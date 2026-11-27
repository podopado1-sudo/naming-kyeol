using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 서버 입력 검사(BE-3) — 성·이름 한글 검사 공용 헬퍼(NameInput), 엄격 날짜·시각 파서 + 범위(BirthInput), 컨트롤러 400 문장,
/// 입력 검증 예외 타입(InputValidationException 만 400), 사용량은 성공한 요청만, 부모 기반 길이 가드(NameReversalEngine·ParentBasedNamingEngine).
/// 기대 문장은 프런트 frontend/src/lib/name-input.ts·tests/fix1127-analysis.test.mjs 의 표와 같은 글자로 적는다(서버·화면이 같은 문장).
/// 표본 이름·성은 지어낸 값(김·이·허·남궁, 서윤·지호·하늘, 2025-03-02).
/// </summary>
public class NameInputTests
{
    private static readonly string Hanja2 = char.ConvertFromUtf32(0x745E) + char.ConvertFromUtf32(0x6F64); // 瑞潤

    [Theory]
    [InlineData("서윤 ", 10, null)]          // 휴대폰 자동완성 끝 공백 — 다듬어 통과
    [InlineData(" 남궁 ", 2, null)]          // 복성 끝 공백
    [InlineData("　하늘﻿", 10, null)] // 전각 공백·BOM(JavaScript trim 과 같은 집합)
    [InlineData("", 10, NameInput.Problem.Empty)]
    [InlineData("   ", 10, NameInput.Problem.Empty)]
    [InlineData("Seoyun", 10, NameInput.Problem.NotHangul)]
    [InlineData("12", 10, NameInput.Problem.NotHangul)]
    [InlineData("서1", 10, NameInput.Problem.NotHangul)]
    [InlineData("ㅋㅋ", 10, NameInput.Problem.Jamo)]
    [InlineData("서ㅇ", 10, NameInput.Problem.Jamo)]
    [InlineData("ᄉ", 10, NameInput.Problem.Jamo)]  // 첫가끝 초성 ㅅ 하나(NFC 로 모이지 않는다)
    [InlineData("서 윤", 10, NameInput.Problem.Space)]
    [InlineData("김 ㅅ", 10, NameInput.Problem.Jamo)]   // 낱자모가 공백보다 먼저(프런트 순서)
    [InlineData("가가가가가가가가가가가", 10, NameInput.Problem.TooLong)]
    [InlineData("남궁민", 2, NameInput.Problem.TooLong)]
    public void ProblemOf_SameOrderAsFrontend(string value, int max, NameInput.Problem? expected)
    {
        Assert.Equal(expected, NameInput.ProblemOf(value, max));
    }

    [Fact]
    public void Clean_NfcAndTrim()
    {
        // 맥·아이폰 입력기의 풀어 쓴 한글(NFD) — NFC 로 모아 한글 음절 둘이 된다
        var nfd = "서윤".Normalize(NormalizationForm.FormD);
        Assert.NotEqual("서윤", nfd);
        Assert.Equal("서윤", NameInput.Clean(nfd));
        Assert.Null(NameInput.ProblemOf(nfd, 10));
        Assert.Equal("서윤", NameInput.Clean("  서윤\t"));
        Assert.Equal("", NameInput.Clean(null));
        Assert.Equal(NameInput.Problem.NotHangul, NameInput.ProblemOf(Hanja2, 10));
        // 홀로 남은 서로게이트 — 정규화하지 못해도 던지지 않고 한글 아님
        Assert.Equal(NameInput.Problem.NotHangul, NameInput.ProblemOf("서\uD83D", 10));
    }

    [Fact]
    public void Messages_SameSentencesAsFrontend()
    {
        // frontend/tests/fix1127-analysis.test.mjs 의 기대 문장과 같은 글자
        Assert.Equal("이름은 한글로만 입력해주세요.", NameInput.MessageFor(NameInput.Problem.NotHangul, "이름", 10));
        Assert.Equal("이름은 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.", NameInput.MessageFor(NameInput.Problem.Jamo, "이름", 10));
        Assert.Equal("이름은 띄어 쓰지 말고 붙여서 입력해주세요.", NameInput.MessageFor(NameInput.Problem.Space, "이름", 10));
        Assert.Equal("이름은 10글자까지 입력할 수 있어요.", NameInput.MessageFor(NameInput.Problem.TooLong, "이름", 10));
        Assert.Equal("성씨는 2글자까지 입력할 수 있어요.", NameInput.MessageFor(NameInput.Problem.TooLong, "성씨", 2));
        Assert.Equal("아버지 이름은 한글로만 입력해주세요.", NameInput.MessageFor(NameInput.Problem.NotHangul, "아버지 이름", 10));
        Assert.Equal("자녀 성씨는 한글로만 입력해주세요.", NameInput.MessageFor(NameInput.Problem.NotHangul, "자녀 성씨", 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => NameInput.MessageFor(NameInput.Problem.Empty, "이름", 10));

        Assert.Equal("성씨 '김씨'는 복성 목록(남궁·독고·동방·사공·서문·선우·제갈·황보·강전·망절)에 없어요. 성씨만 적어 주세요.",
            NameInput.CompoundSurnameProblem("김씨", "성씨"));
        Assert.Equal("자녀 성씨 '김민'은 복성 목록(남궁·독고·동방·사공·서문·선우·제갈·황보·강전·망절)에 없어요. 성씨만 적어 주세요.",
            NameInput.CompoundSurnameProblem("김민", "자녀 성씨"));
        Assert.Null(NameInput.CompoundSurnameProblem("남궁", "성씨"));
        Assert.Null(NameInput.CompoundSurnameProblem("봉", "성씨"));   // 한 글자는 목록을 보지 않는다(희귀 성씨도 받는다)
    }

    [Fact]
    public void FrontendSource_HasSameSentenceTemplates_AndJamoRanges()
    {
        // 화면 문장을 고치면 서버도 — 프런트 원문에 같은 틀이 있는지 본다(문장 몸통·조사 뒤 글자 그대로)
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "lib", "name-input.ts"));
        foreach (var tail in new[]
                 {
                     "${topic} ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.",
                     "${topic} 띄어 쓰지 말고 붙여서 입력해주세요.",
                     "${topic} 한글로만 입력해주세요.",
                     "${topic} ${maxLength}글자까지 입력할 수 있어요.",
                 })
            Assert.Contains(tail, src);
        Assert.Contains("export const SURNAME_MAX_LENGTH = 2;", src);

