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
        // 실명 여부는 통계 원자료로 먼저 확인(기대값이 낡지 않게) — 한리·호지는 0명, 서준·지우·하은은 10명 이상
        Assert.Null(NameGenderData.NameCounts("한리", 10));
        Assert.Null(NameGenderData.NameCounts("호지", 10));
        Assert.NotNull(NameGenderData.NameCounts("지우", 10));
        Assert.NotNull(NameGenderData.NameCounts("하은", 10));
        var ranked = await new RankerEngine().RankCandidatesAsync(new List<Candidate>
        {
            C("한리", 95, 95),            // 실명 아님 — 점수 1위라도 뒤 줄
            C("지우", 70, 70),
            C("호지", 90, 90),
            C("하은", 80, 80),
            C("엠마", 60, 60, english: "Emma"),        // 사용자가 넣은 영어 이름의 음역 — 앞 줄
            C("수민", 50, 50, model: "family-meaning"), // 부모 기반 — 앞 줄
        });
        Assert.Equal(new[] { "하은", "지우", "엠마", "수민", "한리", "호지" }, ranked.Select(c => c.Name).ToArray());
        Assert.Equal(new[] { 80, 70, 60, 50, 95, 90 }, ranked.Select(c => c.FinalScore).ToArray()); // 점수는 그대로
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
}
