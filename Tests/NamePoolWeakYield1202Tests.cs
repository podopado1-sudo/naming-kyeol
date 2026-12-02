using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 기본 추천 풀(NamePoolEngine)의 약자 양보 — 2026-12-02 사용자 결정 2('추천대로'). 음절은 약자 양보로 잃은 글자 품질을 돌려받고,
/// 음절 점수에 들어가는 오행·성별·톤·키워드 가산과 값 보유 가점은 대표(보이는 글자) 것만이다(革/爀 결정 — 2026-07-15).
/// 옛 규칙은 硏 weak(2026-12-01) 뒤 부족 오행 金·水 날(2026-01-20)에 '연'을 풀 상위 45 밖으로 밀어 standard 탭 태연(출생 5,702명)이 0줄이었다.
/// 기대값은 사전 원자료(관련도·약자 판정·오행 값)로 테스트 안에서 따로 센다. 입력은 지어낸 값.
/// </summary>
public class NamePoolWeakYield1202Tests
{
    private const int PoolSize = 45; // NamePoolEngine 첫·둘째 음절 풀 크기

    public NamePoolWeakYield1202Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    /// <summary>엔진의 후보 글자(독음 한 글자·불용 아님)에 성별·톤 거르기 — NamePoolEngine.GenerateCandidatesAsync 의 2단계와 같은 조건</summary>
    private static List<HanjaData.HanjaInfo> Usable(string gender = "none", string tone = "neutral")
    {
        var all = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1 && !HanjaData.IsForbiddenNameHanja(h.Character));
        if (gender == "male") all = all.Where(h => h.GenderPref != HanjaData.GenderPreference.Female);
        if (gender == "female") all = all.Where(h => h.GenderPref != HanjaData.GenderPreference.Male);
        if (tone == "soft") all = all.Where(h => h.TonePref != HanjaData.TonePreference.Strong);
        if (tone == "strong") all = all.Where(h => h.TonePref != HanjaData.TonePreference.Soft);
        return all.ToList();
    }

    /// <summary>요청 가산 — 부족 오행 +350·과다 −120, 성별 +160, 톤 +110/−80(엔진 산식, 키워드 없음)</summary>
    private static Func<HanjaData.HanjaInfo, double> Bonus(string[] lacking, string[] strong, string gender = "none", string tone = "neutral")
        => h =>
        {
            double s = 0;
            if (!string.IsNullOrEmpty(h.FiveElement))
            {
                if (lacking.Contains(h.FiveElement)) s += 350;
                else if (strong.Contains(h.FiveElement)) s -= 120;
            }
            if (gender == "male" && h.GenderPref == HanjaData.GenderPreference.Male) s += 160;
            if (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Female) s += 160;
            if (tone == "soft" && h.TonePref == HanjaData.TonePreference.Soft) s += 110;
            if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Strong) s += 110;
            if (tone == "soft" && h.TonePref == HanjaData.TonePreference.Strong) s -= 80;
            if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft) s -= 80;
            return s;
        };

    private static bool Weak(HanjaData.HanjaInfo h) => HanjaData.IsWeakGivenNameHanja(h.Character);
    private static int R(HanjaData.HanjaInfo h) => HanjaData.CalculateRelevanceScore(h);

    /// <summary>값 보유 가점을 테스트 안에서 따로 — 오행 값 +20·성별 값 +5·톤 값 +5(HanjaData.CalculateRelevanceScore 의 끝 세 줄)</summary>
    private static int ValuePoints(HanjaData.HanjaInfo h)
        => (string.IsNullOrEmpty(h.FiveElement) ? 0 : 20)
           + (h.GenderPref != HanjaData.GenderPreference.Neutral ? 5 : 0)
           + (h.TonePref != HanjaData.TonePreference.Neutral ? 5 : 0);

    private static HanjaData.HanjaInfo Glyph(string ch)
        => HanjaData.HanjaDictionary.TryGetValue(ch, out var h) ? h : throw new InvalidOperationException($"사전에 없는 글자 {ch}");

    // ═══════════════════════════════════════════════════════════════
    // 태연 — 옛 규칙이 '연'을 풀 밖으로 밀던 날
    // ═══════════════════════════════════════════════════════════════

    private static readonly string[] Lacking0120 = { "金", "水" };      // 2026-01-20 원국(시각 없음) — 아래 단언으로 확인
    private static readonly string[] Strong0120 = { "木", "火", "土" };

    [Fact]
    public void Saju_20260120_LacksMetalWater()
    {
        var chart = new SajuCalculationService().CalculateChart(new DateTime(2026, 1, 20));
        Assert.Equal(Lacking0120.OrderBy(x => x), chart.MissingElements.OrderBy(x => x));
        Assert.Equal(Strong0120.OrderBy(x => x), chart.FiveElementCount.Where(kv => kv.Value >= 2).Select(kv => kv.Key).OrderBy(x => x));
    }

    [Fact]
    public void Yeon_LackingMetalWater_StaysInPool_ShownGlyphNotWeak()
    {
        // 硏(갈 연 — 2026-12-01 weak, 빈출·金)이 이날 '연'의 최고점 글자다. 비약자 대표는 水 글자(+350)지만 빈출이 아니라 관련도가 낮다.
        var yeon = Glyph("硏");
        Assert.True(Weak(yeon));
        Assert.Equal("金", yeon.FiveElement);
        Assert.True(HanjaData.IsCommonNameHanja("硏"));

        var bonus = Bonus(Lacking0120, Strong0120);
        var usable = Usable();
        var ranked = NamePoolEngine.RankByReading(usable, bonus);
        int idx = ranked.FindIndex(x => x.hanja.Reading == "연");
        var (shown, score) = ranked[idx];
        Assert.False(Weak(shown), $"보이는 글자 {shown.Character} 가 약자");
        Assert.Equal(350, bonus(shown));

        // 음절 점수 = 硏 의 글자 품질 + 대표의 값 보유 가점 + 대표의 가산(350 — 硏 의 350 이 아니라 대표 것. 둘 다 350 이라 문턱을 넘는다)
        double expected = R(yeon) - ValuePoints(yeon) + ValuePoints(shown) + bonus(shown);
        Assert.Equal(expected, score);

        // 옛 규칙(대표 점수 그대로)이면 풀 밖이었다 — 옛 순위를 테스트 안에서 다시 세어 둘 다 확인
        double OldScore(HanjaData.HanjaInfo h) => R(h) - (Weak(h) ? 3000 : 0) + bonus(h);
        var oldOrder = ranked.Select(x => (x.hanja.Reading, s: OldScore(x.hanja))).OrderByDescending(x => x.s).ToList();
        int oldIdx = oldOrder.FindIndex(x => x.Reading == "연");
        Assert.True(oldIdx >= PoolSize, $"옛 규칙 '연' {oldIdx + 1}위");
        Assert.True(idx < PoolSize, $"'연' {idx + 1}위 — 풀 {PoolSize}칸 밖");
    }

    [Fact]
    public async Task Pool_Kim_20260120_Female_ContainsTaeyeon()
    {
        var pool = new NamePoolEngine(new SajuCalculationService());
        var names = await pool.GenerateCandidatesAsync("김", new DateTime(2026, 1, 20), "female", "neutral");
        Assert.Contains("태연", names);
    }

    [Fact]
    public async Task Standard_Kim_20260120_Female_Taeyeon_InTop10_WithNonWeakHanja()
    {
        Assert.True(NameGenderData.NameCounts("태연", 10) is { } c && c.m + c.f >= 1000, "태연 실명 통계");
        var saju = new SajuCalculationService();
        var yongshin = new YongshinCalculationService();
        var pool = new NamePoolEngine(saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(saju, yongshin), new RarityScoringEngine());
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(),
            new ParentBasedNamingEngine(pool, new NameReversalEngine()), new DualNameEngine(saju, yongshin), NullLogger<RecommendationService>.Instance);
        var r = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto
        {
            LastName = "김", BirthDate = "2026-01-20", Gender = "female", Tone = "neutral",
        });
        var taeyeon = Assert.Single(r.TopCandidates, x => x.Name == "태연");
        Assert.False(string.IsNullOrEmpty(taeyeon.Hanja));
        Assert.All(taeyeon.Hanja!.EnumerateRunes().Select(x => x.ToString()), ch => Assert.False(HanjaData.IsWeakGivenNameHanja(ch), $"카드 한자 {ch} 가 약자"));
    }

    // ═══════════════════════════════════════════════════════════════
    // 革/爀 — 음절 점수의 가산은 대표 글자 것만
    // ═══════════════════════════════════════════════════════════════

    private static List<HanjaData.HanjaInfo> SyllableGroup(string reading) => Usable().Where(h => h.Reading == reading).ToList();

    [Fact]
    public void Hyeok_WeakGlyphBonusValue_NeverEntersScore()
    {
        var group = SyllableGroup("혁");
        var ge = Glyph("革");
        Assert.Contains(ge, group);
        Assert.True(Weak(ge));
        Assert.Contains(group, h => !Weak(h));

        // 革 만 요청에 맞는 경우(부족 오행 +350 이든 성별 +160 이든) — 음절 점수는 같고, 그 값은 대표의 가산(0)으로 센다
        Func<HanjaData.HanjaInfo, double> geFits350 = h => h.Character == "革" ? 350 : 0;
        Func<HanjaData.HanjaInfo, double> geFits160 = h => h.Character == "革" ? 160 : 0;
        var (shown1, s1) = Assert.Single(NamePoolEngine.RankByReading(group, geFits350));
        var (shown2, s2) = Assert.Single(NamePoolEngine.RankByReading(group, geFits160));
        Assert.Equal(shown1, shown2);
        Assert.False(Weak(shown1));
        Assert.Equal(s1, s2);
        Assert.Equal(R(ge) - ValuePoints(ge) + ValuePoints(shown1) + 0, s1);

        // 革 이 대표보다 덜 맞으면(과다 오행 −120 · 대표 쪽 부족 오행 +350) 빌려 오지 않는다 — 옛 점수(대표 관련도 + 350) 그대로
        Func<HanjaData.HanjaInfo, double> shownFits = h => Weak(h) ? -120 : 350;
        var (shown3, s3) = Assert.Single(NamePoolEngine.RankByReading(group, shownFits));
        Assert.Equal(R(shown3) + 350, s3);
    }

    [Fact]
    public void Ju_WeakGlyphValuePoints_NotLent()
    {
        // 主(임금 주 — weak, 남·강함 값)와 周(두루 주 — 값 없음)는 글자 품질이 같고 관련도만 값 보유 가점 10 차이다.
        // 이 10 을 빌려 오면 동점대(4010~4015)에서 '주'가 풀 59위 → 9위로 뛰었다(같은 안의 다른 음절 재·우·서도) — 빌려 오지 않는다
        var zhu = Glyph("主");
        var zhou = Glyph("周");
        Assert.True(Weak(zhu));
        Assert.False(Weak(zhou));
        Assert.True(R(zhu) > R(zhou));
        Assert.Equal(R(zhu) - ValuePoints(zhu), R(zhou) - ValuePoints(zhou));

        var (shown, score) = Assert.Single(NamePoolEngine.RankByReading(SyllableGroup("주"), _ => 0));
        Assert.Equal("周", shown.Character);
        Assert.Equal(R(zhou), score);
    }

    [Fact]
    public void AllWeakSyllable_KeepsWeakPenalty()
    {
        // 토는 土·兎·兔 모두 약자 — 양보할 곳이 없어 약자를 보이고, 음절은 옛 점수(약자 감점 포함)로 풀 뒤쪽에 남는다
        var group = SyllableGroup("토");
        Assert.NotEmpty(group);
        Assert.All(group, h => Assert.True(Weak(h), $"{h.Character} 약자 아님"));
        var (shown, score) = Assert.Single(NamePoolEngine.RankByReading(group, _ => 0));
        Assert.True(Weak(shown));
        Assert.Equal(R(shown) - 3000, score);
    }

    [Fact]
    public void GlyphQuality_IgnoresElementGenderToneValues()
    {
        // 값만 바꾼 복제 글자 — 관련도는 값 보유 가점만큼 움직이고 글자 품질은 그대로
        foreach (var ch in new[] { "主", "硏", "周", "赫", "革" })
        {
            var h = Glyph(ch);
            var bare = Clone(h, five: "", gender: HanjaData.GenderPreference.Neutral, tone: HanjaData.TonePreference.Neutral);
            var full = Clone(h, five: "木", gender: HanjaData.GenderPreference.Male, tone: HanjaData.TonePreference.Strong);
            Assert.Equal(30, R(full) - R(bare));
            Assert.Equal(NamePoolEngine.GlyphQuality(bare), NamePoolEngine.GlyphQuality(full));
            Assert.Equal(NamePoolEngine.GlyphQuality(h), NamePoolEngine.GlyphQuality(full));
            Assert.Equal(R(h) - ValuePoints(h), NamePoolEngine.GlyphQuality(h));
        }
    }

    private static HanjaData.HanjaInfo Clone(HanjaData.HanjaInfo h, string five, HanjaData.GenderPreference gender, HanjaData.TonePreference tone) => new()
    {
        Character = h.Character, Reading = h.Reading, Meaning = h.Meaning, Category = h.Category, StrokeCount = h.StrokeCount,
        IsGovernmentListed = h.IsGovernmentListed, Source = h.Source, FiveElement = five, GenderPref = gender, TonePref = tone,
    };

    // ═══════════════════════════════════════════════════════════════
    // 사전 전체 — 요청 27가지(부족 오행 3 × 성별 3 × 톤 3)
    // ═══════════════════════════════════════════════════════════════

    public static IEnumerable<object[]> Profiles()
    {
        var elements = new (string[] Lacking, string[] Strong)[]
        {
            (Lacking0120, Strong0120),                   // 2026-01-20
            (new[] { "水" }, new[] { "木", "火" }),         // 2025-03-02
            (Array.Empty<string>(), Array.Empty<string>()),
        };
        foreach (var (lacking, strong) in elements)
        foreach (var gender in new[] { "none", "male", "female" })
        foreach (var tone in new[] { "neutral", "soft", "strong" })
            yield return new object[] { string.Join("", lacking), string.Join("", strong), gender, tone };
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void AllSyllables_ShownUnchanged_ScoreOnlyRegainsWhatWeakYieldCost(string lacking, string strong, string gender, string tone)
    {
        var bonus = Bonus(lacking.Select(c => c.ToString()).ToArray(), strong.Select(c => c.ToString()).ToArray(), gender, tone);
        var usable = Usable(gender, tone);
        var groups = usable.GroupBy(h => h.Reading).ToDictionary(g => g.Key, g => g.ToList());
        var ranked = NamePoolEngine.RankByReading(usable, bonus);
        Assert.Equal(groups.Count, ranked.Count);
        int lentCount = 0;
        foreach (var (shown, score) in ranked)
        {
            var group = groups[shown.Reading];
            double Rep(HanjaData.HanjaInfo h) => R(h) - (Weak(h) ? 3000 : 0) + bonus(h);
            // ① 보이는 글자는 옛 대표 그대로(약자는 대안이 있으면 양보)
            var oldShown = group.OrderByDescending(Rep).ThenBy(h => h.Character, StringComparer.Ordinal).First();
            Assert.Same(oldShown, shown);
            double old = Rep(shown);
            // ② 옛 점수보다 낮아지지 않는다
            Assert.True(score >= old, $"{shown.Reading}: {score} < 옛 {old}");
            var lenders = Weak(shown) ? new List<HanjaData.HanjaInfo>() : group.Where(h => Weak(h) && bonus(h) >= bonus(shown)).ToList();
            if (lenders.Count == 0 || lenders.Max(h => R(h) - ValuePoints(h)) <= R(shown) - ValuePoints(shown))
            {
                // ③ 돌려줄 약자가 없으면 옛 점수와 같은 값
                Assert.Equal(old, score);
                continue;
            }
            lentCount++;
            // ④ 값 = (빌려 준 약자의 글자 품질) + 대표의 값 보유 가점 + 대표의 가산 — 약자의 가산·값은 들어가지 않는다
            var lender = lenders.OrderByDescending(h => R(h) - ValuePoints(h)).First();
            Assert.Equal(R(lender) - ValuePoints(lender) + ValuePoints(shown) + bonus(shown), score);
            // ⑤ 그 약자가 약자가 아니었다면 받았을 제 점수(품질 + 제 가산)에 대표의 값 보유 가점 차이를 더한 것을 넘지 않는다
            Assert.True(score <= R(lender) + bonus(lender) + ValuePoints(shown) - ValuePoints(lender));
        }
        Assert.True(lentCount > 0, "빌려 준 음절이 하나도 없다 — 시험이 무의미");
    }

    [Fact]
    public async Task Pool_StaysDeterministic()
    {
        var pool = new NamePoolEngine(new SajuCalculationService());
        var a = await pool.GenerateCandidatesAsync("이", new DateTime(2026, 1, 20), "none", "soft");
        var b = await pool.GenerateCandidatesAsync("이", new DateTime(2026, 1, 20), "none", "soft");
        Assert.Equal(a, b);
    }
}