        // 낱자모 구간 — 프런트 JAMO 정규식의 네 구간(글자로 적힌 끝점을 코드포인트로 읽는다)
        var jamo = Regex.Match(src, @"const JAMO = /\[(?<body>[^\]]+)\]/;");
        Assert.True(jamo.Success, "프런트 JAMO 정규식을 찾지 못했다");
        var body = jamo.Groups["body"].Value;
        var ranges = Regex.Matches(body, @"(.)-(.)").Select(m => ((int)m.Groups[1].Value[0], (int)m.Groups[2].Value[0])).ToList();
        Assert.Equal(new[] { (0x1100, 0x11FF), (0x3130, 0x318F), (0xA960, 0xA97F), (0xD7B0, 0xD7FF) }, ranges);
        foreach (var (lo, hi) in ranges)
        {
            Assert.True(NameInput.IsJamo((char)lo) && NameInput.IsJamo((char)hi));
            Assert.False(NameInput.IsJamo((char)(lo - 1)));
            Assert.False(NameInput.IsJamo((char)(hi + 1)));
        }
    }

    [Fact]
    public void CompoundSurnames_SameAsFrontendAndSurnameData()
    {
        var split = File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "lib", "name-split.ts"));
        var block = Regex.Match(split, @"COMPOUND_SURNAMES: readonly string\[\] = \[(?<b>[^\]]*)\]");
        Assert.True(block.Success, "name-split.ts COMPOUND_SURNAMES 를 찾지 못했다");
        var frontend = Regex.Matches(block.Groups["b"].Value, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(frontend, NameInput.CompoundSurnames);   // 순서까지(문장에 그대로 나온다)

        var surnameData = File.ReadAllText(Path.Combine(RepoRoot(), "Application", "Engines", "Data", "SurnameData.cs"));
        var set = Regex.Match(surnameData, @"TwoCharSurnames = new\(\)\s*\{(?<b>[^}]*)\}");
        Assert.True(set.Success, "SurnameData.TwoCharSurnames 를 찾지 못했다");
        var backend = Regex.Matches(set.Groups["b"].Value, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        Assert.True(backend.SetEquals(NameInput.CompoundSurnames));
        Assert.All(NameInput.CompoundSurnames, s => Assert.True(SurnameData.IsTwoCharSurname(s), s));
    }

    internal static string RepoRoot([CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }
}

public class BirthInputTests
{
    private static void InCultures(Action check)
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { new CultureInfo("ko-KR"), CultureInfo.InvariantCulture })
            {
                CultureInfo.CurrentCulture = culture;
                check();
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void TryParseDate_StrictYyyyMmDd_InKoAndInvariant() => InCultures(() =>
    {
        Assert.True(BirthInput.TryParseDate("2025-03-02", out var d));
        Assert.Equal(new DateTime(2025, 3, 2), d);
        Assert.True(BirthInput.TryParseDate(" 2025-03-02 ", out _));   // 앞뒤 공백만 허용
        foreach (var bad in new[] { "2025/03/02", "2025-3-2", "2025-03-02T00:00:00Z", "2025-03-02+09:00", "20250302", "2021-13-45", "2021-02-30", "abc", "", " ", null })
            Assert.False(BirthInput.TryParseDate(bad, out _), bad ?? "null");
    });

    [Fact]
    public void TryParseTime_StrictHhMm_InKoAndInvariant() => InCultures(() =>
    {
        Assert.True(BirthInput.TryParseTime("09:30", out var t));
        Assert.Equal(new TimeSpan(9, 30, 0), t);
        Assert.True(BirthInput.TryParseTime("00:00", out _));
        Assert.True(BirthInput.TryParseTime("23:59:59", out _));
        // 옛 TimeSpan.TryParse 는 '5' = 5일 · '1.02:00' = 1일 2시간 · '-01:00' = 전날 23시로 받았고 '24:00'·'25:00'은 조용히 버렸다
        foreach (var bad in new[] { "25:00", "24:00", "1.02:00", "-01:00", "14:3", "14:60", "5", "abc", "14:30:00.0" })
            Assert.False(BirthInput.TryParseTime(bad, out _), bad);
        Assert.Null(BirthInput.ParseOptionalTime("25:00"));
        Assert.Null(BirthInput.ParseOptionalTime(null));
        Assert.Equal(new TimeSpan(14, 30, 0), BirthInput.ParseOptionalTime("14:30"));
    });

    [Fact]
    public void CheckDate_Range_1900ToTodayPlusOneYear()
    {
        const string format = "형식";
        Assert.Null(BirthInput.CheckDate("1900-01-01", format, out _));
        Assert.Null(BirthInput.CheckDate("2025-03-02", format, out _));
        // 연도를 '25'로 치면 0025-03-02 — 서기 25년 사주와 '25년생에게는…' 세대 문장이 나왔다(be-scoring/SE-14)
        Assert.Equal(BirthInput.BeforeMinMessage, BirthInput.CheckDate("0025-03-02", format, out _));
        Assert.Equal(BirthInput.BeforeMinMessage, BirthInput.CheckDate("0001-01-01", format, out _));
        Assert.Equal(BirthInput.BeforeMinMessage, BirthInput.CheckDate("1899-12-31", format, out _));
        Assert.Equal(BirthInput.AfterMaxMessage, BirthInput.CheckDate("2999-03-02", format, out _));
        var max = BirthInput.MaxBirthDate();
        Assert.Equal(BirthInput.TodayKst().AddYears(1), max);
        Assert.Null(BirthInput.CheckDate(max.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), format, out _));   // 출산 예정일 — 1년 뒤까지
        Assert.Equal(BirthInput.AfterMaxMessage, BirthInput.CheckDate(max.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), format, out _));
        Assert.Equal(format, BirthInput.CheckDate("2025/03/02", format, out _));
        Assert.Equal(format, BirthInput.CheckDate(null, format, out _));

        Assert.Null(BirthInput.CheckOptionalTime(null, out var none));
        Assert.Null(none);
        Assert.Equal(BirthInput.TimeFormatMessage, BirthInput.CheckOptionalTime("25:00", out _));
        Assert.Null(BirthInput.CheckOptionalTime("09:30", out var nine));
        Assert.Equal(new TimeSpan(9, 30, 0), nine);
    }

    [Fact]
    public void ServerCode_HasNoLooseDateOrTimeParse()
    {
        // 생년월일·출생 시각은 모두 BirthInput 으로 읽는다 — 합칠 때(2026-11-27) /search 희귀 성씨 탭에 TimeSpan.TryParse 가 하나 남아
        // '5'(5일)·'-01:00'(전날 23시)을 시각으로 받았다. 주석 줄은 옛 동작 설명이라 건너뛴다
        var loose = new Regex(@"\b(DateTime|DateTimeOffset|TimeSpan|DateOnly|TimeOnly)\.(TryParse|Parse)\s*\(", RegexOptions.CultureInvariant);
        var root = NameInputTests.RepoRoot();
        var hits = new List<string>();
        foreach (var dir in new[] { "Api", "Application" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].TrimStart();
                    if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal)) continue;
                    if (loose.IsMatch(line)) hits.Add($"{Path.GetRelativePath(root, file)}:{i + 1}: {line}");
                }
            }
        Assert.True(hits.Count == 0, string.Join("\n", hits));
    }

    [Fact]
    public void TodayKst_IsUtcPlusNine_NotServerLocal()
    {
        // 서버 시간대(운영 Render = UTC, 개발 PC = KST)와 무관 — UTC + 9시간의 날짜
        var expected = DateTime.UtcNow.AddHours(9).Date;
        var today = BirthInput.TodayKst();
        Assert.True(today == expected || today == expected.AddDays(1) || today == expected.AddDays(-1)); // 자정 경계에서 두 호출 사이
        Assert.Equal(DateTimeKind.Unspecified, DateTime.SpecifyKind(today, DateTimeKind.Unspecified).Kind);
    }
}

