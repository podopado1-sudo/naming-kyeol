using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Services;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Data;
using NameForm.Infrastructure.Repositories;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 BE-6 운영 갈래 — /smart 엔진 실패 로그·저장 실패 분리(smart-swallows-engine-errors), 3글자 탭 점수 순서(three-syllable-tab-order),
/// 레거시 추천 성별·톤 소문자(legacy-recommend-case), 사용량 실패 엔티티 떼기(EfUsageTracker), 조화 엔진 원국 재사용·폴백(birthdate-range-unchecked).
/// </summary>
public class SmartOpsTests
{
    // ── 도우미 ──────────────────────────────────────────────────────────────────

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

    private sealed class ThrowingRecommendationService : IRecommendationService
    {
        public Task<RecommendationResponseDto> CreateRecommendationAsync(CreateRecommendationRequestDto request)
            => throw new InvalidOperationException("db down");
        public Task<RecommendationResponseDto?> GetRecommendationAsync(string id) => Task.FromResult<RecommendationResponseDto?>(null);
    }

    private sealed class ThrowingRepository : IRecommendationRepository
    {
        public int SaveCalls;
        public Task SaveAsync(Recommendation recommendation) { SaveCalls++; throw new InvalidOperationException("read-only transaction"); }
        public Task<Recommendation?> GetByIdAsync(string id) => Task.FromResult<Recommendation?>(null);
        public Task SaveFeedbackAsync(UserFeedback feedback) => throw new InvalidOperationException();
        public Task<List<UserFeedback>> GetFeedbackByRecommendationIdAsync(string recommendationId) => Task.FromResult(new List<UserFeedback>());
    }

    private static (RecommendationService Rec, NamePoolEngine Pool, ParentBasedNamingEngine Parent, TwinNameService Twin, FakeSajuCalculationService Saju) Engines(
        IRecommendationRepository? repository = null, ILogger<RecommendationService>? logger = null)
    {
        var saju = new FakeSajuCalculationService();
        var pool = new NamePoolEngine(saju);
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(saju), new RarityScoringEngine());
        var rec = new RecommendationService(repository ?? new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(),
            new ExplanationEngine(), parent, new DualNameEngine(saju, new YongshinCalculationService()),
            logger ?? NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        return (rec, pool, parent, twin, saju);
    }

    private static SmartRecommendationService Smart(IRecommendationService rec, ILogger<SmartRecommendationService>? logger = null)
    {
        var (_, _, parent, twin, saju) = Engines();
        return new SmartRecommendationService(rec, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new RareSurnameEngine(), parent, twin, new RequiredCharEngine(saju), new DualNameEngine(saju, new YongshinCalculationService()), logger);
    }

    private static SmartRecommendationRequestDto Request(string lastName = "김") => new()
    {
        LastName = lastName, BirthDate = "2025-03-02", Gender = "female", Tone = "soft",
    };

    // ── /smart 엔진 실패 — 부분 결과 그대로, 오류 로그 남김 ─────────────────────────

    [Fact]
    public async Task Smart_EngineFailure_IsLogged_OtherTabsStillReturned()
    {
        var logger = new CollectingLogger<SmartRecommendationService>();
        var result = await Smart(new ThrowingRecommendationService(), logger).GenerateSmartRecommendationsAsync(Request());

        var types = result.Categories.Select(c => c.Type).ToList();
        Assert.DoesNotContain("standard", types);   // 사용자 응답은 그대로 부분 결과(그 탭만 빠진다)
        Assert.Contains("pure-korean", types);
        Assert.Contains("creative", types);

        var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains("standard", error.Message);   // 어느 탭이 빠졌는지 남는다(옛 RunSafeAsync 는 catch(Exception){})
        Assert.IsType<InvalidOperationException>(error.Exception);
        Assert.DoesNotContain("2025", error.Message); // 로그 문장에 생년월일을 넣지 않는다
    }

