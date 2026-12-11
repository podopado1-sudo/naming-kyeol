using System.Text.Json;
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
/// 추천 순서 규칙(2026-12-11 사용자 결정) 가운데 한자 이름(standard) 둘:
///  · 규칙 1 — 상위 10 에 같은 끝 음절 2개까지(RankerEngine.SpreadLastSyllable — 순서만, 1위와 청한 이름은 밀지 않고, 실명 먼저 유지)
///  · 규칙 3 — 1위(= Top Pick)에서 반대 성별이 더 많은 이름 빼기(SmartRecommendationService.PickLead — 청한 이름 예외, 2위부터는 제 차례)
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
    private static long Side(string name, string gender) => gender == "male" ? Raw(name).M : gender == "female" ? Raw(name).F : Raw(name).M + Raw(name).F;
    private static bool OppositeMore(string name, string gender)
        => (gender == "male" && Raw(name).F > Raw(name).M) || (gender == "female" && Raw(name).M > Raw(name).F);
    private static int MaxSameLast(IEnumerable<string> names) => names.GroupBy(n => n[^1]).Max(g => g.Count());

    // ═══════════════════════════════════════════════════════════════
    // 규칙 1 — 손 목록
    // ═══════════════════════════════════════════════════════════════

    private static Candidate C(string name, int score, string? hanja = null, string? english = null, string? model = null) => new()
    {
        Name = name, FinalScore = score, AestheticScore = score, SyllableHanja = new List<string?> { hanja, null }, EnglishEquivalent = english, NamingModel = model,
    };

    private static string[] Spread(IReadOnlyCollection<string>? keywordHanja, params Candidate[] ranked) => SpreadWith(null, keywordHanja, ranked);

    /// <summary><paramref name="tabLead"/> = /smart 탭의 1위가 될 이름(null 이면 주지 않는다).</summary>
    private static string[] SpreadWith(string? tabLead, IReadOnlyCollection<string>? keywordHanja, params Candidate[] ranked)
    {
        var result = RankerEngine.SpreadLastSyllable(ranked.ToList(), keywordHanja, ranked.SingleOrDefault(c => c.Name == tabLead));
        // 어느 목록이든: 거르지 않고 점수도 그대로(같은 후보 객체), 목록 1위 그대로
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
    public void Spread_TabLead_IsCountedFirst_SoItStays()
    {
        // 탭 1위가 될 희주(앞의 영주·예주는 남아 탭에서 노트·출생 수로 내려가는 이름이라 치자)를 먼저 센다 — 희주가 남고 예주가 밀린다. '2개까지'는 그대로
        Assert.Equal(new[] { "영주", "희주", "태유", "호성", "예주", "윤주" },
            SpreadWith("희주", null, C("영주", 90), C("예주", 89), C("희주", 88), C("윤주", 87), C("태유", 86), C("호성", 85)));
        // 목록 첫째와 탭 1위가 같은 이름이거나 끝 음절이 다르면 지키지 않을 때와 같다
        Assert.Equal(new[] { "영주", "예주", "태유", "호성", "희주" }, SpreadWith("영주", null, C("영주", 90), C("예주", 89), C("희주", 88), C("태유", 86), C("호성", 85)));
        Assert.Equal(new[] { "영주", "예주", "태유", "호성", "희주" }, SpreadWith("태유", null, C("영주", 90), C("예주", 89), C("희주", 88), C("태유", 86), C("호성", 85)));
        // 탭 1위가 지은 이름(가주 — 노트 없는 실명이 하나도 없을 때)이어도 실명 줄이 먼저다 — 지은 이름 가운데에서만 밀리지 않는다
        Assert.Equal(new[] { "영주", "예주", "희주", "가주", "호지" }, SpreadWith("가주", null, C("영주", 90), C("예주", 89), C("희주", 88), C("가주", 94), C("호지", 93)));
        Assert.Equal(new[] { "영주", "예주", "희주", "호지", "가주" }, SpreadWith(null, null, C("영주", 90), C("예주", 89), C("희주", 88), C("가주", 94), C("호지", 93)));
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
        // 실명이 하나도 없고 자리를 받은 키워드 후보 둘이 목록 1위와 같은 끝 음절이어도 1위는 그대로(Spread 가 함께 단언) — 키워드 후보를 먼저 세면 한리가 맨 뒤로 갔다
        Assert.All(new[] { "뷁리", "쀍리" }, n => Assert.Null(NameGenderData.NameCounts(n, 1)));
        Assert.Equal(new[] { "한리", "해잔", "호지" }, Spread(sea, C("한리", 99), C("해잔", 82, "海"), C("호지", 80)));
        Assert.Equal(new[] { "한리", "뷁리", "쀍리", "호지" }, Spread(sea, C("한리", 99), C("뷁리", 82, "海"), C("쀍리", 81, "海"), C("호지", 80)));
        // 탭 1위(호지)를 따로 주어도 목록 1위는 함께 지킨다
        Assert.Equal(new[] { "한리", "뷁리", "쀍리", "호지" }, SpreadWith("호지", sea, C("한리", 99), C("뷁리", 82, "海"), C("쀍리", 81, "海"), C("호지", 80)));
    }

    // ═══════════════════════════════════════════════════════════════
    // 규칙 3 — 손 목록
    // ═══════════════════════════════════════════════════════════════

    private static SmartNameCandidateDto N(string name, double score, string? note = null, bool requested = false)
        => new() { Name = name, FullName = "김" + name, Score = score, GenderNote = note, IsRequested = requested };

    /// <summary>탭 순서를 세우고, 그 탭으로 고른 Top Pick 이 탭 1위이며 손질 전 목록으로 골라도 같은 이름인지 함께 본다.</summary>
    private static string[] Tab(string gender, params SmartNameCandidateDto[] list)
    {
        static List<NameCategoryDto> Standard(List<SmartNameCandidateDto> names) => new() { new NameCategoryDto { Type = "standard", Label = "한자 이름", Names = names } };
        var tab = SmartRecommendationService.PromoteRequestedGenderTopTier(list.ToList(), gender);
        Assert.Equal(list.Length, tab.Count);
        Assert.Equal(list.ToHashSet(), tab.ToHashSet());
        Assert.Same(tab[0], SmartRecommendationService.BuildTopPick(Standard(tab), gender)!.Candidate);
        Assert.Same(tab[0], SmartRecommendationService.BuildTopPick(Standard(list.ToList()), gender)!.Candidate);
        return tab.Select(n => n.Name).ToArray();
    }

    [Fact]
    public void Lead_OppositeGenderMajority_MovesOffFirst_Only()
    {
        // 원자료(2008~2019 출생신고): 하주 남 111·여 161, 영주 남 443·여 687, 태유 남 497·여 125, 호선 남 110·여 24, 원선 남 40·여 25
        Assert.Equal(new[] { (111L, 161L), (443L, 687L), (497L, 125L), (110L, 24L), (40L, 25L) }, new[] { "하주", "영주", "태유", "호선", "원선" }.Select(Raw));
        // 1위만 바뀐다 — 내려간 하주·영주는 바로 2위부터 원래 차례(옛 순서는 하주 영주 태유 호선)
        Assert.Equal(new[] { "태유", "하주", "영주", "호선" }, Tab("male", N("하주", 90), N("영주", 89), N("태유", 88), N("호선", 87)));
        // 여아 요청이면 하주·영주가 요청 성별 쪽 — 그대로. 무관도 그대로
        Assert.Equal(new[] { "하주", "영주", "태유", "호선" }, Tab("female", N("하주", 90), N("영주", 89), N("태유", 88), N("호선", 87)));
        Assert.Equal(new[] { "하주", "영주", "태유", "호선" }, Tab("none", N("하주", 90), N("영주", 89), N("태유", 88), N("호선", 87)));
        // 여아 쪽 거울 — 선진(남 188·여 133)은 문턱을 넘어도 1위에서 빠진다
        Assert.Equal((188L, 133L), Raw("선진"));
        Assert.Equal(new[] { "하주", "선진", "영주" }, Tab("female", N("선진", 90), N("하주", 89), N("영주", 88)));
    }

    [Fact]
    public void Lead_FallbackSteps()
    {
        // 셋째 갈래: 100명은 안 되지만 남자가 더 많은 실명(원선 남 40·여 25)이 여자가 더 많은 100명 이상 이름(하주·영주)보다 1위에서는 먼저. 2~3위는 100명 이상 먼저 그대로
        Assert.Equal(new[] { "원선", "하주", "영주", "한리" }, Tab("male", N("하주", 90), N("영주", 89), N("한리", 88), N("원선", 80)));
        // 통계에 없는 이름(한리)은 '반대 성별이 더 많은 이름'이 아니지만 실명도 아니라 100명 이상 이름 뒤 — 대안이 없으면 옛 1위 그대로
        Assert.Null(NameGenderData.NameCounts("한리", 1));
        Assert.Equal(new[] { "하주", "영주", "한리" }, Tab("male", N("하주", 90), N("영주", 89), N("한리", 88)));
        // 요청 성별 출생이 10명이 안 되는 이름은 셋째 갈래가 아니다 — 상주 남 8·여 2
        Assert.Equal((8L, 2L), Raw("상주"));
        Assert.Equal(new[] { "하주", "상주" }, Tab("male", N("하주", 90), N("상주", 89)));
        // 동수는 해당 없음 — 규연 남 599·여 599 는 남아·여아 모두 1위 그대로
        Assert.Equal((599L, 599L), Raw("규연"));
        Assert.Equal(new[] { "규연", "태유" }, Tab("male", N("규연", 90), N("태유", 89)));
        Assert.Equal(new[] { "규연", "하주" }, Tab("female", N("규연", 90), N("하주", 89)));
        // 모두 반대 성별이 더 많으면 옛 규칙(100명 이상 → 실명 → 점수)
        Assert.Equal(new[] { "하주", "온주" }, Tab("male", N("온주", 95), N("하주", 90))); // 온주 남 13·여 17
        Assert.Equal((13L, 17L), Raw("온주"));
    }

    [Fact]
    public void Lead_RequestedName_IsExempt_ButNoteStillWins()
    {
        // 직접 청한 이름은 여자가 더 많아도 1위 자격 그대로
        Assert.Equal(new[] { "하주", "영주", "태유" }, Tab("male", N("하주", 90, requested: true), N("영주", 89), N("태유", 88)));
        // 청한 이름이 더 낮으면 점수순 — 자격만 줄 뿐 올려 주지 않는다
        Assert.Equal(new[] { "태유", "영주", "하주" }, Tab("male", N("영주", 89), N("태유", 88), N("하주", 80, requested: true)));
        // 반대 성별 노트(70% 이상)가 있으면 청한 이름도 지금처럼 아래 — 하은 남 179(노트)
        Assert.Equal(new[] { "태유", "하은" }, Tab("male", N("하은", 95, "주로 여자 이름", requested: true), N("태유", 80)));
        Assert.Equal(new[] { "원선", "하은" }, Tab("male", N("하은", 95, "주로 여자 이름", requested: true), N("원선", 70)));
    }

    [Fact]
    public void Lead_FromRankedCandidates_IsTheTabLead()
    {
        // 자르기 전 랭커 목록에서 고르는 1위(규칙 1 이 지키는 이름)와 탭의 1위가 같은 판정이다 — 노트·점수·청한 이름·출생 수
        void Same(string expected, string gender, string[] asked, params (string Name, int Score)[] list)
        {
            Assert.Equal(expected, SmartRecommendationService.PickLead(list.Select(x => C(x.Name, x.Score)), gender, c => asked.Contains(c.Name))!.Name);
            Assert.Equal(expected, Tab(gender, list.Select(x => N(x.Name, x.Score, NamingPrinciples.GenderLeanLabel(x.Name, gender), asked.Contains(x.Name))).ToArray())[0]);
        }
        Assert.NotNull(NamingPrinciples.GenderLeanLabel("하은", "male"));
        Same("태유", "male", Array.Empty<string>(), ("하은", 95), ("하주", 90), ("호선", 87), ("태유", 88)); // 노트 있는 하은·여자가 더 많은 하주는 아니고, 남은 둘은 점수순
        Same("하주", "male", new[] { "하은", "하주" }, ("하은", 95), ("하주", 90), ("호선", 87), ("태유", 88)); // 청한 하주는 자격이 있고, 청한 하은은 노트 때문에 아니다
        Same("원선", "male", Array.Empty<string>(), ("하주", 90), ("한리", 89), ("원선", 80)); // 셋째 갈래
        Same("하은", "none", Array.Empty<string>(), ("하은", 95), ("하주", 90), ("태유", 88));
        Assert.Null(SmartRecommendationService.PickLead(Array.Empty<Candidate>(), "male", _ => false));
    }

    [Fact]
    public void RequestedFlag_IsNotInJson()
    {
        var json = JsonSerializer.Serialize(N("하주", 90, requested: true), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"name\":\"하주\"", System.Text.RegularExpressions.Regex.Unescape(json));
        Assert.DoesNotContain("requested", json, StringComparison.OrdinalIgnoreCase);
    }

    // ═══════════════════════════════════════════════════════════════
    // 실제 /smart — 손 셈과 대조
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

    private (RecommendationService Rec, SmartRecommendationService Smart, CapturingRanker Ranker) Services()
    {
        var ranker = new CapturingRanker();
        var pool = new NamePoolEngine(_saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, ranker, new ExplanationEngine(),
            parent, new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(_saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        var smart = new SmartRecommendationService(rec, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new RareSurnameEngine(), parent, twin, new RequiredCharEngine(_saju), new DualNameEngine(_saju, _yongshin));
        return (rec, smart, ranker);
    }

    private static bool Asked(Candidate c, IReadOnlyCollection<string> keywords)
        => !string.IsNullOrEmpty(c.EnglishEquivalent) || !string.IsNullOrEmpty(c.NamingModel)
           || (c.SyllableHanja?.Any(h => h != null && keywords.Contains(h)) ?? false);

    /// <summary>규칙 1 손 셈 — 실명·음역·부모 이름과 이미 상위 10 에 든 청한 이름을 먼저, 그 안에서 같은 끝 음절 셋째부터 뒤로(청한 이름은 빼고), 지은 이름은 맨 뒤.
    /// 목록 첫째와 규칙 전 상위 10 으로 세운 탭의 1위(<see cref="HandTab"/> — <paramref name="askedLead"/> 는 1위 예외인 청한 이름)는 미리 한 자리씩 맡아 둔다.
    /// 키워드가 있으면 뽑힌 10개를 실명 → 미루지 않은 것 → 점수 → 미학 → 원래 차례로 다시 세운다.</summary>
    private static List<Candidate> HandTop10(List<Candidate> ranked, IReadOnlyCollection<string> keywords, string gender, Func<Candidate, bool> askedLead,
        bool exemptAsked = true, bool holdLead = true)
    {
        bool Front(Candidate c) => Real(c.Name) || !string.IsNullOrEmpty(c.EnglishEquivalent) || !string.IsNullOrEmpty(c.NamingModel);
        var held = new HashSet<Candidate> { ranked[0] };
        if (holdLead) held.Add(HandTab(ranked.Take(10).ToList(), gender, askedLead)[0]);
        var index = ranked.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
        var seen = new Dictionary<char, int>();
        var late = new HashSet<Candidate>();
        var order = new List<Candidate>();
        foreach (var group in ranked.GroupBy(c => Front(c) || (index[c] < 10 && Asked(c, keywords)) ? 0 : 1).OrderBy(g => g.Key))
        {
            foreach (var c in group.Where(held.Contains)) seen[c.Name[^1]] = seen.GetValueOrDefault(c.Name[^1]) + 1;
            foreach (var c in group)
            {
                if (held.Contains(c)) { order.Add(c); continue; }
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

    /// <summary>탭 순서 손 셈 — 노트 없는 이름 먼저 → 1위(조건을 앞에서부터 보아 처음으로 비지 않은 묶음의 최고점) → 2~3위 요청 성별 100명 이상 → 나머지.
    /// <paramref name="dropOpposite"/> = false 면 규칙 3 을 끈 옛 1위.</summary>
    private static List<Candidate> HandTab(List<Candidate> top, string gender, Func<Candidate, bool> asked, bool dropOpposite = true)
    {
        bool NoNote(Candidate c) => NamingPrinciples.GenderLeanLabel(c.Name, gender) == null;
        var list = top.Where(NoNote).Concat(top.Where(c => !NoNote(c))).ToList();
        var open = list.Where(NoNote).ToList();
        bool Fits(Candidate c) => asked(c) || !OppositeMore(c.Name, gender);
        var pools = new[]
        {
            dropOpposite ? open.Where(c => Fits(c) && Side(c.Name, gender) >= 100) : open.Where(c => Side(c.Name, gender) >= 100),
            dropOpposite ? open.Where(c => Fits(c) && Side(c.Name, gender) >= 10) : open.Where(c => false),
            open.Where(c => Side(c.Name, gender) >= 100), open.Where(c => Real(c.Name)), open, list.Where(c => Real(c.Name)), list,
        };
        var pool = pools.Select(p => p.ToList()).First(p => p.Count > 0);
        var lead = pool.First(c => c.FinalScore == pool.Max(x => x.FinalScore));
        var next = open.Where(c => c != lead && Side(c.Name, gender) >= 100).Take(2).ToList();
        return new[] { lead }.Concat(next).Concat(list.Where(c => c != lead && !next.Contains(c))).ToList();
    }

    private static SmartRecommendationRequestDto Request(string lastName, string birth, string gender, string tone = "neutral", string? keyword = null, string? english = null) => new()
    {
        LastName = lastName, BirthDate = birth, Gender = gender, Tone = tone,
        PreferredMeanings = keyword == null ? null : new List<string> { keyword }, PreferredEnglishName = english,
        IncludePureKorean = false, IncludeCreative = false, IncludeThreeSyllable = false,
    };

    [Fact]
    public async Task Smart_Standard_Grid_MatchesHandOrder()
    {
        var (_, smart, ranker) = Services();
        int calls = 0, baseThree = 0, leadMoved = 0, oldOpposite = 0, oldLeadGone = 0, heldMatters = 0, third = 0, shortage = 0;
        var cases = (from s in new[] { "김", "이", "박", "정", "탁", "남궁" }
                     from g in new[] { "male", "female", "none" }
                     from b in new[] { "2025-03-02", "2026-01-20", "2019-01-01", "2021-05-02", "2023-11-20" }
                     select (s, g, b, "neutral"))
            .Concat(from g in new[] { "male", "female", "none" } from t in new[] { "soft", "strong" } from b in new[] { "2025-03-02", "2020-08-20" } select ("최", g, b, t))
            // 박 2025-12-31: 1위에서 내려간 은재가 '-재' 셋째라 상위 10 밖 · 김 2020-07-22: 셋째 갈래(1위 이선 남 99·여 79)
            .Concat(new[] { ("박", "male", "2025-12-31", "neutral"), ("김", "male", "2020-07-22", "soft") });
        foreach (var (lastName, gender, birth, tone) in cases)
        {
            var label = $"{lastName}/{gender}/{birth}/{tone}";
            var r = await smart.GenerateSmartRecommendationsAsync(Request(lastName, birth, gender, tone));
            var tab = r.Categories.Single(c => c.Type == "standard").Names;
            var names = tab.Select(n => n.Name).ToList();
            var ranked = ranker.Ranked;
            calls++;

            Assert.Equal(10, names.Count);
            Assert.Same(tab[0], r.TopPick!.Candidate);
            var top = HandTop10(ranked, ranker.Keywords, gender, _ => false);
            Assert.True(HandTab(top, gender, _ => false).Select(c => c.Name).SequenceEqual(names), $"{label}: {string.Join(",", names)}");
            // 카드 점수는 랭커가 매긴 값 그대로
            Assert.All(tab, n => Assert.Equal(ranked.Single(c => c.Name == n.Name).FinalScore, n.Score));

            // 규칙 1 — 같은 끝 음절 셋은 남은 실명이 모두 이미 둘씩 실린 끝 음절뿐일 때(실명 부족)만
            if (MaxSameLast(names) > 2)
            {
                shortage++;
                Assert.All(ranked.Where(c => Real(c.Name) && !names.Contains(c.Name)), c => Assert.True(names.Count(n => n[^1] == c.Name[^1]) >= 2, $"{label}: {c.Name} 이 남는데 같은 끝 음절 셋 — {string.Join(",", names)}"));
            }
            if (MaxSameLast(ranked.Take(10).Select(c => c.Name)) > 2) baseThree++;
            // 규칙 1 은 화면의 1위를 밀어내지 않는다 — 이 격자(키워드 없음)에서는 규칙 전 상위 10 으로 세운 탭의 1위 = 실제 1위
            var before = ranked.Take(10).ToList();
            var lead = HandTab(before, gender, _ => false)[0].Name;
            Assert.True(lead == names[0], $"{label}: 규칙 전 1위 {lead} → {string.Join(",", names)}");
            if (HandTop10(ranked, ranker.Keywords, gender, _ => false, holdLead: false).All(c => c.Name != lead)) heldMatters++;
            // 규칙 전 상위 10 의 끝 음절마다 둘은 남는다(1위와 목록 첫째를 먼저 세고, 그다음은 앞에서부터)
            Assert.All(before.GroupBy(c => c.Name[^1]).SelectMany(g => g.OrderByDescending(c => c.Name == lead || c == ranked[0]).Take(2)), c => Assert.Contains(c.Name, names));

            // 규칙 3 — 남아·여아 1위가 반대 성별 우세면 대안(노트 없고 요청 성별이 적지 않은 실명)이 목록에 하나도 없어야 한다
            var oldLead = HandTab(before, gender, _ => false, dropOpposite: false)[0].Name;
            if (OppositeMore(oldLead, gender)) oldOpposite++;
            if (OppositeMore(names[0], gender))
                Assert.DoesNotContain(tab, n => n.GenderNote == null && !OppositeMore(n.Name, gender) && Side(n.Name, gender) >= 10);
            if (gender == "none") Assert.Equal(oldLead, names[0]); // 무관은 규칙 3 의 영향이 없다
            if (oldLead != names[0])
            {
                leadMoved++;
                Assert.True(OppositeMore(oldLead, gender), label);
                if (names.Contains(oldLead)) Assert.InRange(names.IndexOf(oldLead), 1, 2); // 1위에서 빠진 100명 이상 이름은 바로 아래
                else
                {
                    oldLeadGone++; // 이제 1위가 아니므로 다른 이름처럼 규칙 1 을 받는다 — 같은 끝 음절이 이미 둘일 때만 빠진다
                    Assert.Equal(2, names.Count(n => n[^1] == oldLead[^1]));
                }
            }
            if (gender != "none" && Side(names[0], gender) < 100) third++;
        }
        _out.WriteLine($"호출 {calls} · 규칙 전 같은 끝 음절 셋 이상 {baseThree} · 실명 부족 {shortage} · 옛 1위 반대 성별 우세 {oldOpposite} · 1위 바뀜 {leadMoved}(그 이름이 상위 10 밖 {oldLeadGone}) · 1위를 지키지 않으면 1위가 빠지는 호출 {heldMatters} · 1위가 100명 미만 {third}");
        Assert.True(baseThree > 10 && oldOpposite > 5 && leadMoved == oldOpposite && oldLeadGone > 0 && heldMatters > 0 && third > 0, "격자가 규칙을 가르지 못함 — 입력을 다시 고를 것");
    }

    [Theory]
    // 같은 끝 음절을 앞에서부터만 세면 화면의 1위가 상위 10 밖으로 나가던 입력(2026-12-11 반박 검토) — 앞 넷의 1위는 규칙을 넣기 전 코드의 Top Pick 그대로다
    [InlineData("탁", "female", "2019-04-14", "soft", null, "소하")]
    [InlineData("강", "female", "2020-11-02", "soft", null, "수안")]
    [InlineData("제갈", "female", "2020-11-02", "soft", null, "수안")]
    [InlineData("이", "male", "2019-10-12", "neutral", "하늘", "현재")]
    // 규칙 3 이 하주·영주(여자가 더 많은 이름)를 1위에서 빼고 고른 한주(남 254·여 108)를 규칙 1 이 다시 밀어내지 않는다
    [InlineData("이", "male", "2025-03-22", "neutral", null, "한주")]
    public async Task Smart_FirstPlace_IsNotPushedOutBySameLastSyllable(string lastName, string gender, string birth, string tone, string? keyword, string first)
    {
        var (_, smart, ranker) = Services();
        var r = await smart.GenerateSmartRecommendationsAsync(Request(lastName, birth, gender, tone, keyword));
        var tab = r.Categories.Single(c => c.Type == "standard").Names;
        _out.WriteLine(string.Join(",", tab.Select(n => $"{n.Name}{n.Score}")));
        Assert.Equal(first, tab[0].Name);
        Assert.Same(tab[0], r.TopPick!.Candidate);
        Assert.False(OppositeMore(first, gender));
        Assert.True(MaxSameLast(tab.Select(n => n.Name)) <= 2);
        // 입력이 규칙을 가른다 — 랭커 목록에서 같은 끝 음절의 이름 둘이 앞에 있다
        var same = ranker.Ranked.Take(10).Where(c => c.Name[^1] == first[^1]).Select(c => c.Name).ToList();
        Assert.True(same.IndexOf(first) >= 2, string.Join(",", same));
    }

    [Fact]
    public async Task Smart_KeywordRequests_KeepEveryRequestedCard()
    {
        var (_, smart, ranker) = Services();
        int calls = 0, plainLoses = 0, overTwo = 0;
        foreach (var lastName in new[] { "김", "이", "박" })
        foreach (var gender in new[] { "male", "female", "none" })
        foreach (var birth in new[] { "2019-01-01", "2021-05-02", "2025-03-02" })
        foreach (var keyword in new[] { "바다", "빛", "용기", "지혜" })
        {
            var label = $"{lastName}/{gender}/{birth}/{keyword}";
            var r = await smart.GenerateSmartRecommendationsAsync(Request(lastName, birth, gender, keyword: keyword));
            var tab = r.Categories.Single(c => c.Type == "standard").Names;
            var names = tab.Select(n => n.Name).ToList();
            var (ranked, keywords) = (ranker.Ranked, ranker.Keywords);
            calls++;
            Assert.NotEmpty(keywords);

            // 규칙을 끈 상위 10 의 청한 카드는 모두 남는다
            var askedBefore = ranked.Take(10).Where(c => Asked(c, keywords)).Select(c => c.Name).ToList();
            Assert.All(askedBefore, n => Assert.True(names.Contains(n), $"{label}: 청한 {n} 이 빠짐 — {string.Join(",", names)}"));
            // 1위 예외는 키워드 한자로 채점한 후보(EvaluateHanja — 청한 카드는 위에서 모두 탭에 남았으니 탭에 없는 이름은 아니다)
            var byName = tab.ToDictionary(n => n.Name);
            bool AskedLead(Candidate c) => byName.TryGetValue(c.Name, out var n) && n.EvaluateHanja != null;
            if (HandTop10(ranked, keywords, gender, AskedLead, exemptAsked: false).Count(c => Asked(c, keywords)) < askedBefore.Count) plainLoses++;
            var expected = HandTab(HandTop10(ranked, keywords, gender, AskedLead), gender, AskedLead).Select(c => c.Name).ToList();
            Assert.True(expected.SequenceEqual(names), $"{label}: {string.Join(",", names)}");
            Assert.Same(tab[0], r.TopPick!.Candidate);
            Assert.Equal(HandTab(ranked.Take(10).ToList(), gender, AskedLead)[0].Name, names[0]); // 규칙 1 은 화면의 1위를 바꾸지 않는다

            // 같은 끝 음절 셋은 청한 이름이 끼었을 때만 — 청하지 않은 이름은 둘까지
            foreach (var g in names.GroupBy(n => n[^1]).Where(g => g.Count() > 2))
            {
                overTwo++;
                Assert.InRange(g.Count(n => !Asked(ranked.Single(c => c.Name == n), keywords)), 0, 2);
            }
        }
        _out.WriteLine($"호출 {calls} · 예외가 없으면 청한 카드가 주는 호출 {plainLoses} · 청한 이름 때문에 셋이 넘는 끝 음절 {overTwo}");
        Assert.True(plainLoses > 0 && overTwo > 0, "격자가 예외를 가르지 못함 — 입력을 다시 고를 것");
    }

    [Theory]
    // 키워드 자리 보장이 11위 아래로 내린 이름(진하·강민·재연·호준)이 미룬 자리로 돌아와 1위를 가져가던 입력 — 무작위 24,000호출에서 나온 여섯(마씨 둘은 같은 갈래)
    [InlineData("표", "2022-08-04", "08:30", "strong", "희망", "Joan", "희성", "진하")]
    [InlineData("마", "2022-08-04", "08:30", "strong", "바다", "Leo", "해준", "강민")]
    [InlineData("문", "2025-12-31", "08:30", "neutral", "바다+숲", "Noah", "해성", "재연")]
    [InlineData("배", "2022-08-04", "08:30", "strong", "맑음+희망", "Joan", "희성", "진하")]
    [InlineData("우", "2025-03-02", null, "soft", "사랑+지혜+희망", "Leo", "노영", "호준")]
    public async Task Smart_NewcomerDoesNotTakeTheLead(string lastName, string birth, string? time, string tone, string keywords, string english, string lead, string newcomer)
    {
        var (_, smart, ranker) = Services();
        var request = Request(lastName, birth, "male", tone, english: english);
        request.BirthTime = time;
        request.PreferredMeanings = keywords.Split('+').ToList();
        var r = await smart.GenerateSmartRecommendationsAsync(request);
        var tab = r.Categories.Single(c => c.Type == "standard").Names;
        _out.WriteLine(string.Join(",", tab.Select(n => $"{n.Name}{n.Score}{(n.EvaluateHanja != null ? "*" : "")}")));
        Candidate? Pick(IEnumerable<Candidate> top) => SmartRecommendationService.PickLead(top, "male", c => Asked(c, ranker.Keywords));
        Assert.Equal(lead, Pick(ranker.Ranked.Take(10))!.Name); // 규칙 1 이 없을 때의 화면 1위
        Assert.Equal(lead, tab[0].Name);
        Assert.Same(tab[0], r.TopPick!.Candidate);
        // 이 입력이 가른다 — 1위를 지키기만 하고(밀어내지 않기) 새로 든 이름을 보지 않으면 1위가 바뀐다
        Assert.Equal(newcomer, Pick(RankerEngine.SpreadLastSyllable(ranker.Ranked, ranker.Keywords, ranker.Ranked.First(c => c.Name == lead)).Take(10))!.Name);
        Assert.DoesNotContain(tab, n => n.Name == newcomer);
        // 나머지 약속은 그대로 — 10장, 실명으로 채움, 청한 카드가 남고, 청하지 않은 같은 끝 음절은 둘까지
        Assert.Equal(10, tab.Count);
        Assert.All(ranker.Ranked.Take(10).Where(c => Asked(c, ranker.Keywords)), c => Assert.Contains(tab, n => n.Name == c.Name));
        Assert.All(tab, n => Assert.True(RankerEngine.IsFrontTier(ranker.Ranked.Single(c => c.Name == n.Name)) || Asked(ranker.Ranked.Single(c => c.Name == n.Name), ranker.Keywords), n.Name));
        Assert.All(tab.Where(n => !Asked(ranker.Ranked.Single(c => c.Name == n.Name), ranker.Keywords)).GroupBy(n => n.Name[^1]), g => Assert.InRange(g.Count(), 1, 2));
        // 상위 10 밖으로 나간 이름도 사라지지 않는다 — 바로 다음 자리
        var all = RankerEngine.SpreadKeepingLead(ranker.Ranked, ranker.Keywords, Pick);
        Assert.Equal(newcomer, all[10].Name);
        Assert.Equal(ranker.Ranked.Count, all.Distinct().Count());
    }

    [Theory]
    // 남아 + '맑음' → 키워드 한자로 채점한 영주(남 443·여 687)가 노트 없는 100명 이상 이름 가운데 1위 자격이 있는 최고점이다(하주 남 111·여 161 은 점수가 더 높아도 자격이 없다)
    [InlineData("김", "2025-03-22")]
    [InlineData("박", "2025-03-22")]
    public async Task Smart_RequestedName_CanBeFirst_EvenIfOppositeGenderIsMore(string lastName, string birth)
    {
        var (_, smart, ranker) = Services();
        var r = await smart.GenerateSmartRecommendationsAsync(Request(lastName, birth, "male", keyword: "맑음"));
        var tab = r.Categories.Single(c => c.Type == "standard").Names;
        _out.WriteLine(string.Join(",", tab.Select(n => $"{n.Name}{n.Score}{(n.EvaluateHanja != null ? "*" : "")}")));
        Assert.Equal("영주", tab[0].Name);
        Assert.Same(tab[0], r.TopPick!.Candidate);
        Assert.NotNull(tab[0].EvaluateHanja);
        Assert.True(OppositeMore("영주", "male"));
        // 예외가 아니면 1위를 내줄 이름이 목록에 있다 — 이 입력이 예외를 가른다
        Assert.Contains(tab, n => n.GenderNote == null && !OppositeMore(n.Name, "male") && Side(n.Name, "male") >= 100);
        // 키워드로 채점하지 않은 하주는 예외가 아니다 — 점수가 더 높아도 1위는 아니고, 바로 2위에 선다
        Assert.Equal("하주", tab[1].Name);
        Assert.Null(tab[1].EvaluateHanja);
        Assert.True(tab[1].Score > tab[0].Score);
        // 규칙 1 이 먼저 세어 지키는 이름도 이 영주다 — 청한 이름인 줄 모르면 한주(남 254·여 108)를 1위로 알고 지켜 '-주'가 셋이 된다(김)
        bool AskedLead(Candidate c) => tab.Any(n => n.Name == c.Name && n.EvaluateHanja != null);
        Assert.Equal(HandTab(HandTop10(ranker.Ranked, ranker.Keywords, "male", AskedLead), "male", AskedLead).Select(c => c.Name), tab.Select(n => n.Name));
        Assert.Equal(2, tab.Count(n => n.Name.EndsWith('주')));
    }

    [Theory]
    // 남아 + Ryan → 리안(남 1,047·여 2,298, 70% 밑이라 노트는 없다) — 넣은 영어 이름의 음역도 직접 청한 이름이라 1위 자격 그대로
    [InlineData("권", "2022-08-04")]
    [InlineData("김", "2022-05-30")]
    // 규칙 1 이 먼저 세어 지키는 이름도 이 리안이다 — 음역이 청한 이름인 줄 모르면 앞의 나안·수안이 '-안' 두 자리를 채우고, 밀지 않는 리안까지 셋이 되어 이선이 빠진다
    [InlineData("김", "2020-01-17")]
    public async Task Smart_EnglishName_CanBeFirst_EvenIfOppositeGenderIsMore(string lastName, string birth)
    {
        var (_, smart, ranker) = Services();
        var r = await smart.GenerateSmartRecommendationsAsync(Request(lastName, birth, "male", "soft", english: "Ryan"));
        var tab = r.Categories.Single(c => c.Type == "standard").Names;
        _out.WriteLine(string.Join(",", tab.Select(n => $"{n.Name}{n.Score}")));
        Assert.Equal("리안", tab[0].Name);
        Assert.Same(tab[0], r.TopPick!.Candidate);
        Assert.Equal((1047L, 2298L), Raw("리안"));
        Assert.Null(tab[0].GenderNote);
        // 키워드가 아니라 음역이라서 예외다
        Assert.Null(tab[0].EvaluateHanja);
        Assert.Equal("Ryan", ranker.Ranked.Single(c => c.Name == "리안").EnglishEquivalent);
        // 예외가 아니면 1위를 내줄 이름이 목록에 있다 — 이 입력이 예외를 가른다
        Assert.Contains(tab, n => n.GenderNote == null && !OppositeMore(n.Name, "male") && Side(n.Name, "male") >= 100);
        // 탭 전체가 손 셈과 같다 — 상위 10 을 고를 때(규칙 1 이 지키는 1위)와 탭을 세울 때 모두 음역을 청한 이름으로 본다
        static bool AskedLead(Candidate c) => c.EnglishEquivalent != null;
        Assert.Equal(HandTab(HandTop10(ranker.Ranked, ranker.Keywords, "male", AskedLead), "male", AskedLead).Select(c => c.Name), tab.Select(n => n.Name));
    }

    [Theory]
    // 예외 없이 걸면 하나뿐인 음역 카드가 상위 10 에서 사라지는 요청(해리·루나)
    [InlineData("박", "male", "2019-01-01", "Harry", "해리")]
    [InlineData("박", "female", "2021-05-02", "Luna", "루나")]
    public async Task Smart_EnglishName_TransliterationCardStays(string lastName, string gender, string birth, string english, string korean)
    {
        var (_, smart, ranker) = Services();
        var r = await smart.GenerateSmartRecommendationsAsync(Request(lastName, birth, gender, english: english));
        var tab = r.Categories.Single(c => c.Type == "standard").Names;
        Assert.Contains(ranker.Ranked.Take(10), c => c.Name == korean && c.EnglishEquivalent == english);
        Assert.DoesNotContain(HandTop10(ranker.Ranked, ranker.Keywords, gender, c => c.EnglishEquivalent != null, exemptAsked: false), c => c.Name == korean); // 예외가 없으면 빠지는 입력
        Assert.Contains(tab, n => n.Name == korean);
        Assert.Same(tab[0], r.TopPick!.Candidate);
    }

    [Fact]
    public async Task Recommendations_ParentCards_Stay()
    {
        // POST /api/v1/recommendations 는 부모 기반 후보를 같은 랭킹에 합친다(/smart 는 넘기지 않는다) — 이 경로도 규칙 1 을 받는다
        var (rec, _, ranker) = Services();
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
            Assert.Equal(HandTop10(ranker.Ranked, ranker.Keywords, gender, _ => false).Select(c => c.Name), names);
            Assert.Equal(ranker.Ranked[0].Name, names[0]);
            var parents = ranker.Ranked.Take(10).Where(c => c.NamingModel != null).Select(c => c.Name).ToList();
            Assert.All(parents, n => Assert.Contains(n, names));
            if (HandTop10(ranker.Ranked, ranker.Keywords, gender, _ => false, exemptAsked: false).Count(c => c.NamingModel != null) < parents.Count) plainLoses++;
        }
        Assert.True(plainLoses > 0, "예외가 없으면 부모 카드가 주는 입력이 없어 이 테스트가 예외를 보지 못한다");
    }
}
