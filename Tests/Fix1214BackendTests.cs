using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-14 저녁 점검(review1214) 서버 버그 묶음 — 사용자 결정 '추천대로':
///  · 결과지 풀이 음양 문장의 숫자 뒤 조사('陽 2으로' → '陽 2로')와 획수 조화 문장의 앞뒤 어긋남('획수를 모르는 글자가 있어 0.75' + '셋째 글자부터는 세지 않아요')
///  · /smart 희귀 성씨 엔진이 RunSafeAsync 밖이라 그 예외 하나가 /smart 전체를 500 으로 만들던 것
///  · /dual-name 영어 이름 앞뒤 공백(' Noah' → 0개 + '지도에 없는 이름'), 공백뿐인 칸(기본 목록 대신 빈 목록)
/// 기대값은 손으로 적는다(검사 대상 함수를 기대값 계산에 쓰지 않는다).
/// </summary>
public class Fix1214BackendTests
{
    public Fix1214BackendTests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ── 숫자 뒤 '(으)로' ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, "으로")] [InlineData(1, "로")] [InlineData(2, "로")] [InlineData(3, "으로")] [InlineData(4, "로")]
    [InlineData(5, "로")] [InlineData(6, "으로")] [InlineData(7, "로")] [InlineData(8, "로")] [InlineData(9, "로")]
    [InlineData(10, "으로")] [InlineData(11, "로")] [InlineData(13, "으로")] [InlineData(16, "으로")] [InlineData(20, "으로")] [InlineData(100, "으로")]
    public void EuroRoAfterNumber_ByReadingSound(long n, string expected)
        => Assert.Equal(expected, KoreanUtils.EuroRoAfterNumber(n));

    [Theory]
    [InlineData(1, 2, "陽 2로")]   // 일 · 이 → 로 (옛 '陽 2으로')
    [InlineData(2, 1, "陽 1로")]
    [InlineData(1, 3, "陽 3으로")]
    [InlineData(3, 1, "陽 1로")]
    public void YinYang_ParticleAfterCount(int yin, int yang, string expected)
    {
        var items = Enumerable.Range(0, yin).Select(_ => ("書", 10, "陰")).Concat(Enumerable.Range(0, yang).Select(_ => ("瑞", 13, "陽"))).ToList();
        var text = ScoreExplain.YinYang(items, yin, yang, 5);
        Assert.Contains(expected + " 한쪽이 많아 5점이에요.", text);
        Assert.DoesNotContain("2으로", text);
        Assert.DoesNotContain("1으로", text);
    }

    // ── 획수 조화 문장 — 0.75 의 까닭이 합에 든 두 글자 밖이면 그렇게 말한다 ────────────────

    [Fact]
    public void Strokes_UnknownBeyondFirstTwo_SaysThirdSyllableOnward_NoContradiction()
    {
        var text = ScoreExplain.Strokes(new[] { ('서', (string?)"書", 10, false), ('윤', (string?)"潤", 16, false) }, 3, 16, 12);
        Assert.Contains("26획이라 16점이고, 셋째 글자 이후에 획수를 모르는 글자가 있어 0.75를 곱해 12점이에요.", text);
        Assert.EndsWith("셋째 글자부터는 획수 합에 넣지 않아요.", text);
        Assert.DoesNotContain("세지 않아요", text);   // 옛 끝 문장 — 0.75 는 셋째 글자의 '모름'을 센다
    }

    [Fact]
    public void Strokes_UnknownInFirstTwo_KeepsPlainReason()
    {
        var text = ScoreExplain.Strokes(new[] { ('서', (string?)"書", 10, false), ('봄', (string?)null, 5, true) }, 2, 16, 12);
        Assert.Contains("이고, 획수를 모르는 글자가 있어 0.75를 곱해 12점이에요.", text);
        Assert.DoesNotContain("셋째 글자", text);   // 두 글자 이름
    }

    [Fact]
    public async Task Evaluate_ThirdSyllableWithoutHanja_StrokeSentenceSaysWhere()
    {
        // 서윤봄 — 서·윤은 한자가 있고 봄은 사전 독음이 아니다(획수 모름 → 5획, ×0.75)
        var saju = new SajuCalculationService();
        var service = new NameEvaluationService(
            new ScoringService(new AestheticEngine(), new HarmonyEngine(saju, new YongshinCalculationService()), new RarityScoringEngine()),
            new ExplanationEngine());
        var r = await service.EvaluateNameAsync("서윤봄", "김", new DateTime(2024, 3, 15), "female", "neutral");
        var text = r.Harmony.Explain.ResourceElement!;
        Assert.Contains("셋째 글자 이후에 획수를 모르는 글자가 있어 0.75를 곱해", text);
        Assert.Contains("셋째 글자부터는 획수 합에 넣지 않아요.", text);
    }

    private static NameEvaluationService EvalService()
    {
        var saju = new SajuCalculationService();
        return new NameEvaluationService(
            new ScoringService(new AestheticEngine(), new HarmonyEngine(saju, new YongshinCalculationService()), new RarityScoringEngine()),
            new ExplanationEngine());
    }

    private static HanjaPicks Picks(string name, string lastName, string nameHanja)
    {
        var (picks, problem) = HanjaInput.Resolve(name, lastName, nameHanja, null);
        Assert.Null(problem);
        return picks ?? throw new InvalidOperationException("지정 없음으로 접혔다");
    }

    [Fact]
    public async Task Evaluate_UserLeftThirdSlotBlank_SaysLeftBlank_NotUnknownStrokes()
    {
        // 서윤아 + '書潤-' — 셋째 칸을 사용자가 '한자 없이'로 비웠다. 노트는 '한자를 두지 않은 음절이 있어 …'라 풀이 문장도 같은 말이어야 한다
        var r = await EvalService().EvaluateNameAsync("서윤아", "김", new DateTime(2024, 3, 15), "female", "neutral", null, Picks("서윤아", "김", "書潤-"));
        var text = r.Harmony.Explain.ResourceElement!;
        Assert.Contains("셋째 글자 이후에 한자를 두지 않은 음절이 있어 0.75를 곱해", text);
        Assert.DoesNotContain("획수를 모르는", text);
        Assert.DoesNotContain("획수를 몰라", text);
        Assert.Contains(r.Harmony.Notes, n => n.Contains("한자를 두지 않은 음절이 있어 획수 조화를 낮춰"));
    }

    [Fact]
    public async Task Evaluate_UserLeftSecondSlotBlank_TermSaysLeftBlank()
    {
        var r = await EvalService().EvaluateNameAsync("서윤", "김", new DateTime(2024, 3, 15), "female", "neutral", null, Picks("서윤", "김", "書-"));
        var text = r.Harmony.Explain.ResourceElement!;
        Assert.Contains("‘윤’ 5획(한자를 두지 않아 5획으로 셈)", text);
        Assert.Contains("이고, 한자를 두지 않은 음절이 있어 0.75를 곱해", text);
        Assert.DoesNotContain("획수를 몰라", text);
    }

    [Fact]
    public void Strokes_BlankAndUnknownBeyondFirstTwo_NamesBoth()
    {
        var text = ScoreExplain.Strokes(new[] { ('서', (string?)"書", 10, false), ('윤', (string?)"潤", 16, false) }, 4, 16, 12,
            new[] { (false, false), (false, false), (true, true), (true, false) });
        Assert.Contains("셋째 글자 이후에 한자를 두지 않은 음절과 획수를 모르는 글자가 있어 0.75를 곱해 12점이에요.", text);
    }

    // ── /smart 희귀 성씨 엔진 실패 → 그 탭만 빠진다 ────────────────────────────────

    private sealed class ThrowingRareSurnameEngine : IRareSurnameEngine
    {
        public Task<RareSurnameAnalysis> AnalyzeAndRecommendAsync(string lastName, DateTime birthDate, string gender, string tone, int count, TimeSpan? birthTime = null)
            => throw new InvalidOperationException("rare engine down");
        public int DetermineRarityLevel(string surname) => 4;
    }

    private sealed class CollectingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Entries) Entries.Add((logLevel, formatter(state, exception), exception));
        }
    }

    [Fact]
    public async Task Smart_RareSurnameEngineFailure_OnlyThatTabMissing_Logged()
    {
        var saju = new FakeSajuCalculationService();
        var pool = new NamePoolEngine(saju);
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(saju), new RarityScoringEngine());
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(),
            new ExplanationEngine(), parent, new DualNameEngine(saju, new YongshinCalculationService()), NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        var logger = new CollectingLogger<SmartRecommendationService>();
        var smart = new SmartRecommendationService(rec, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new ThrowingRareSurnameEngine(), parent, twin, new RequiredCharEngine(saju), new DualNameEngine(saju, new YongshinCalculationService()), logger);

        var result = await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
            { LastName = "탁", BirthDate = "2025-03-02", Gender = "female", Tone = "soft" });

        var types = result.Categories.Select(c => c.Type).ToList();
        Assert.DoesNotContain("rare-surname", types);   // 옛 코드는 여기까지 오지 못하고 예외가 컨트롤러 500 이 됐다
        Assert.Contains("standard", types);
        Assert.Contains("pure-korean", types);
        Assert.NotNull(result.TopPick);
        var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains("rare-surname", error.Message);
        Assert.IsType<InvalidOperationException>(error.Exception);
        Assert.DoesNotContain("탁", error.Message);   // 로그 문장에 입력값을 넣지 않는다
    }

    // ── /dual-name 영어 이름 다듬기 ────────────────────────────────────────────────

    [Theory]
    [InlineData(" Noah", "Noah")] [InlineData("Noah ", "Noah")] [InlineData("\tNoah\n", "Noah")]
    [InlineData("   ", null)] [InlineData("", null)] [InlineData(null, null)] [InlineData("Mary Jane", "Mary Jane")]
    public void CleanEnglishName_TrimsOrNull(string? input, string? expected)
        => Assert.Equal(expected, DualNameEngine.CleanEnglishName(input));

    private sealed class NullTracker : IUsageTracker
    {
        public Task TrackAsync(string eventType, string key) => Task.CompletedTask;
    }

    private static DualNameEngine Engine() => new(new SajuCalculationService(), new YongshinCalculationService());

    [Fact]
    public async Task DualName_PaddedEnglishName_SameAsTrimmed()
    {
        var birth = new DateTime(2025, 3, 2);
        var plain = (await Engine().GenerateDualNamesAsync("김", "Noah", birth, "male", "neutral")).Select(c => c.KoreanName + string.Concat(c.HanjaCharacters)).ToList();
        Assert.NotEmpty(plain);
        foreach (var padded in new[] { " Noah", "Noah ", "  Noah  " })
        {
            var got = (await Engine().GenerateDualNamesAsync("김", padded, birth, "male", "neutral")).Select(c => c.KoreanName + string.Concat(c.HanjaCharacters)).ToList();
            Assert.Equal(plain, got);
            Assert.Null(DualNameEngine.ExplainEmptyResult(padded));   // 옛: not-in-map(지도에 없는 이름)
        }
    }

    [Fact]
    public async Task DualName_WhitespaceOnly_IsDefaultList()
    {
        var birth = new DateTime(2025, 3, 2);
        var none = await Engine().GenerateDualNamesAsync("김", null, birth, "female", "neutral");
        var blank = await Engine().GenerateDualNamesAsync("김", "   ", birth, "female", "neutral");
        Assert.InRange(none.Count, 16, 20);   // 기본 목록(영어 이름 없음) — 성·성별마다 16~20개
        Assert.Equal(none.Select(c => c.KoreanName), blank.Select(c => c.KoreanName));
        Assert.Null(DualNameEngine.ExplainEmptyResult("   "));
    }

    [Fact]
    public async Task Controller_DualName_PaddedName_HasCandidates_NoEmptyReason()
    {
        var controller = new RecommendationsController(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, Engine(), null!, null!, null!, null!, null!, null!, null!, new NullTracker());
        var ok = Assert.IsType<OkObjectResult>((await controller.GenerateDualNames(new DualNameRequestDto
        {
            LastName = "김", PreferredEnglishName = " Noah", BirthDate = "2025-03-02", Gender = "male", Tone = "neutral", IncludeEmptyReason = true,
        })).Result);
        var body = Assert.IsType<DualNameResponseDto>(ok.Value);
        Assert.NotEmpty(body.Candidates);
        Assert.Null(body.EmptyReason);
    }

    [Fact]
    public async Task Recommendation_WhitespaceEnglishName_DoesNotMergeDefaultDualList()
    {
        // 공백뿐인 영어 이름 칸은 '영어 이름 없음'이다 — 엔진이 그 값을 기본 목록으로 읽는다고 standard 랭킹에 기본 목록 20개를 섞지 않는다
        var saju = new FakeSajuCalculationService();
        var pool = new NamePoolEngine(saju);
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(saju), new RarityScoringEngine());
        RecommendationService Rec() => new(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(),
            new ExplanationEngine(), parent, new DualNameEngine(saju, new YongshinCalculationService()), NullLogger<RecommendationService>.Instance);
        var req = new CreateRecommendationRequestDto { LastName = "김", BirthDate = "2025-03-02", Gender = "female", Tone = "neutral" };
        var none = await Rec().CreateRecommendationAsync(req);
        req.PreferredEnglishName = "   ";
        var blank = await Rec().CreateRecommendationAsync(req);
        Assert.Equal(none.TopCandidates.Select(c => c.Name), blank.TopCandidates.Select(c => c.Name));
    }
}