/// <summary>
/// 컨트롤러 400 문장·다듬기·사용량·예외 분류 — 컨트롤러를 직접 만든다(검증에서 돌아가는 경로는 서비스·엔진이 null).
/// </summary>
public class ControllerInputValidationTests
{
    // ── 도우미 ──────────────────────────────────────────────────────────────────

    private sealed class RecordingTracker : IUsageTracker
    {
        public List<(string EventType, string Key)> Events { get; } = new();
        public Task TrackAsync(string eventType, string key) { Events.Add((eventType, key)); return Task.CompletedTask; }
    }

    private static string ErrorOf<T>(ActionResult<T> result)
    {
        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        return (string)bad.Value!.GetType().GetProperty("error")!.GetValue(bad.Value)!;
    }

    private static (int Status, string Error, bool HasMessage) ServerErrorOf<T>(ActionResult<T> result)
    {
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.IsNotType<BadRequestObjectResult>(obj);
        var error = (string)obj.Value!.GetType().GetProperty("error")!.GetValue(obj.Value)!;
        return (obj.StatusCode ?? 0, error, obj.Value.GetType().GetProperty("message") != null);
    }

    private static RecommendationsController Recs(RecordingTracker tracker,
        ISmartRecommendationService? smart = null, INameEvaluationService? evaluation = null,
        IRareSurnameEngine? rare = null, IPureKoreanNameEngine? pure = null)
        => new(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, null!, null!, pure!, rare!, null!, null!, smart!, evaluation!, tracker);

    private const string Kim = "김";
    private static readonly string HanjaKim = char.ConvertFromUtf32(0x91D1); // 金

    // ── 성씨 한글 검사 — 모든 성·이름 입력 엔드포인트 ─────────────────────────────

    [Fact]
    public async Task EverySurnameEndpoint_RejectsNonHangul_WithFrontendSentence_AndDoesNotTrack()
    {
        var tracker = new RecordingTracker();
        var recs = Recs(tracker);
        var analysis = new NameAnalysisController(null!, NullLogger<NameAnalysisController>.Instance, tracker);
        var twin = new TwinNameController(null!, NullLogger<TwinNameController>.Instance, tracker);

        foreach (var (surname, expected) in new[]
                 {
                     (HanjaKim, "성씨는 한글로만 입력해주세요."),
                     ("ㅅ", "성씨는 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요."),
                     ("K", "성씨는 한글로만 입력해주세요."),
                     ("김 ", (string?)null),   // 끝 공백은 다듬어 통과 — 이 표에서는 400 이 아닌지만 본다(아래 테스트가 다듬은 값을 본다)
                 })
        {
            if (expected == null) continue;
            Assert.Equal(expected, ErrorOf(await recs.CreateRecommendation(new CreateRecommendationRequestDto { LastName = surname, BirthDate = "2025-03-02" })));
            Assert.Equal(expected, ErrorOf(await recs.GenerateRequiredCharNames(new RequiredCharRequest { LastName = surname, RequiredChar = "윤", BirthDate = "2025-03-02" })));
            Assert.Equal(expected.Replace("성씨는", "자녀 성씨는"), ErrorOf(await recs.GenerateParentBasedNames(new ParentBasedRequestDto { LastName = surname, BirthDate = "2025-03-02", FatherName = "민수" })));
            Assert.Equal(expected, ErrorOf(await recs.GenerateDualNames(new DualNameRequestDto { LastName = surname, BirthDate = "2025-03-02" })));
            Assert.Equal(expected, ErrorOf(await recs.GeneratePureKoreanNames(new PureKoreanRequestDto { LastName = surname })));
            Assert.Equal(expected, ErrorOf(await recs.GenerateRareSurnameNames(new RareSurnameRequestDto { LastName = surname, BirthDate = "2025-03-02" })));
            Assert.Equal(expected, ErrorOf(await recs.GenerateThreeSyllableNames(new ThreeSyllableRequestDto { LastName = surname })));
            Assert.Equal(expected, ErrorOf(await recs.GenerateCreativeNames(new CreativeNamingRequestDto { LastName = surname })));
            Assert.Equal(expected, ErrorOf(await recs.GenerateSmartRecommendations(new SmartRecommendationRequestDto { LastName = surname, BirthDate = "2025-03-02" })));
            Assert.Equal(expected, ErrorOf(await recs.EvaluateName(new NameEvaluateRequestDto { Name = "서윤", LastName = surname })));
            Assert.Equal(expected, ErrorOf(await analysis.AnalyzeName(new NameAnalysisRequestDto { LastName = surname, FirstName = "서윤" })));
            Assert.Equal(expected, ErrorOf(await twin.GenerateTwinNames(new TwinNameRequestDto { LastName = surname, BirthDate = "2025-03-02" })));
        }
        Assert.Empty(tracker.Events);
    }

