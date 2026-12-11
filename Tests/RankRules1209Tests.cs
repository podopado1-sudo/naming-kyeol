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
///  · 2-1 /smart standard 탭 1~3위·Top Pick 은 요청 성별 출생 100명 이상 먼저(순서만). 2026-12-11 부터 1위에서는 반대 성별이 더 많은 이름을 뺀다(OrderRules1211StdTests)
///  · 6-3 성별 무관 요청의 2음절 순우리말·3글자 순우리말 상위 3에 성별 태그마다 첫 후보(순서만)
///  · 11-1 이중 이름 기본 목록(영어 이름 없음) = 관문을 지난 후보 전부에서 출생 수 내림차순 → 지도 순서 20개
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
        // 반대 성별 노트(GenderLeanLabel) 있는 이름 뒤로 → 노트 없고 요청 성별 출생 100명 이상(원자료)인 앞쪽 셋을 1~3위로 — 테스트 안에서 따로 짓는다.
        // 2026-12-11 사용자 결정: 1위는 그 가운데 반대 성별이 더 많지 않은 첫 이름(박·남아 2025-03-02 — 하주 남 111·여 161 → 호선 남 110·여 24), 빠진 이름은 바로 2위부터 제 차례.
        // 이 격자에는 그런 이름이 늘 있다(아래 단언) — 없을 때의 차례는 OrderRules1211StdTests
        var (rec, smart) = Services();
        int calls = 0, reordered = 0, genderSideMatters = 0, leadMoved = 0;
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
            var over100 = noteOrder.Where(n => NamingPrinciples.GenderLeanLabel(n, gender) == null && RawBirths(n, gender) >= 100).ToList();
            var lead = over100.FirstOrDefault(n => gender == "none" || RawBirths(n, gender) >= RawBirths(n, gender == "male" ? "female" : "male"));
            Assert.True(lead != null, $"{lastName}/{gender}/{birth}: 1위 자격(요청 성별 100명 이상·반대 성별이 더 많지 않음)을 갖춘 이름 없음");
            if (lead != over100[0]) leadMoved++;
            var top = over100.Where(n => n != lead).Take(2).Prepend(lead!).ToList();
            var expected = top.Concat(noteOrder.Where(n => !top.Contains(n))).ToList();

            var standard = r.Categories.Single(c => c.Type == "standard");
            var actual = standard.Names.Select(n => n.Name).ToList();
            calls++;
            if (!actual.SequenceEqual(noteOrder)) reordered++;
            var topByTotal = noteOrder.Where(n => NamingPrinciples.GenderLeanLabel(n, gender) == null && RawBirths(n, "none") >= 100).Take(3);
            if (!over100.Take(3).SequenceEqual(topByTotal)) genderSideMatters++;
            Assert.Equal(expected, actual);
            // 1~3위의 문턱 이름 수 = min(3, 목록의 노트 없는 문턱 이름 수)
            int qualifying = actual.Count(n => NamingPrinciples.GenderLeanLabel(n, gender) == null && RawBirths(n, gender) >= 100);
            Assert.Equal(Math.Min(3, qualifying), actual.Take(3).Count(n => RawBirths(n, gender) >= 100 && NamingPrinciples.GenderLeanLabel(n, gender) == null));
            // Top Pick = 탭 1위(문턱을 넘는 노트 없는 이름이 있을 때 — 이 격자에서는 늘 있다)
            Assert.True(qualifying > 0, $"{lastName}/{gender}/{birth}: 문턱 이름 없음");
            Assert.Equal("standard", r.TopPick!.CategoryType);
            Assert.Same(standard.Names[0], r.TopPick.Candidate);
        }
        _out.WriteLine($"호출 {calls} · 순서가 바뀐 호출 {reordered} · 남녀 합으로 세면 1~3위가 달라지는 호출 {genderSideMatters} · 반대 성별이 더 많아 1위에서 빠진 호출 {leadMoved}");
        Assert.True(reordered > 0 && genderSideMatters > 0 && leadMoved > 0, "격자가 규칙을 가르지 못함 — 입력을 다시 고를 것");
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

    // ═══════════════════════════════════════════════════════════════
    // 6-3 — 성별 무관 순우리말·3글자 순우리말 상위 3 남녀 섞기
    // ═══════════════════════════════════════════════════════════════

    private static string[] Mix(params string[] tagged)
        => NoneGenderTopMix.Arrange(tagged, s => s.Split(':')[1] switch { "F" => "female", "M" => "male", _ => "neutral" },
                new Func<string, string>[] { s => s[..1], s => s.Split(':')[0][^1..] }) // 첫·끝 음절(2026-12-11 — 고른 셋이 같은 음절 셋인지 본다)
            .Select(s => s.Split(':')[0]).ToArray();

    [Fact]
    public void NoneGenderTopMix_HandCases()
    {
        // 태그마다 첫 후보(여 0·중 2·남 4) → 원래 순서로 1~3위, 나머지 원래 순서
        Assert.Equal(new[] { "a", "c", "e", "b", "d", "f" }, Mix(new[] { "a:F", "b:F", "c:N", "d:F", "e:M", "f:N" }));
        // 남자 태그가 없으면 다음 후보로 채운다 — 순서 그대로
        Assert.Equal(new[] { "a", "b", "c", "d" }, Mix(new[] { "a:F", "b:F", "c:N", "d:F" }));
        // 1위는 늘 그대로(1위의 태그 첫 후보는 1위 자신)
        Assert.Equal(new[] { "a", "c", "d", "b" }, Mix(new[] { "a:M", "b:M", "c:F", "d:N" }));
        // 고른 셋이 서로 겹치지 않으면 그대로(2026-12-11) — 마루빛은 이슬빛까지 세면 '-빛' 셋째지만 1~3위의 '-빛'은 둘이다
        Assert.Equal(new[] { "아라별", "누리빛", "마루빛", "이슬빛", "솔바람" }, Mix("아라별:F", "누리빛:N", "이슬빛:F", "마루빛:M", "솔바람:M"));
        // 셋이 모두 '-빛'이면 2개에 들지 못하는 이름을 앞에서부터 같은 태그의 2개 안 첫 이름으로 — 하늘빛 → 나래솔 로 풀리므로 마루빛은 둔다
        Assert.Equal(new[] { "노을빛", "마루빛", "나래솔", "이슬빛", "하늘빛", "솔바람" }, Mix("노을빛:F", "이슬빛:F", "하늘빛:N", "마루빛:M", "나래솔:N", "솔바람:M"));
        // 2개에 드는 이슬빛은 두고 셋째인 마루빛을 바꾼다
        Assert.Equal(new[] { "누리빛", "이슬빛", "솔바람", "마루빛", "이슬별" }, Mix("누리빛:N", "이슬빛:F", "마루빛:M", "이슬별:F", "솔바람:M"));
        // 2개 안에 바꿀 이름이 없으면 그대로 — 태그를 잃지 않는다
        Assert.Equal(new[] { "노을빛", "하늘빛", "마루빛", "아라별" }, Mix("노을빛:F", "하늘빛:N", "마루빛:M", "아라별:F"));
        // 채운 자리도 같다 — 중성이 없어 채운 '-빛' 셋째 하늘빛 대신 아라별
        Assert.Equal(new[] { "노을빛", "마루빛", "아라별", "하늘빛" }, Mix("노을빛:F", "마루빛:M", "하늘빛:F", "아라별:F"));
        // 셋보다 짧은 목록·빈 목록
        Assert.Equal(new[] { "a", "b" }, Mix(new[] { "a:F", "b:M" }));
        Assert.Equal(new[] { "a" }, Mix(new[] { "a:M" }));
        Assert.Empty(Mix(Array.Empty<string>()));
    }

    /// <summary>
    /// <paramref name="group"/>(목록 순서)의 첫 이름보다 점수가 높은데 뒤에 선 이름 가운데 '셋째'가 아닌 것 — 같은 첫 음절이나 같은 끝 음절로
    /// 점수가 같거나 높은 다른 이름이 둘 이상이면 셋째라 뒤로 간 것이다(2026-12-11 순서 규칙 2).
    /// </summary>
    private static List<string> HigherButNotThird(List<(string Name, double Score)> list, List<string> group)
    {
        double first = list.Single(c => c.Name == group[0]).Score;
        return group.Skip(1).Select(n => list.Single(c => c.Name == n)).Where(c => c.Score > first)
            .Where(c => list.Count(o => o.Name != c.Name && o.Score >= c.Score && o.Name[0] == c.Name[0]) < 2
                     && list.Count(o => o.Name != c.Name && o.Score >= c.Score && o.Name[^1] == c.Name[^1]) < 2)
            .Select(c => c.Name).ToList();
    }

    [Fact]
    public async Task PureKorean_None_Top3HasEachPresentTag_Grid()
    {
        // dump-gen 순우리말 격자(성 89 × 무관 × 톤 neutral·30개) + 흔한 성 10 × 톤 soft·strong.
        // 결과에 보이는 태그는 모두 1~3위에 있다(태그 첫 후보가 1~3위로 오므로), 1위는 발음 점수 최고점, 4위부터는 열 칸마다 점수 내림차순(앞 칸에서 미룬 이름이 다음 칸 앞에 오므로 11·21위는 앞 자리보다 높을 수 있다), 개수 30.
        // 2026-12-11 같은 첫·끝 음절 2개까지(SyllableSpread)와 함께 — 태그 첫 후보는 그 태그의 최고점이되, 태그 첫 후보 셋이 모두 같은 첫(끝) 음절일 때만 셋째로 뒤로 간 이름의 다음 이름이다(OrderRules1211SpecTests)
        var engine = new PureKoreanNameEngine();
        int calls = 0, maleTop3 = 0;
        var firsts = new Dictionary<string, int>(StringComparer.Ordinal);
        var cases = NameForm.Api.Tools.GenerationDump.AllSurnames.Select(s => (s, "neutral"))
            .Concat(NameForm.Api.Tools.GenerationDump.CommonSurnames.Take(10).SelectMany(s => new[] { (s, "soft"), (s, "strong") }));
        foreach (var (lastName, tone) in cases)
        {
            var list = await engine.GenerateCandidatesAsync(lastName, "none", tone, 30);
            calls++;
            Assert.Equal(30, list.Count);
            var top3Tags = list.Take(3).Select(c => c.GenderFit).ToHashSet();
            foreach (var tag in list.GroupBy(c => c.GenderFit))
            {
                Assert.True(top3Tags.Contains(tag.Key), $"{lastName}/{tone}: 태그 {tag.Key} 가 결과에 있는데 1~3위에 없음");
                Assert.Empty(HigherButNotThird(list.Select(c => (c.Name, (double)c.PronunciationScore)).ToList(), tag.Select(c => c.Name).ToList())); // 그 태그의 최고점(2개 안에서)
            }
            Assert.Equal(list.Max(c => c.PronunciationScore), list[0].PronunciationScore);
            for (int i = 4; i < list.Count; i++) Assert.True(i % 10 == 0 || list[i - 1].PronunciationScore >= list[i].PronunciationScore, $"{lastName}: {i}위 뒤 점수 순서");
            for (int i = 1; i < 3; i++) Assert.True(list[i - 1].PronunciationScore >= list[i].PronunciationScore, $"{lastName}: 1~3위 안 순서");
            if (top3Tags.Contains("male")) maleTop3++;
            firsts[list[0].Name] = firsts.GetValueOrDefault(list[0].Name) + 1;
        }
        _out.WriteLine($"호출 {calls} · 1~3위에 남자 태그 {maleTop3} · 1위 " + string.Join(" ", firsts.OrderByDescending(x => x.Value).Select(x => $"{x.Key}{x.Value}")));
        Assert.Equal(calls, maleTop3); // 사전에 male genderFit 이름이 있어 무관 결과마다 든다
    }

    [Fact]
    public async Task PureKorean_GenderRequests_ScoreOrderOnly()
    {
        // male·female 요청은 섞지 않는다 — 결과가 열 칸마다 발음 점수 내림차순(2026-12-11 같은 글자 미루기가 열 칸 단위 — 11·21위만 앞 자리보다 높을 수 있다). 섞으면 이 순서가 깨지는 호출이 격자에 있다(문·남아, 국·여아, 김·남아·강함 …)
        var engine = new PureKoreanNameEngine();
        int mixWouldBreak = 0;
        foreach (var lastName in NameForm.Api.Tools.GenerationDump.AllSurnames)
        foreach (var g in new[] { "male", "female" })
        foreach (var tone in new[] { "neutral", "soft", "strong" })
        {
            var list = await engine.GenerateCandidatesAsync(lastName, g, tone, 30);
            for (int i = 1; i < list.Count; i++) Assert.True(i % 10 == 0 || list[i - 1].PronunciationScore >= list[i].PronunciationScore, $"{lastName}/{g}/{tone} {i}위");
            // 섞었다면 1~3위에 올 '태그마다 첫 후보'의 점수가 4위 자리 점수보다 낮은 호출
            var firstOfTag = list.GroupBy(c => c.GenderFit).Select(t => list.IndexOf(t.First())).Max();
            if (firstOfTag >= 3 && list[firstOfTag].PronunciationScore < list[2].PronunciationScore) mixWouldBreak++;
        }
        Assert.True(mixWouldBreak > 0, "격자가 규칙을 가르지 못함 — 입력을 다시 고를 것");
    }

    /// <summary>같은 첫 음절이나 같은 끝 음절이 셋째가 되는 첫 자리 — 순서 규칙 2(2026-12-11)로 미룬 묶음이 시작되는 곳. 없으면 목록 길이.</summary>
    private static int DeferredFrom(List<string> names)
    {
        for (int i = 2; i < names.Count; i++)
            if (names.Take(i).Count(n => n[0] == names[i][0]) >= 2 || names.Take(i).Count(n => n[^1] == names[i][^1]) >= 2) return i;
        return names.Count;
    }

    [Fact]
    public async Task ThreeSyllable_PureKoreanNone_Top3Mixed_CuratedFirstKept()
    {
        // 3글자 순우리말 무관(성 89 × 톤 3 × 30개 — neutral 이 dump-gen 격자): 큐레이션 이름이 조합 폴백보다 늘 앞(계약), 결과의 큐레이션 안에 보이는 태그는
        // 1~3위에 있다, 1위는 큐레이션 최고점. 부드러움 톤은 큐레이션 순우리말에 남자 태그가 없어 1~3위에 남자 태그가 없다.
        // 2026-12-11 같은 첫·끝 음절 2개까지 — 태그 첫 후보는 셋이 모두 겹쳐 바꾼 곳 말고는 그 태그의 최고점이고, 큐레이션 안은 먼저 실은 묶음·미룬 묶음이 각각 점수순이다.
        // 큐레이션 여부는 데이터 파일(three-syllable-curated.json)에서 따로 읽는다 — 반대 톤 항목은 그 요청의 큐레이션이 아니다(같은 이름이 조합 폴백으로 나올 수는 있다)
        var engine = new ThreeSyllableEngine();
        int calls = 0, maleTop3 = 0, curatedMaleCalls = 0;
        foreach (var lastName in NameForm.Api.Tools.GenerationDump.AllSurnames)
        foreach (var tone in new[] { "neutral", "soft", "strong" })
        {
            var curated = ThreeSyllableCuratedLoader.Entries
                .Where(e => e.NameType == "pure-korean" && (tone == "neutral" || e.Tone == "neutral" || e.Tone == tone))
                .Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
            var list = await engine.GenerateCandidatesAsync(lastName, "none", tone, "pure-korean", 30);
            calls++;
            Assert.Equal(30, list.Count);
            int firstFallback = list.FindIndex(c => !curated.Contains(c.Name));
            if (firstFallback >= 0)
                Assert.DoesNotContain(list.Skip(firstFallback), c => curated.Contains(c.Name)); // 큐레이션 먼저
            var cur = list.Where(c => curated.Contains(c.Name)).ToList();
            Assert.True(cur.Count >= 3, $"{lastName}/{tone}: 큐레이션 {cur.Count}개");
            var top3Tags = list.Take(3).Select(c => c.GenderTag).ToHashSet();
            foreach (var tag in cur.GroupBy(c => c.GenderTag))
            {
                Assert.True(top3Tags.Contains(tag.Key), $"{lastName}/{tone}: 큐레이션 태그 {tag.Key} 가 1~3위에 없음");
                Assert.Empty(HigherButNotThird(cur.Select(c => (c.Name, c.PronunciationScore)).ToList(), tag.Select(c => c.Name).ToList())); // 그 태그의 최고점(2개 안에서)
            }
            Assert.Equal(cur.Max(c => c.PronunciationScore), list[0].PronunciationScore);
            int back = DeferredFrom(cur.Select(c => c.Name).ToList());
            for (int i = 4; i < cur.Count; i++)
                if (i != back) Assert.True(cur[i - 1].PronunciationScore >= cur[i].PronunciationScore, $"{lastName}/{tone}: 큐레이션 {i}위 뒤 점수 순서");
            if (cur.Any(c => c.GenderTag == "male")) curatedMaleCalls++;
            if (list.Take(3).Any(c => c.GenderTag == "male")) maleTop3++;
        }
        _out.WriteLine($"호출 {calls} · 결과 큐레이션에 남자 태그 {curatedMaleCalls} · 1~3위에 남자 태그 {maleTop3}");
        Assert.Equal(curatedMaleCalls, maleTop3);
        Assert.Equal(NameForm.Api.Tools.GenerationDump.AllSurnames.Count() * 2, maleTop3); // neutral·strong 은 모두, soft 는 0
    }

    [Fact]
    public async Task ThreeSyllable_HanjaMixedAndGenderRequests_NotMixed()
    {
        // 한자·혼합 유형의 무관 요청, 순우리말 유형의 male·female 요청은 섞지 않는다 — 큐레이션 묶음 안이 점수 내림차순 그대로
        // (2026-12-11 부터 같은 첫·끝 음절 2개까지 먼저라 먼저 실은 묶음·미룬 묶음이 각각 점수순)
        var curated = ThreeSyllableCuratedLoader.Entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var engine = new ThreeSyllableEngine();
        foreach (var lastName in new[] { "김", "이", "박", "남궁" })
        foreach (var (type, g) in new[] { ("hanja", "none"), ("mixed", "none"), ("pure-korean", "male"), ("pure-korean", "female") })
        {
            var list = await engine.GenerateCandidatesAsync(lastName, g, "neutral", type, 30);
            var cur = list.TakeWhile(c => curated.Contains(c.Name)).ToList();
            int back = DeferredFrom(cur.Select(c => c.Name).ToList());
            for (int i = 1; i < cur.Count; i++)
                if (i != back) Assert.True(cur[i - 1].PronunciationScore >= cur[i].PronunciationScore, $"{lastName}/{type}/{g} {i}위");
        }
    }

    [Fact]
    public async Task Smart_NoneTabs_FollowEngines()
    {
        // /smart 무관 — 순우리말 탭(10개)은 엔진 순서 그대로, 3글자 탭은 유형마다 7개(2026-12-11 — 옛 5개)를 받아 15장을 고르고 점수순으로 다시 세운다(MergeThreeSyllable).
        // 유형마다 엔진 1~3위를 먼저 실으므로 3글자 탭에는 남자 태그 순우리말이 들어오지만 자리는 점수대로다
        var (_, smart) = Services();
        foreach (var lastName in new[] { "김", "이", "박" })
        {
            var r = await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
            {
                LastName = lastName, BirthDate = "2025-03-02", Gender = "none", Tone = "neutral",
            });
            var pkTab = r.Categories.Single(c => c.Type == "pure-korean").Names;
            Assert.Equal(new[] { "female", "male", "neutral" }, pkTab.Take(3).Select(n => n.Tags[0]).OrderBy(t => t, StringComparer.Ordinal)); // 첫 칩 = genderFit
            var pk3 = await new ThreeSyllableEngine().GenerateCandidatesAsync(lastName, "none", "neutral", "pure-korean", 7);
            Assert.Contains(pk3.Take(3), c => c.GenderTag == "male");
            var tab3 = r.Categories.Single(c => c.Type == "three-syllable").Names;
            var shown = tab3.Where(n => n.Tags[0] == "pure-korean").Select(n => n.Name).ToList();
            Assert.Subset(pk3.Select(c => c.Name).ToHashSet(), shown.ToHashSet());
            Assert.Subset(shown.ToHashSet(), pk3.Take(3).Select(c => c.Name).ToHashSet()); // 엔진 1~3위는 모두 든다
            for (int i = 1; i < tab3.Count; i++) Assert.True(tab3[i - 1].Score >= tab3[i].Score, $"{lastName} 3글자 탭 {i}위 뒤 점수 순서");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 11-1 — 이중 이름 기본 목록은 출생 수 내림차순 → 지도 순서
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("김")]
    [InlineData("이")]
    [InlineData("남궁")]
    [InlineData("피")]
    public async Task DualDefaultList_BirthsDesc_ThenMapOrder(string lastName)
    {
        var engine = new DualNameEngine(_saju, _yongshin);
        var birth = new DateTime(2025, 3, 2);
        // 지도 순서 = data/english_korean_names.json 의 (항목, 한글 표기) 순서
        var mapOrder = new Dictionary<(string, string), int>();
        foreach (var m in EnglishKoreanNameMap.GetMappings())
            foreach (var ko in m.Korean) mapOrder.TryAdd((m.English, ko), mapOrder.Count);
        static long Births(string ko) => NameGenderData.NameCounts(ko, 20) is { } c ? c.m + c.f : 0;

        foreach (var gender in Genders)
        {
            // 관문을 지나는 후보 전부(기대 집합): 그 성별의 지도 항목 × 한글 표기, 성 + 이름 3~5음절, 기본 목록 관문 통과, 영어 이름을 넣으면 그 표기의 후보가 나옴
            var passing = new List<(string English, string Korean)>();
            foreach (var m in EnglishKoreanNameMap.GetByGender(gender))
            {
                var made = (await engine.GenerateDualNamesAsync(lastName, m.English, birth, gender, "neutral")).Select(c => c.KoreanName).ToHashSet(StringComparer.Ordinal);
                foreach (var ko in m.Korean)
                {
                    int len = lastName.Length + ko.Length;
                    if (len < 3 || len > 5) continue;
                    if (DualNameEngine.DefaultListRejectReason(lastName, ko, gender) != null) continue;
                    if (made.Contains(ko)) passing.Add((m.English, ko));
                }
            }
            var expected = passing
                .OrderByDescending(p => Births(p.Korean))
                .ThenBy(p => mapOrder[(p.English, p.Korean)])
                .Take(20)
                .Select(p => $"{p.English} {p.Korean}")
                .ToList();
            var actual = (await engine.GenerateDualNamesAsync(lastName, null, birth, gender, "neutral"))
                .Select(c => $"{c.EnglishEquivalent} {c.KoreanName}").ToList();
            _out.WriteLine($"{lastName}/{gender} 통과 {passing.Count}: {string.Join(" · ", actual)}");
            Assert.Equal(expected, actual);
            // 통계 없는 음역은 통계 있는 이름 뒤(20명 미만 0)
            var births = actual.Select(a => Births(a.Split(' ')[1])).ToList();
            for (int i = 1; i < births.Count; i++) Assert.True(births[i - 1] >= births[i]);
        }
    }

    [Fact]
    public async Task DualDefaultList_DecisionHandCases()
    {
        // 결정 문서 11-1: 남아 1~3위 이안·시안·리안, 여아 유나·하나·한나, 무관은 남녀가 섞인다(유진·유나·이안·하나 …)
        // 원자료: 이안 8,720 · 시안 3,825 · 리안 3,345 / 유나 13,189 · 하나 4,126 · 한나 3,215 / 필립 571 · 피터 14(20명 미만 → 0)
        Assert.True(NameGenderData.NameCounts("이안", 20) is { } ian && ian.m + ian.f == 8720);
        Assert.True(NameGenderData.NameCounts("유나", 20) is { } yuna && yuna.m + yuna.f == 13189);
        Assert.Null(NameGenderData.NameCounts("피터", 20));
        var engine = new DualNameEngine(_saju, _yongshin);
        var birth = new DateTime(2025, 3, 2);
        async Task<string[]> Top3(string g) => (await engine.GenerateDualNamesAsync("김", null, birth, g, "neutral")).Take(3).Select(c => c.KoreanName).ToArray();
        Assert.Equal(new[] { "이안", "시안", "리안" }, await Top3("male"));
        Assert.Equal(new[] { "유나", "하나", "한나" }, await Top3("female"));
        Assert.Equal(new[] { "유진", "유나", "이안" }, await Top3("none"));
        var male = (await engine.GenerateDualNamesAsync("김", null, birth, "male", "neutral")).Select(c => c.KoreanName).ToList();
        Assert.True(male.IndexOf("피터") > male.IndexOf("필립"), "통계 없는 피터는 필립 뒤");
    }
}
