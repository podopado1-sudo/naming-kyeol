using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 이름 비교(POST /recommendations/compare, 2026-12-16 — /compare 화면). 지키는 것:
/// ① 이름마다 /evaluate 와 같은 값(한자 후보 표만 비운다) — 같은 컨트롤러의 EvaluateName 을 불러 직렬화째 대조한다
/// ② 넣은 차례 그대로, 2~5개만, 모두 검사한 뒤 평가(뒤쪽 이름이 틀리면 평가 서비스를 부르지 않는다), 틀린 이름의 400 은 /evaluate 와 같은 본문
/// ③ 서버 로그에 이름·성씨·출생 정보·한자가 없다(개수만) ④ 사용 통계 키는 성공한 요청 하나에 'compare' 하나
/// ⑤ 아기 수 = 출생 통계 파일 그대로(두 글자는 names, 그 밖은 otherNames — 10명 미만은 null), 엔진의 2음절 판정(NameCounts)은 그대로
/// ⚠️ 이름에 넣는 한자는 코드포인트 숫자(<see cref="Cp"/>)로만 적는다.
/// </summary>
public class NameCompare1216Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public NameCompare1216Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private static string Cp(int codePoint) => char.ConvertFromUtf32(codePoint);

    private sealed class CollectingLogger<T> : ILogger<T>
    {
        public List<string> Texts { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            Texts.Add(state.ToString() ?? "");
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Texts.Add(formatter(state, exception));
            if (state is IEnumerable<KeyValuePair<string, object?>> props)
                foreach (var kv in props) Texts.Add($"{kv.Key}={kv.Value}");
            if (exception != null) Texts.Add(exception.ToString());
        }
    }

    private sealed class RecordingTracker : IUsageTracker
    {
        public List<(string EventType, string Key)> Events { get; } = new();
        public Task TrackAsync(string eventType, string key) { Events.Add((eventType, key)); return Task.CompletedTask; }
    }

    /// <summary>진짜 평가 서비스를 부르면서 불린 횟수를 센다.</summary>
    private sealed class CountingEvaluationService(INameEvaluationService inner) : INameEvaluationService
    {
        public int Calls { get; private set; }

        public Task<NameEvaluationResultDto> EvaluateNameAsync(
            string name, string lastName, DateTime? birthDate, string gender, string tone,
            TimeSpan? birthTime = null, HanjaPicks? picks = null)
        {
            Calls++;
            return inner.EvaluateNameAsync(name, lastName, birthDate, gender, tone, birthTime, picks);
        }
    }

    private sealed class Api
    {
        public CollectingLogger<RecommendationsController> Logger { get; } = new();
        public RecordingTracker Tracker { get; } = new();
        public CountingEvaluationService Service { get; }
        public RecommendationsController Controller { get; }

        public Api(INameEvaluationService real)
        {
            Service = new CountingEvaluationService(real);
            // 평가·비교 엔드포인트가 쓰는 것은 로거·평가 서비스·사용 통계뿐이다
            Controller = new RecommendationsController(null!, null!, Logger,
                null!, null!, null!, null!, null!, null!, null!, null!, Service, Tracker);
        }
    }

    private Api NewApi() => new(new NameEvaluationService(
        new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine()),
        new ExplanationEngine()));

    private static readonly JsonSerializerOptions ApiJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static string Json(object value) => JsonSerializer.Serialize(value, ApiJsonOptions);

    private static NameCompareRequestDto Compare(
        string lastName, (string Name, string? Hanja)[] names, string? date = null, string? time = null,
        string gender = "none", string tone = "neutral", string? lastNameHanja = null)
        => new()
        {
            LastName = lastName, LastNameHanja = lastNameHanja, BirthDate = date ?? "", BirthTime = time,
            Gender = gender, Tone = tone,
            Names = names.Select(n => new NameCompareEntryDto { Name = n.Name, NameHanja = n.Hanja }).ToList(),
        };

    private static NameEvaluateRequestDto EvaluateOf(NameCompareRequestDto c, NameCompareEntryDto e) => new()
    {
        Name = e.Name, NameHanja = e.NameHanja, LastName = c.LastName, LastNameHanja = c.LastNameHanja,
        BirthDate = c.BirthDate, BirthTime = c.BirthTime, Gender = c.Gender, Tone = c.Tone,
    };

    private static T Ok<T>(ActionResult<T> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<T>(ok.Value);
    }

    private static object BadValue<T>(ActionResult<T> result)
        => Assert.IsType<BadRequestObjectResult>(result.Result).Value!;

    private static string ErrorOf(object value) => (string)value.GetType().GetProperty("error")!.GetValue(value)!;

    // ═══════════════════════════════════════════════════════════════
    // ① /evaluate 와 같은 값 · 넣은 차례
    // ═══════════════════════════════════════════════════════════════

    public static IEnumerable<object?[]> SameAsEvaluateCases() => new[]
    {
        new object?[] { "김", new[] { "서윤", "하늘", "도윤" }, new string?[] { null, null, null }, null, null, "female", "neutral", null },
        new object?[] { "김", new[] { "은결", "아인" }, new string?[] { null, null }, "2026-11-07", null, "female", "soft", null },
        new object?[] { "박", new[] { "나래", "율", "다니엘", "서아린", "준" }, new string?[] { null, null, null, null, null }, "2024-03-15", "09:30", "male", "strong", null },
        // 한자를 정한 이름과 정하지 않은 이름을 섞는다 — 瑞潤(서윤)·道*(도윤, 둘째 자동)·'-' 한글로 둔 칸
        new object?[] { "이", new[] { "서윤", "도윤", "하늘" }, new string?[] { Cp(0x745E) + Cp(0x6F64), Cp(0x9053) + "*", "--" }, "2021-07-08", null, "none", "neutral", null },
        // 성씨 한자(柳) — 모든 이름에 같이 쓴다
        new object?[] { "유", new[] { "하린", "서아" }, new string?[] { null, null }, "2023-11-20", null, "female", "neutral", Cp(0x67F3) },
        // 앞뒤 공백·NFC — /evaluate 처럼 다듬은 값으로 평가한다
        new object?[] { " 김 ", new[] { " 지우 ", "지민" }, new string?[] { null, null }, null, null, "male", "neutral", null },
    };

    [Theory]
    [MemberData(nameof(SameAsEvaluateCases))]
    public async Task Compare_EachItem_IsEvaluateResult_WithoutCandidateTable(
        string lastName, string[] names, string?[] hanja, string? date, string? time, string gender, string tone, string? lastNameHanja)
    {
        var request = Compare(lastName, names.Select((n, i) => (n, hanja[i])).ToArray(), date, time, gender, tone, lastNameHanja);
        var api = NewApi();
        var result = Ok(await api.Controller.CompareNames(request));

        Assert.Equal(names.Length, result.Items.Count);
        for (int i = 0; i < names.Length; i++)
        {
            var single = Ok(await NewApi().Controller.EvaluateName(
                EvaluateOf(request, new NameCompareEntryDto { Name = names[i], NameHanja = hanja[i] })));
            var item = result.Items[i];
            Assert.Equal(names[i].Trim(), item.Evaluation.Name);                 // 넣은 차례
            Assert.Empty(item.Evaluation.HanjaCandidates);                       // 후보 표만 비운다
            single.HanjaCandidates = new();
            Assert.Equal(Json(single), Json(item.Evaluation));
        }

        Assert.Equal(new[] { ("endpoint", "compare") }, api.Tracker.Events);
        Assert.Equal(names.Length, api.Service.Calls);
    }

    [Fact]
    public async Task Compare_Births_AreTheStatsFile_TenOrMoreOnly()
    {
        var request = Compare("김", new (string, string?)[] { ("서윤", null), ("율", null), ("다니엘", null), ("서아린", null), ("뷁뷁", null) });
        var result = Ok(await NewApi().Controller.CompareNames(request));

        var stats = JsonDocument.Parse(File.ReadAllText(StatsPath())).RootElement;
        (long, long)? FromFile(string section, string name)
            => stats.GetProperty(section).TryGetProperty(name, out var v) ? (v.GetProperty("m").GetInt64(), v.GetProperty("f").GetInt64()) : null;

        Assert.Equal(FromFile("names", "서윤"), Pair(result.Items[0].Births));
        Assert.Equal(FromFile("otherNames", "율"), Pair(result.Items[1].Births));
        Assert.Equal(FromFile("otherNames", "다니엘"), Pair(result.Items[2].Births));
        Assert.NotNull(result.Items[0].Births);
        Assert.NotNull(result.Items[1].Births);
        Assert.NotNull(result.Items[2].Births);
        Assert.Null(result.Items[3].Births);   // 서아린 — 10명 미만(파일에 없음)
        Assert.Null(result.Items[4].Births);
        var b = result.Items[0].Births!;
        Assert.Equal(b.Male + b.Female, b.Total);

        static (long, long)? Pair(NameBirthCountDto? d) => d is null ? null : (d.Male, d.Female);
    }

    private static string StatsPath()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                var p = Path.Combine(dir.FullName, "data", "name-gender-stats.json");
                if (File.Exists(p)) return p;
                dir = dir.Parent;
            }
        }
        throw new FileNotFoundException("data/name-gender-stats.json");
    }

    // ═══════════════════════════════════════════════════════════════
    // ② 2~5개 · 틀린 이름 · 모두 검사한 뒤 평가
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    public async Task Compare_NameCount_OutsideTwoToFive_Is400(int count)
    {
        var names = Enumerable.Range(0, count).Select(i => (new[] { "서윤", "하늘", "도윤", "은결", "아인", "지우" }[i], (string?)null)).ToArray();
        var api = NewApi();
        var value = BadValue(await api.Controller.CompareNames(Compare("김", names)));
        Assert.Equal("이름은 2~5개를 넣어 주세요.", ErrorOf(value));
        Assert.Equal(0, api.Service.Calls);
        Assert.Empty(api.Tracker.Events);
    }

    [Fact]
    public async Task Compare_NullNamesOrEntry_Is400()
    {
        var api = NewApi();
        var none = Compare("김", Array.Empty<(string, string?)>());
        none.Names = null;
        Assert.Equal("이름은 2~5개를 넣어 주세요.", ErrorOf(BadValue(await api.Controller.CompareNames(none))));

        var holed = Compare("김", new (string, string?)[] { ("서윤", null), ("하늘", null) });
        holed.Names![1] = null!;
        Assert.Equal("이름은 2~5개를 넣어 주세요.", ErrorOf(BadValue(await api.Controller.CompareNames(holed))));
        Assert.Equal(0, api.Service.Calls);
        Assert.Empty(api.Tracker.Events);
    }

    [Fact]
    public void Compare_RequestDto_ModelValidation_SameLimits()
    {
        static List<ValidationResult> Validate(object o)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(o, new ValidationContext(o), results, validateAllProperties: true);
            return results;
        }

        Assert.Empty(Validate(Compare("김", new (string, string?)[] { ("서윤", null), ("하늘", null) })));
        // 개수는 모델 검증이 아니라 컨트롤러가 막는다 — 그래야 HTTP 로도 {error} 꼴이다(아래 Compare_Http_*)
        Assert.Empty(Validate(Compare("김", new (string, string?)[] { ("서윤", null) })));
        Assert.Empty(Validate(Compare("김", Enumerable.Repeat(("서윤", (string?)null), 6).ToArray())));
        Assert.Contains(Validate(Compare("김씨네", new (string, string?)[] { ("서윤", null), ("하늘", null) })), r => r.ErrorMessage == "성씨는 1~2자여야 합니다.");
        Assert.Contains(Validate(new NameCompareEntryDto { Name = new string('가', 11) }), r => r.ErrorMessage == "이름은 1~10자여야 합니다.");
        Assert.Contains(Validate(new NameCompareEntryDto { Name = "서윤", NameHanja = new string('*', 65) }), r => r.ErrorMessage == "이름 한자는 이름 글자 수만큼 넣어 주세요.");

        // 칸 길이 제한이 /evaluate 요청과 같다
        static int Max(Type t, string p) => ((StringLengthAttribute)Attribute.GetCustomAttribute(t.GetProperty(p)!, typeof(StringLengthAttribute))!).MaximumLength;
        foreach (var p in new[] { "LastName", "LastNameHanja", "BirthDate", "BirthTime", "Gender", "Tone" })
            Assert.Equal(Max(typeof(NameEvaluateRequestDto), p), Max(typeof(NameCompareRequestDto), p));
        foreach (var p in new[] { "Name", "NameHanja" })
            Assert.Equal(Max(typeof(NameEvaluateRequestDto), p), Max(typeof(NameCompareEntryDto), p));
    }

    // ═══════════════════════════════════════════════════════════════
    // HTTP 층(Program.cs 그대로 — 모델 검증·리미터 포함). 방문자 주소는 문서용 대역 203.0.113.x
    // ═══════════════════════════════════════════════════════════════

    private static async Task<(int Status, JsonElement Body)> PostCompareAsync(ApiHostFactory factory, string visitor, string json)
    {
        var ctx = await factory.Server.SendAsync(c =>
        {
            c.Request.Method = "POST";
            c.Request.Scheme = "https";
            c.Request.Host = new Microsoft.AspNetCore.Http.HostString("localhost");
            c.Request.Path = "/api/v1/recommendations/compare";
            c.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.21.157.68");
            c.Request.Headers["CF-Connecting-IP"] = visitor;
            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            c.Request.ContentType = "application/json";
            c.Request.ContentLength = bytes.Length;
            c.Request.Body = new MemoryStream(bytes);
        });
        var text = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        using var doc = JsonDocument.Parse(text);
        return (ctx.Response.StatusCode, doc.RootElement.Clone());
    }

    [Fact]
    public async Task Compare_Http_WrongCount_IsErrorShapedBody_LikeApiTable()
    {
        using var factory = new ApiHostFactory("Development");
        const string tail = "\"lastName\":\"김\",\"gender\":\"none\",\"tone\":\"neutral\"";
        var bodies = new[]
        {
            "{\"names\":[{\"name\":\"서윤\"}]," + tail + "}",
            "{\"names\":[" + string.Join(",", Enumerable.Repeat("{\"name\":\"서윤\"}", 6)) + "]," + tail + "}",
            "{\"names\":[]," + tail + "}",
            "{\"names\":null," + tail + "}",
            "{" + tail + "}",
            "{\"names\":[{\"name\":\"서윤\"},null]," + tail + "}",
        };
        for (var i = 0; i < bodies.Length; i++)
        {
            var (status, body) = await PostCompareAsync(factory, $"203.0.113.{120 + i}", bodies[i]);
            Assert.Equal(400, status);
            Assert.Equal("이름은 2~5개를 넣어 주세요.", body.GetProperty("error").GetString());
        }

        // 이름 한 칸의 길이는 /evaluate 와 같은 모델 검증(errors) — 화면(lib/api.ts messageFor)은 두 꼴을 모두 읽는다
        var (longStatus, longBody) = await PostCompareAsync(factory, "203.0.113.130",
            "{\"names\":[{\"name\":\"서윤\"},{\"name\":\"" + new string('가', 11) + "\"}]," + tail + "}");
        Assert.Equal(400, longStatus);
        Assert.Contains("이름은 1~10자여야 합니다.", longBody.GetRawText());

        // 맞는 요청은 200 — 이름마다 평가와 아기 수
        var (okStatus, okBody) = await PostCompareAsync(factory, "203.0.113.131",
            "{\"names\":[{\"name\":\"서윤\"},{\"name\":\"하늘\"}]," + tail + "}");
        Assert.Equal(200, okStatus);
        var items = okBody.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("김서윤", items[0].GetProperty("evaluation").GetProperty("fullName").GetString());
        Assert.True(items[1].GetProperty("births").GetProperty("total").GetInt32() >= 10);
    }

    public static IEnumerable<object?[]> BadEntryCases() => new[]
    {
        new object?[] { "ㅅ", null, "김", null, null },                 // 낱자모
        new object?[] { "서 윤", null, "김", null, null },              // 가운데 공백
        new object?[] { Cp(0x745E) + Cp(0x6F64), null, "김", null, null }, // 한자로 친 이름(화면이 한글로 바꿔 보낸다)
        new object?[] { "", null, "김", null, null },
        new object?[] { "서윤", Cp(0x9053) + "*", "김", null, null },   // 道 는 '서'로 읽지 않는다 — reading_mismatch
        new object?[] { "서윤", "*", "김", null, null },                // 한자 칸 수가 다르다
        new object?[] { "서윤", null, "김", "2024-13-40", null },       // 날짜
        new object?[] { "서윤", null, "김", "2024-03-15", "25:00" },    // 시각
        new object?[] { "서윤", null, "金", null, null },               // 한글 아닌 성씨
    };

    [Theory]
    [MemberData(nameof(BadEntryCases))]
    public async Task Compare_BadEntry_SameBodyAsEvaluate_AndNothingEvaluated(
        string badName, string? badHanja, string lastName, string? date, string? time)
    {
        var request = Compare(lastName, new (string, string?)[] { ("하늘", null), (badName, badHanja), ("도윤", null) }, date, time);
        var api = NewApi();
        var compared = BadValue(await api.Controller.CompareNames(request));

        var single = BadValue(await NewApi().Controller.EvaluateName(EvaluateOf(request, request.Names![1])));
        Assert.Equal(Json(single), Json(compared));
        Assert.Equal(0, api.Service.Calls);        // 앞쪽 '하늘'도 평가하지 않았다
        Assert.Empty(api.Tracker.Events);
    }

    [Fact]
    public async Task Compare_BadGenderOrTone_SameAsEvaluate()
    {
        foreach (var (gender, tone) in new[] { ("girl", "neutral"), ("female", "loud"), (null!, "neutral") })
        {
            var request = Compare("김", new (string, string?)[] { ("하늘", null), ("도윤", null) }, gender: gender, tone: tone);
            var compared = BadValue(await NewApi().Controller.CompareNames(request));
            var single = BadValue(await NewApi().Controller.EvaluateName(EvaluateOf(request, request.Names![0])));
            Assert.Equal(Json(single), Json(compared));
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // ③ 로그 · ④ 사용 통계
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Compare_Logs_OnlyCount_NoNamesBirthOrHanja()
    {
        var api = NewApi();
        var request = Compare("남궁", new (string, string?)[] { ("서윤", Cp(0x745E) + Cp(0x6F64)), ("하늘", null), ("도담", null) },
            "2024-03-15", "09:30", "female", "soft");
        Ok(await api.Controller.CompareNames(request));

        var all = string.Join("\n", api.Logger.Texts);
        Assert.Contains("이름 비교 요청: 3개", all);
        foreach (var secret in new[] { "서윤", "하늘", "도담", "남궁", "2024", "09:30", Cp(0x745E), "female", "soft" })
            Assert.DoesNotContain(secret, all);

        // 틀린 요청도 이름을 남기지 않는다
        var bad = NewApi();
        BadValue(await bad.Controller.CompareNames(Compare("김", new (string, string?)[] { ("하늘", null), ("ㅅ윤", null) })));
        Assert.DoesNotContain("하늘", string.Join("\n", bad.Logger.Texts));
    }

    [Fact]
    public async Task Compare_Usage_OneCompareKey_EvenWithHanja()
    {
        var api = NewApi();
        Ok(await api.Controller.CompareNames(Compare("김", new (string, string?)[] { ("서윤", Cp(0x745E) + "*"), ("하늘", null) })));
        Ok(await api.Controller.CompareNames(Compare("김", new (string, string?)[] { ("서윤", null), ("하늘", null), ("도윤", null) })));
        Assert.Equal(new[] { ("endpoint", "compare"), ("endpoint", "compare") }, api.Tracker.Events);
    }

    [Fact]
    public void Compare_UsesExpensiveLimiter_LikeEvaluate()
    {
        var attr = typeof(RecommendationsController).GetCustomAttributes(typeof(Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute), true)
            .Cast<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>().Single();
        Assert.Equal("expensive", attr.PolicyName);
        var method = typeof(RecommendationsController).GetMethod(nameof(RecommendationsController.CompareNames))!;
        var route = (HttpPostAttribute)Attribute.GetCustomAttribute(method, typeof(HttpPostAttribute))!;
        Assert.Equal("compare", route.Template);
    }

    // ═══════════════════════════════════════════════════════════════
    // ⑤ 출생 통계 파일 — 두 글자가 아닌 이름은 엔진이 읽지 않는 칸에만
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void StatsFile_OtherNames_AreHangul_NotTwoSyllables_TenOrMore()
    {
        var root = JsonDocument.Parse(File.ReadAllText(StatsPath())).RootElement;
        long min = root.GetProperty("minNameTotal").GetInt64();
        Assert.Equal(10, min);   // 화면 문장 '10명 미만'이 이 값을 쓴다(frontend lib/compare-text.ts)

        var others = root.GetProperty("otherNames").EnumerateObject().ToList();
        Assert.True(others.Count > 400, others.Count.ToString());
        foreach (var p in others)
        {
            Assert.Matches(new Regex("^[가-힣]+$"), p.Name);
            Assert.NotEqual(2, p.Name.Length);
            long total = p.Value.GetProperty("m").GetInt64() + p.Value.GetProperty("f").GetInt64();
            Assert.True(total >= min, p.Name);
            Assert.False(root.GetProperty("names").TryGetProperty(p.Name, out _), p.Name);
            // 엔진의 실명·성별 판정은 2음절만 — 세 글자 이름을 실명으로 읽지 않는다
            Assert.Null(NameGenderData.NameCounts(p.Name, 1));
        }

        foreach (var p in root.GetProperty("names").EnumerateObject())
        {
            Assert.Equal(2, p.Name.Length);
            var counts = NameGenderData.BirthCounts(p.Name);
            Assert.Equal((p.Value.GetProperty("m").GetInt64(), p.Value.GetProperty("f").GetInt64()), counts);
        }
    }
}