    [Fact]
    public async Task GivenNameFields_RejectJamoSpaceHanjaLength()
    {
        var tracker = new RecordingTracker();
        var recs = Recs(tracker);
        var analysis = new NameAnalysisController(null!, NullLogger<NameAnalysisController>.Instance, tracker);

        // /analysis — 프런트 표(fix1127-analysis.test.mjs)와 같은 입력·문장
        async Task<string> Analysis(string first) => ErrorOf(await analysis.AnalyzeName(new NameAnalysisRequestDto { LastName = Kim, FirstName = first }));
        Assert.Equal("이름은 한글로만 입력해주세요.", await Analysis(char.ConvertFromUtf32(0x745E) + char.ConvertFromUtf32(0x6F64)));
        Assert.Equal("이름은 한글로만 입력해주세요.", await Analysis("Seoyun"));
        Assert.Equal("이름은 한글로만 입력해주세요.", await Analysis("12"));
        Assert.Equal("이름은 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.", await Analysis("ㅋㅋ"));
        Assert.Equal("이름은 띄어 쓰지 말고 붙여서 입력해주세요.", await Analysis("서 윤"));
        Assert.Equal("이름은 10글자까지 입력할 수 있어요.", await Analysis(new string('가', 11)));

        // /evaluate(한자 지정 없음)
        Assert.Equal("이름은 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.", ErrorOf(await recs.EvaluateName(new NameEvaluateRequestDto { Name = "ㅅ", LastName = Kim })));
        Assert.Equal("이름은 한글로만 입력해주세요.", ErrorOf(await recs.EvaluateName(new NameEvaluateRequestDto { Name = "abc", LastName = Kim })));

        // /parent-based 부모 칸 — 화면과 같은 라벨(아버지 성씨 → 아버지 이름 → 어머니 성씨 → 어머니 이름 순으로 첫 문제)
        async Task<string> Parent(string? fs, string? fn, string? ms, string? mn) => ErrorOf(await recs.GenerateParentBasedNames(new ParentBasedRequestDto
            { LastName = Kim, BirthDate = "2025-03-02", FatherSurname = fs, FatherName = fn, MotherSurname = ms, MotherName = mn }));
        Assert.Equal("아버지 이름은 한글로만 입력해주세요.", await Parent(null, "Minsu", null, null));
        Assert.Equal("어머니 이름은 띄어 쓰지 말고 붙여서 입력해주세요.", await Parent("박", "민수", "이", "서 연"));
        Assert.Equal("아버지 이름은 10글자까지 입력할 수 있어요.", await Parent(null, new string('가', 11), null, null));
        Assert.Equal("아버지 성씨 '김민'은 복성 목록(남궁·독고·동방·사공·서문·선우·제갈·황보·강전·망절)에 없어요. 성씨만 적어 주세요.",
            await Parent("김민", "수", null, null));
        Assert.Equal("어머니 성씨는 한글로만 입력해주세요.", await Parent(null, "민수", "Lee", "서연"));
        Assert.Equal("자녀 성씨 '김민'은 복성 목록(남궁·독고·동방·사공·서문·선우·제갈·황보·강전·망절)에 없어요. 성씨만 적어 주세요.",
            ErrorOf(await recs.GenerateParentBasedNames(new ParentBasedRequestDto { LastName = "김민", BirthDate = "2025-03-02", FatherName = "민수" })));

        // /rare-surname — 두 글자 성씨는 복성 목록(화면과 같다). 옛 서버는 '김씨'를 희귀 성씨(희귀도 3)로 판정했다
        Assert.Equal("성씨 '김씨'는 복성 목록(남궁·독고·동방·사공·서문·선우·제갈·황보·강전·망절)에 없어요. 성씨만 적어 주세요.",
            ErrorOf(await recs.GenerateRareSurnameNames(new RareSurnameRequestDto { LastName = "김씨", BirthDate = "2025-03-02" })));

        // 필수 글자 — 낱자모는 프런트 nameInputMessage('jamo', '필수 글자') 문장, 한글 아닌 글자는 /search 문장
        Assert.Equal("필수 글자는 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.", ErrorOf(await recs.GenerateRequiredCharNames(
            new RequiredCharRequest { LastName = Kim, RequiredChar = "ㅈ", BirthDate = "2025-03-02" })));
        Assert.Equal("필수 글자는 한글 한 글자로 입력해주세요.", ErrorOf(await recs.GenerateRequiredCharNames(
            new RequiredCharRequest { LastName = Kim, RequiredChar = "a", BirthDate = "2025-03-02" })));
        Assert.Equal("필수 글자는 한글 한 글자로 입력해주세요.", ErrorOf(await recs.GenerateSmartRecommendations(
            new SmartRecommendationRequestDto { LastName = Kim, BirthDate = "2025-03-02", RequiredChar = "a" })));

        // /smart 부모 칸 — 복성 목록은 보지 않는다(/search 화면이 보지 않는다), 한글 검사는 같다
        Assert.Equal("아버지 이름은 한글로만 입력해주세요.", ErrorOf(await recs.GenerateSmartRecommendations(
            new SmartRecommendationRequestDto { LastName = Kim, BirthDate = "2025-03-02", FatherName = "Minsu" })));

        // /smart 부모 성 쪽 문제도 /search 의 칸 이름('아버지 이름'·'어머니 이름')으로 — 그 화면은 성 포함 전체 이름 한 칸을 splitParentName 으로
        // 나눠 보내 '아버지 성씨' 칸이 없다(2026-11-27 검토: 'Minsu' → 'M' + 'insu', '金民秀' → '金' + '民秀', 'a 김민호' → 'a' + '김민호' 가
        // 없는 칸 이름 '아버지 성씨는 한글로만 입력해주세요.'로 막혔다). 입력은 프런트 splitParentName 이 실제로 보내는 꼴 그대로
        async Task<string> SmartParent(string? fs, string? fn, string? ms, string? mn) => ErrorOf(await recs.GenerateSmartRecommendations(new SmartRecommendationRequestDto
            { LastName = Kim, BirthDate = "2025-03-02", FatherSurname = fs, FatherName = fn, MotherSurname = ms, MotherName = mn }));
        var smartParentCases = new (string? Fs, string? Fn, string? Ms, string? Mn, string Expected)[]
        {
            ("M", "insu", null, null, "아버지 이름은 한글로만 입력해주세요."),
            (HanjaKim, char.ConvertFromUtf32(0x6C11) + char.ConvertFromUtf32(0x79C0), null, null, "아버지 이름은 한글로만 입력해주세요."), // 金 + 民秀
            ("a", "김민호", null, null, "아버지 이름은 한글로만 입력해주세요."),
            ("ㄱ", "민수", null, null, "아버지 이름은 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요."),
            ("박", "민수", "L", "ee", "어머니 이름은 한글로만 입력해주세요."),
            (null, "민수", "ㅇ", "서연", "어머니 이름은 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요."),
        };
        foreach (var (fs, fn, ms, mn, expected) in smartParentCases)
        {
            var error = await SmartParent(fs, fn, ms, mn);
            Assert.Equal(expected, error);
            Assert.DoesNotContain("성씨", error);
        }
        // 같은 성 쪽 문제가 /parent-based(성 칸이 따로 있는 화면)에서는 그대로 '아버지 성씨'·'어머니 성씨'
        Assert.Equal("아버지 성씨는 한글로만 입력해주세요.", await Parent("M", "insu", null, null));
        Assert.Equal("어머니 성씨는 한글로만 입력해주세요.", await Parent("박", "민수", "L", "ee"));

        // 쌍둥이 기존 형제자매 이름
        var twin = new TwinNameController(null!, NullLogger<TwinNameController>.Instance, tracker);
        Assert.Equal("형제자매 이름은 한글로만 입력해주세요.", ErrorOf(await twin.GenerateTwinNames(new TwinNameRequestDto
            { LastName = "이", BirthDate = "2025-03-02", ExistingSiblingNames = new() { "지호", "Minsu" } })));

        Assert.Empty(tracker.Events);
    }

