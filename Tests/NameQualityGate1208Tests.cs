using NameForm.Api.Tools;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 사용자 결정 9-1~9-4(결정-1208 '추천대로') — 놀림·성 경계: 추 + 하X '추하' 막음(탁 + 하X 는 그대로), 염 + 라X '염라' 주의만,
/// 소리(받침 연음) 기준 성 경계 항목(BySound), 성 경계 금칙어의 소리 대조(<see cref="ForbiddenWordData.ForbiddenAcrossSurname"/>), 현직·전직 대통령 성명.
/// 기대 소리·기대 결과는 손으로 적었다(표준 발음법 제13·14항, ㅎ 은 제12항 4). 엔진 9종 출력 ∩ 표 = ∅ 은 <see cref="NameQualityGate1201Tests"/> 가 같은 성을 더해 본다.
/// </summary>
public class NameQualityGate1208Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private readonly SajuCalculationService _saju = new();
    private readonly ExplanationEngine _explanation = new();

    public NameQualityGate1208Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ═══════════════════════════════════════════════════════════════
    // KoreanUtils.Liaison — 손 사례
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("박애새", "바개새")]
    [InlineData("김우식", "기무식")]
    [InlineData("함아름", "하마름")]
    [InlineData("변솔이", "변소리")]   // 이름 안 연음도 한다(성 경계 판정은 호출부가 자리로 가린다)
    [InlineData("임오름", "이모름")]
    [InlineData("임온유", "이모뉴")]   // 받은 음절의 제 받침도 다음 음절로 — 왼쪽부터 한 번 훑는다
    [InlineData("김일연", "기미련")]
    [InlineData("제갈애진", "제가래진")]
    [InlineData("황보진아", "황보지나")]
    [InlineData("닭이", "달기")]       // 겹받침은 뒤 자음만 옮는다
    [InlineData("값이", "갑시")]       // 경음화([갑씨])는 하지 않는다
    [InlineData("않아", "아나")]       // ㄶ — ㅎ 이 떨어지고 ㄴ 이 옮는다(제12항 4)
    [InlineData("싫어", "시러")]       // ㅀ
    [InlineData("좋아", "조아")]       // ㅎ 받침은 떨어진다
    [InlineData("있어", "이써")]       // ㅆ 은 통째로
    [InlineData("강아지", "강아지")]   // ㅇ 받침은 그대로
    [InlineData("박하늘", "박하늘")]   // 다음 첫소리가 ㅇ 이 아니면 그대로(ㅎ 첫소리 약화는 하지 않는다 — 변솔하늘 그대로)
    [InlineData("선우아라", "서누아라")]
    [InlineData("A김아", "A기마")]     // 한글 음절이 아닌 글자는 그대로
    [InlineData("김", "김")]
    [InlineData("", "")]
    public void Liaison_HandCases(string text, string expected)
    {
        Assert.Equal(expected, KoreanUtils.Liaison(text));
        Assert.Equal(expected, NameQualityGate1201Tests.TestLiaison(text)); // 테스트 쪽 규칙도 같은 손 사례를 지난다
    }

    [Fact]
    public void Liaison_SameAsTestRule_OverGridSurnamesAndRealNames()
    {
        // dump-gen 격자 89성 × 출생 10명 이상 실명 — 제품 규칙(번호 표)과 이 테스트의 자모 규칙이 같고 글자 수가 같다
        var names = RealNamesTenPlus();
        Assert.True(names.Count > 5000);
        var diff = new List<string>();
        foreach (var s in GenerationDump.AllSurnames)
            foreach (var n in names)
            {
                var full = s + n;
                var heard = KoreanUtils.Liaison(full);
                if (heard.Length != full.Length || heard != NameQualityGate1201Tests.TestLiaison(full)) diff.Add($"{full} → {heard}");
            }
        Assert.True(diff.Count == 0, string.Join(", ", diff.Take(20)));
    }

    /// <summary>출생 통계 10명 이상 2음절 실명(원자료 — NameGenderData.DistinctiveNames 의 구간을 넓혀 그대로 읽는다).</summary>
    private static List<string> RealNamesTenPlus()
        => NameGenderData.DistinctiveNames(minTotal: 10, maxTotal: long.MaxValue).Select(x => x.name).ToList();

    // ═══════════════════════════════════════════════════════════════
    // 9-3 금칙어 소리 대조 — ForbiddenWordData.ForbiddenAcrossSurname
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("박", "애새", true)]     // [바개새] '개새'
    [InlineData("제갈", "애진", true)]   // [제가래진] '가래'
    [InlineData("김", "우식", true)]     // [기무식] '무식' — 받아들인 대가(실명 우식 74명)
    [InlineData("김", "일연", true)]     // [기미련] '미련'
    [InlineData("변", "택연", true)]     // [변태견] '변태' — 이름 안 연음(택연 → 태견)이 성에 이어져 생긴 말. 표기 '변택'에는 없다
    [InlineData("설", "산이", true)]     // [설사니] '설사'
    [InlineData("박", "어지", true)]     // [바거지] '거지'
    [InlineData("모", "길우", true)]     // [모기루] '모기'
    [InlineData("천", "민수", true)]     // 표기 그대로 '천민'
    [InlineData("박", "애린", false)]    // [바개린]
    [InlineData("함", "아름", false)]    // [하마름] — '하마'는 금칙어가 아니다(소리 기준 성 경계 표가 막는다)
    [InlineData("김", "아린", false)]    // [기마린]
    [InlineData("박", "우린", false)]    // [바구린] — '구린'은 이름 단위 표에만 있다(받침 + 우린은 넣지 않는다)
    [InlineData("이", "밀연", false)]    // [이미련] — 이름 안에서만 생긴 소리는 세지 않는다
    [InlineData("선우", "미숙", false)]  // [서누미숙] — 성 안에서만 생긴 소리, '미숙'은 이름 안 금칙어 검사가 막는다
    [InlineData("박", "우식", false)]    // [바구식]
    [InlineData("이", "우식", false)]
    public void ForbiddenAcrossSurname_ReadsSpellingAndSound(string surname, string name, bool expected)
        => Assert.Equal(expected, ForbiddenWordData.ForbiddenAcrossSurname(surname, name));

    [Fact]
    public void ForbiddenAcrossSurname_SameAsTestRule_OverGridSurnamesAndRealNames()
    {
        // 격자 89성 × 실명(10명 이상)에서 관문 판정이 이 테스트의 따로 쓴 규칙(NameQualityGate1201Tests.BoundaryForbiddenHit)과 같다
        var names = RealNamesTenPlus();
        var diff = new List<string>();
        var heardOnly = new SortedDictionary<string, int>(StringComparer.Ordinal); // 소리로만 걸린 조합 — 금칙어별 수
        foreach (var s in GenerationDump.AllSurnames)
            foreach (var n in names)
            {
                var expected = NameQualityGate1201Tests.BoundaryForbiddenHit(s, n);
                if (ForbiddenWordData.ForbiddenAcrossSurname(s, n) != (expected != null)) diff.Add($"{s}+{n}: {expected}");
                if (expected?.IndexOf('[') is > 0 and var cut) heardOnly[expected[..cut]] = heardOnly.GetValueOrDefault(expected[..cut]) + 1;
            }
        Assert.True(diff.Count == 0, string.Join(", ", diff.Take(20)));
        // 소리로만 걸리는 실명 조합 61개 — 출생 통계 원자료에서 따로 센 값(2026-12-11). 결정 문서의 '62조합'과 다른 하나는 선우 + 미숙이다:
        // 성 안에서만 생긴 소리(서누)라 세지 않고, 그 이름은 이름 안 금칙어('미숙')로 이미 막힌다
        Assert.Equal(new SortedDictionary<string, int>(StringComparer.Ordinal)
            { ["가래"] = 30, ["무식"] = 8, ["미련"] = 8, ["변태"] = 6, ["설사"] = 6, ["모기"] = 3 }, heardOnly);
        Assert.Equal(61, heardOnly.Values.Sum());
    }

    [Fact]
    public async Task AcceptedCost_Usik_DropsWithMieumCodaSurnames()
    {
        // 결정 9-3 이 받아들인 대가: 실명 우식(출생 74명)이 ㅁ 받침 성에서 [X무식]으로 빠진다
        var usik = NameGenderData.NameCounts("우식", minTotal: 10);
        Assert.NotNull(usik);
        Assert.Equal(74, usik!.Value.m + usik.Value.f);
        // 격자 성 가운데 받침이 ㅁ(종성 번호 16)인 외자 성 — 음절 산술로 따로 센다
        var mieum = GenerationDump.AllSurnames.Where(s => s.Length == 1 && (s[0] - 0xAC00) % 28 == 16).ToHashSet();
        Assert.Equal(new HashSet<string> { "김", "임", "심", "남", "엄", "함", "염", "감" }, mieum);
        foreach (var s in GenerationDump.AllSurnames)
            Assert.True(ForbiddenWordData.ForbiddenAcrossSurname(s, "우식") == mieum.Contains(s), s);
        // 필수 글자 김 + '식' 끝 자리 — 12/08 덤프 1위 김우식(사용자가 고른 음절이어도 금칙어 소리는 막는다)
        var engine = new RequiredCharEngine(_saju);
        foreach (var g in new[] { "none", "male" })
        {
            var kim = await engine.GenerateCandidatesAsync("김", "식", "last", Birth, g, "neutral");
            Assert.NotEmpty(kim);
            Assert.DoesNotContain(kim, c => c.Name == "우식");
        }
    }

    [Fact]
    public async Task AcceptedCost_JegalAe_FirstSyllableHasNoCandidates()
    {
        // 결정 9-3 이 받아들인 대가(2026-12-11 반박 검토에서 확인): 성 제갈 + 첫 글자 '애'는 짝이 무엇이든 [제가래X] '가래'라 필수 글자 '첫 글자' 결과가 0개다
        // (기점 무관 43·여 23·남 32개 — 격자 89성 × 독음 489 전수에서 새로 0개가 된 것은 이 세 호출뿐). 금칙어는 고른 음절이어도 막는다 — 표기 금칙어의 천 + '민'(첫) '천민'이 전부터 0개인 것과 같은 규칙이다
        var engine = new RequiredCharEngine(_saju);
        foreach (var (surname, ch) in new[] { ("제갈", "애"), ("천", "민") })
            foreach (var g in new[] { "none", "male", "female" })
                Assert.Empty(await engine.GenerateCandidatesAsync(surname, ch, "first", Birth, g, "neutral"));
        // 끝 자리 '애'는 그대로 나온다(제갈선애 — [제갈서내])
        Assert.NotEmpty(await engine.GenerateCandidatesAsync("제갈", "애", "last", Birth, "female", "neutral"));
    }

    [Theory]
    // 앞부분이 두 음절인 소리 항목 — 끝 음절을 고른 요청에서 [보지]를 만드는 '진'은 엔진이 고른 글자다(2026-12-11 반박 검토: 진우 3위·진아 2위·진영 6위가 그대로 나왔다)
    [InlineData("우", "진우")]
    [InlineData("아", "진아")]
    [InlineData("영", "진영")]
    public async Task RequiredChar_HwangboLastSyllableChosen_NoJinX(string ch, string blocked)
    {
        var engine = new RequiredCharEngine(_saju);
        foreach (var pos in new[] { "last", "any" })
            foreach (var g in new[] { "none", "male", "female" })
            {
                var hwangbo = await engine.GenerateCandidatesAsync("황보", ch, pos, Birth, g, "neutral");
                Assert.NotEmpty(hwangbo);
                Assert.DoesNotContain(hwangbo, c => c.Name == blocked);
            }
        // 성이 다르면 그대로 나온다(이름 자체를 막은 것이 아니다)
        Assert.Contains(await engine.GenerateCandidatesAsync("김", ch, "last", Birth, "none", "neutral"), c => c.Name == blocked);
    }

    [Fact]
    public async Task RequiredChar_HwangboJinChosenFirst_KeepsJinU()
    {
        // 사용자가 첫 글자 '진'을 고르면(황보 집안의 돌림자) 성 경계를 보지 않는다 — 이 + '별'과 같은 원칙
        var engine = new RequiredCharEngine(_saju);
        Assert.Contains(await engine.GenerateCandidatesAsync("황보", "진", "first", Birth, "none", "neutral"), c => c.Name == "진우");
    }

    // ═══════════════════════════════════════════════════════════════
    // 손 사례 — SurnameRejectReason
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    // 9-1 추하 — 탁 + 하X 는 계속 막지 않는다(강도 차이)
    [InlineData("추", "하주", -1, null, "surname-boundary")]
    [InlineData("추", "하늘빈", -1, null, "surname-boundary")]
    [InlineData("추", "하주", 0, null, null)]           // 필수 글자 첫 자리에 사용자가 '하'를 고른 경우
    [InlineData("추", "주하", -1, null, null)]
    [InlineData("탁", "하늘", -1, null, null)]
    [InlineData("탁", "하주", -1, null, null)]
    // 9-2 염라 — 주의만
    [InlineData("염", "라온", -1, null, null)]
    // 9-3 소리 기준 성 경계
    [InlineData("함", "아름", -1, null, "surname-boundary")]  // [하마름]
    [InlineData("함", "아름", 0, null, null)]                 // 사용자가 고른 '아'
    [InlineData("함", "하늘", -1, null, null)]
    [InlineData("임", "오름", -1, null, "surname-boundary")]  // [이모름]
    [InlineData("임", "온유", -1, null, "surname-boundary")]  // [이모뉴]
    [InlineData("임", "하늘", -1, null, null)]
    [InlineData("심", "오름", -1, null, "surname-boundary")]  // [시모름]
    [InlineData("심", "온율", -1, null, "surname-boundary")]  // [시모뉼]
    [InlineData("황보", "진아", -1, null, "surname-boundary")] // [황보지나]
    [InlineData("황보", "진우", -1, null, "surname-boundary")]
    [InlineData("황보", "진영", -1, null, "surname-boundary")]
    [InlineData("황보", "진민", -1, null, null)]               // 연음형만 — '진' 전체는 막지 않는다
    [InlineData("황보", "진아", 0, null, null)]                // 사용자가 고른 '진'(성과 맞닿는 첫 음절)
    [InlineData("황보", "진우", 1, null, "surname-boundary")]  // 끝 '우'를 골랐다 — '진'은 엔진이 고른 글자라 그대로 막는다
    [InlineData("황보", "진아", 1, null, "surname-boundary")]
    [InlineData("황보", "진영", 1, null, "surname-boundary")]
    [InlineData("황보", "선우", 1, null, null)]
    [InlineData("변", "솔이슬", -1, null, "surname-boundary")] // [변소리슬]
    [InlineData("빈", "솔이슬", -1, null, "surname-boundary")]
    [InlineData("변", "솔이", 1, null, "surname-boundary")]   // 끝 '이'를 골랐다
    [InlineData("빈", "솔이", 1, null, "surname-boundary")]
    [InlineData("변", "솔이", 0, null, null)]                // 사용자가 고른 '솔'
    [InlineData("변", "솔하늘", -1, null, null)]
    [InlineData("엄", "이룸", -1, null, null)]                 // [어미룸] — 주의만
    // 9-3 금칙어 소리 대조
    [InlineData("김", "우식", -1, null, "forbidden")]
    [InlineData("김", "우식", 1, null, "forbidden")]           // 사용자가 끝 '식'을 골라도
    [InlineData("박", "우식", -1, null, null)]
    [InlineData("제갈", "애진", -1, null, "forbidden")]
    [InlineData("박", "애새", -1, null, "forbidden")]
    [InlineData("박", "애린", -1, null, null)]
    // 9-3 성명 전체 소리
    [InlineData("박", "아지", -1, null, "full-name-word")]    // [바가지]
    [InlineData("박", "아지", 0, null, "full-name-word")]     // 필수 글자에서 '아'를 골라도 성명 표는 막는다
    [InlineData("조", "용희", -1, null, "full-name-word")]    // [조용히]
    [InlineData("김", "용희", -1, null, null)]
    // 9-4 현직·전직 대통령 성명
    [InlineData("이", "재명", -1, null, "full-name-block")]
    [InlineData("이", "재명", 0, null, "full-name-block")]   // 필수 글자 이+재(첫) 무관 1위였다
    [InlineData("박", "정희", -1, null, "full-name-block")]
    [InlineData("이", "승만", -1, null, "full-name-block")]
    [InlineData("윤", "석열", -1, null, "full-name-block")]
    [InlineData("이", "재민", -1, null, null)]
    [InlineData("김", "재명", -1, null, null)]                // 이름만으로는 막지 않는다(재명 162명)
    [InlineData("김", "건희", -1, null, null)]                // 대통령 가족은 넣지 않는다(결정 9-4)
    public void SurnameRejectReason_Decision1208(string lastName, string name, int fixedIndex, string? gender, string? expected)
        => Assert.Equal(expected, NamingPrinciples.SurnameRejectReason(lastName, name, fixedIndex: fixedIndex, gender: gender));

    [Theory]
    // 2026-12-11 합친 덤프 심사 — 생성 전용 낱말 표(출생 통계에 없는 이름). 사용자가 고른 음절이어도 거른다
    [InlineData("음호", 0)]
    [InlineData("수마", 1)]
    [InlineData("우랑", 0)]
    public void GeneratedWords_Review1211(string name, int fixedIndex)
    {
        Assert.Null(NameGenderData.NameCounts(name));
        Assert.Equal("word-name", NamingPrinciples.WordNameRejectReason(name));
        Assert.True(RequiredCharEngine.IsExcludedName("김", name, fixedIndex));
    }

    [Fact]
    public void FullNameBlock_Presidents_AreTheFourteenHeldOffice()
    {
        // 제1~21대 대통령(권한대행 제외) — 손으로 적은 목록. 악명 인물 11명은 2026-12-01·12-08, 정남규는 2026-12-14 사용자 결정
        var presidents = new[] { "이승만", "윤보선", "박정희", "최규하", "전두환", "노태우", "김영삼", "김대중", "노무현", "이명박", "박근혜", "문재인", "윤석열", "이재명" };
        var notorious = new[] { "김정은", "김정일", "김일성", "이완용", "고유정", "이영학", "정유정", "조주빈", "이은해", "최원종", "최윤종", "정남규" };
        Assert.Equal(presidents.Concat(notorious).ToHashSet(), SurnameBoundaryData.FullNameBlock.ToHashSet());
        Assert.DoesNotContain("김건희", SurnameBoundaryData.FullNameBlock);
    }

    [Theory]
    [InlineData("박", "정희", "full-name-block")]
    [InlineData("함", "아름", "surname-boundary")]
    [InlineData("김", "일연", "forbidden")]
    [InlineData("조", "용희", "full-name-word")]
    public void ParentQualityRejectReason_Decision1208(string lastName, string name, string expected)
        => Assert.Equal(expected, ParentBasedNamingEngine.QualityRejectReason(name, lastName, Array.Empty<string>(), Array.Empty<string>()));

    [Fact]
    public async Task Parent_MotherSurnameJeong_NoParkJeonghui()
    {
        // 12/08 덤프: 박 + 어머니 성 정 + 여아 '어머니 성 + 실명 짝 글자'에 박정희 9줄(18~21위) — 그 자리는 다음 실명으로 채운다
        var engine = new ParentBasedNamingEngine(new NamePoolEngine(_saju), new NameReversalEngine());
        var cands = await engine.GenerateCandidatesAsync("박", "박", "영수", "정", "미경", null, Birth, "female", "neutral");
        Assert.Contains(cands, c => c.Name.StartsWith('정'));
        Assert.DoesNotContain(cands, c => c.Name == "정희");
    }

    [Fact]
    public void BoundaryCaution_YeomRaAndEomI_NotBlockedButOnCard()
    {
        Assert.Equal("염라", SurnameBoundaryData.BoundaryCautionFor("염", "라온")?.Reading);
        Assert.Equal("어미", SurnameBoundaryData.BoundaryCautionFor("엄", "이룸")?.Reading);
        Assert.True(SurnameBoundaryData.BoundaryCautionFor("엄", "이룸")!.Value.BySound);
        Assert.Null(SurnameBoundaryData.BoundaryCautionFor("염", "온라"));
        Assert.Null(SurnameBoundaryData.BoundaryCautionFor("엄", "이룸", fixedIndex: 0)); // 사용자가 고른 '이'
        Assert.Null(SurnameBoundaryData.BoundaryWordFor("염", "라온"));
        Assert.Null(SurnameBoundaryData.BoundaryWordFor("엄", "이룸"));
    }

    [Theory]
    [InlineData("염", "라온", "성 경계 — 성씨와 이어 읽으면 '염라'로 들릴 수 있음")]
    [InlineData("엄", "이룸", "성 경계 — 성씨와 이어 읽으면 '어미'로 들릴 수 있음")]
    public async Task Cautions_Decision1208_OneLine(string lastName, string name, string expected)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.Contains(expected, ex.Cautions);
    }

    [Fact]
    public async Task ThreeSyllable_Chu_NoLongerHaneulbin()
    {
        // 12/08 덤프: 3글자 추 + 하늘빈 4위 → 이제 없다. 탁 + 하X 는 그대로 나올 수 있다(막지 않는다)
        var three = new ThreeSyllableEngine();
        foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
        {
            var chu = await three.GenerateCandidatesAsync("추", "none", "neutral", type, 30);
            Assert.NotEmpty(chu);
            Assert.DoesNotContain(chu, c => c.Name.StartsWith('하'));
        }
    }
}
