using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 생성 엔진 2단계 — 특화 엔진(버그 목록 bughunt-1127):
///   rare-surname-birthdate-unused · rare-surname-score-saturated · rare-hanja-per-syllable (희귀 성씨 — 사용자 결정: 출생일을 실제로 쓴다),
///   parent-keywords-first-only (부모 기반 키워드 여러 개), three-syllable-hanja-combos-outrank (3글자 한자 조합),
///   creative-surname-tailored-missing (창의 성씨 특화), company-keyword-truncated (상호 키워드 자르기).
/// 기대값은 검사 대상 엔진 밖에서 따로 구한다 — 종합 점수는 ScoringService 를 직접 불러, 한자 옵션은 사전(FindByCharacter·GlossForReading)으로,
/// 큐레이션 여부는 큐레이션 파일(ThreeSyllableCuratedLoader)로 본다. 표본은 지어낸 값(김·이·허·남궁·봉·소, 2025-03-02).
/// </summary>
public class SpecialtyEngineFix1127Tests
{
    private static readonly SajuCalculationService Saju = new();
    private static readonly YongshinCalculationService Yongshin = new();
    private static readonly DateTime Birth = new(2025, 3, 2);

    public SpecialtyEngineFix1127Tests() => HanjaData.LoadExternalData();

    private static ScoringService NewScoring()
        => new(new AestheticEngine(), new HarmonyEngine(Saju, Yongshin), new RarityScoringEngine());

    // ═══════════════════════════════════════════════════════════════
    // 희귀 성씨 — 출생일을 실제로 쓴다(종합 점수로 다시 정렬)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("남궁", "none", "neutral", null)]
    [InlineData("봉", "male", "strong", null)]
    [InlineData("허", "female", "soft", "09:30")]
    [InlineData("소", "none", "neutral", "23:40")]
    public async Task Rare_FinalScore_IsSameAsEvaluate(string lastName, string gender, string tone, string? time)
    {
        // 카드 점수 = /evaluate(같은 이름·생년월일·시각·성별·톤)의 종합 점수. 배정 한자도 그 채점이 쓴 글자
        TimeSpan? birthTime = time == null ? null : TimeSpan.Parse(time, CultureInfo.InvariantCulture);
        var scoring = NewScoring();
        var engine = new RareSurnameEngine(scoring);
        var result = await engine.AnalyzeAndRecommendAsync(lastName, Birth, gender, tone, 10, birthTime);

        Assert.Equal(10, result.Candidates.Count);
        foreach (var c in result.Candidates)
        {
            var expected = await NewScoring().EvaluateAsync(c.Name, lastName, Birth, gender, tone, birthTime);
            Assert.Equal(expected.FinalScore, c.FinalScore);
            Assert.Equal(expected.AestheticScore, c.AestheticScore);
            Assert.Equal(expected.HarmonyScore, c.BirthHarmonyScore);
            var assigned = expected.AssignedHanja;
            var shown = assigned.All(h => h != null) ? string.Concat(assigned.Select(h => h!.Character)) : null;
            Assert.Equal(shown, c.Hanja);
        }
    }

    [Fact]
    public async Task Rare_Candidates_SortedByFinalScore_ThenHarmony()
    {
        var result = await new RareSurnameEngine().AnalyzeAndRecommendAsync("탁", Birth, "none", "neutral", 20);
        for (int i = 1; i < result.Candidates.Count; i++)
        {
            var (a, b) = (result.Candidates[i - 1], result.Candidates[i]);
            Assert.True(a.FinalScore > b.FinalScore || (a.FinalScore == b.FinalScore && a.HarmonyScore >= b.HarmonyScore),
                $"{a.Name}({a.FinalScore}/{a.HarmonyScore}) 다음 {b.Name}({b.FinalScore}/{b.HarmonyScore})");
        }
    }