    [Fact]
    public async Task Dates_StrictFormatAndRange_TimesStrict_BirthplaceKnown()
    {
        var tracker = new RecordingTracker();
        var recs = Recs(tracker);
        var analysis = new NameAnalysisController(null!, NullLogger<NameAnalysisController>.Instance, tracker);
        var twin = new TwinNameController(null!, NullLogger<TwinNameController>.Instance, tracker);

        // 범위 — 0025(연도 '25')·0001(옛 영문 예외 문구 400)·2999
        Assert.Equal(BirthInput.BeforeMinMessage, ErrorOf(await recs.GenerateSmartRecommendations(new SmartRecommendationRequestDto { LastName = Kim, BirthDate = "0025-03-02" })));
        Assert.Equal(BirthInput.BeforeMinMessage, ErrorOf(await recs.EvaluateName(new NameEvaluateRequestDto { Name = "서윤", LastName = Kim, BirthDate = "0001-01-01" })));
        Assert.Equal(BirthInput.AfterMaxMessage, ErrorOf(await analysis.AnalyzeName(new NameAnalysisRequestDto { LastName = Kim, FirstName = "서윤", BirthDate = "2999-03-02" })));
        Assert.Equal(BirthInput.BeforeMinMessage, ErrorOf(await recs.CreateRecommendation(new CreateRecommendationRequestDto { LastName = Kim, BirthDate = "1899-12-31" })));
        Assert.Equal(BirthInput.BeforeMinMessage, ErrorOf(await recs.GenerateRareSurnameNames(new RareSurnameRequestDto { LastName = "봉", BirthDate = "0025-03-02" })));

        // 형식 — 엔드포인트가 쓰던 문장 그대로, 옛 DateTime.TryParse 가 받던 꼴('2025/03/02'·'…Z')을 막는다
        Assert.Equal("생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", ErrorOf(await twin.GenerateTwinNames(new TwinNameRequestDto { LastName = "이", BirthDate = "2025/03/02" })));
        Assert.Equal("생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", ErrorOf(await recs.GenerateParentBasedNames(new ParentBasedRequestDto { LastName = Kim, BirthDate = "2025-03-02T00:00:00Z", FatherName = "민수" })));
        Assert.Equal("생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", ErrorOf(await recs.GenerateDualNames(new DualNameRequestDto { LastName = Kim, BirthDate = "2025-03-02+09:00" })));
        Assert.Equal("생년월일은 YYYY-MM-DD 형식이어야 합니다.", ErrorOf(await recs.GenerateSmartRecommendations(new SmartRecommendationRequestDto { LastName = Kim, BirthDate = "2025-3-2" })));
        Assert.Equal("생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)", ErrorOf(await recs.EvaluateName(new NameEvaluateRequestDto { Name = "서윤", LastName = Kim, BirthDate = "2025/03/02" })));

        // 시각 — 옛 TimeSpan.TryParse 는 '25:00'을 버리고 '1.02:00'을 하루 뒤로 읽었다
        Assert.Equal(BirthInput.TimeFormatMessage, ErrorOf(await recs.GenerateDualNames(new DualNameRequestDto { LastName = Kim, BirthDate = "2025-03-02", BirthTime = "25:00" })));
        Assert.Equal(BirthInput.TimeFormatMessage, ErrorOf(await recs.EvaluateName(new NameEvaluateRequestDto { Name = "서윤", LastName = Kim, BirthDate = "2025-03-02", BirthTime = "1.02:00" })));
        Assert.Equal(BirthInput.TimeFormatMessage, ErrorOf(await analysis.AnalyzeName(new NameAnalysisRequestDto { LastName = Kim, FirstName = "서윤", BirthDate = "2025-03-02", BirthTime = "24:00" })));
        Assert.Equal(BirthInput.TimeFormatMessage, ErrorOf(await recs.GenerateParentBasedNames(new ParentBasedRequestDto { LastName = Kim, BirthDate = "2025-03-02", BirthTime = "-01:00", FatherName = "민수" })));
        Assert.Equal(BirthInput.TimeFormatMessage, ErrorOf(await twin.GenerateTwinNames(new TwinNameRequestDto { LastName = "이", BirthDate = "2025-03-02", BirthTime = "5" })));

        // 출생지 — /saju/elements 와 같은 문장(옛 /name-analysis 는 모르는 코드를 조용히 서울로)
        Assert.Equal("출생지는 목록에 있는 시·도 가운데 하나여야 합니다.", ErrorOf(await analysis.AnalyzeName(
            new NameAnalysisRequestDto { LastName = Kim, FirstName = "서윤", BirthDate = "2025-03-02", BirthplaceCode = "mars" })));

        // 쌍둥이 톤 — 옛 검사는 성별만 봤다
        Assert.Equal("톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다.", ErrorOf(await twin.GenerateTwinNames(
            new TwinNameRequestDto { LastName = "이", BirthDate = "2025-03-02", Tone = "loud" })));

        Assert.Empty(tracker.Events);
    }