    [Fact]
    public async Task RecommendationSaveFailure_KeepsResult_LogsWarning_SmartKeepsStandardTab()
    {
        var repo = new ThrowingRepository();
        var recLogger = new CollectingLogger<RecommendationService>();
        var (rec, _, _, _, _) = Engines(repo, recLogger);

        // 레거시 서비스 단독 — 저장이 실패해도 결과를 돌려준다
        var direct = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto
            { LastName = "김", BirthDate = "2025-03-02", Gender = "female", Tone = "soft" });
        Assert.NotEmpty(direct.TopCandidates);
        Assert.Equal(1, repo.SaveCalls);
        var warn = Assert.Single(recLogger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("저장 실패", warn.Message);

        // /smart — 옛 코드는 저장 예외가 standard 작업까지 올라가 '한자 이름' 탭이 말없이 사라지고 Top Pick 이 다른 척도의 탭에서 뽑혔다
        var smartLogger = new CollectingLogger<SmartRecommendationService>();
        var result = await Smart(rec, smartLogger).GenerateSmartRecommendationsAsync(Request());
        Assert.Equal("standard", result.Categories[0].Type);
        Assert.Equal("standard", result.TopPick!.CategoryType);
        Assert.DoesNotContain(smartLogger.Entries, e => e.Level == LogLevel.Error);
    }

    // ── 3글자 탭 — 순위 번호 = 점수 순서 ──────────────────────────────────────────

    [Theory]
    [InlineData("김")]
    [InlineData("남궁")]
    [InlineData("이")]
    public async Task Smart_ThreeSyllableTab_SortedByScoreDescending(string lastName)
    {
        var (rec, _, _, _, _) = Engines();
        var result = await Smart(rec).GenerateSmartRecommendationsAsync(Request(lastName));
        var three = result.Categories.Single(c => c.Type == "three-syllable");
        var scores = three.Names.Select(n => n.Score ?? double.MinValue).ToList();
        Assert.True(scores.Count >= 5, $"3글자 후보 {scores.Count}개");
        // 옛 응답은 유형별 5개씩 완료 순서대로 이어 붙여 #6 이 #1 보다 높았다(rt-core/CF-13 — 김 2025-03-02: #1 76 … #6 80)
        Assert.Equal(scores.OrderByDescending(s => s).ToList(), scores);
        Assert.Equal(three.Names.Count, three.Names.Select(n => n.FullName).Distinct().Count());

        // 결정성 — 병렬 작업의 완료 순서와 무관하게 같은 목록
        var again = await Smart(rec).GenerateSmartRecommendationsAsync(Request(lastName));
        Assert.Equal(three.Names.Select(n => n.FullName), again.Categories.Single(c => c.Type == "three-syllable").Names.Select(n => n.FullName));
    }

    [Fact]
    public void MergeThreeSyllable_TypeOrderThenStableScoreSort_DedupFirst()
    {
        static SmartNameCandidateDto C(string full, double? score) => new() { Name = full[1..], FullName = full, Score = score };
        var pure = new List<SmartNameCandidateDto> { C("김하늘빛", 76), C("김은하수", 80) };
        var hanja = new List<SmartNameCandidateDto> { C("김서윤아", 80), C("김하늘빛", 99) };   // 같은 FullName — 앞(순우리말)의 것
        var mixed = new List<SmartNameCandidateDto> { C("김지호빈", null) };

        var merged = SmartRecommendationService.MergeThreeSyllable(new[] { pure, null, hanja, mixed });
        Assert.Equal(new[] { "김은하수", "김서윤아", "김하늘빛", "김지호빈" }, merged.Select(n => n.FullName));  // 80·80 은 유형 순서 그대로
        Assert.Equal(76, merged.Single(n => n.FullName == "김하늘빛").Score);
    }

    // ── 레거시 POST /recommendations — 성별·톤 소문자 ─────────────────────────────

