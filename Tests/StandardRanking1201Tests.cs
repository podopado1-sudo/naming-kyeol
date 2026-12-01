using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Repositories;
using Xunit.Abstractions;

namespace NameForm.Tests;

/// <summary>
/// 이름 품질 묶음 ranking 갈래(2026-12-01 결정표 K4·K5) — 기본 추천(standard) 순위는 실명(출생 10명 이상) 우선·거르지 않음, Top Pick 은 실명만(없으면 옛 규칙).
/// 실명 여부는 출생 통계 원자료(NameGenderData)로 테스트 안에서 먼저 확인한다. 입력은 지어낸 값.
/// </summary>
public class StandardRanking1201Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly ITestOutputHelper _out;

    public StandardRanking1201Tests(ITestOutputHelper output)
    {
        _out = output;
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private ScoringService Scoring() => new(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());

    // ═══════════════════════════════════════════════════════════════
    // K4 — standard 순위는 실명 우선(거르지 않음)
    // ═══════════════════════════════════════════════════════════════

    private static Candidate C(string name, int aesthetic, int harmony, string? english = null, string? model = null) => new()
    {
        Name = name, AestheticScore = aesthetic, HarmonyScore = harmony, EnglishEquivalent = english, NamingModel = model,
    };

    [Fact]
    public async Task Ranker_RealNamesFirst_ThenScore_NothingDropped()
    {
        // 실명 여부는 통계 원자료로 먼저 확인(기대값이 낡지 않게) — 한리·호지는 0명, 지우·하은은 10명 이상.
        // 음역·부모 기반 예는 실명이 아닌 이름(클로이·민련 — 통계 10명 미만)으로 둔다: 실명이면 IsFrontTier 의 이중 이름·부모 기반 갈래를 지워도 단언이 맞는다(12/01 반박 검토 nit)
        Assert.Null(NameGenderData.NameCounts("한리", 10));
        Assert.Null(NameGenderData.NameCounts("호지", 10));
        Assert.Null(NameGenderData.NameCounts("클로이", 10));
        Assert.Null(NameGenderData.NameCounts("민련", 10));
        Assert.NotNull(NameGenderData.NameCounts("지우", 10));
        Assert.NotNull(NameGenderData.NameCounts("하은", 10));
        var ranked = await new RankerEngine().RankCandidatesAsync(new List<Candidate>
        {
            C("한리", 95, 95),            // 실명 아님 — 점수 1위라도 뒤 줄
            C("지우", 70, 70),
            C("호지", 90, 90),
            C("하은", 80, 80),
            C("클로이", 60, 60, english: "Chloe"),     // 사용자가 넣은 영어 이름의 음역 — 실명 아니어도 앞 줄
            C("민련", 50, 50, model: "family-meaning"), // 부모 기반 — 실명 아니어도 앞 줄
        });
        Assert.Equal(new[] { "하은", "지우", "클로이", "민련", "한리", "호지" }, ranked.Select(c => c.Name).ToArray());
        Assert.Equal(new[] { 80, 70, 60, 50, 95, 90 }, ranked.Select(c => c.FinalScore).ToArray()); // 점수는 그대로
        Assert.True(RankerEngine.IsFrontTier(C("클로이", 1, 1, english: "Chloe")));
        Assert.False(RankerEngine.IsFrontTier(C("클로이", 1, 1)));
        Assert.True(RankerEngine.IsFrontTier(C("민련", 1, 1, model: "family-meaning")));
        Assert.False(RankerEngine.IsFrontTier(C("민련", 1, 1)));
    }

    [Fact]
    public async Task Ranker_KeywordSlots_KeepRealFirstOrder()
    {
        Candidate K(string name, int score, string? hanja) => new()
        {
            Name = name, AestheticScore = score, HarmonyScore = score,
            SyllableHanja = new List<string?> { hanja, null },
        };
        // 실명 10명(점수 90~81) + 실명 아닌 키워드 후보(82) + 실명 키워드 후보(80)
        var real = NameGenderData.DistinctiveNames(1000, long.MaxValue).Select(x => x.name)
            .Where(n => !n.Contains('해')).OrderBy(n => n, StringComparer.Ordinal).Take(10).ToList();
        Assert.Equal(10, real.Count);
        var list = real.Select((n, i) => K(n, 90 - i, null)).ToList();
        list.Add(K("해잔", 82, "海"));
        Assert.Null(NameGenderData.NameCounts("해잔", 10));
        var realKeyword = NameGenderData.DistinctiveNames(10, long.MaxValue).Select(x => x.name)
            .Where(n => n[0] == '해').OrderBy(n => n, StringComparer.Ordinal).First();
        list.Add(K(realKeyword, 80, "海"));
        var ranked = await new RankerEngine().RankCandidatesAsync(list, null, new HashSet<string> { "海" });
        var top = ranked.Take(RankerEngine.KeywordTopWindow).ToList();
        Assert.Contains(top, c => c.Name == "해잔");
        Assert.Contains(top, c => c.Name == realKeyword);
        // 상위 10 안도 실명 먼저(그 안은 점수순)
        Assert.Equal(top.OrderBy(c => c, RankerEngine.RankOrder).Select(c => c.Name), top.Select(c => c.Name));
        Assert.Equal("해잔", top[^1].Name);
    }

    [Fact]
    public async Task Standard_Top10_AreRealNames_WhenPoolHasEnough()
    {
        var pool = new NamePoolEngine(_saju);
        var scoring = Scoring();
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(),
            new ParentBasedNamingEngine(pool, new NameReversalEngine()), new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance);
        foreach (var (lastName, gender) in new[] { ("김", "male"), ("이", "female"), ("최", "none") })
        {
            var r = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto
            {
                LastName = lastName, BirthDate = "2025-03-02", Gender = gender, Tone = "neutral",
            });
            var names = r.TopCandidates.Select(c => c.Name).ToList();
            var poolNames = await pool.GenerateCandidatesAsync(lastName, Birth, gender, "neutral");
            int realInPool = poolNames.Count(n => NameGenderData.NameCounts(n, 10) != null);
            _out.WriteLine($"{lastName}/{gender}: 풀 실명 {realInPool}/{poolNames.Count} · 상위 {string.Join(",", names)}");
            Assert.True(realInPool >= 10);
            Assert.All(names, n => Assert.True(NameGenderData.NameCounts(n, 10) != null, $"{lastName}{n}: 실명 아님"));
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // K5 — Top Pick 은 실명(10명 이상)만, 없으면 지금처럼
    // ═══════════════════════════════════════════════════════════════

    private static List<NameCategoryDto> Standard(params (string Name, double Score, string? Note)[] names) => new()
    {
        new NameCategoryDto
        {
            Type = "standard", Label = "한자 이름",
            Names = names.Select(n => new SmartNameCandidateDto { Name = n.Name, FullName = "김" + n.Name, Score = n.Score, GenderNote = n.Note }).ToList(),
        },
    };

    [Fact]
    public void TopPick_PrefersRealName_OverHigherNonReal()
    {
        var pick = SmartRecommendationService.BuildTopPick(Standard(("호지", 90, null), ("지우", 80, null), ("하은", 85, null)));
        Assert.Equal("하은", pick!.Candidate.Name);
    }

    [Fact]
    public void TopPick_NoRealName_FallsBackToHighestScore()
    {
        var pick = SmartRecommendationService.BuildTopPick(Standard(("호지", 80, null), ("한리", 90, null)));
        Assert.Equal("한리", pick!.Candidate.Name);
    }

    [Fact]
    public void TopPick_GenderNote_StillComesFirst()
    {
        // 요청 성별과 반대로 기우는 실명(노트 있음)보다 노트 없는 이름이 먼저 — 옛 규칙 그대로
        var pick = SmartRecommendationService.BuildTopPick(Standard(("하은", 95, "주로 여자 이름"), ("호지", 70, null), ("지우", 60, null)));
        Assert.Equal("지우", pick!.Candidate.Name);
    }

    // ═══════════════════════════════════════════════════════════════
    // K6 — 창의 실명 풀의 옛 세대 이름은 거르지 않고 맨 뒤로
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("영희", true)]   // 표 1950~1969
    [InlineData("영수", true)]   // 1950~1969
    [InlineData("상수", true)]   // 1945~1960
    [InlineData("은주", true)]   // 1975~1988 — 실명(2008~2019 출생 1,000명 넘음)이어도 표 기준으로 옛 세대
    [InlineData("동현", false)]  // 1978~1992 · 1990~2005 두 항목 — 늦은 항목이 1990 을 넘는다
    [InlineData("동훈", false)]  // 1975~1990 항목이 있지만 시대 무관 이름(TimelessNames)
    [InlineData("서준", false)]
    [InlineData("하늘", false)]  // 표에 없는 이름
    public void OldGenerationName_TableEndAtMost1990(string name, bool expected)
        => Assert.Equal(expected, GenerationNameData.IsOldGenerationName(name));

    [Theory]
    // 12/01 덤프(이 갈래 반박 검토 d1 — 고치기 전): 임·여·부드러움 smart:creative 1위 영희, 양·손·남 2위 영수, 신·남 3위 영수
    [InlineData("임", "female", "soft")]
    [InlineData("양", "male", "neutral")]
    [InlineData("손", "none", "neutral")]
    [InlineData("신", "male", "neutral")]
    public async Task Creative_OldGenerationNames_NotAheadOfOthers(string lastName, string gender, string tone)
    {
        var result = await new CreativeNamingEngine().GenerateCandidatesAsync(lastName, gender, tone, 30);
        Assert.Equal(30, result.Count);
        // 거르지 않고 뒤로 — 다른 후보가 30개를 채우므로 결과에 들지 않는다(표시 점수 내림차순 계약도 그대로)
        Assert.DoesNotContain(result, c => GenerationNameData.IsOldGenerationName(c.Name));
        for (int i = 1; i < result.Count; i++) Assert.True(result[i - 1].CreativityScore >= result[i].CreativityScore);
    }

    [Fact]
    public void TopPick_AllRealNamesNoted_NoteStillWins()
    {
        // 가장자리(의도 — SmartRecommendationService.BuildTopPick 주석): 노트 없는 실명이 하나도 없으면 노트 없는 실명 아닌 이름이 실명(노트 있음)보다 앞선다 —
        // 반대 성별로 기우는 이름을 핵심 추천으로 내지 않는다. standard 탭 1위(노트 없는 이름 먼저)와 같은 이름이다
        Assert.Null(NameGenderData.NameCounts("호지", 10));
        Assert.NotNull(NameGenderData.NameCounts("하은", 10));
        var pick = SmartRecommendationService.BuildTopPick(Standard(("하은", 95, "주로 여자 이름"), ("호지", 70, null)));
        Assert.Equal("호지", pick!.Candidate.Name);
    }
}