    // ── 다듬은 값이 서비스로 간다 · 사용량은 성공만 · 예외 분류 ───────────────────────

    private sealed class FakeAnalysis(Func<NameAnalysisRequestDto, NameAnalysisResponseDto> run) : INameAnalysisService
    {
        public List<NameAnalysisRequestDto> Requests { get; } = new();
        public Task<NameAnalysisResponseDto> AnalyzeNameAsync(NameAnalysisRequestDto request)
        {
            Requests.Add(request);
            return Task.FromResult(run(request));
        }
    }

    [Fact]
    public async Task Analysis_TrimsBeforeService_TracksOnlySuccess_ClassifiesExceptions()
    {
        var tracker = new RecordingTracker();
        var ok = new FakeAnalysis(r => new NameAnalysisResponseDto { FullName = r.LastName + r.FirstName });
        var controller = new NameAnalysisController(ok, NullLogger<NameAnalysisController>.Instance, tracker);

        // '서윤 '(끝 공백) — 옛 서버는 3음절로 채점했다(유니크 10 → 90). 다듬은 값이 서비스로 간다
        var result = await controller.AnalyzeName(new NameAnalysisRequestDto
            { LastName = " 김", FirstName = "서윤 ", BirthDate = " 2025-03-02 ", BirthplaceCode = " Busan " });
        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal("김", ok.Requests[0].LastName);
        Assert.Equal("서윤", ok.Requests[0].FirstName);
        Assert.Equal("busan", ok.Requests[0].BirthplaceCode);
        Assert.Equal(new[] { ("endpoint", "analysis") }, tracker.Events);

        // 엔진 계산 오류(ArgumentException 파생) — 400 이 아니라 500 고정 문구, 예외 문구를 싣지 않고, 세지 않는다
        var calcTracker = new RecordingTracker();
        var broken = new NameAnalysisController(
            new FakeAnalysis(_ => throw new ArgumentOutOfRangeException("t", "The added or subtracted value results in an un-representable DateTime.")),
            NullLogger<NameAnalysisController>.Instance, calcTracker);
        var (status, error, hasMessage) = ServerErrorOf(await broken.AnalyzeName(new NameAnalysisRequestDto { LastName = Kim, FirstName = "서윤" }));
        Assert.Equal(500, status);
        Assert.Equal("이름 분석 중 오류가 발생했습니다.", error);
        Assert.False(hasMessage);
        Assert.Empty(calcTracker.Events);

        // 서비스가 직접 막은 입력 오류(InputValidationException)만 400 + 문구
        var inputTracker = new RecordingTracker();
        var input = new NameAnalysisController(
            new FakeAnalysis(_ => throw new InputValidationException("생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)")),
            NullLogger<NameAnalysisController>.Instance, inputTracker);
        Assert.Equal("생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)",
            ErrorOf(await input.AnalyzeName(new NameAnalysisRequestDto { LastName = Kim, FirstName = "서윤" })));
        Assert.Empty(inputTracker.Events);
    }

    private sealed class FakeSmart(Func<SmartRecommendationRequestDto, SmartRecommendationResponseDto> run) : ISmartRecommendationService
    {
        public List<SmartRecommendationRequestDto> Requests { get; } = new();
        public Task<SmartRecommendationResponseDto> GenerateSmartRecommendationsAsync(SmartRecommendationRequestDto request)
        {
            Requests.Add(request);
            return Task.FromResult(run(request));
        }
    }

