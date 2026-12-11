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
/// 추천 순서 규칙(2026-12-11 사용자 결정) 가운데 한자 이름(standard):
///  · 규칙 1 — 상위 10 에 같은 끝 음절 2개까지(RankerEngine.SpreadLastSyllable — 순서만, 청한 이름은 밀지 않고, 실명 먼저 유지)
/// 기대값은 검사 대상 함수를 쓰지 않고 손 표와 테스트 안의 손 셈으로 짓는다 — 출생 수는 NameGenderData 원자료. 규칙 전 순서는 랭커가 낸 목록(CapturingRanker)이다. 입력은 지어낸 값.
/// </summary>
public class OrderRules1211StdTests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly ITestOutputHelper _out;

    public OrderRules1211StdTests(ITestOutputHelper output)
    {
        _out = output;
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private static (long M, long F) Raw(string name) => NameGenderData.NameCounts(name, 1) ?? (0, 0);
    private static bool Real(string name) => Raw(name).M + Raw(name).F >= 10;

    // ═══════════════════════════════════════════════════════════════
    // 규칙 1 — 손 목록
    // ═══════════════════════════════════════════════════════════════

    private static Candidate C(string name, int score, string? hanja = null, string? english = null, string? model = null) => new()
    {
        Name = name, FinalScore = score, AestheticScore = score, SyllableHanja = new List<string?> { hanja, null }, EnglishEquivalent = english, NamingModel = model,
    };

    private static string[] Spread(IReadOnlyCollection<string>? keywordHanja, params Candidate[] ranked)
    {
        var result = RankerEngine.SpreadLastSyllable(ranked.ToList(), keywordHanja);
        // 어느 목록이든: 거르지 않고 점수도 그대로(같은 후보 객체), 1위 그대로
        Assert.Equal(ranked.Length, result.Count);
        Assert.Equal(ranked.Select(c => (c.Name, c.FinalScore)).OrderBy(x => x.Name, StringComparer.Ordinal), result.Select(c => (c.Name, c.FinalScore)).OrderBy(x => x.Name, StringComparer.Ordinal));
        Assert.Same(ranked[0], result[0]);
        return result.Select(c => c.Name).ToArray();
    }

    [Fact]
    public void Spread_ThirdSameLast_MovesBehind_InOriginalOrder()
    {
        Assert.All(new[] { "영주", "예주", "희주", "윤주", "태유", "호성", "준하", "은재" }, n => Assert.True(Real(n), n));
        // '-주' 셋째(희주)·넷째(윤주)는 뒤로 — 미룬 것끼리는 원래 차례, 나머지도 원래 차례
        Assert.Equal(new[] { "영주", "예주", "태유", "호성", "준하", "희주", "윤주" },
            Spread(null, C("영주", 90), C("예주", 89), C("희주", 88), C("태유", 87), C("윤주", 86), C("호성", 85), C("준하", 84)));
        // 둘까지면 그대로 — 첫 음절이 같은 것(호성·호선)은 보지 않는다
        Assert.Equal(new[] { "영주", "태유", "예주", "호성", "호선", "호정" },
            Spread(null, C("영주", 90), C("태유", 89), C("예주", 88), C("호성", 87), C("호선", 86), C("호정", 85)));
        Assert.Empty(RankerEngine.SpreadLastSyllable(new List<Candidate>()));
    }

    [Fact]
    public void Spread_RequestedNames_NeverMove_ButCount()
    {
        var sea = new HashSet<string> { "海" };
        // 키워드 한자(海)가 든 희주는 셋째여도 제자리, 청하지 않은 윤주만 뒤로
        Assert.Equal(new[] { "영주", "예주", "희주", "태유", "윤주" },
            Spread(sea, C("영주", 90), C("예주", 89), C("희주", 88, "海"), C("윤주", 87), C("태유", 86)));
        // 청한 이름도 센다 — 앞의 둘이 청한 이름이면 다음 '-주'는 셋째라 뒤로
        Assert.Equal(new[] { "영주", "예주", "태유", "윤주" },
            Spread(sea, C("영주", 90, "海"), C("예주", 89, "海"), C("윤주", 87), C("태유", 86)));
        // 넣은 영어 이름의 음역·부모 기반도 청한 이름
        Assert.Equal(new[] { "영주", "예주", "희주", "태유", "윤주" },
            Spread(null, C("영주", 90), C("예주", 89), C("희주", 88, english: "Heeju"), C("윤주", 87), C("태유", 86)));
        Assert.Equal(new[] { "영주", "예주", "희주", "태유", "윤주" },
            Spread(null, C("영주", 90), C("예주", 89), C("희주", 88, model: "family-meaning"), C("윤주", 87), C("태유", 86)));
        // 키워드를 넣지 않은 요청이면 같은 한자가 있어도 청한 이름이 아니다
        Assert.Equal(new[] { "영주", "예주", "태유", "희주", "윤주" },
            Spread(null, C("영주", 90), C("예주", 89), C("희주", 88, "海"), C("윤주", 87), C("태유", 86)));
    }

    [Fact]
    public void Spread_DeferredRealName_StaysAheadOfMadeUpNames()
    {
        // 한리·호지·가주는 통계에 없는 지은 이름 — 실명이 모자라면 같은 끝 음절이 셋이 되어도 지은 이름으로 채우지 않는다(K4 실명 먼저)
        Assert.All(new[] { "한리", "호지", "가주" }, n => Assert.Null(NameGenderData.NameCounts(n, 1)));
        Assert.Equal(new[] { "영주", "예주", "태유", "희주", "한리", "호지", "가주" },
            Spread(null, C("영주", 90), C("예주", 89), C("희주", 88), C("태유", 70), C("한리", 95), C("가주", 94), C("호지", 93)));
        // 지은 이름끼리도 앞에서 센 수를 이어 센다 — '-주' 둘이 앞에 있으니 가주는 지은 이름 가운데 맨 뒤(위 단언의 꼬리)
    }

    [Fact]
    public void Spread_KeywordSlot_KeepsItsPlaceInTop10_AndScoreOrder()
    {
        // 랭커가 상위 10 에 올려 둔 실명 아닌 키워드 후보(해잔) — 앞의 '-주' 둘이 미뤄져 새 실명 둘이 들어도 상위 10 에 남고, 상위 10 안은 앞 줄 → 점수순 그대로
        Assert.Null(NameGenderData.NameCounts("해잔", 10));
        var sea = new HashSet<string> { "海" };
        var ranked = new[]
        {
            C("영주", 95), C("예주", 94), C("희주", 93), C("윤주", 92), C("태유", 91), C("호성", 90), C("준하", 89), C("은재", 88), C("해선", 80, "海"), C("해잔", 82, "海"),
            C("지우", 87), C("서준", 86), C("민서", 85), C("한리", 99),
        };
        Assert.All(ranked.Where(c => c.Name is not ("해잔" or "한리")), c => Assert.True(Real(c.Name), c.Name));
        Assert.Equal(new[] { "영주", "예주", "태유", "호성", "준하", "은재", "지우", "서준", "해선", "해잔", "민서", "희주", "윤주", "한리" }, Spread(sea, ranked));
        // 실명이 하나도 없을 때도 1위는 그대로(Spread 가 함께 단언)
        Assert.Equal(new[] { "한리", "해잔", "호지" }, Spread(sea, C("한리", 99), C("해잔", 82, "海"), C("호지", 80)));
    }

    // ═══════════════════════════════════════════════════════════════
    // 실제 요청 — 손 셈과 대조
    // ═══════════════════════════════════════════════════════════════

    /// <summary>랭커가 낸 목록(규칙 1 을 걸기 전 순서)과 키워드 한자를 붙잡아 둔다 — 그 앞 10개가 규칙을 끈 상위 10 이다.</summary>
    private sealed class CapturingRanker : IRankerEngine
    {
        private readonly RankerEngine _inner = new();
        public List<Candidate> Ranked { get; private set; } = new();
        public IReadOnlyCollection<string> Keywords { get; private set; } = Array.Empty<string>();

        public async Task<List<Candidate>> RankCandidatesAsync(List<Candidate> candidates, string? preferredFiveElement = null, IReadOnlyCollection<string>? keywordHanja = null)
        {
            var ranked = await _inner.RankCandidatesAsync(candidates, preferredFiveElement, keywordHanja);
            Ranked = ranked.ToList();
            Keywords = keywordHanja ?? Array.Empty<string>();
            return ranked;
        }
    }

    private (RecommendationService Rec, CapturingRanker Ranker) Services()
    {
        var ranker = new CapturingRanker();
        var pool = new NamePoolEngine(_saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, ranker, new ExplanationEngine(),
            parent, new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance);
        return (rec, ranker);
    }

    private static bool Asked(Candidate c, IReadOnlyCollection<string> keywords)
        => !string.IsNullOrEmpty(c.EnglishEquivalent) || !string.IsNullOrEmpty(c.NamingModel)
           || (c.SyllableHanja?.Any(h => h != null && keywords.Contains(h)) ?? false);

    /// <summary>규칙 1 손 셈 — 실명·음역·부모 이름과 이미 상위 10 에 든 청한 이름을 먼저, 그 안에서 같은 끝 음절 셋째부터 뒤로(청한 이름은 빼고), 지은 이름은 맨 뒤.
    /// 키워드가 있으면 뽑힌 10개를 실명 → 미루지 않은 것 → 점수 → 미학 → 원래 차례로 다시 세운다.</summary>
    private static List<Candidate> HandTop10(List<Candidate> ranked, IReadOnlyCollection<string> keywords, bool exemptAsked = true)
    {
        bool Front(Candidate c) => Real(c.Name) || !string.IsNullOrEmpty(c.EnglishEquivalent) || !string.IsNullOrEmpty(c.NamingModel);
        var index = ranked.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
        var seen = new Dictionary<char, int>();
        var late = new HashSet<Candidate>();
        var order = new List<Candidate>();
        foreach (var group in ranked.GroupBy(c => Front(c) || (index[c] < 10 && Asked(c, keywords)) ? 0 : 1).OrderBy(g => g.Key))
        {
            foreach (var c in group)
            {
                int n = seen.GetValueOrDefault(c.Name[^1]);
                if (n >= 2 && !(exemptAsked && Asked(c, keywords))) { late.Add(c); continue; }
                seen[c.Name[^1]] = n + 1;
                order.Add(c);
            }
            order.AddRange(group.Where(late.Contains));
        }
        var top = order.Take(10).ToList();
        return keywords.Count == 0 ? top
            : top.OrderBy(c => Front(c) ? 0 : 1).ThenBy(c => late.Contains(c) ? 1 : 0).ThenByDescending(c => c.FinalScore).ThenByDescending(c => c.AestheticScore).ThenBy(c => index[c]).ToList();
    }

    [Fact]
    public async Task Recommendations_ParentCards_Stay()
    {
        // POST /api/v1/recommendations 는 부모 기반 후보를 같은 랭킹에 합친다(/smart 는 넘기지 않는다) — 이 경로도 규칙 1 을 받는다
        var (rec, ranker) = Services();
        int plainLoses = 0;
        foreach (var gender in new[] { "male", "female", "none" })
        foreach (var birth in new[] { "2019-01-01", "2021-05-02", "2023-09-01", "2025-12-31" })
        {
            var r = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto
            {
                LastName = "김", BirthDate = birth, Gender = gender, Tone = "neutral",
                FatherSurname = "김", FatherName = "민수", MotherSurname = "이", MotherName = "서연",
            });
            var names = r.TopCandidates.Select(c => c.Name).ToList();
            Assert.Equal(HandTop10(ranker.Ranked, ranker.Keywords).Select(c => c.Name), names);
            Assert.Equal(ranker.Ranked[0].Name, names[0]);
            var parents = ranker.Ranked.Take(10).Where(c => c.NamingModel != null).Select(c => c.Name).ToList();
            Assert.All(parents, n => Assert.Contains(n, names));
            if (HandTop10(ranker.Ranked, ranker.Keywords, exemptAsked: false).Count(c => c.NamingModel != null) < parents.Count) plainLoses++;
        }
        Assert.True(plainLoses > 0, "예외가 없으면 부모 카드가 주는 입력이 없어 이 테스트가 예외를 보지 못한다");
    }
}
