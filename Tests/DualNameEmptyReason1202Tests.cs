using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-02 결정(이름 품질 묶음 '정해 주실 것' — 이중 이름 Daniel·Ethan 0개): 영어 이름을 넣었는데 후보가 0이면 /dual-name 이 까닭을 사실대로 알린다.
/// 서버는 includeEmptyReason: true 요청에만 {candidates, emptyReason} 을 주고(옛 화면·dump-gen 은 배열 그대로), 까닭은 엔진의 후보 관문
/// (DualNameEngine.TransliterationRejectReason — CreateCandidate 가 같은 함수를 쓴다)에서 나온다.
/// 기대값은 지도 원자료(EnglishKoreanNameMap)와 사전(HanjaData.FindByReading + 불용·뜻 판정)으로 테스트 안에서 따로 센다.
/// </summary>
public class DualNameEmptyReason1202Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly DualNameEngine _engine;

    public DualNameEmptyReason1202Tests()
    {
        HanjaData.LoadExternalData();
        _engine = new DualNameEngine(_saju, _yongshin);
    }

    private static readonly DateTime[] Births = { new(2025, 3, 2), new(2024, 3, 15), new(2021, 7, 8) };
    private static readonly TimeSpan?[] Times = { null, new TimeSpan(9, 30, 0) };
    private static readonly string[] Genders = { "male", "female", "none" };
    private static readonly string?[] Elements = { null, "木", "火", "土", "金", "水" };

    private static IEnumerable<string> EnglishNames()
        => EnglishKoreanNameMap.GetMappings().Select(m => m.English).Distinct(StringComparer.OrdinalIgnoreCase);

    private static List<string> TransliterationsOf(string english)
        => EnglishKoreanNameMap.FindByEnglishName(english).SelectMany(m => m.Korean).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>음절에 이름에 쓸 수 있는 글자가 있는가 — 검사 대상(HanjaSelector)을 거치지 않고 사전에서 불용·뜻 없음을 따로 거른다</summary>
    private static bool SyllableUsableIndependent(string syllable)
        => HanjaData.FindByReading(syllable).Any(h => !HanjaData.IsForbiddenNameHanja(h.Character) && !string.IsNullOrEmpty(h.Meaning));

    // ═══════════════════════════════════════════════════════════════
    // 관문 = 엔진 출력 — 까닭을 말하는 표기와 엔진이 버린 표기가 같다
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Gate_MatchesEngineOutput_AllMappings_GendersBirthsTimes()
    {
        var mismatches = new List<string>();
        int empty = 0;
        foreach (var english in EnglishNames())
        {
            var translits = TransliterationsOf(english);
            var expected = translits.Where(k => DualNameEngine.TransliterationRejectReason(k) == null).ToList();
            foreach (var gender in Genders)
                foreach (var birth in Births)
                    foreach (var time in Times)
                    {
                        var got = (await _engine.GenerateDualNamesAsync("김", english, birth, gender, "neutral", time)).Select(c => c.KoreanName).ToList();
                        if (!got.SequenceEqual(expected))
                            mismatches.Add($"{english} {gender} {birth:yyyy-MM-dd} {time}: 엔진 [{string.Join(",", got)}] ≠ 관문 통과 [{string.Join(",", expected)}]");
                    }

            var why = DualNameEngine.ExplainEmptyResult(english);
            if (expected.Count == 0)
            {
                empty++;
                if (why == null) { mismatches.Add($"{english}: 0개인데 까닭 없음"); continue; }
                Assert.Equal(DualNameEmptyReason.NoUsableTransliteration, why.Code);
                Assert.Equal(translits, why.Transliterations.Select(t => t.Korean).ToList());
            }
            else if (why != null)
            {
                mismatches.Add($"{english}: 후보가 있는데 까닭 {why.Code}");
            }
        }
        Assert.True(mismatches.Count == 0, string.Join("\n", mismatches.Take(30)));
        // 지도 110개 중 0개인 영어 이름 — 2026-12-02 67개(10-28 기록 65 + 12-01 단열·이단을 지운 Daniel·Ethan). 줄면 화면 문장이 덜 나올 뿐이라 하한만 본다
        Assert.True(empty >= 60, $"0개 영어 이름 {empty}");
    }

    [Fact]
    public void NoHanjaSyllables_AreExactlyTheUnusableSyllables_AndSelectAgrees_ForEveryGenderAndYongshin()
    {
        // 지도의 모든 한글 표기 음절 — '쓸 한자 없음' 판정이 사전 독립 판정과 같고, Select 가 그 음절에 쓸 수 없는 글자(또는 null)를 내는 것과
        // 성별 3 × 용신(없음·오행 5) × 희신·기신 조합 모두에서 같다(까닭이 성별·출생일과 무관하다는 전제)
        var syllables = EnglishKoreanNameMap.GetMappings().SelectMany(m => m.Korean).SelectMany(k => k.Select(c => c.ToString()))
            .Where(s => s[0] >= 0xAC00 && s[0] <= 0xD7A3).Distinct(StringComparer.Ordinal).ToList();
        Assert.True(syllables.Count > 100, $"음절 {syllables.Count}");
        var bad = new List<string>();
        int unusable = 0;
        foreach (var s in syllables)
        {
            var independent = SyllableUsableIndependent(s);
            if (!independent) unusable++;
            if (HanjaSelector.HasUsableHanja(s) != independent) bad.Add($"{s}: HasUsableHanja {!independent}");
            foreach (var gender in Genders)
                foreach (var p in Elements)
                    foreach (var hee in Elements)
                    {
                        var h = HanjaSelector.Select(s, gender, p, hee, p == null ? null : "土")[0];
                        var selectUsable = h != null && !HanjaData.IsForbiddenNameHanja(h.Character) && !string.IsNullOrEmpty(h.Meaning);
                        if (selectUsable != independent) bad.Add($"{s} {gender} {p}/{hee}: Select {h?.Character ?? "null"}");
                    }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
        Assert.True(unusable > 40, $"쓸 한자 없는 음절 {unusable}"); // 2026-12-02 지도 음절 123개 중 57개 안팎

        // 표기마다 까닭 = 독립 판정(길이 → 한글 → 쓸 수 없는 음절 — 지도에는 엔진 금칙어가 든 표기가 없다)
        foreach (var korean in EnglishKoreanNameMap.GetMappings().SelectMany(m => m.Korean).Distinct(StringComparer.Ordinal))
        {
            var r = DualNameEngine.TransliterationRejectReason(korean);
            var missing = korean.Select(c => c.ToString()).Where(x => !SyllableUsableIndependent(x)).Distinct().ToList();
            if (korean.Length < 2) { Assert.Equal(DualTransliterationRejection.TooShort, r?.Code); continue; }
            if (missing.Count == 0) { Assert.Null(r); continue; }
            Assert.NotNull(r);
            Assert.Equal(DualTransliterationRejection.NoHanja, r!.Code);
            Assert.Equal(missing, r.Syllables);
            Assert.Empty(r.Words);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 손 사례
    // ═══════════════════════════════════════════════════════════════

    private static string Describe(DualNameEmptyReason? r)
        => r == null ? "null"
            : r.Code + ":" + string.Join(" ", r.Transliterations.Select(t =>
                $"{t.Korean}/{t.Code}" + (t.Syllables.Count > 0 ? $"[{string.Join("·", t.Syllables)}]" : "") + (t.Words.Count > 0 ? $"<{string.Join("·", t.Words)}>" : "")));

    [Theory]
    [InlineData("Daniel", "no-usable-transliteration:다니엘/no-hanja[엘]")]
    [InlineData("daniel", "no-usable-transliteration:다니엘/no-hanja[엘]")] // 지도 찾기는 대소문자 무시(엔진과 같다)
    [InlineData("Ethan", "no-usable-transliteration:이든/no-hanja[든]")]
    [InlineData("Michael", "no-usable-transliteration:마이클/no-hanja[클] 미카엘/no-hanja[카·엘]")]
    [InlineData("Emily", "no-usable-transliteration:에밀리/no-hanja[에]")] // 에 = 曀·恚 — 사전에 있지만 모두 불용
    [InlineData("Grace", "no-usable-transliteration:그레이스/no-hanja[그·레·스]")]
    [InlineData("Paul", "no-usable-transliteration:바울/no-hanja[바] 폴/too-short")]
    [InlineData("Sam", "no-usable-transliteration:샘/too-short")]
    [InlineData("Ella", "not-in-map:")] // 지도에 없는 이름 — 직접 음역은 아직 빈 목록
    [InlineData("Aiden", "not-in-map:")]
    [InlineData("Noah", "null")]
    [InlineData("Mia", "null")] // 사용자가 넣은 영어 이름은 관문(낱말 표)을 거치지 않는다 — 미아 후보가 있다
    [InlineData("John", "null")] // 존은 한 음절이지만 요한이 후보다
    [InlineData("", "null")]
    public void ExplainEmptyResult_HandCases(string english, string expected)
        => Assert.Equal(expected, Describe(DualNameEngine.ExplainEmptyResult(english)));

    [Fact]
    public void ExplainEmptyResult_NullEnglishName_IsNull() => Assert.Null(DualNameEngine.ExplainEmptyResult(null));

    [Fact]
    public void TransliterationRejectReason_OrderAndCodes_LikeCreateCandidate()
    {
        // 지도에는 없는 까닭 둘(금칙어·한글 아님)과 검사 순서(길이 → 금칙어 → 한글 → 음절) — CreateCandidate 의 옛 순서 그대로
        Assert.Equal(DualTransliterationRejection.TooShort, DualNameEngine.TransliterationRejectReason("존")!.Code);
        Assert.Equal(DualTransliterationRejection.TooShort, DualNameEngine.TransliterationRejectReason("")!.Code);
        Assert.Equal(DualTransliterationRejection.TooShort, DualNameEngine.TransliterationRejectReason("병")!.Code); // 한 음절이 먼저
        var forbidden = DualNameEngine.TransliterationRejectReason("죽바보")!;
        Assert.Equal(DualTransliterationRejection.ForbiddenWord, forbidden.Code);
        Assert.Equal(new[] { "죽", "바보" }, forbidden.Words); // 표기 안 위치 순
        Assert.Empty(forbidden.Syllables);
        Assert.Equal(DualTransliterationRejection.NotHangul, DualNameEngine.TransliterationRejectReason("노a")!.Code);
        Assert.Equal(DualTransliterationRejection.NoHanja, DualNameEngine.TransliterationRejectReason("엘엘")!.Code);
        Assert.Equal(new[] { "엘" }, DualNameEngine.TransliterationRejectReason("엘엘")!.Syllables); // 겹침 없이
        Assert.Null(DualNameEngine.TransliterationRejectReason("노아"));
    }

    // ═══════════════════════════════════════════════════════════════
    // 컨트롤러 — includeEmptyReason 을 켠 요청만 새 꼴
    // ═══════════════════════════════════════════════════════════════

    private sealed class NullTracker : IUsageTracker
    {
        public Task TrackAsync(string eventType, string key) => Task.CompletedTask;
    }

    private RecommendationsController Recs()
        => new(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, _engine, null!, null!, null!, null!, null!, null!, null!, new NullTracker());

    private static DualNameRequestDto Request(string? english, string gender = "male", bool include = true) => new()
    {
        LastName = "김", PreferredEnglishName = english, BirthDate = "2025-03-02", Gender = gender, Tone = "neutral", IncludeEmptyReason = include,
    };

    [Fact]
    public async Task Controller_WithoutFlag_KeepsArrayShape()
    {
        var ok = Assert.IsType<OkObjectResult>((await Recs().GenerateDualNames(Request("Daniel", include: false))).Result);
        Assert.Empty(Assert.IsType<List<DualNameCandidate>>(ok.Value));
        ok = Assert.IsType<OkObjectResult>((await Recs().GenerateDualNames(Request("Noah", include: false))).Result);
        Assert.NotEmpty(Assert.IsType<List<DualNameCandidate>>(ok.Value));
    }

    [Fact]
    public async Task Controller_WithFlag_ReturnsCandidatesAndReason()
    {
        async Task<DualNameResponseDto> Call(DualNameRequestDto r)
            => Assert.IsType<DualNameResponseDto>(Assert.IsType<OkObjectResult>((await Recs().GenerateDualNames(r)).Result).Value);

        var daniel = await Call(Request("Daniel"));
        Assert.Empty(daniel.Candidates);
        Assert.NotNull(daniel.EmptyReason);
        Assert.Equal("no-usable-transliteration", daniel.EmptyReason!.Code);
        var t = Assert.Single(daniel.EmptyReason.Transliterations);
        Assert.Equal(("다니엘", "no-hanja"), (t.Korean, t.Reason));
        Assert.Equal(new[] { "엘" }, t.Syllables);
        Assert.Empty(t.Words);

        var ella = await Call(Request("Ella", "female"));
        Assert.Empty(ella.Candidates);
        Assert.Equal("not-in-map", ella.EmptyReason!.Code);
        Assert.Empty(ella.EmptyReason.Transliterations);

        // 후보가 있으면 까닭 없음 — 같은 후보가 배열 꼴과 같다
        var noah = await Call(Request("Noah"));
        Assert.NotEmpty(noah.Candidates);
        Assert.Null(noah.EmptyReason);
        var noahArray = (List<DualNameCandidate>)((OkObjectResult)(await Recs().GenerateDualNames(Request("Noah", include: false))).Result!).Value!;
        Assert.Equal(noahArray.Select(c => c.KoreanName + string.Concat(c.HanjaCharacters)), noah.Candidates.Select(c => c.KoreanName + string.Concat(c.HanjaCharacters)));

        // 영어 이름을 비운 기본 목록 — 까닭은 영어 이름 갈래에서만
        foreach (var g in Genders)
        {
            var blank = await Call(Request(null, g));
            Assert.NotEmpty(blank.Candidates);
            Assert.Null(blank.EmptyReason);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // HTTP — 화면이 읽는 JSON 키, 그리고 서버가 모르는 칸을 무시한다는 전제(새 화면이 옛 서버에 includeEmptyReason 을 보내도 배열이 온다)
    // ═══════════════════════════════════════════════════════════════

    private static async Task<(int Status, JsonElement Body)> PostAsync(ApiHostFactory factory, string visitor, object body)
    {
        var context = await factory.Server.SendAsync(c =>
        {
            c.Request.Method = "POST";
            c.Request.Scheme = "https";
            c.Request.Host = new HostString("localhost");
            c.Request.Path = "/api/v1/recommendations/dual-name";
            c.Connection.RemoteIpAddress = IPAddress.Parse("10.21.157.68");
            c.Request.Headers["CF-Connecting-IP"] = visitor;
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body));
            c.Request.ContentType = "application/json";
            c.Request.ContentLength = bytes.Length;
            c.Request.Body = new MemoryStream(bytes);
        });
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        return (context.Response.StatusCode, JsonDocument.Parse(text).RootElement.Clone());
    }

    [Fact]
    public async Task Http_JsonShape_FlagObject_NoFlagArray_UnknownFieldIgnored()
    {
        using var factory = new ApiHostFactory("Production");

        var (status, body) = await PostAsync(factory, "203.0.113.121", new
        {
            lastName = "김", preferredEnglishName = "Daniel", birthDate = "2025-03-02", gender = "male", tone = "neutral", includeEmptyReason = true,
        });
        Assert.Equal(200, status);
        Assert.Equal(JsonValueKind.Object, body.ValueKind);
        Assert.Equal(0, body.GetProperty("candidates").GetArrayLength());
        var reason = body.GetProperty("emptyReason");
        Assert.Equal("no-usable-transliteration", reason.GetProperty("code").GetString());
        var t = reason.GetProperty("transliterations")[0];
        Assert.Equal("다니엘", t.GetProperty("korean").GetString());
        Assert.Equal("no-hanja", t.GetProperty("reason").GetString());
        Assert.Equal("엘", t.GetProperty("syllables")[0].GetString());
        Assert.Equal(0, t.GetProperty("words").GetArrayLength());

        (status, body) = await PostAsync(factory, "203.0.113.122", new
        {
            lastName = "김", preferredEnglishName = "Noah", birthDate = "2025-03-02", gender = "male", tone = "neutral", includeEmptyReason = true,
        });
        Assert.Equal(200, status);
        Assert.True(body.GetProperty("candidates").GetArrayLength() > 0);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("emptyReason").ValueKind);

        // 칸이 없으면 옛 꼴 — 배열
        (status, body) = await PostAsync(factory, "203.0.113.123", new
        {
            lastName = "김", preferredEnglishName = "Daniel", birthDate = "2025-03-02", gender = "male", tone = "neutral",
        });
        Assert.Equal(200, status);
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        Assert.Equal(0, body.GetArrayLength());

        // 서버가 모르는 칸은 400 이 아니라 무시 — includeEmptyReason 을 모르는 옛 서버가 새 화면 요청에 배열로 답하는 근거(System.Text.Json 기본값)
        (status, body) = await PostAsync(factory, "203.0.113.124", new
        {
            lastName = "김", preferredEnglishName = "Noah", birthDate = "2025-03-02", gender = "male", tone = "neutral", someFutureField = true,
        });
        Assert.Equal(200, status);
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        Assert.True(body.GetArrayLength() > 0);
    }
}