    [Fact]
    public async Task Rare_BirthDate_ChangesResult()
    {
        // 옛 엔진은 birthDate 를 읽지 않아 봉 · 2025-03-02 와 2020-08-20 의 결과가 글자 하나까지 같았다(성·날짜가 달라도 원준·영수·유수 … 100점)
        var engine = new RareSurnameEngine();
        var a = await engine.AnalyzeAndRecommendAsync("봉", Birth, "none", "neutral", 10);
        var b = await engine.AnalyzeAndRecommendAsync("봉", new DateTime(2020, 8, 20), "none", "neutral", 10);

        static string Key(RareSurnameAnalysis r) => string.Join(" ", r.Candidates.Select(c => $"{c.Name}:{c.FinalScore}:{c.Hanja}"));
        Assert.NotEqual(Key(a), Key(b));
    }

    [Fact]
    public async Task Rare_DifferentSurnames_DifferentLists()
    {
        // 옛 결과: 김·봉·남궁 모두 원준·영수·유수·연수·윤정·예선·우정·아정·용준·은준(같은 순서)
        var engine = new RareSurnameEngine();
        var lists = new List<string>();
        foreach (var ln in new[] { "김", "남궁", "소", "봉" })
        {
            var r = await engine.AnalyzeAndRecommendAsync(ln, Birth, "none", "neutral", 10);
            lists.Add(string.Join(" ", r.Candidates.Select(c => c.Name)));
        }
        Assert.Equal(lists.Count, lists.Distinct().Count());
    }

    [Theory]
    [InlineData("김")]
    [InlineData("봉")]
    [InlineData("남궁")]
    [InlineData("소")]
    public async Task Rare_HarmonyScore_NotSaturated(string lastName)
    {
        // 옛 산식은 구간 점수라 상위 후보가 모두 상한(100·받침 없는 성 99·복성 98)에 닿았다 — 10개가 모두 같은 점수
        var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(lastName, Birth, "none", "neutral", 20);
        var harmony = r.Candidates.Select(c => c.HarmonyScore).ToList();
        Assert.True(harmony.Distinct().Count() >= 3, $"{lastName}: 발음 조화 {string.Join(",", harmony)}");
        Assert.True(harmony.Count(h => h >= 99) <= 2, $"{lastName}: 상한 근처 {string.Join(",", harmony)}");
        Assert.True(r.Candidates.Select(c => c.FinalScore).Distinct().Count() >= 3);
    }

    [Theory]
    [InlineData("남궁", "none")]
    [InlineData("탁", "female")]
    [InlineData("봉", "male")]
    public async Task Rare_HanjaOptions_BySyllable(string lastName, string gender)
    {
        // 옛 응답은 음절마다 3자를 평평한 목록에 이어 붙여 화면이 첫 칸(첫 음절) 하나만 보였고 두 음절의 글자가 한 줄에 섞였다
        var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(lastName, Birth, gender, "neutral", 10);
        foreach (var c in r.Candidates)
        {
            Assert.Equal(c.Name.Length, c.HanjaOptionsBySyllable.Count);
            var flat = new List<string>();
            for (int i = 0; i < c.Name.Length; i++)
            {
                var syllable = c.Name[i].ToString();
                var group = c.HanjaOptionsBySyllable[i];
                Assert.Equal(syllable, group.Syllable);
                Assert.InRange(group.Options.Count, 1, 3);
                Assert.Equal(group.Options.Count, group.Options.Select(o => o.Char).Distinct().Count());
                foreach (var o in group.Options)
                {
                    var info = HanjaData.FindByCharacter(o.Char);
                    Assert.NotNull(info);
                    Assert.True(info!.Reading == syllable || info.AlternateReadings.Contains(syllable), $"{c.Name}/{syllable}: 독음이 다른 {o.Char}");
                    Assert.False(HanjaData.IsForbiddenNameHanja(o.Char), $"불용 {o.Char}");
                    Assert.Equal(HanjaData.GlossForReading(info.Meaning, syllable), o.Gloss);
                    flat.Add($"{o.Char}({info.Meaning})");
                }
                // 첫 칸 = 카드에 보이는 배정 한자(Hanja 의 그 음절)
                if (c.Hanja != null) Assert.Equal(c.Hanja[i].ToString(), group.Options[0].Char);
            }
            // 옛 평평한 목록은 같은 글자를 같은 순서로(호환)
            Assert.Equal(flat, c.HanjaOptions);
        }
    }