    [Fact]
    public async Task LegacyRecommendation_UppercaseGenderTone_SameAsLowercase()
    {
        var (rec, pool, _, _, _) = Engines();
        var upper = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto { LastName = "허", BirthDate = "2025-03-02", Gender = "Female", Tone = "Soft" });
        var lower = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto { LastName = "허", BirthDate = "2025-03-02", Gender = "female", Tone = "soft" });
        Assert.Equal(lower.TopCandidates.Select(c => (c.Name, c.FinalScore, c.Hanja)), upper.TopCandidates.Select(c => (c.Name, c.FinalScore, c.Hanja)));

        // 고치기 전 경로의 재현: 풀 엔진에 원문('Female'·'Soft')을 넘기면 성별·톤 거르기가 빠져 후보 풀이 달라진다
        var rawPool = await pool.GenerateCandidatesAsync("허", new DateTime(2025, 3, 2), "Female", "Soft");
        var normalizedPool = await pool.GenerateCandidatesAsync("허", new DateTime(2025, 3, 2), "female", "soft");
        Assert.NotEqual(normalizedPool, rawPool);
    }

    // ── 사용량 기록 실패 — 엔티티를 떼어 같은 요청의 다음 저장이 함께 실패하지 않게 ───────────

    [Fact]
    public async Task UsageTrackerFailure_DetachesEvent_NextSaveOnSameContextSucceeds()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("DROP TABLE UsageEvents"); // 기록 표만 없는 DB(개발 DB 함정의 반대 꼴) — 기록은 반드시 실패한다

        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        await tracker.TrackAsync("endpoint", "smart");                  // 던지지 않는다
        Assert.DoesNotContain(db.ChangeTracker.Entries(), e => e.Entity is UsageEvent); // 실패한 행이 Added 로 남지 않는다

        // 같은 컨텍스트(요청 범위 Scoped)의 추천 기록 저장 — 옛 코드는 남은 UsageEvent 를 다시 넣으려다 함께 실패했다
        var repository = new EfRecommendationRepository(db);
        await repository.SaveAsync(new Recommendation { Id = "abc123def456", LastName = "김", Gender = "female", Tone = "soft", BirthDate = new DateTime(2025, 3, 2) });
        Assert.NotNull(await repository.GetByIdAsync("abc123def456"));
    }

    // ── 조화 엔진 — 원국은 한 번만, 계산 못 하면 기본값 + 노트(예외를 올리지 않는다) ─────────

    private sealed class ThrowingSaju : ISajuCalculationService
    {
        public NameForm.Domain.Models.Saju.SajuChart CalculateChart(DateTime birthDate, TimeSpan? birthTime = null, string? birthplaceCode = null)
            => throw new ArgumentOutOfRangeException("t", "The added or subtracted value results in an un-representable DateTime.");
    }

    private sealed class CountingSaju(ISajuCalculationService inner) : ISajuCalculationService
    {
        public int Calls;
        public NameForm.Domain.Models.Saju.SajuChart CalculateChart(DateTime birthDate, TimeSpan? birthTime = null, string? birthplaceCode = null)
        {
            Interlocked.Increment(ref Calls);
            return inner.CalculateChart(birthDate, birthTime, birthplaceCode);
        }
    }

    [Fact]
    public async Task Harmony_ChartUnavailable_FallsBack_InsteadOfThrowing()
    {
        // 옛 CalculateFiveElementScore 는 원국을 try 밖에서 한 번 더 구해 0001-01-01 같은 날짜의 예외가 컨트롤러까지 올라갔다(영문 문구 400)
        var engine = new HarmonyEngine(new ThrowingSaju(), new YongshinCalculationService());
        var breakdown = await engine.CalculateScoreWithBreakdownAsync("서윤", "김", new DateTime(2025, 3, 2), "female");
        Assert.Equal(15, breakdown.FiveElementScore);
        Assert.Contains(HarmonyEngine.ChartUnavailableNote, breakdown.Notes);
        Assert.Null(breakdown.ElementFit);
    }

    [Fact]
    public async Task Harmony_ComputesChartOnce_SameScoresAsBefore()
    {
        var counting = new CountingSaju(new SajuCalculationService());
        var engine = new HarmonyEngine(counting, new YongshinCalculationService());
        var reference = new HarmonyEngine(new SajuCalculationService(), new YongshinCalculationService());
        foreach (var (name, last, date, time) in new[]
                 {
                     ("서윤", "김", new DateTime(2025, 3, 2), (TimeSpan?)null),
                     ("지호", "남궁", new DateTime(2024, 3, 15), (TimeSpan?)new TimeSpan(9, 30, 0)),
                     ("하늘", "허", new DateTime(2021, 7, 8), (TimeSpan?)null),
                 })
        {
            counting.Calls = 0;
            var a = await engine.CalculateScoreWithBreakdownAsync(name, last, date, "female", time);
            Assert.Equal(1, counting.Calls);   // 배정 단계의 원국(chart0)을 자원오행 보완이 그대로 쓴다(옛 코드는 두 번)
            var b = await reference.CalculateScoreWithBreakdownAsync(name, last, date, "female", time);
            Assert.Equal((b.TotalScore, b.FiveElementScore), (a.TotalScore, a.FiveElementScore));
            Assert.Equal(b.Notes, a.Notes);
        }
    }
}
