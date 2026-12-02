using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 기본 추천 풀(NamePoolEngine)의 음절 점수 — 2026-12-02 사용자 결정 2('추천대로' — 필수 글자처럼 음절을 약자 포함 최고점으로).
/// 대표(보이는 글자)는 그대로 약자를 양보하고, 음절 점수는 그 독음 후보 글자 전체(약자 포함)의 관련도 + 제 가산 최고점이다(RequiredCharEngine.RankByReading 과 같은 값).
/// 대표가 약자로 남는 음절(토·녀·북)만 약자 감점을 진 옛 점수. 약자의 오행·성별 가산이 음절 점수에 드는 것(革/爀 결정과 부딪힘)은 결정 2 가 받아들인 대가다.
/// 옛 규칙은 硏 weak(2026-12-01) 뒤 부족 오행 金·水 날(2026-01-20)에 '연'을 풀 상위 45 밖으로 밀어 standard 탭 태연(출생 5,702명)이 0줄이었다.
/// 기대값은 사전 원자료(관련도·약자 판정·오행·성별·톤 값·뜻)로 테스트 안에서 따로 센다. 입력은 지어낸 값.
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

    /// <summary>요청 가산 — 부족 오행 +350·과다 −120, 성별 +160, 톤 +110/−80, 키워드(뜻·갈래·태그에 든 키워드마다 +220, 최대 500) — 엔진 산식을 따로 적음</summary>
    private static Func<HanjaData.HanjaInfo, double> Bonus(
        string[] lacking, string[] strong, string gender = "none", string tone = "neutral", string[]? keywords = null)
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
            if (keywords is { Length: > 0 })
            {
                int n = keywords.Count(k => (h.Meaning ?? "").Contains(k) || (h.Category ?? "").Contains(k)
                                            || (h.CategoryTags?.Any(t => t.Contains(k)) ?? false));
                s += Math.Min(500, n * 220);
            }
            return s;
        };

    private static bool Weak(HanjaData.HanjaInfo h) => HanjaData.IsWeakGivenNameHanja(h.Character);
    private static int R(HanjaData.HanjaInfo h) => HanjaData.CalculateRelevanceScore(h);

    /// <summary>옛 대표 점수(약자 감점 포함) — 보이는 글자를 고르는 점수이자 옛 음절 점수</summary>
    private static Func<HanjaData.HanjaInfo, double> Old(Func<HanjaData.HanjaInfo, double> bonus) => h => R(h) - (Weak(h) ? 3000 : 0) + bonus(h);

    /// <summary>음절의 글자 전체(약자 포함) 관련도 + 제 가산 최고점 — 결정 2 의 음절 점수를 테스트 안에서 따로</summary>
    private static double SyllableBest(IEnumerable<HanjaData.HanjaInfo> group, Func<HanjaData.HanjaInfo, double> bonus) => group.Max(h => R(h) + bonus(h));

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

        // 음절 점수 = 硏 자신의 관련도 + 가산(350) — 그 음절 글자 전체의 최고점
        var group = usable.Where(h => h.Reading == "연").ToList();
        Assert.Equal(R(yeon) + bonus(yeon), SyllableBest(group, bonus));
        Assert.Equal(R(yeon) + bonus(yeon), score);

        // 옛 규칙(대표 점수 그대로)이면 풀 밖이었다 — 옛 순위를 테스트 안에서 다시 세어 둘 다 확인
        var oldOrder = ranked.Select(x => (x.hanja.Reading, s: Old(bonus)(x.hanja))).OrderByDescending(x => x.s).ToList();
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
        var rec = NewRecommendationService();
        var r = await rec.CreateRecommendationAsync(new CreateRecommendationRequestDto
        {
            LastName = "김", BirthDate = "2026-01-20", Gender = "female", Tone = "neutral",
        });
        var taeyeon = Assert.Single(r.TopCandidates.Take(10), x => x.Name == "태연");
        Assert.False(string.IsNullOrEmpty(taeyeon.Hanja));
        Assert.All(taeyeon.Hanja!.EnumerateRunes().Select(x => x.ToString()), ch => Assert.False(HanjaData.IsWeakGivenNameHanja(ch), $"카드 한자 {ch} 가 약자"));
    }

    private static RecommendationService NewRecommendationService()
    {
        var saju = new SajuCalculationService();
        var yongshin = new YongshinCalculationService();
        var pool = new NamePoolEngine(saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(saju, yongshin), new RarityScoringEngine());
        return new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(),
            new ParentBasedNamingEngine(pool, new NameReversalEngine()), new DualNameEngine(saju, yongshin), NullLogger<RecommendationService>.Instance);
    }

    // ═══════════════════════════════════════════════════════════════
    // 革/爀 — 보이는 글자는 비약자, 음절 점수는 약자 자신의 가산까지(결정 2 가 받아들인 대가)
    // ═══════════════════════════════════════════════════════════════

    private static List<HanjaData.HanjaInfo> SyllableGroup(string reading) => Usable().Where(h => h.Reading == reading).ToList();

    [Fact]
    public void Hyeok_ShownStaysNonWeak_ScoreTakesWeakGlyphOwnBonus()
    {
        var group = SyllableGroup("혁");
        var ge = Glyph("革");
        Assert.Contains(ge, group);
        Assert.True(Weak(ge));
        Assert.Contains(group, h => !Weak(h));

        // 革 만 요청에 맞는 경우(부족 오행 +350 · 성별 +160) — 보이는 글자는 같은 비약자이고, 음절 점수는 革 자신의 관련도 + 그 가산까지 센다
        Func<HanjaData.HanjaInfo, double> geFits350 = h => h.Character == "革" ? 350 : 0;
        Func<HanjaData.HanjaInfo, double> geFits160 = h => h.Character == "革" ? 160 : 0;
        var (shown1, s1) = Assert.Single(NamePoolEngine.RankByReading(group, geFits350));
        var (shown2, s2) = Assert.Single(NamePoolEngine.RankByReading(group, geFits160));
        Assert.Equal(shown1, shown2);
        Assert.False(Weak(shown1));
        Assert.True(R(ge) + 160 > R(shown1), "革 의 가산이 음절 최고점을 정하는 사례여야 한다");
        Assert.Equal(R(ge) + 350, s1);
        Assert.Equal(R(ge) + 160, s2);

        // 대표 쪽이 요청에 맞고 革 이 과다 오행(−120)이면 음절 점수는 대표 것 그대로
        Func<HanjaData.HanjaInfo, double> shownFits = h => Weak(h) ? -120 : 350;
        var (shown3, s3) = Assert.Single(NamePoolEngine.RankByReading(group, shownFits));
        Assert.False(Weak(shown3));
        Assert.Equal(Math.Max(R(shown3) + 350, R(ge) - 120), s3);
        Assert.Equal(SyllableBest(group, shownFits), s3);
    }

    [Fact]
    public void Ju_WeakGlyphRelevance_SetsSyllableScore()
    {
        // 主(임금 주 — weak, 남·강함 값)의 관련도는 周(두루 주)보다 값 보유 가점 10 만큼 높다. 보이는 글자는 周, 음절 점수는 主 의 관련도
        var zhu = Glyph("主");
        var zhou = Glyph("周");
        Assert.True(Weak(zhu));
        Assert.False(Weak(zhou));
        Assert.True(R(zhu) > R(zhou));

        var group = SyllableGroup("주");
        var (shown, score) = Assert.Single(NamePoolEngine.RankByReading(group, _ => 0));
        Assert.Equal("周", shown.Character);
        Assert.Equal(group.Max(R), score);
        Assert.Equal(R(zhu), score);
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
    public void AllSyllables_ShownUnchanged_ScoreIsSyllableBest_SameAsRequiredCharRule(string lacking, string strong, string gender, string tone)
    {
        var bonus = Bonus(lacking.Select(c => c.ToString()).ToArray(), strong.Select(c => c.ToString()).ToArray(), gender, tone);
        var usable = Usable(gender, tone);
        var groups = usable.GroupBy(h => h.Reading).ToDictionary(g => g.Key, g => g.ToList());
        var ranked = NamePoolEngine.RankByReading(usable, bonus);
        var requiredRule = RequiredCharEngine.RankByReading(usable, h => R(h) + bonus(h))
            .ToDictionary(x => x.hanja.Reading, x => x.score);
        Assert.Equal(groups.Count, ranked.Count);
        int weakSet = 0;
        foreach (var (shown, score) in ranked)
        {
            var group = groups[shown.Reading];
            // ① 보이는 글자는 옛 대표 그대로(약자는 대안이 있으면 양보)
            var oldShown = group.OrderByDescending(Old(bonus)).ThenBy(h => h.Character, StringComparer.Ordinal).First();
            Assert.Same(oldShown, shown);
            double old = Old(bonus)(shown);
            if (Weak(shown))
            {
                // ② 대표가 약자로 남는 음절(토·녀·북)은 옛 점수 그대로
                Assert.Equal(old, score);
                continue;
            }
            // ③ 그 밖에는 음절 글자 전체(약자 포함)의 관련도 + 제 가산 최고점 = 필수 글자 짝 음절 풀의 음절 점수
            double best = SyllableBest(group, bonus);
            Assert.Equal(best, score);
            Assert.Equal(requiredRule[shown.Reading], score);
            Assert.True(score >= old, $"{shown.Reading}: {score} < 옛 {old}");
            if (score > old)
            {
                // ④ 옛 점수보다 높아지는 것은 약자 글자가 최고점일 때뿐
                Assert.Contains(group, h => Weak(h) && R(h) + bonus(h) == score);
                weakSet++;
            }
        }
        Assert.True(weakSet > 0, "약자가 최고점인 음절이 하나도 없다 — 시험이 무의미");
    }

    // ═══════════════════════════════════════════════════════════════
    // '담고 싶은 의미' 키워드 음절 — 보이는 글자는 키워드 한자, 음절 점수는 같은 규칙
    // ═══════════════════════════════════════════════════════════════

    public static IEnumerable<object[]> KeywordCases()
    {
        foreach (var kw in new[] { "지혜", "용기", "맑음", "바다", "하늘", "빛", "밝음", "사랑", "희망", "꿈", "행복", "평화", "건강", "숲", "믿음", "정의", "슬기" })
        foreach (var gender in new[] { "none", "male", "female" })
            yield return new object[] { kw, gender };
    }

    [Theory]
    [MemberData(nameof(KeywordCases))]
    public void ApplyKeywordHanja_ShowsKeywordGlyph_ScoreIsSyllableBest(string keyword, string gender)
    {
        foreach (var (lacking, strong) in new[] { (Lacking0120, Strong0120), (new[] { "水" }, new[] { "木", "火" }) })
        {
            var keywords = new[] { keyword };
            var bonus = Bonus(lacking, strong, gender, "neutral", keywords);
            var usable = Usable(gender);
            var table = MeaningKeywordHanja.Match(keywords, gender, "neutral");
            var applied = NamePoolEngine.ApplyKeywordHanja(NamePoolEngine.RankByReading(usable, bonus), table, usable, bonus);
            Assert.Equal(applied.Select(x => x.score).OrderByDescending(x => x), applied.Select(x => x.score));
            foreach (var (syllable, m) in table)
            {
                if (m.Hanja.Reading != syllable) continue; // 두음 꼴 키(엔진은 대표 독음이 그 음절인 글자만 바꾼다)
                var (hanja, score) = Assert.Single(applied, x => x.hanja.Reading == syllable);
                Assert.Same(m.Hanja, hanja);
                Assert.False(Weak(m.Hanja));
                Assert.Equal(SyllableBest(usable.Where(h => h.Reading == syllable), bonus), score);
            }
        }
    }

    [Fact]
    public void ApplyKeywordHanja_SomeKeywordSyllables_RankAboveKeywordGlyphOwnScore()
    {
        // 옛 코드는 키워드 음절 점수를 키워드 한자 자신의 점수로 두어, 같은 음절에 점수가 더 높은 글자가 있으면 음절이 뒤로 밀렸다.
        // 위 Theory 가 그 값을 막으려면 그런 사례(약자가 최고점인 사례 포함)가 실제로 있어야 한다.
        int higher = 0, weakBest = 0;
        foreach (var row in KeywordCases())
        {
            var (keyword, gender) = ((string)row[0], (string)row[1]);
            foreach (var (lacking, strong) in new[] { (Lacking0120, Strong0120), (new[] { "水" }, new[] { "木", "火" }) })
            {
                var bonus = Bonus(lacking, strong, gender, "neutral", new[] { keyword });
                var usable = Usable(gender);
                foreach (var (syllable, m) in MeaningKeywordHanja.Match(new[] { keyword }, gender, "neutral"))
                {
                    if (m.Hanja.Reading != syllable) continue;
                    var group = usable.Where(h => h.Reading == syllable).ToList();
                    double best = SyllableBest(group, bonus);
                    if (best <= R(m.Hanja) + bonus(m.Hanja)) continue;
                    higher++;
                    if (group.Any(h => Weak(h) && R(h) + bonus(h) == best)) weakBest++;
                }
            }
        }
        Assert.True(higher > 0, "키워드 한자보다 높은 글자가 있는 키워드 음절이 없다");
        Assert.True(weakBest > 0, "약자가 최고점인 키워드 음절이 없다");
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