    [Theory]
    [InlineData("봉", "none")]
    [InlineData("소", "male")]
    [InlineData("남궁", "female")]
    public async Task Rare_Generation_UsesCommonGate(string lastName, string gender)
    {
        // 생성 경로 공용 관문(gen-pool 의 NamingPrinciples.CompletedNameRejectReason) — 성과 같은 첫 글자·두음·생성 전용 낱말·반대 성별 등
        var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(lastName, Birth, gender, "neutral", 30);
        Assert.NotEmpty(r.Candidates);
        Assert.All(r.Candidates, c =>
            Assert.Null(NamingPrinciples.CompletedNameRejectReason(lastName, c.Name, gender)));
    }

    [Fact]
    public void Rare_ScoreCandidate_HasNoTotalScore_AndTopForDisplayOptions()
    {
        // 단독 채점(ScoreCandidate)은 종합 점수를 매기지 않는다 — 한자 옵션은 표시 순서 그대로(배정 없음)
        var c = new RareSurnameEngine().ScoreCandidate("하", "은서");
        Assert.Equal(0, c.FinalScore);
        Assert.Null(c.Hanja);
        var expected = new[] { "은", "서" }
            .SelectMany(s => HanjaSelector.TopForDisplay(s, 3).Select(h => $"{h.Character}({h.Meaning})"))
            .ToList();
        Assert.Equal(expected, c.HanjaOptions);
    }

    [Fact]
    public async Task Smart_RareTab_CarriesFinalScore_AndAssignedHanja()
    {
        // /search 특이 성씨 탭 = 같은 엔진·같은 입력. Score = 종합(옛 값은 발음 조화), 미학·조화는 그 채점의 값, 칩에는 발음 조화와 '희귀성씨'만
        var scoring = NewScoring();
        var service = BuildSmartService(scoring);
        var response = await service.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
        {
            LastName = "봉", BirthDate = "2025-03-02", BirthTime = "09:30", Gender = "none", Tone = "neutral",
        });
        var tab = Assert.Single(response.Categories, c => c.Type == "rare-surname");
        var expected = await new RareSurnameEngine(NewScoring())
            .AnalyzeAndRecommendAsync("봉", Birth, "none", "neutral", 5, new TimeSpan(9, 30, 0));

