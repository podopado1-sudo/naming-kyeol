using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Tools;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-14 사용자 결정('진행해') — 추천 순서 세 규칙(nq1211) 최종 검토에서 드러난 이름 막기:
///  · 성명 둘 — 정남규(연쇄 살인범 성명, FullNameBlock)·이태리(나라 이름, FullNameWords). 규칙 3 이 옛 1위(우정·인하)를 1위 자리에서 빼며 2위였던 이 성명이 1위로 올라왔다.
///  · 3글자 조합 폴백에서 낱말로 먼저 읽히는 이름(아래 3글자 절).
/// 입력은 지어낸 값이다. 기대값은 검사 대상 표를 읽지 않고 손으로 적는다.
/// </summary>
public class NameQuality1214Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public NameQuality1214Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ═══════════════════════════════════════════════════════════════
    // 성명 둘
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void FullNames_Blocked_OnlyWithThatSurname()
    {
        Assert.Equal("full-name-block", NamingPrinciples.SurnameRejectReason("정", "남규"));
        foreach (var g in new string?[] { "male", "female", "none", null })
            Assert.Equal("full-name-word", NamingPrinciples.SurnameRejectReason("이", "태리", gender: g));
        // 이름만으로는 막지 않는다 — 남규(남 287명)·태리(여 1,336명)는 다른 성에서 그대로
        Assert.True((NameGenderData.NameCounts("남규", 1)?.m ?? 0) > 200);
        Assert.True((NameGenderData.NameCounts("태리", 1)?.f ?? 0) > 1000);
        foreach (var s in new[] { "김", "박", "최", "강" })
        {
            Assert.Null(NamingPrinciples.SurnameRejectReason(s, "남규"));
            Assert.Null(NamingPrinciples.SurnameRejectReason(s, "태리"));
        }
    }

    private SmartRecommendationService Smart()
    {
        var pool = new NamePoolEngine(_saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var rec = new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(),
            parent, new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(_saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        return new SmartRecommendationService(rec, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new RareSurnameEngine(), parent, twin, new RequiredCharEngine(_saju), new DualNameEngine(_saju, _yongshin));
    }

    [Theory]
    // nq1211 측정에서 이 성명이 1위(Top Pick)였던 호출 — 정 + 남아 soft(楠珪), 이 + 여아 strong(泰理)
    [InlineData("정", "male", "soft", "2025-05-13", "남규")]
    [InlineData("정", "male", "soft", "2025-07-03", "남규")]
    [InlineData("이", "female", "strong", "2022-05-24", "태리")]
    [InlineData("이", "female", "strong", "2023-05-21", "태리")]
    [InlineData("이", "female", "strong", "2023-06-16", "태리")]
    public async Task Smart_ThoseCalls_NoLongerShowTheName(string surname, string gender, string tone, string birthDate, string name)
    {
        var r = await Smart().GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
            { LastName = surname, Gender = gender, Tone = tone, BirthDate = birthDate, IncludeCreative = false });
        Assert.NotNull(r.TopPick);
        Assert.NotEqual(name, r.TopPick!.Candidate.Name);
        foreach (var cat in r.Categories)
            Assert.DoesNotContain(cat.Names, c => c.Name == name);
        var standard = r.Categories.Single(c => c.Type == "standard");
        Assert.Equal(10, standard.Names.Count);
    }

    // ═══════════════════════════════════════════════════════════════
    // 3글자 조합 폴백 — 넷째 판(50개 요청 격자의 폴백 이름 1,191개를 판정·반박 검토한 것)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>사용자가 짚은 예와 판정에서 막기로 한 이름 가운데 30개 보기에 나왔던 것(10개 보기 하루세·새벽호·마루호·나래호·다울호·미르호 포함) — 손 목록</summary>
    private static readonly string[] BlockedFallbackNames =
    {
        "바다리", "누리용", "나래용", "하리용", "미르용", "보라지", "바람세", "가을시", "푸른소", "하중광", "하중빈", "희태중", "원중수",
        "하루세", "새벽호", "마루호", "나래호", "다울호", "미르호", "바다호", "누리호", "푸른호", "라온호", "바람호", "가온호",
        "나래형", "가온형", "누리형", "가온중", "건희샘", "하늘소", "소담하", "새벽울", "유창혜", "채운건", "원하건", "채운지", "푸른지", "푸른건",
        "형중수", "명세형", "명세건", "원하중", "명재형", "준하충", "새벽충", "새벽동", "소담련",
        // 둘째 훑기(빈자리를 채우려 올라온 118개에서 막은 것)
        "윤창중", "인중결", "다울울", "채운련",
        // 같은 날 둘째 결정('추천대로' — 판정이 갈려 둔 것): 창 '소태'·이름째 수혜중·수복중 — 이 줄은 50개 요청 기준(30개 보기 안은 유소태뿐 — 25~28위).
        // 50개 요청 격자 용소태 88·유소태 56·수복중 28·수혜중 14·미소태 1. 격자에 나오지 않는 영소태는 ThreeSyllableNameQualityTests 손 사례
        "유소태", "용소태", "미소태", "수혜중", "수복중",
        // 같은 날 셋째 결정(저녁 점검): 이름째 누리시('누리시다') — 50개 요청 격자 30개 보기 46줄(최고 15위)
        "누리시",
        // 같은 날 넷째 결정(운영 확인 뒤): 같은 '누리-' 활용형 누리지('누리지 못한') — 30개 보기 43줄(누리시를 막은 뒤 든 39 + 전부터 4 · 최고 27위)
        "누리지",
    };

    [Fact]
    public async Task ThreeSyllable_AllSurnames_ThirtyFull_BlockedNamesAbsent()
    {
        var surnames = GenerationDump.AllSurnames.ToList();
        Assert.Equal(89, surnames.Count);
        var engine = new ThreeSyllableEngine();
        var blocked = BlockedFallbackNames.ToHashSet(StringComparer.Ordinal);
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        int calls = 0;
        async Task Run(string s)
        {
            foreach (var g in new[] { "male", "female", "none" })
                foreach (var tone in new[] { "neutral", "soft", "strong" })
                    foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                    {
                        var thirty = await engine.GenerateCandidatesAsync(s, g, tone, type, 30);
                        if (thirty.Count != 30) problems.Add($"{s}/{g}/{tone}/{type}: 30개 요청에 {thirty.Count}개");
                        foreach (var c in await engine.GenerateCandidatesAsync(s, g, tone, type, 50))
                            if (blocked.Contains(c.Name)) problems.Add($"{s}/{g}/{tone}/{type}: {c.Name}");
                        Interlocked.Increment(ref calls);
                    }
        }
        await Run(surnames[0]);
        await Parallel.ForEachAsync(surnames.Skip(1), new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (s, _) => await Run(s));
        Assert.Equal(89 * 27, calls);
        Assert.True(problems.IsEmpty, string.Join("\n", problems.Take(40)));
    }
}