    [Fact]
    public async Task Smart_TrimsAndPassesCleanedParentFields_TracksAfterResult_500WithoutTracking()
    {
        var tracker = new RecordingTracker();
        var smart = new FakeSmart(r => new SmartRecommendationResponseDto { LastName = r.LastName });
        var recs = Recs(tracker, smart: smart);

        var result = await recs.GenerateSmartRecommendations(new SmartRecommendationRequestDto
        {
            LastName = "허 ", BirthDate = "2025-03-02", FatherName = " 김민수 ", MotherSurname = " ", MotherName = "이서연", RequiredChar = " 윤 ",
        });
        Assert.IsType<OkObjectResult>(result.Result);
        var sent = smart.Requests.Single();
        Assert.Equal("허", sent.LastName);
        Assert.Equal("김민수", sent.FatherName);   // 성 칸 없는 전체 이름은 서비스가 나눈다(ParentNameSplit) — 여기서는 다듬기만
        Assert.Null(sent.MotherSurname);           // 빈 칸은 null(엔진에 '없음')
        Assert.Equal("이서연", sent.MotherName);
        Assert.Equal("윤", sent.RequiredChar);
        Assert.Equal(new[] { ("endpoint", "smart") }, tracker.Events);

        var failTracker = new RecordingTracker();
        var failing = Recs(failTracker, smart: new FakeSmart(_ => throw new InvalidOperationException("boom")));
        var (status, error, hasMessage) = ServerErrorOf(await failing.GenerateSmartRecommendations(new SmartRecommendationRequestDto { LastName = Kim, BirthDate = "2025-03-02" }));
        Assert.Equal(500, status);
        Assert.Equal("스마트 추천 생성 중 오류가 발생했습니다.", error);
        Assert.False(hasMessage);
        Assert.Empty(failTracker.Events);

        // 엔진 안의 ArgumentException(입력 오류 아님)은 500 — 옛 컨트롤러는 400 + 영문 문구였다
        var argTracker = new RecordingTracker();
        var argFailing = Recs(argTracker, smart: new FakeSmart(_ => throw new ArgumentException("nameLength는 1, 2, 3 중 하나여야 합니다.", "nameLength")));
        Assert.Equal(500, ServerErrorOf(await argFailing.GenerateSmartRecommendations(new SmartRecommendationRequestDto { LastName = Kim, BirthDate = "2025-03-02" })).Status);
        Assert.Empty(argTracker.Events);
    }

    private sealed class FakeEvaluation(Exception? throwThis = null) : INameEvaluationService
    {
        public List<(string Name, string LastName, TimeSpan? Time)> Calls { get; } = new();
        public Task<NameEvaluationResultDto> EvaluateNameAsync(string name, string lastName, DateTime? birthDate, string gender, string tone,
            TimeSpan? birthTime = null, HanjaPicks? picks = null)
        {
            Calls.Add((name, lastName, birthTime));
            if (throwThis != null) throw throwThis;
            return Task.FromResult(new NameEvaluationResultDto { Name = name, LastName = lastName });
        }
    }

    [Fact]
    public async Task Evaluate_TrimsNames_StrictTime_TracksOnlySuccess()
    {
        var tracker = new RecordingTracker();
        var evaluation = new FakeEvaluation();
        var recs = Recs(tracker, evaluation: evaluation);

        var ok = await recs.EvaluateName(new NameEvaluateRequestDto { Name = " 서윤 ", LastName = "남궁 ", BirthDate = "2025-03-02", BirthTime = "09:30" });
        Assert.IsType<OkObjectResult>(ok.Result);
        Assert.Equal(("서윤", "남궁", (TimeSpan?)new TimeSpan(9, 30, 0)), evaluation.Calls.Single());
        Assert.Equal(new[] { ("endpoint", "evaluate") }, tracker.Events);

        var failTracker = new RecordingTracker();
        var failing = Recs(failTracker, evaluation: new FakeEvaluation(new KeyNotFoundException("x")));
        var (status, error, hasMessage) = ServerErrorOf(await failing.EvaluateName(new NameEvaluateRequestDto { Name = "서윤", LastName = Kim }));
        Assert.Equal((500, "서버 오류가 발생했습니다.", false), (status, error, hasMessage));
        Assert.Empty(failTracker.Events);
    }

    [Fact]
    public async Task RareSurname_RealEngine_TrimmedSurname_TracksAfterResult()
    {
        var tracker = new RecordingTracker();
        var recs = Recs(tracker, rare: new RareSurnameEngine());
        var ok = Assert.IsType<OkObjectResult>((await recs.GenerateRareSurnameNames(new RareSurnameRequestDto
            { LastName = " 남궁 ", BirthDate = "2025-03-02", Count = 3 })).Result);
        var body = Assert.IsType<RareSurnameResponseDto>(ok.Value);
        Assert.Equal("남궁", body.LastName);
        Assert.All(body.Candidates, c => Assert.StartsWith("남궁", c.FullName));
        Assert.Equal(new[] { ("endpoint", "rare-surname") }, tracker.Events);
    }

    // ── 쌍둥이 서비스 — 날짜 폴백 없음 · 성별·톤 소문자 ─────────────────────────────

    private sealed class RecordingTwinEngine : ITwinNameEngine
    {
        public List<(DateTime Date, string Gender, string Tone)> Calls { get; } = new();
        public Task<List<TwinNameSet>> GenerateTwinSetsAsync(string lastName, DateTime birthDate, string gender, string tone,
            int childCount, List<string>? existingSiblingNames)
        {
            Calls.Add((birthDate, gender, tone));
            return Task.FromResult(new List<TwinNameSet> { new() { Theme = "공유톤", Names = new() { "서윤", "지호" }, CoherenceScore = 80 } });
        }
    }