        Assert.Equal(expected.Candidates.Select(c => c.Name), tab.Names.Select(n => n.Name));
        for (int i = 0; i < tab.Names.Count; i++)
        {
            var (n, c) = (tab.Names[i], expected.Candidates[i]);
            Assert.Equal(c.FinalScore, n.Score);
            Assert.Equal(c.AestheticScore, n.AestheticScore);
            Assert.Equal(c.BirthHarmonyScore, n.HarmonyScore);
            Assert.Equal(c.Hanja, n.Hanja);
            Assert.Equal(new[] { "희귀성씨", $"발음 조화:{c.HarmonyScore}" }, n.Tags);
            Assert.Equal($"성씨와의 발음 조화 {c.HarmonyScore}점", n.Reasons[0]);
        }
    }

    [Fact]
    public async Task Smart_CommonSurname_HasNoRareTab()
    {
        var response = await BuildSmartService(NewScoring()).GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
        {
            LastName = "김", BirthDate = "2025-03-02", Gender = "none", Tone = "neutral",
        });
        Assert.False(response.IsRareSurname);
        Assert.Equal(1, response.RarityLevel);
        Assert.DoesNotContain(response.Categories, c => c.Type == "rare-surname");
    }

    private static SmartRecommendationService BuildSmartService(ScoringService scoring)
    {
        var pool = new NamePoolEngine(Saju);
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine(), Saju, Yongshin);
        var recommendation = new RecommendationService(
            new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(), parent,
            new DualNameEngine(Saju, Yongshin), NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(Saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        return new SmartRecommendationService(recommendation, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new RareSurnameEngine(scoring), parent, twin, new RequiredCharEngine(Saju), new DualNameEngine(Saju, Yongshin));
    }

    // ═══════════════════════════════════════════════════════════════
    // 부모 기반 — 키워드 여러 개는 낱말마다 몫
    // ═══════════════════════════════════════════════════════════════

    private static ParentBasedNamingEngine NewParent() => new(new NamePoolEngine(Saju), new NameReversalEngine(), Saju, Yongshin);

    /// <summary>카드 설명이 인용한 키워드 낱말('키워드 'X'의 뜻' / 'X'과·와 이어지는 관용구) — 뜻 방식 카드만</summary>
    private static string? QuotedMeaningWord(ParentBasedNameCandidate c)
    {
        if (c.NamingModel != ParentNamingModels.KeywordMeaning) return null;
        var m = System.Text.RegularExpressions.Regex.Match(c.Description, @"^키워드 '([^']+)'");
        return m.Success ? m.Groups[1].Value : null;
    }

    [Theory]
    [InlineData("ko-KR")]
    [InlineData("")]
    public async Task Parent_MultiKeyword_EachWordGetsShare(string culture)
    {
        // 옛 결과(김·'사랑, 희망, 빛'·2025-03-02): 15장 중 14장이 '빛' 한자(철호·명철 …), 사랑·희망 0장, 설명은 "키워드 '사랑, 희망, 빛'의 뜻을 담은"
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var list = await NewParent().GenerateCandidatesAsync("김", null, null, null, null, "사랑, 희망, 빛", Birth, "none", "neutral");
            var byWord = list.Select(QuotedMeaningWord).Where(w => w != null).GroupBy(w => w!).ToDictionary(g => g.Key, g => g.Count());

            foreach (var word in new[] { "사랑", "희망", "빛" })
                Assert.True(byWord.GetValueOrDefault(word) >= 3, $"'{word}' 카드 {byWord.GetValueOrDefault(word)}장: {string.Join(" ", list.Select(c => c.Name))}");
            Assert.DoesNotContain(list, c => c.Description.Contains("'사랑, 희망, 빛'", StringComparison.Ordinal));
            // 낱말 차례로 한 장씩 — 앞 세 장의 뜻 카드가 세 낱말
            var firstThree = list.Select(QuotedMeaningWord).Where(w => w != null).Take(3).ToHashSet();
            Assert.Equal(new HashSet<string?> { "사랑", "희망", "빛" }, firstThree);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public async Task Parent_MultiKeyword_UnmatchedWord_IsAnnounced()
    {
        // '지혜, 건강' — '건강'은 뜻이 맞는 한자로 이름을 만들지 못한다. 옛 설명은 "키워드 '지혜, 건강'의 뜻"이라 적고 말없이 버렸다
        var list = await NewParent().GenerateCandidatesAsync("김", null, null, null, null, "지혜, 건강", Birth, "none", "neutral");
        Assert.NotEmpty(list);
        const string notice = "(키워드 '건강'은 뜻이 맞는 한자로 이름을 만들지 못했어요)";
        var noticed = list.Where(c => c.Description.Contains(notice, StringComparison.Ordinal)).ToList();
        var one = Assert.Single(noticed);
        Assert.Same(list.First(c => c.NamingModel is ParentNamingModels.KeywordMeaning or ParentNamingModels.KeywordSound), one);
        Assert.DoesNotContain(list, c => QuotedMeaningWord(c) == "건강");
        Assert.All(list.Select(QuotedMeaningWord).Where(w => w != null), w => Assert.Equal("지혜", w));
    }

    [Theory]
    [InlineData("사랑")]
    [InlineData("신의 손")]
    [InlineData("바다처럼")]
    public async Task Parent_SingleKeyword_QuotesInputAsBefore(string keyword)
    {
        // 낱말이 하나면(띄어쓰기는 한 키워드 — '신의 손') 옛 동작 그대로: 설명은 입력을 인용하고 안내는 붙지 않는다
        var list = await NewParent().GenerateCandidatesAsync("김", null, null, null, null, keyword, Birth, "none", "neutral");
        Assert.NotEmpty(list);
        Assert.All(list.Where(c => c.NamingModel is ParentNamingModels.KeywordMeaning or ParentNamingModels.KeywordSound),
            c => Assert.StartsWith($"키워드 '{keyword}'", c.Description, StringComparison.Ordinal));
        Assert.DoesNotContain(list, c => c.Description.Contains("만들지 못했어요", StringComparison.Ordinal));
    }

    // ═══════════════════════════════════════════════════════════════
    // 3글자 — 큐레이션 먼저, 조합은 뒤에서만
    // ═══════════════════════════════════════════════════════════════

    private static HashSet<string> CuratedNames() => ThreeSyllableCuratedLoader.Entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);

    [Theory]
    [InlineData("김", "female", "strong", "hanja")]
    [InlineData("김", "male", "strong", "hanja")]
    [InlineData("김", "male", "soft", "hanja")]
    [InlineData("이", "none", "neutral", "pure-korean")]
    [InlineData("박", "female", "soft", "mixed")]
    public async Task ThreeSyllable_MoreCount_KeepsSameTop(string lastName, string gender, string tone, string type)
    {
        // 옛 결과(김·여·강함·한자): 10개 = 윤서하·민지혜 … 큐레이션, 20개 = '김요태빈·김요태국 …' 조합 20개(큐레이션 0)
        var engine = new ThreeSyllableEngine();
        var ten = (await engine.GenerateCandidatesAsync(lastName, gender, tone, type, 10)).Select(c => c.Name).ToList();
        var twenty = (await engine.GenerateCandidatesAsync(lastName, gender, tone, type, 20)).Select(c => c.Name).ToList();
        var thirty = (await engine.GenerateCandidatesAsync(lastName, gender, tone, type, 30)).Select(c => c.Name).ToList();

        Assert.Equal(ten, twenty.Take(ten.Count));
        Assert.Equal(twenty, thirty.Take(twenty.Count));
        // 큐레이션 이름은 조합보다 늘 앞
        var curated = CuratedNames();
        var firstFallback = thirty.FindIndex(n => !curated.Contains(n));
        if (firstFallback >= 0) Assert.All(thirty.Skip(firstFallback), n => Assert.DoesNotContain(n, curated));
    }

    [Theory]
    [InlineData("김", "female", "strong")]
    [InlineData("김", "male", "strong")]
    [InlineData("김", "male", "soft")]
    [InlineData("남궁", "none", "neutral")]
    public async Task ThreeSyllable_HanjaFallback_PassesGates_AndFirstSyllableCap(string lastName, string gender, string tone)
    {
        // 조합 폴백: 두음 첫 음절(옛 '김룡요호') 없음, 같은 독음 반복 없음, 공용 관문 통과, 같은 첫 음절 2개까지(옛 20개 중 15개 '요')
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync(lastName, gender, tone, "hanja", 50);
        var curated = CuratedNames();
        var fallback = list.Where(c => !curated.Contains(c.Name)).ToList();
        Assert.NotEmpty(fallback);
        foreach (var c in fallback)
        {
            Assert.False(NamingPrinciples.ViolatesInitialDueum(c.Name[0]), $"두음: {c.Name}");
            Assert.Equal(3, c.Name.Distinct().Count());
            Assert.Null(NamingPrinciples.CommonRejectReason(lastName, c.Name));
        }
        Assert.All(fallback.GroupBy(c => c.Name[0]), g => Assert.True(g.Count() <= 2, $"첫 음절 '{g.Key}' {g.Count()}개"));
    }

    // ═══════════════════════════════════════════════════════════════
    // 창의 — 성씨와 이어 읽어 낱말이 되는 이름에 먼저 자리
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("한", 3)]
    [InlineData("정", 2)]
    [InlineData("박", 1)]
    public async Task Creative_VerifiedSurnameWords_GetReservedSlots(string lastName, int atLeast)
    {
        // 옛 결과: 성 19개 × 톤 3 × 50개에서 성씨 특화 후보 0(실명 풀의 시드 지터 ×35 가 늘 이겼다)
        var list = await new CreativeNamingEngine().GenerateCandidatesAsync(lastName, "none", "neutral", 10);
        Assert.Equal(10, list.Count);
        var tailored = list.Where(c => c.SurnameTailored && CreativeNamingEngine.VerifiedSurnameWords.Contains(c.FullName)).ToList();
        Assert.True(tailored.Count >= atLeast, $"{lastName}: {string.Join(" ", list.Select(c => c.FullName))}");
        Assert.True(tailored.Count <= CreativeNamingEngine.ReservedTailoredSlots + 1);
    }

    [Fact]
    public async Task Creative_UnverifiedPatterns_AreNotPromoted()
    {
        // 표의 '김솔'·'김빛'·'김결'·'김나래'는 낱말이 아니다('단어/구절을 이룸'이라 적혀 있다) — 자리를 주지 않는다
        var list = await new CreativeNamingEngine().GenerateCandidatesAsync("김", "none", "neutral", 10);
        Assert.DoesNotContain(list, c => c.FullName is "김솔" or "김빛" or "김결" or "김나래");
        // 성씨 특화 표에 낱말이 없는 성은 예전처럼 실명 풀 — 화면 문구가 그 경우를 적는다
        Assert.All(list, c => Assert.False(c.SurnameTailored && !CreativeNamingEngine.VerifiedSurnameWords.Contains(c.FullName)));
    }

    [Fact]
    public async Task Creative_CountOne_TakesTailoredFirst()
    {
        var list = await new CreativeNamingEngine().GenerateCandidatesAsync("한", "none", "neutral", 1);
        var only = Assert.Single(list);
        Assert.True(only.SurnameTailored);
        Assert.Contains(only.FullName, CreativeNamingEngine.VerifiedSurnameWords);
    }

    // ═══════════════════════════════════════════════════════════════
    // 상호 — 3음절 이상 명사를 앞 두 글자로 자르지 않는다
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("강아지")]
    [InlineData("고양이")]
    [InlineData("오렌지")]
    public async Task Company_ThreeSyllableNoun_UsedWhole(string keyword)
    {
        // 옛 결과: '강아지' → '강아솔'·'고양이' → '고양담' + "'강아'만 따서 썼어요"
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { keyword }, "warm", "all", 0, 12);
        Assert.Contains(r.Candidates, c => c.Name.Contains(keyword, StringComparison.Ordinal));
        Assert.All(r.Candidates, c => Assert.True(!c.Name.Contains(keyword[..2], StringComparison.Ordinal) || c.Name.Contains(keyword, StringComparison.Ordinal),
            $"잘린 조각: {c.Name}"));
        Assert.DoesNotContain(r.KeywordNotices, n => n.Contains("따서 썼어요", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("해바라기")]
    [InlineData("바이올린")]
    public async Task Company_LongNoun_NotTruncated_Announced(string keyword)
    {
        // 어미 없는 4음절 이상 — 넣지 않고 '길어서 넣지 못했어요'(옛 '해바솔'·'바이담' + "'해바'만 따서 썼어요")
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { keyword }, "warm", "all", 0, 12);
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(keyword[..2], StringComparison.Ordinal));
        var notice = Assert.Single(r.KeywordNotices);
        Assert.Contains("길어", notice, StringComparison.Ordinal);
        Assert.Contains("넣지 못했어요", notice, StringComparison.Ordinal);
        Assert.DoesNotContain("따서 썼어요", notice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Company_Rainbow_ForbiddenSyllableJudgedOnWholeWord()
    {
        // '무지개' — 원형으로 보면 금칙어 '개'가 든다(옛 절단 '무지'는 그것을 감춰 '무지담'을 첫 자리에 앉혔다). '조화' → '화' 와 같은 안내
        var plain = await new CompanyNamingEngine().GenerateAsync("pet", Array.Empty<string>(), "warm", "all", 0, 12);
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { "무지개" }, "warm", "all", 0, 12);
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains("무지", StringComparison.Ordinal));
        var notice = Assert.Single(r.KeywordNotices);
        Assert.Contains("'개'", notice, StringComparison.Ordinal);
        Assert.Contains("키워드 전체를 쓰지 않았어요", notice, StringComparison.Ordinal);
        Assert.Equal(plain.Candidates.Select(c => c.Name), r.Candidates.Select(c => c.Name));
    }
}

