using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit.Abstractions;

namespace NameForm.Tests;

/// <summary>
/// 이름 품질 묶음 ranking 갈래(2026-12-01 결정표 K1~K3) — 쌍둥이 세트는 실명(출생 20명 이상) 짝, 성씨마다 다른 순위(결정적), 사실대로의 테마 문장
/// (카드에 보이는 훈 기준 — 같은 날 반박 검토 뒤, 사전 갈래 칸이 아니라), 톤 요청은 이름을 빼지 않음.
/// 기대값은 엔진 점수를 다시 쓰지 않고 출생 통계 원자료(NameGenderData)·평가 경로(ScoringService.AssignedHanja)·사전 훈 문자열·손 사례로 따로 본다.
/// 낱말 표(ForbiddenWordData)에 기대는 단언(특정 이름이 나온다/안 나온다)은 두지 않는다 — 표는 gate 갈래가 바꾼다. 입력은 지어낸 값.
/// </summary>
public class TwinQuality1201Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly ITestOutputHelper _out;

    public TwinQuality1201Tests(ITestOutputHelper output)
    {
        _out = output;
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private TwinNameEngine Engine() => new(_saju, _yongshin);

    private ScoringService Scoring() => new(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());

    private TwinNameService TwinService() => new(Engine(), Scoring(), new ExplanationEngine(), NullLogger<TwinNameService>.Instance);

    private static string SetKey(IEnumerable<string> names) => string.Join("|", names.OrderBy(n => n, StringComparer.Ordinal));

    // ═══════════════════════════════════════════════════════════════
    // K1 — 쌍둥이 세트는 실명(출생 20명 이상) 짝
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("김", "male", 2)]
    [InlineData("이", "female", 2)]
    [InlineData("지", "none", 2)]    // 11/30 덤프: 지 + 하철(실명 0명) = '지하철' 공유글자 5위
    [InlineData("윤", "female", 3)]  // 11/30 덤프: 원사/우정/원주·우정/윤사/윤주(윤사·원사 실명 0명) 첫 세트
    [InlineData("황보", "female", 3)]
    [InlineData("피", "none", 2)]
    public async Task Twin_EveryName_IsRealNameWith20Births(string lastName, string gender, int childCount)
    {
        var sets = await Engine().GenerateTwinSetsAsync(lastName, Birth, gender, "neutral", childCount, null);
        Assert.NotEmpty(sets);
        foreach (var set in sets)
        {
            Assert.Equal(childCount, set.Names.Count);
            foreach (var n in set.Names)
            {
                var counts = NameGenderData.NameCounts(n, minTotal: 20);
                Assert.True(counts != null, $"{lastName}{n}: 출생 통계 20명 미만");
            }
        }
    }

    [Fact]
    public async Task Twin_OldNonRealNames_NeverAppear()
    {
        // 11/30 덤프의 실명 0명 이름 — 통계 원자료로 실명이 아님을 먼저 확인하고(기대값이 낡지 않게), 어느 입력에도 나오지 않음을 본다
        var oldNonReal = new[] { "하철", "윤사", "우숙", "원조", "원사", "호지", "우소", "우하", "하상", "태향", "태해" };
        Assert.All(oldNonReal, n => Assert.Null(NameGenderData.NameCounts(n, minTotal: 20)));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lastName in new[] { "김", "지", "윤", "탁", "남궁" })
        foreach (var gender in new[] { "male", "female", "none" })
        foreach (var set in await Engine().GenerateTwinSetsAsync(lastName, Birth, gender, "neutral", 2, null))
            seen.UnionWith(set.Names);
        Assert.Empty(seen.Intersect(oldNonReal));
    }

    [Fact]
    public async Task Twin_ExistingSiblings_AreNotUsed()
    {
        var first = await Engine().GenerateTwinSetsAsync("김", Birth, "female", "soft", 2, null);
        var sibling = first[0].Names[0];
        var sets = await Engine().GenerateTwinSetsAsync("김", Birth, "female", "soft", 2, new List<string> { sibling });
        Assert.NotEmpty(sets);
        Assert.DoesNotContain(sets, s => s.Names.Contains(sibling));
    }

    // ═══════════════════════════════════════════════════════════════
    // K2 — 성씨마다 다시 매긴다(결정적)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Twin_SameInput_SameSets()
    {
        foreach (var (lastName, gender, count) in new[] { ("김", "male", 2), ("오", "none", 3) })
        {
            var a = await TwinService().GenerateTwinNamesAsync(Request(lastName, gender, count));
            var b = await TwinService().GenerateTwinNamesAsync(Request(lastName, gender, count));
            string Dump(TwinNameResponseDto r) => string.Join("\n", r.NameSets.Select(s =>
                $"{s.Theme}|{s.ThemeDescription}|{s.CoherenceScore}|{string.Join("/", s.Names.Select(n => $"{n.Name}:{n.FinalScore}"))}"));
            Assert.Equal(Dump(a), Dump(b));
        }
    }

    [Fact]
    public async Task Twin_Surname_ChangesTopSets()
    {
        // 옛 엔진은 89성의 상위 세트가 김과 평균 87% 같았다(11/30 덤프 — 한자 관련도 수천 점이 성씨 연음 250점을 덮었다).
        // 성 끝소리(받침 유무)·첫소리 오행이 김(받침 + ㄱ 木)과 다른 성씨 일곱을 같은 날·같은 성별로 — 상위 10세트가 김과 모두 같은 성씨가 없어야 하고,
        // 평균 겹침이 절반을 넘지 않는다. 김과 소리 부류가 같은 성(남궁 — 받침 + ㄱ)은 같은 세트가 나오는 것이 맞아 넣지 않는다
        var surnames = new[] { "김", "이", "박", "오", "정", "한", "서", "최" };
        var tops = new Dictionary<string, HashSet<string>>();
        foreach (var s in surnames)
        {
            var r = await TwinService().GenerateTwinNamesAsync(Request(s, "female", 2));
            tops[s] = r.NameSets.Select(x => SetKey(x.Names.Select(n => n.Name))).ToHashSet(StringComparer.Ordinal);
            Assert.NotEmpty(tops[s]);
        }
        var overlaps = surnames.Skip(1).Select(s => (s, ratio: (double)tops[s].Intersect(tops["김"]).Count() / tops[s].Count)).ToList();
        foreach (var (s, ratio) in overlaps) _out.WriteLine($"김 ↔ {s}: {ratio:P0}");
        Assert.All(overlaps, o => Assert.True(o.ratio < 1.0, $"{o.s}: 김과 상위 세트가 모두 같다"));
        Assert.True(overlaps.Average(o => o.ratio) <= 0.5, $"평균 겹침 {overlaps.Average(o => o.ratio):P0}");
    }

    [Fact]
    public void Twin_NameScore_SurnameMovesScore()
    {
        // 같은 이름·같은 한자·같은 통계에서 성씨만 바꾼다 — 김 + 가진: 받침 ㅁ + ㄱ(경음화 0.45)·초성 ㄱ 겹침, 이 + 가진: 받침 없는 성 + 평음(0.75)·초성 다름.
        // 기대 차이는 엔진 점수를 다시 쓰지 않고 성씨 쪽 소리 함수 셋의 차이로만 잡는다(가중치 0.20·0.10·0.06 — 이름 점수 머리말의 36%)
        var empty = new List<string>();
        var g = HanjaSelector.Select("가진", "none", null, null, null).Select(x => x!).ToList();
        double kim = TwinNameEngine.NameScore("김", "가진", 500, 0.9, g, empty, empty, "none", "neutral");
        double yi = TwinNameEngine.NameScore("이", "가진", 500, 0.9, g, empty, empty, "none", "neutral");
        double expected = 0.20 * (NamingPrinciples.EvalSurnameFlow("이", "가진") - NamingPrinciples.EvalSurnameFlow("김", "가진"))
            + 0.10 * (NamingPrinciples.EvalOhaengSynergy("이", "가") - NamingPrinciples.EvalOhaengSynergy("김", "가"))
            + 0.06 * (NamingPrinciples.EvalInitialDiversity("이", "가") - NamingPrinciples.EvalInitialDiversity("김", "가"));
        Assert.True(expected > 0.05, $"손 사례가 성씨 차이를 보여야 한다: {expected:F3}");
        Assert.Equal(expected, yi - kim, 9);
    }

    // ═══════════════════════════════════════════════════════════════
    // K3 — 테마 문장은 보이는 배정 한자의 사실(출생 시각과 무관하게)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("2025-03-02", "male")]
    [InlineData("2025-03-02", "female")]
    [InlineData("2023-11-20", "none")]  // 출생 시각에 따라 용신 조합이 둘로 갈리는 날
    [InlineData("2021-07-02", "female")]
    public async Task Twin_ThemeClaims_HoldOnCardHanja_AnyBirthTime(string birthDate, string gender)
    {
        var scoring = Scoring();
        var service = new TwinNameService(Engine(), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        int meaningSets = 0, toneSets = 0;
        foreach (var time in new[] { null, "00:10", "05:30", "12:00", "17:45", "23:50" })
        foreach (var lastName in new[] { "김", "이", "박" })
        {
            var r = await service.GenerateTwinNamesAsync(new TwinNameRequestDto
            {
                LastName = lastName, BirthDate = birthDate, BirthTime = time, Gender = gender, Tone = "neutral", ChildCount = 2,
            });
            BirthInput.TryParseDate(birthDate, out var date);
            var birthTime = BirthInput.ParseOptionalTime(time);
            foreach (var set in r.NameSets)
            {
                // 영문 코드(NATURE·VIRTUE·Soft·Strong)를 싣지 않는다
                Assert.DoesNotMatch("[A-Za-z]", set.ThemeDescription);
                if (set.Theme == "공유글자") continue;
                var cards = new List<(string Name, IReadOnlyList<HanjaData.HanjaInfo?> Hanja)>();
                foreach (var n in set.Names)
                    cards.Add((n.Name, (await scoring.EvaluateAsync(n.Name, lastName, date, gender, "neutral", birthTime)).AssignedHanja));
                Assert.All(cards, c => Assert.All(c.Hanja, h => Assert.NotNull(h)));
                // 카드 '한자 뜻' 줄의 훈(그 음절로 읽는 훈 조각에서 독음을 뗀 것)을 테스트 안에서 따로 구해 테마 훈 표와 맞댄다 — 사전의 갈래 칸(Category·TonePref)은 보지 않는다
                var huns = cards.SelectMany(c => c.Hanja.Select((h, i) => (Hanja: h!, Syllable: c.Name[i], Hun: CardHun(h!, c.Name[i])))).ToList();
                if (set.Theme == "공유의미")
                {
                    meaningSets++;
                    var theme = TwinNameEngine.MeaningThemeHuns.Keys.Single(t => set.ThemeDescription == $"'{t}' 의미를 공유하는 이름 세트");
                    Assert.All(huns, x => Assert.True(TwinNameEngine.MeaningThemeHuns[theme].Contains(x.Hun)
                        && TwinNameEngine.MeaningThemeOf(x.Hanja, x.Syllable) == theme,
                        $"{lastName}{string.Join("/", set.Names.Select(n => n.Name))} '{theme}': {x.Hanja.Character} '{x.Hun}'"));
                }
                else
                {
                    toneSets++;
                    var tone = set.ThemeDescription.StartsWith("부드러운 톤", StringComparison.Ordinal) ? HanjaData.TonePreference.Soft
                        : set.ThemeDescription.StartsWith("강한 톤", StringComparison.Ordinal) ? HanjaData.TonePreference.Strong
                        : throw new Xunit.Sdk.XunitException($"모르는 톤 문장: {set.ThemeDescription}");
                    Assert.All(huns, x => Assert.True(TwinNameEngine.ToneThemeHuns[tone].Contains(x.Hun)
                        && TwinNameEngine.ToneThemeOf(x.Hanja, x.Syllable) == tone, $"{tone}: {x.Hanja.Character} '{x.Hun}'"));
                }
            }
        }
        _out.WriteLine($"{birthDate} {gender}: 공유의미 {meaningSets} · 공유톤 {toneSets}");
        Assert.True(meaningSets + toneSets > 0, "공유의미·공유톤 세트가 하나도 없어 단언이 비었다");
    }

    /// <summary>카드 '한자 뜻' 줄의 훈 — 그 음절로 읽는 훈 조각(GlossForReading)에서 끝의 독음과 괄호 두음 꼴을 뗀 것(엔진의 VisibleHun 을 쓰지 않고 따로).</summary>
    private static string CardHun(HanjaData.HanjaInfo h, char syllable)
    {
        var gloss = HanjaData.GlossForReading(h.Meaning, syllable.ToString());
        var cut = gloss.Contains('(') ? gloss[..gloss.IndexOf('(')].TrimEnd() : gloss;
        return cut.Contains(' ') ? cut[..cut.LastIndexOf(' ')] : "";
    }

    [Theory]
    // 반박 검토(12/01)가 '자연'·'덕목' 세트에서 찾은 카드 한자 — 사전 갈래 칸(분류기 값)은 자연·덕목이지만 보이는 훈은 아니다
    [InlineData("然", '연', "그럴", null)]
    [InlineData("周", '주', "두루", null)]
    [InlineData("亨", '형', "형통할", null)]
    [InlineData("民", '민', "백성", null)]
    [InlineData("健", '건', "굳셀", null)]
    [InlineData("至", '지', "지극할", null)] // 2026-12-02 대표 훈 '지극할 지'(옛 첫 훈 '이를') — 어느 테마 훈 표에도 없다
    [InlineData("麟", '린', "기린", null)]
    [InlineData("勝", '승', "이길", null)]
    // 훈이 그 테마의 낱말인 글자
    [InlineData("海", '해', "바다", "자연")]
    [InlineData("蓮", '연', "연꽃", "자연")]
    [InlineData("星", '성', "별", "자연")]
    [InlineData("夏", '하', "여름", "자연")]
    [InlineData("仁", '인', "어질", "덕목")]
    [InlineData("義", '의', "옳을", "덕목")]
    // 훈 글자는 같지만 뜻이 다른 글자(동형이의 훈) — 月 '달'(하늘의 달) ↔ 甘 '달'(달다), 石 '돌' ↔ 旋 '돌'(돌다), 義 '옳을' ↔ 可 '옳을'(허락)
    [InlineData("月", '월', "달", "자연")]
    [InlineData("甘", '감', "달", null)]
    [InlineData("石", '석', "돌", "자연")]
    [InlineData("旋", '선', "돌", null)]
    [InlineData("可", '가', "옳을", null)]
    public void Twin_MeaningTheme_FollowsVisibleHun(string character, char syllable, string expectedHun, string? expectedTheme)
    {
        var h = HanjaData.FindByCharacter(character);
        Assert.NotNull(h);
        Assert.Equal(expectedHun, CardHun(h!, syllable)); // 기대값은 사전 훈 문자열 그대로
        Assert.Equal(expectedHun, TwinNameEngine.VisibleHun(h!, syllable));
        Assert.Equal(expectedTheme, TwinNameEngine.MeaningThemeOf(h!, syllable));
    }

    [Theory]
    // 반박 검토의 '강한 톤' 세트 예랑=叡朗(밝을·밝을)·태연=兌然 — 톤 칸(분류기 값)은 Strong 이지만 보이는 훈은 굳센 결이 아니다
    [InlineData("叡", '예', "밝을", "Neutral")]
    [InlineData("朗", '랑', "밝을", "Neutral")]
    [InlineData("然", '연', "그럴", "Neutral")]
    [InlineData("健", '건', "굳셀", "Strong")]
    [InlineData("勝", '승', "이길", "Strong")]
    [InlineData("柔", '유', "부드러울", "Soft")]
    [InlineData("仁", '인', "어질", "Neutral")]
    public void Twin_ToneTheme_FollowsVisibleHun(string character, char syllable, string expectedHun, string expectedTone)
    {
        var h = HanjaData.FindByCharacter(character);
        Assert.NotNull(h);
        Assert.Equal(expectedHun, CardHun(h!, syllable));
        Assert.Equal(Enum.Parse<HanjaData.TonePreference>(expectedTone), TwinNameEngine.ToneThemeOf(h!, syllable));
    }

    [Fact]
    public async Task Twin_MeaningSets_NeverShowReviewedNonThemeHanja()
    {
        // 반박 검토가 든 세트(연주=然周·주형=周亨·민권=民淃·민건=民健 '자연', 지인=至麟 '덕목')의 글자가 공유의미 세트 카드에 나오지 않는다(같은 날 2025-03-02, 시각 없음 카드).
        var reviewed = new[] { "然", "周", "亨", "民", "健", "至", "麟" };
        var y = _yongshin.Calculate(_saju.CalculateChart(Birth));
        int meaning = 0;
        foreach (var lastName in new[] { "김", "이", "박", "최", "정", "오" })
        foreach (var gender in new[] { "male", "female", "none" })
        foreach (var set in await Engine().GenerateTwinSetsAsync(lastName, Birth, gender, "neutral", 2, null))
        {
            if (set.Theme != "공유의미") continue;
            meaning++;
            foreach (var n in set.Names)
                Assert.All(HanjaSelector.Select(n, gender, y.PrimaryYongshin, y.Heeshin, y.Gishin), h => Assert.DoesNotContain(h!.Character, reviewed));
        }
        _out.WriteLine($"공유의미 세트 {meaning}");
        Assert.True(meaning > 0, "공유의미 세트가 하나도 없어 단언이 비었다");
    }

    // ═══════════════════════════════════════════════════════════════
    // 톤 요청은 점수로만 — 이름을 빼지 않는다
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("male")]
    [InlineData("female")]
    [InlineData("none")]
    public void Twin_ToneRequest_KeepsSameCandidates(string gender)
    {
        // 반박 검토(12/01) — 반대 톤 배정 한자로 이름을 빼던 때 김·2025-03-02 후보: 남 4,205 → 부드러움 1,498, 여 2,143 → 강함 455
        var engine = Engine();
        var neutral = engine.CandidatePool("김", Birth, gender, "neutral", null).Select(c => c.Name).ToList();
        Assert.True(neutral.Count > 1500, $"{gender}: 후보 {neutral.Count}");
        foreach (var tone in new[] { "soft", "strong", "Soft" })
            Assert.Equal(neutral, engine.CandidatePool("김", Birth, gender, tone, null).Select(c => c.Name).ToList());
    }

    [Theory]
    // 옛 규칙에서 톤 요청 때문에 빠진 흔한 실명(반박 검토 표 — 배정 한자의 톤 칸): 도현 炫·건희 健(남·부드러움), 성민·성현 星(남·강함), 다연·도연 然(여·부드러움), 가은 婽·나은 娜(여·강함)
    [InlineData("male", "soft", "도현")]
    [InlineData("male", "soft", "건희")]
    [InlineData("male", "strong", "성민")]
    [InlineData("male", "strong", "성현")]
    [InlineData("female", "soft", "다연")]
    [InlineData("female", "soft", "도연")]
    [InlineData("female", "strong", "가은")]
    [InlineData("female", "strong", "나은")]
    public void Twin_ToneRequest_KeepsCommonRealName(string gender, string tone, string name)
    {
        Assert.NotNull(NameGenderData.NameCounts(name, minTotal: 1000)); // 출생 1,000명 넘는 흔한 실명 — 통계 원자료로 먼저 확인
        Assert.Contains(Engine().CandidatePool("김", Birth, gender, tone, null), c => c.Name == name);
    }

    [Fact]
    public async Task Twin_AlwaysFillsTenSets_WhenThemesAreRare()
    {
        // 공유의미·공유톤 세트가 드물어도 서비스가 보이는 10세트를 채운다(갈래 상한을 넘는 공유글자로) — 한 이름 두 세트까지는 그대로
        foreach (var (lastName, gender) in new[] { ("김", "male"), ("황보", "female"), ("피", "none") })
        {
            var sets = await Engine().GenerateTwinSetsAsync(lastName, Birth, gender, "neutral", 2, null);
            Assert.True(sets.Count >= TwinNameEngine.FillSets, $"{lastName}/{gender}: {sets.Count}세트");
            Assert.All(sets.SelectMany(s => s.Names).GroupBy(n => n), g => Assert.True(g.Count() <= TwinNameEngine.MaxSetsPerName, g.Key));
        }
    }

    [Fact]
    public async Task Twin_ProductionDi_InjectsYongshin()
    {
        // 운영 등록(AddNamingServices)의 엔진은 용신 서비스를 받는다 — 받지 못하면 배정 한자가 카드(ScoringService — 용신 배정)와 달라 테마 문장이 틀어진다.
        // 용신 없는 엔진과 결과가 갈리는 입력이 있어야 이 대조가 의미가 있다
        using var provider = new ServiceCollection().AddLogging().AddNamingServices().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var di = scope.ServiceProvider.GetRequiredService<ITwinNameEngine>();
        static string Dump(List<TwinNameSet> sets) => string.Join("\n", sets.Select(s => $"{s.ThemeDescription}|{s.CoherenceScore}|{string.Join("/", s.Names)}"));
        bool anyDiffersWithoutYongshin = false;
        foreach (var date in new[] { new DateTime(2025, 3, 2), new DateTime(2023, 11, 20), new DateTime(2021, 7, 2) })
        foreach (var gender in new[] { "male", "female" })
        {
            var expected = Dump(await Engine().GenerateTwinSetsAsync("김", date, gender, "neutral", 2, null));
            Assert.Equal(expected, Dump(await di.GenerateTwinSetsAsync("김", date, gender, "neutral", 2, null)));
            anyDiffersWithoutYongshin |= expected != Dump(await new TwinNameEngine(_saju).GenerateTwinSetsAsync("김", date, gender, "neutral", 2, null));
        }
        Assert.True(anyDiffersWithoutYongshin, "용신 유무로 갈리는 입력이 없어 대조가 비었다");
    }

    [Fact]
    public async Task Twin_SoftRequest_HasNoStrongToneSet()
    {
        var sets = await Engine().GenerateTwinSetsAsync("김", Birth, "female", "soft", 2, null);
        Assert.DoesNotContain(sets, s => s.ThemeDescription.StartsWith("강한 톤", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Twin_Service_ShowsMoreThanSharedCharTheme()
    {
        // 공유글자 상한(첫 4·끝 4) — 공유의미·공유톤 세트가 있으면 서비스의 10세트에 남는다
        var r = await TwinService().GenerateTwinNamesAsync(Request("이", "female", 2));
        Assert.True(r.NameSets.Count(s => s.Theme == "공유글자") <= 8);
        Assert.Contains(r.NameSets, s => s.Theme != "공유글자");
        Assert.All(r.NameSets, s => Assert.True(s.CoherenceScore >= TwinNameEngine.MinCoherence, $"{s.CoherenceScore}"));
    }

    private static TwinNameRequestDto Request(string lastName, string gender, int count) => new()
    {
        LastName = lastName, BirthDate = "2025-03-02", Gender = gender, Tone = "neutral", ChildCount = count,
    };

}
