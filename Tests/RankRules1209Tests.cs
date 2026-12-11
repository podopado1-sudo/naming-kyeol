using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Xunit.Abstractions;

namespace NameForm.Tests;

/// <summary>
/// 이름 품질 결정-1208 '추천대로' 순서 규칙(2026-12-08 — nq1209 rank 영역):
///  · 2-1 /smart standard 탭 1~3위·Top Pick 은 요청 성별 출생 100명 이상 먼저(순서만)
/// 기대값은 검사 대상 함수를 부르지 않고 테스트 안에서 따로 센다 — 출생 통계는 NameGenderData 원자료(NameCounts), 순서는 손 표·지도 파일 순서. 입력은 지어낸 값.
/// </summary>
public class RankRules1209Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly ITestOutputHelper _out;

    public RankRules1209Tests(ITestOutputHelper output)
    {
        _out = output;
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private static readonly string[] Genders = { "male", "female", "none" };

    /// <summary>요청 성별 쪽 출생 수를 원자료에서 따로 센다(male → 남, female → 여, none → 합, 통계에 없으면 0).</summary>
    private static long RawBirths(string name, string gender)
    {
        if (NameGenderData.NameCounts(name, 1) is not { } c) return 0;
        return gender == "male" ? c.m : gender == "female" ? c.f : c.m + c.f;
    }

    // ═══════════════════════════════════════════════════════════════
    // 2-1 — standard 상위 3·Top Pick 은 요청 성별 출생 100명 이상 먼저
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    // data/name-gender-stats.json(2008~2019 출생신고) 원자료 — 원선 남 40·여 25, 호선 남 110·여 24, 하주 남 111·여 161, 한리 통계 없음
    [InlineData("원선", "male", 40)]
    [InlineData("원선", "female", 25)]
    [InlineData("원선", "none", 65)]
    [InlineData("호선", "male", 110)]
    [InlineData("하주", "male", 111)]
    [InlineData("하주", "female", 161)]
    [InlineData("한리", "none", 0)]
    public void RequestedGenderBirths_HandTable(string name, string gender, long expected)
    {
        Assert.Equal(expected, SmartRecommendationService.RequestedGenderBirths(name, gender));
        Assert.Equal(expected >= 100, SmartRecommendationService.QualifiesForTopTier(N(name, 80), gender));
        Assert.False(SmartRecommendationService.QualifiesForTopTier(N(name, 80, "주로 여자 이름"), gender)); // 노트가 있으면 출생 수와 무관하게 아니다
    }

    private static SmartNameCandidateDto N(string name, double score, string? note = null)
        => new() { Name = name, FullName = "김" + name, Score = score, GenderNote = note };

    [Fact]
    public void PromoteTopTier_HandLists()
    {
        // 원자료 확인(기대값이 낡지 않게): 원선 남 40·여 25, 한리 없음, 호선 남 110·여 24, 하은 남 179·여 25,374, 태유 남 497·여 125, 서준 남 32,228·여 49
        Assert.Equal((40L, 25L), NameGenderData.NameCounts("원선", 1));
        Assert.Null(NameGenderData.NameCounts("한리", 1));
        Assert.Equal((110L, 24L), NameGenderData.NameCounts("호선", 1));
        Assert.True(NameGenderData.NameCounts("하은", 1) is { m: >= 100, f: >= 100 });
        Assert.True(NameGenderData.NameCounts("태유", 1) is { m: >= 100, f: >= 100 });
        Assert.True(NameGenderData.NameCounts("서준", 1) is { m: >= 100, f: < 100 });

        static string[] Run(string gender, params SmartNameCandidateDto[] list)
            => SmartRecommendationService.PromoteRequestedGenderTopTier(list.ToList(), gender).Select(n => n.Name).ToArray();

        // 남아: 노트 없고 남 100명 이상 = 호선·태유·서준 → 1~3위(그 순서), 나머지 원래 순서. 하은(남 179)은 노트가 있어 올리지 않는다
        Assert.Equal(new[] { "호선", "태유", "서준", "원선", "한리", "하은" },
            Run("male", N("원선", 90), N("한리", 89), N("호선", 88), N("하은", 87, "주로 여자 이름"), N("태유", 86), N("서준", 85)));
        // 여아: 여 100명 이상 = 하은·태유(서준은 노트) — 둘만 올리고 3위부터 원래 순서
        Assert.Equal(new[] { "하은", "태유", "원선", "한리", "호선", "서준" },
            Run("female", N("원선", 90), N("한리", 89), N("호선", 88), N("하은", 87), N("태유", 86), N("서준", 85, "주로 남자 이름")));
        // 무관: 남녀 합 — 원선 65 는 못 넘고 호선 134 는 넘는다
        Assert.Equal(new[] { "호선", "하은", "태유", "원선", "한리", "서준" },
            Run("none", N("원선", 90), N("한리", 89), N("호선", 88), N("하은", 87), N("태유", 86), N("서준", 85)));
        // 이미 앞에 있으면 그대로, 문턱을 넘는 이름이 없으면 그대로
        Assert.Equal(new[] { "태유", "서준", "하은", "원선" }, Run("male", N("태유", 90), N("서준", 89), N("하은", 88), N("원선", 87)));
        Assert.Equal(new[] { "원선", "한리" }, Run("male", N("원선", 90), N("한리", 80)));
        // 개수·구성은 그대로(거르지 않는다)
        var list = new[] { N("원선", 90), N("한리", 89), N("호선", 88), N("태유", 86) };
        var promoted = SmartRecommendationService.PromoteRequestedGenderTopTier(list.ToList(), "male");
        Assert.Equal(list.Length, promoted.Count);
        Assert.Equal(list.Select(n => n.Name).OrderBy(n => n, StringComparer.Ordinal), promoted.Select(n => n.Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    private static List<NameCategoryDto> Standard(params SmartNameCandidateDto[] names) => new()
    {
        new NameCategoryDto { Type = "standard", Label = "한자 이름", Names = names.ToList() },
    };

    [Fact]
    public void TopPick_RequestedGenderBirths_BeforeRealNameAndScore()
    {
        // 남아: 원선(남 40 — 실명이지만 문턱 밑) 90점보다 호선(남 110) 85점이 먼저
        Assert.Equal("호선", SmartRecommendationService.BuildTopPick(Standard(N("원선", 90), N("호선", 85)), "male")!.Candidate.Name);
        // 여아: 둘 다 여 100명 밑(25·24) → 옛 규칙(실명 → 점수)
        Assert.Equal("원선", SmartRecommendationService.BuildTopPick(Standard(N("원선", 90), N("호선", 85)), "female")!.Candidate.Name);
        // 무관: 남녀 합(65·134)
        Assert.Equal("호선", SmartRecommendationService.BuildTopPick(Standard(N("원선", 90), N("호선", 85)), "none")!.Candidate.Name);
        // 생략하면 무관과 같다(옛 호출 꼴)
        Assert.Equal("호선", SmartRecommendationService.BuildTopPick(Standard(N("원선", 90), N("호선", 85)))!.Candidate.Name);
        // 노트가 여전히 먼저 — 문턱을 넘는 하은(남 179)이라도 노트가 있으면 노트 없는 원선
        Assert.Equal("원선", SmartRecommendationService.BuildTopPick(Standard(N("하은", 95, "주로 여자 이름"), N("원선", 70)), "male")!.Candidate.Name);
        // 모두 노트가 있으면 옛 규칙(실명 → 점수) 그대로 — 노트 있는 이름의 출생 수는 보지 않는다
        Assert.Equal("원선", SmartRecommendationService.BuildTopPick(Standard(N("하은", 80, "주로 여자 이름"), N("원선", 90, "주로 여자 이름")), "male")!.Candidate.Name);
        // 문턱을 넘는 이름끼리는 점수순
        Assert.Equal("태유", SmartRecommendationService.BuildTopPick(Standard(N("호선", 80), N("태유", 88), N("원선", 99)), "male")!.Candidate.Name);
    }

    private (RecommendationService Rec, SmartRecommendationService Smart) Services()
    {
        var pool = new NamePoolEngine(_saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(),
            parent, new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(_saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        var smart = new SmartRecommendationService(rec, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new RareSurnameEngine(), parent, twin, new RequiredCharEngine(_saju), new DualNameEngine(_saju, _yongshin));
        return (rec, smart);
    }

    [Fact]
    public async Task Smart_StandardTop3AndTopPick_Grid()
    {
        // dump-gen smart 격자의 일부(성 6 × 성별 3 × 생년월일 2 × 톤 neutral + 성별 쪽과 남녀 합이 갈리는 남아 5호출 — 성지 남 70·여 69, 조·윤은 합으로 세면 성지가 Top Pick). 기대 순서 = RecommendationService 직접 결과(RankOrder) →
        // 반대 성별 노트(GenderLeanLabel) 있는 이름 뒤로 → 노트 없고 요청 성별 출생 100명 이상(원자료)인 앞쪽 셋을 1~3위로 — 테스트 안에서 따로 짓는다
        var (rec, smart) = Services();
        int calls = 0, reordered = 0, genderSideMatters = 0;
        var cases = (from s in new[] { "김", "이", "박", "최", "남궁", "탁" } from g in Genders from b in new[] { "2025-03-02", "2026-01-20" } select (s, g, b, "neutral"))
            .Concat(new[] { ("이", "2026-01-20"), ("윤", "2026-01-20"), ("임", "2026-01-20"), ("조", "2025-03-14"), ("윤", "2024-10-10") }
                .Select(x => (x.Item1, "male", x.Item2, "strong")));
        foreach (var (lastName, gender, birth, tone) in cases)
        {
            var r = await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
            {
                LastName = lastName, BirthDate = birth, Gender = gender, Tone = tone,
                IncludePureKorean = false, IncludeCreative = false, IncludeThreeSyllable = false,
            });
            var direct = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto
            {
                LastName = lastName, BirthDate = birth, Gender = gender, Tone = tone,
            });
            var noteOrder = direct.TopCandidates.Select(c => c.Name)
                .OrderByDescending(n => NamingPrinciples.GenderLeanLabel(n, gender) == null).ToList();
            var top = noteOrder.Where(n => NamingPrinciples.GenderLeanLabel(n, gender) == null && RawBirths(n, gender) >= 100).Take(3).ToList();
            var expected = top.Concat(noteOrder.Where(n => !top.Contains(n))).ToList();

            var standard = r.Categories.Single(c => c.Type == "standard");
            var actual = standard.Names.Select(n => n.Name).ToList();
            calls++;
            if (!actual.SequenceEqual(noteOrder)) reordered++;
            var topByTotal = noteOrder.Where(n => NamingPrinciples.GenderLeanLabel(n, gender) == null && RawBirths(n, "none") >= 100).Take(3);
            if (!top.SequenceEqual(topByTotal)) genderSideMatters++;
            Assert.Equal(expected, actual);
            // 1~3위의 문턱 이름 수 = min(3, 목록의 노트 없는 문턱 이름 수)
            int qualifying = actual.Count(n => NamingPrinciples.GenderLeanLabel(n, gender) == null && RawBirths(n, gender) >= 100);
            Assert.Equal(Math.Min(3, qualifying), actual.Take(3).Count(n => RawBirths(n, gender) >= 100 && NamingPrinciples.GenderLeanLabel(n, gender) == null));
            // Top Pick = 탭 1위(문턱을 넘는 노트 없는 이름이 있을 때 — 이 격자에서는 늘 있다)
            Assert.True(qualifying > 0, $"{lastName}/{gender}/{birth}: 문턱 이름 없음");
            Assert.Equal("standard", r.TopPick!.CategoryType);
            Assert.Same(standard.Names[0], r.TopPick.Candidate);
        }
        _out.WriteLine($"호출 {calls} · 순서가 바뀐 호출 {reordered} · 남녀 합으로 세면 1~3위가 달라지는 호출 {genderSideMatters}");
        Assert.True(reordered > 0 && genderSideMatters > 0, "격자가 규칙을 가르지 못함 — 입력을 다시 고를 것");
    }

    [Fact]
    public async Task Smart_MaleTopPick_WonSeonMovesDown()
    {
        // 12/08 덤프(64a0cf4) 박·남아·2025-03-02·neutral Top Pick 이 원선 原仙(남 40) — 결정 2-1 뒤에는 1~3위 밖(목록에는 남는다)
        Assert.Equal(40L, RawBirths("원선", "male"));
        var (_, smart) = Services();
        var r = await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
        {
            LastName = "박", BirthDate = "2025-03-02", Gender = "male", Tone = "neutral",
            IncludePureKorean = false, IncludeCreative = false, IncludeThreeSyllable = false,
        });
        var names = r.Categories.Single(c => c.Type == "standard").Names.Select(n => n.Name).ToList();
        _out.WriteLine(string.Join(",", names) + " · Top Pick " + r.TopPick!.Candidate.Name);
        Assert.Contains("원선", names);
        Assert.True(names.IndexOf("원선") >= 3, $"원선 {names.IndexOf("원선") + 1}위");
        Assert.NotEqual("원선", r.TopPick.Candidate.Name);
        Assert.True(RawBirths(r.TopPick.Candidate.Name, "male") >= 100);
    }
}