    [Fact]
    public async Task TwinService_NoTodayFallback_LowercasesGenderAndTone()
    {
        var engine = new RecordingTwinEngine();
        var saju = new FakeSajuCalculationService();
        var service = new TwinNameService(engine,
            new ScoringService(new AestheticEngine(), new HarmonyEngine(saju), new RarityScoringEngine()),
            new ExplanationEngine(), NullLogger<TwinNameService>.Instance);

        // 옛 코드: 파싱 실패 → 서버 시계(UTC)의 오늘로 대신해 오늘 날짜의 사주를 오류 없이 냈다
        var ex = await Assert.ThrowsAsync<InputValidationException>(() => service.GenerateTwinNamesAsync(
            new TwinNameRequestDto { LastName = "이", BirthDate = "2025/03/02" }));
        Assert.Equal("생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", ex.Message);
        Assert.Empty(engine.Calls);

        // 11/26 쌍둥이 수정의 남은 것 — 대문자로 온 성별·톤도 엔진에는 소문자로(엔진은 == "female"·== "soft" 로 거른다)
        await service.GenerateTwinNamesAsync(new TwinNameRequestDto { LastName = "이", BirthDate = "2025-03-02", Gender = "Female", Tone = "Soft" });
        await service.GenerateTwinNamesAsync(new TwinNameRequestDto { LastName = "이", BirthDate = "2025-03-02", Gender = "female", Tone = "soft" });
        Assert.Equal((new DateTime(2025, 3, 2), "female", "soft"), engine.Calls[0]);
        Assert.Equal(engine.Calls[0], engine.Calls[1]);
    }
}

/// <summary>부모 기반 DoS — NameReversalEngine 길이 가드·설명·중복 제거, ParentBasedNamingEngine 입력 길이 가드</summary>
public class ParentBasedInputGuardTests
{
    private readonly NameReversalEngine _reversal = new();

    [Fact]
    public async Task Reversal_LongerThanTen_ReturnsEmpty_FastEvenForThousandChars()
    {
        Assert.Empty(await _reversal.GenerateVariantsAsync(new string('가', NameReversalEngine.MaxNameLength + 1)));

        var sw = Stopwatch.StartNew();
        var huge = await _reversal.GenerateVariantsAsync(string.Concat(Enumerable.Repeat("서윤지호하늘", 170))); // 1,020자
        sw.Stop();
        Assert.Empty(huge);
        Assert.True(sw.ElapsedMilliseconds < 200, $"{sw.ElapsedMilliseconds}ms — 옛 엔진은 200자 한 요청에 약 3초");
    }

    [Fact]
    public async Task Reversal_TenChars_NoDuplicates_DescriptionsDoNotRepeatName()
    {
        const string name = "가나다라마바사아자차";
        var variants = await _reversal.GenerateVariantsAsync(name);
        Assert.NotEmpty(variants);
        Assert.Equal(variants.Count, variants.Select(v => v.Name).Distinct().Count());
        Assert.DoesNotContain(variants, v => v.Name == name);
        Assert.All(variants, v =>
        {
            Assert.DoesNotContain(name, v.Description);           // 옛 설명은 변형마다 원래 이름 전체를 담았다(n² × n 글자)
            Assert.True(v.Description.Length <= 30, v.Description);
        });
        // 반전 1 + 인접 교환 9 + 두 글자 고르기 90 = 100 (금칙 낱말 없는 이름 — 겹침 없음)
        Assert.Equal(100, variants.Count);
    }

    [Fact]
    public async Task Reversal_KeepsOldOrderAndTypes()
    {
        var variants = await _reversal.GenerateVariantsAsync("민서준");
        Assert.Equal(("준서민", "반전", "전체 글자 순서를 뒤집은 이름"), (variants[0].Name, variants[0].VariationType, variants[0].Description));
        Assert.Equal(("서민준", "음절교환", "1번째와 2번째 음절을 맞바꾼 이름"), (variants[1].Name, variants[1].VariationType, variants[1].Description));
        Assert.Contains(variants, v => v is { Name: "민준", VariationType: "재조합", Description: "1번째와 3번째 글자를 골라 이은 이름" });

        // 2음절 — 반전과 교환이 같은 이름이라 먼저 만든 '반전' 하나만(옛 GroupBy(...).First() 와 같다)
        var two = await _reversal.GenerateVariantsAsync("수지");
        Assert.Equal(new[] { ("지수", "반전") }, two.Select(v => (v.Name, v.VariationType)));
    }

    [Theory]
    [InlineData("김", null, "민수", null, "서연", "사랑", false)]
    [InlineData("남궁", "박", "가나다라마바사아자차", "이", "서연", null, false)]  // 10자 — 경계 안
    [InlineData("김", null, "가나다라마바사아자차카", null, null, null, true)]       // 11자
    [InlineData("김", "남궁민", "수", null, null, null, true)]                   // 부모 성 3자
    [InlineData("남궁민", null, "민수", null, null, null, true)]                  // 아이 성 3자
    [InlineData("김", null, null, null, null, "가나다라마바사아자차가나다라마바사아자차가나다라마바사아자차가나다라마바사아자차가나다라마바사아자차가", true)] // 키워드 51자
    [InlineData("김", null, " 민수 ", null, null, null, false)]                  // 앞뒤 공백은 세지 않는다
    public void ParentEngine_ExceedsInputLimits(string last, string? fs, string? fn, string? ms, string? mn, string? keyword, bool expected)
    {
        Assert.Equal(expected, ParentBasedNamingEngine.ExceedsInputLimits(last, fs, fn, ms, mn, keyword));
    }

    [Fact]
    public async Task ParentEngine_OverLongName_ReturnsEmptyQuickly()
    {
        var engine = new ParentBasedNamingEngine(new NamePoolEngine(new FakeSajuCalculationService()), new NameReversalEngine());
        var sw = Stopwatch.StartNew();
        var none = await engine.GenerateCandidatesAsync("김", null, new string('민', 200), null, "서연", null,
            new DateTime(2025, 3, 2), "none", "neutral");
        sw.Stop();
        Assert.Empty(none);
        Assert.True(sw.ElapsedMilliseconds < 200, $"{sw.ElapsedMilliseconds}ms");

        // 보통 입력은 그대로 후보를 낸다
        var some = await engine.GenerateCandidatesAsync("김", "박", "민수", "이", "서연", null, new DateTime(2025, 3, 2), "none", "neutral");
        Assert.NotEmpty(some);
    }
}
