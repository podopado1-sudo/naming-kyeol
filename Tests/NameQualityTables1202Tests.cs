using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-02 이름 품질 결정('추천대로' — 인계 12/01 '정해 주실 것') 가운데 표 갈래:
/// 유린(蹂躪) 부정 표 · 순우리말 '나을' 삭제 · 정 + 해진 성명 전체 표 · 탁 + 한X 성 경계(탁 + 하X 는 막지 않음) · 3글자 조합 폴백의 '성 + 실명' 꼴.
/// 기대값은 관문 함수를 다시 쓰지 않고 출생 통계 원자료·dump-gen 격자 목록·손 사례로 따로 센다. 입력은 모두 지어낸 값(성, 2025-03-02).
/// </summary>
public class NameQualityTables1202Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private static readonly string[] Genders = { "none", "male", "female" };

    public NameQualityTables1202Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    /// <summary>출생 통계 원자료의 남 + 여(통계에 없으면 0) — 엔진의 문턱 판정과 따로 센다.</summary>
    private static long Births(string name) => NameGenderData.NameCounts(name, minTotal: 1) is { } n ? n.m + n.f : 0;

    // ═══════════════════════════════════════════════════════════════
    // 유린(蹂躪) — 부정 낱말은 실명 수와 무관(유아 398·영아 284 선례)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Yurin_IsNegativeWord_DespiteRealNameCount()
    {
        Assert.Contains("유린", ForbiddenWordData.GeneratedNegativeOrKinshipWords);
        Assert.DoesNotContain("유린", ForbiddenWordData.GeneratedEverydayNouns); // 중립 표는 실명 10명 미만만
        Assert.Equal(408, Births("유린"));                                       // 12/01 덤프 real 값 — 낱말로 먼저 읽히는 말 줄(10~350) 밖이라 부정 묶음에 둔다
        Assert.Equal("word-name", NamingPrinciples.WordNameRejectReason("유린"));
        Assert.Equal("word-name", NamingPrinciples.CommonRejectReason("김", "유린"));
        Assert.Equal("word-name", ThreeSyllableEngine.WordNameReason("유린"));
    }

    [Fact]
    public async Task Yurin_GoneFromCreativeAndRequiredChar()
    {
        // 12/01 덤프: 창의 이·최·장 여아 1위(창의 66줄), 필수 글자 '유' 첫·'린' 끝(72줄). 두음 꼴 류린(실명 10명 미만)도 함께 빠진다
        var creative = new CreativeNamingEngine();
        foreach (var s in new[] { "이", "최", "장", "차" })
            foreach (var g in Genders)
                Assert.DoesNotContain(await creative.GenerateCandidatesAsync(s, g, "neutral", 50), c => c.Name == "유린");

        var required = new RequiredCharEngine(new SajuCalculationService());
        foreach (var (ch, pos) in new[] { ("유", "first"), ("린", "last"), ("류", "first"), ("유", "any"), ("린", "any") })
            foreach (var g in Genders)
                Assert.DoesNotContain(await required.GenerateCandidatesAsync("김", ch, pos, Birth, g, "neutral"), c => c.Name is "유린" or "류린");
    }

    // ═══════════════════════════════════════════════════════════════
    // 순우리말 '나을' — '낫다' 활용형(출생 24명), 사전에서 지움
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task PureKorean_Naeul_RemovedFromDictionaryAndOutput()
    {
        Assert.False(PureKoreanNameEngine.IsDictionaryName("나을"));
        Assert.DoesNotContain(PureKoreanNameEngine.DictionaryEntries, e => e.Name == "나을");
        Assert.Equal(24, Births("나을"));
        // 12/01 덤프: 순우리말 탭 최고 2위(여아·무관 — 김·이·박 …). 지운 뒤 같은 자리를 다른 사전 이름이 채운다(30개 그대로)
        var engine = new PureKoreanNameEngine();
        foreach (var s in new[] { "김", "이", "박" })
            foreach (var g in Genders)
                foreach (var tone in new[] { "neutral", "soft" })
                {
                    var list = await engine.GenerateCandidatesAsync(s, g, tone, 30);
                    Assert.DoesNotContain(list, c => c.Name == "나을");
                    Assert.Equal(30, list.Count);
                }
    }

    // ═══════════════════════════════════════════════════════════════
    // 성명 전체 '정해진'·성 경계 '탁한' (탁 + 하X 는 막지 않는다)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("정", "해진", "full-name-word")]   // '정해진'(정하다 관형형) — 성명으로만
    [InlineData("박", "해진", null)]               // 해진 697명은 다른 성에서 그대로
    [InlineData("정", "해인", null)]               // 정 + 해X 를 통째로 막지 않는다
    [InlineData("정", "해원", null)]
    [InlineData("탁", "한주", "surname-boundary")] // '탁한'(탁하다 관형형) — 12/01 표에 이미 있다(확인)
    [InlineData("탁", "한별", "surname-boundary")]
    [InlineData("탁", "하주", null)]               // 탁 + 하X '탁하'는 낱말을 이루지 않는다(11/27 결정)
    [InlineData("탁", "하늘", null)]
    [InlineData("탁", "하서", null)]
    public void FullNameAndBoundary_HandCases(string lastName, string name, string? expected)
    {
        Assert.Equal(expected, NamingPrinciples.SurnameRejectReason(lastName, name));
        // 성별·완성 이름 관문(쌍둥이·필수 글자·희귀 성씨)도 같은 표를 본다
        if (expected != null)
            foreach (var g in new[] { "male", "female" })
                Assert.Equal(expected, NamingPrinciples.CompletedNameRejectReason(lastName, name, g));
    }

    [Fact]
    public void FullNameTable_HasJeongHaejin_Unconditional()
    {
        Assert.True(SurnameBoundaryData.FullNameWords.TryGetValue("정해진", out var only));
        Assert.Null(only); // 성별 한정 아님
        Assert.Contains(SurnameBoundaryData.SurnameBoundaryWords, w => w.Surname == "탁" && w.Prefix == "한" && w.Reading == "탁한");
        Assert.DoesNotContain(SurnameBoundaryData.SurnameBoundaryWords, w => w.Surname == "탁" && w.Prefix == "하");
        Assert.DoesNotContain(SurnameBoundaryData.SurnameBoundaryCautions, w => w.Surname == "탁" && w.Prefix == "하");
    }

    // ═══════════════════════════════════════════════════════════════
    // 3글자 조합 폴백 — '성 + 실명' 꼴(원태호·유소혜). 큐레이션은 손으로 고른 이름이라 그대로
    // ═══════════════════════════════════════════════════════════════

    /// <summary>dump-gen 격자의 외자 성(흔한 65 + 희귀 17) — 큐레이션 한자 절 검사(Curated_HanjaSection_NoDumpGridSurnamePlusRealName)와 같은 목록.</summary>
    private static HashSet<char> GridSurnames() =>
        NameForm.Api.Tools.GenerationDump.AllSurnames.Where(s => s.Length == 1).Select(s => s[0]).ToHashSet();

    [Fact]
    public void SurnameLikeFirstSyllables_SameAsDumpGrid()
    {
        var grid = GridSurnames();
        Assert.Equal(82, grid.Count);
        Assert.True(grid.SetEquals(ThreeSyllableEngine.SurnameLikeFirstSyllables),
            "엔진 목록과 dump-gen 격자가 다르다 — 엔진에만: " + string.Join("", ThreeSyllableEngine.SurnameLikeFirstSyllables.Except(grid))
            + " · 격자에만: " + string.Join("", grid.Except(ThreeSyllableEngine.SurnameLikeFirstSyllables)));
        Assert.Equal(100, ThreeSyllableEngine.SurnamePlusRealNameMinBirths);
        // 성씨 대표 한자 표의 드문 성(태·호·아·미·인)은 이 목록 밖이다 — 이름 첫 음절로 더 흔해 '아라 + 혜'·'미나 + 혜'까지 잡게 된다
        foreach (var c in "태호아미인") Assert.DoesNotContain(c, ThreeSyllableEngine.SurnameLikeFirstSyllables);
    }

    [Theory]
    // 12/01 덤프 폴백 307줄(한자 277·혼합 30)의 여덟 이름 — 뒤 두 글자 실명 수.
    // 셋째 칸 = FallbackRejectReason 의 결과(첫 규칙 하나) — 2026-12-14 넷째 판의 규칙이 성 + 실명 꼴보다 앞에 있어 채운호는 그쪽 이유로 막힌다
    [InlineData("원태호", true, "surname-plus-real-name")] // 태호 3,313
    [InlineData("안태호", true, "surname-plus-real-name")]
    [InlineData("유소혜", true, "surname-plus-real-name")] // 소혜 303
    [InlineData("유승혜", true, "surname-plus-real-name")] // 승혜 504
    [InlineData("채운호", true, "korean-prefix-tail")]     // 운호 123 — 혼합(채운 + 호). 넷째 판 '순우리말 조각 + 호'(~호 號)가 먼저 잡는다
    [InlineData("유건태", true, "surname-plus-real-name")] // 건태 129
    [InlineData("원태미", true, "surname-plus-real-name")] // 태미 133
    [InlineData("용규태", true, "surname-plus-real-name")] // 규태 724 — 용은 격자의 희귀 성
    // 지나가는 것: 뒤 두 글자가 실명 100명 미만, 첫 음절이 격자 밖(태·호·영·규), 실명이 앞 두 글자
    [InlineData("유강태", false, null)]                     // 강태 32
    [InlineData("유창혜", false, "excluded-name")]          // 창혜 0 — 이 규칙은 지나가고, 넷째 판 이름째 표(유창혜 '유창해')가 막는다
    [InlineData("호승태", false, null)]                     // 호(扈)는 격자 밖
    [InlineData("태용규", false, null)]
    [InlineData("영소혜", false, null)]
    [InlineData("태호규", false, null)]                     // 태호 + 규 — 다른 꼴
    [InlineData("누리주", false, null)]
    public void FallbackRejectReason_SurnamePlusRealName(string name, bool readsAsSurnamePlusRealName, string? expectedReason)
    {
        Assert.Equal(readsAsSurnamePlusRealName, ThreeSyllableEngine.ReadsAsSurnamePlusRealName(name));
        Assert.Equal(expectedReason, ThreeSyllableEngine.FallbackRejectReason(name));
        // 기대값 따로 세기 — 첫 음절이 격자 외자 성이고 뒤 두 글자 출생 100명 이상
        Assert.Equal(readsAsSurnamePlusRealName, GridSurnames().Contains(name[0]) && Births(name[1..]) >= 100);
    }

    [Fact]
    public async Task Fallback_Grid_NoSurnamePlusRealName_CuratedKept_ThirtyFilled()
    {
        var grid = GridSurnames();
        var curated = ThreeSyllableCuratedLoader.Entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var engine = new ThreeSyllableEngine();
        var bad = new List<string>();
        var curatedKept = new HashSet<string>(StringComparer.Ordinal);
        int fallbackRows = 0;
        // 12/01 덤프에서 그 꼴이 나온 성(원·안·유·채·용) + 흔한 성·복성·희귀 성
        foreach (var s in new[] { "원", "안", "유", "채", "용", "김", "이", "박", "남궁", "봉" })
            foreach (var g in Genders)
                foreach (var tone in new[] { "neutral", "soft", "strong" })
                    foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                    {
                        var thirty = await engine.GenerateCandidatesAsync(s, g, tone, type, 30);
                        if (thirty.Count != 30) bad.Add($"{s}/{g}/{tone}/{type}: 30개 요청에 {thirty.Count}개");
                        foreach (var c in await engine.GenerateCandidatesAsync(s, g, tone, type, 50))
                        {
                            if (curated.Contains(c.Name))
                            {
                                if (grid.Contains(c.Name[0]) && Births(c.Name[1..]) >= 100) curatedKept.Add(c.Name);
                                continue;
                            }
                            fallbackRows++;
                            if (grid.Contains(c.Name[0]) && Births(c.Name[1..]) >= 100)
                                bad.Add($"{s}/{g}/{tone}/{type}: {c.Name}({c.Name[..1]} + {c.Name[1..]} {Births(c.Name[1..])}명)");
                        }
                    }
        Assert.True(fallbackRows > 1000, $"폴백 표본이 적다({fallbackRows}줄)");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct().Take(40)));
        // 큐레이션의 같은 꼴은 손으로 고른 이름이라 남는다(사용자 결정 — 폴백만 막기): 나래윤·도담윤·한이룸(혼합)·한가람·한슬기(순우리말)
        Assert.Contains("나래윤", curatedKept);
        Assert.Contains("한이룸", curatedKept);
        Assert.Contains("한가람", curatedKept);
    }
}