/// <summary>POST /api/v1/recommendations/rare-surname — 출생 시각을 읽고 음절별 한자·종합 점수를 싣는다(Program.cs 그대로 띄움)</summary>
public class RareSurnameApiFix1127Tests : IClassFixture<RateLimitAppFactory>
{
    private readonly RateLimitAppFactory _factory;
    public RareSurnameApiFix1127Tests(RateLimitAppFactory factory) => _factory = factory;

    [Fact]
    public async Task RareSurname_Response_HasFinalScoreAndHanjaBySyllable_UsingBirthTime()
    {
        HanjaData.LoadExternalData();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.201");
        var res = await client.PostAsJsonAsync("/api/v1/recommendations/rare-surname", new
        {
            lastName = "남궁", birthDate = "2025-03-02", birthTime = "23:40", gender = "Female", tone = "Soft", count = 5,
        });
        Assert.Equal(200, (int)res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var candidates = doc.RootElement.GetProperty("candidates");
        Assert.Equal(5, candidates.GetArrayLength());

        var scoring = new ScoringService(new AestheticEngine(),
            new HarmonyEngine(new SajuCalculationService(), new YongshinCalculationService()), new RarityScoringEngine());
        foreach (var c in candidates.EnumerateArray())
        {
            var name = c.GetProperty("name").GetString()!;
            var bySyllable = c.GetProperty("hanjaOptionsBySyllable");
            Assert.Equal(name.Length, bySyllable.GetArrayLength());
            var first = bySyllable[0].GetProperty("options")[0];
            Assert.False(string.IsNullOrEmpty(first.GetProperty("char").GetString()));
            Assert.True(first.TryGetProperty("gloss", out _));
            Assert.Equal(name[0].ToString(), bySyllable[0].GetProperty("syllable").GetString());
            Assert.True(c.GetProperty("hanjaOptions").GetArrayLength() > 0); // 옛 평평한 목록도 그대로

            // 출생 시각 23:40 을 그대로 썼다(옛 컨트롤러는 BirthTime 을 읽지 않았다) — /evaluate 와 같은 값
            var expected = await scoring.EvaluateAsync(name, "남궁", new DateTime(2025, 3, 2), "female", "soft", new TimeSpan(23, 40, 0));
            Assert.Equal(expected.FinalScore, c.GetProperty("finalScore").GetInt32());
            Assert.Equal(expected.HarmonyScore, c.GetProperty("birthHarmonyScore").GetInt32());
        }
    }
}
