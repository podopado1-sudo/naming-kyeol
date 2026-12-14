using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-14 사용자 결정('이거 진행') — 3글자 폴백 넷째 판(nq1214)에서 '성씨가 붙어야 생겨 성 경계 몫'으로 남긴 목록:
///  · 막는 성 경계 15쌍 — 피 + 바다·바람·보라, 도/사 + 라온('돌아온'·'살아온'), 안 + 아라, 배 + 채운, 방 + 광, 지 + 하철, 남 + 근, 변 + 덕, 구 + 충, 소 + 인, 오 + 덕,
///    마 + 누리 [마누라와 한 소리 차이]
///  · 주의만 둘 4쌍 — 주/함 + 정(정X 실명이 많다)·노 + 인·성 + 형(중립 낱말 × 흔한 첫 음절 — 반박 검토로 막기에서 내림)
///  · 성명 전체 2 — 이상형·이태원
///  · 세 글자 이상만 막는 알려진 성명 — 박 + 나래X·김/이 + 건희X(두 글자 박나래·김건희·이건희는 12/08 결정 9-4 그대로 막지 않는다)
///  · 같은 날 둘째 결정('추천대로'): 대통령·악명 인물 성명으로 시작하는 세 글자(박 + 정희X)도 막고, 성명 전체 표의 세 글자 꼴(이 + 태원X·소 + 원지X — 규칙),
///    성명 전체 소형선·소원지 + 반박 검토의 같은 기준 이용원·연수원·경유지·경주용, 성 경계 노 + 안X '노안'. 이원용 [≈ 이완용]은 두지 않는다(9-4 — 그 인물과 같은 성명만)
///  · 같은 날 셋째 결정('추천대로' — 저녁 점검 review1214): 노 + 한X '노한'(怒한 — 추한·탁한 꼴), 경 + 솔X '경솔'(輕率), 제갈 + 봄이X [제갈보미 — '갈보'](소리 항목, 연음형만)
///  · 두지 않음 — 차 + 가온 [차가온 ≈ 차가운](놀림이 약하고 가온 9,207명), 하 + 마루는 이미 (하, 마) '하마'가 막고 있었다(덤프 0줄)
/// 기대값은 검사 대상 표를 읽지 않고 손으로 적는다. 이름 예는 2026-12-14 덤프(8bad749 — 둘째 결정은 9b1d1dc)에 나온 것과 같은 꼴의 예방 예다.
/// </summary>
public class SurnameBoundary1214Tests
{
    private readonly ExplanationEngine _explanation = new();

    public SurnameBoundary1214Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    [Theory]
    [InlineData("피", "바다별")] [InlineData("피", "바다솔")] [InlineData("피", "바람준")] [InlineData("피", "바람규")] [InlineData("피", "보라")]
    [InlineData("도", "라온")] [InlineData("도", "라온하")] [InlineData("사", "라온")] [InlineData("사", "라온빛")]
    [InlineData("안", "아라")] [InlineData("안", "아라별")] [InlineData("배", "채운")] [InlineData("배", "채운시")]
    [InlineData("방", "광수")] [InlineData("지", "하철수")] [InlineData("지", "하철민")]
    [InlineData("남", "근우")] [InlineData("변", "덕수")] [InlineData("구", "충현")] [InlineData("소", "인환")] [InlineData("소", "인태소")]
    [InlineData("오", "덕희")] [InlineData("마", "누리서")] [InlineData("마", "누리")]
    [InlineData("노", "안호규")] [InlineData("노", "안세건")] [InlineData("노", "안나")] // 둘째 결정 — 老顔 '노안'(3글자 한자 노+안호규 28위)
    [InlineData("하", "마루")] [InlineData("하", "마루별")] // (하, 마) '하마' — 전부터
    // 셋째 결정 — 노한주(smart standard Top Pick)·노한이룸·경솔바람·경솔하늘·제갈봄이슬·제갈봄이
    [InlineData("노", "한주")] [InlineData("노", "한이룸")] [InlineData("노", "한결")] [InlineData("경", "솔바람")] [InlineData("경", "솔하늘")] [InlineData("경", "솔")]
    [InlineData("제갈", "봄이슬")] [InlineData("제갈", "봄이")]
    public void NewPairs_Blocked(string lastName, string name)
    {
        Assert.Equal("surname-boundary", NamingPrinciples.SurnameWordRejectReason(lastName, name));
        Assert.NotNull(NamingPrinciples.SurnameRejectReason(lastName, name));
    }

    [Theory]
    // 같은 이름은 다른 성에서 그대로 — 막는 것은 그 성과 이어 읽을 때뿐
    [InlineData("김", "바다솔")] [InlineData("김", "라온")] [InlineData("박", "라온하")] [InlineData("이", "아라")] [InlineData("김", "채운")]
    [InlineData("김", "인우")] [InlineData("김", "광수")] [InlineData("김", "근우")] [InlineData("김", "덕수")] [InlineData("김", "인환")]
    [InlineData("김", "형준")] [InlineData("김", "누리")] [InlineData("김", "가온")] [InlineData("박", "나래")] [InlineData("최", "나래솔")]
    // 앞부분이 다르면 그대로 — 피 + 보람(보라 아님)·도 + 라희·차 + 가은·마 + 루
    [InlineData("피", "보람")] [InlineData("도", "라희")] [InlineData("차", "가은")] [InlineData("마", "루리")]
    // 주의만 두는 쌍(아래)과 두지 않은 차 + 가온은 막지 않는다
    [InlineData("노", "인우")] [InlineData("노", "인호규")] [InlineData("성", "형준")] [InlineData("주", "정우")] [InlineData("함", "정민")]
    [InlineData("차", "가온")] [InlineData("차", "가온서")]
    // 둘째 결정의 새 표도 성이 다르면 그대로
    [InlineData("김", "태원수")] [InlineData("박", "형선")] [InlineData("김", "원지")] [InlineData("최", "정희윤")] [InlineData("김", "안호규")] [InlineData("김", "용원")]
    // 두지 않은 이원용 [≈ 이완용] — 성명 완전 일치 표는 그 인물과 같은 성명만(9-4), 이윤용도 그대로
    [InlineData("이", "원용")] [InlineData("이", "윤용")]
    // 셋째 결정의 쌍도 성·앞부분이 다르면 그대로 — 노 + 하X(탁 + 하 와 같은 기준)·김 + 한주·김 + 솔바람·제갈 + 봄나래(연음이 없다)·남궁 + 봄이슬(갈보 소리가 없다)
    [InlineData("노", "하윤")] [InlineData("노", "해인")] [InlineData("김", "한주")] [InlineData("김", "솔바람")] [InlineData("경", "소율")]
    [InlineData("제갈", "봄나래")] [InlineData("남궁", "봄이슬")] [InlineData("김", "봄이슬")]
    public void SameNames_OtherSurnamesOrPrefixes_Pass(string lastName, string name)
        => Assert.Null(NamingPrinciples.SurnameWordRejectReason(lastName, name));

    [Fact]
    public void RequiredChar_UserPickedFirstSyllable_PairNotApplied()
    {
        // 필수 글자에서 이름 첫 음절을 사용자가 고르면 그 경계는 사용자의 선택이다(결정표 R5 — 이 + 별 '이별')
        Assert.Null(SurnameBoundaryData.BoundaryWordFor("남", "근우", fixedIndex: 0));
        Assert.Equal("남근", SurnameBoundaryData.BoundaryWordFor("남", "근우", fixedIndex: 1)?.Reading);
        Assert.Null(SurnameBoundaryData.BoundaryCautionFor("노", "인우", fixedIndex: 0));
    }

    [Theory]
    [InlineData("주", "정우", "주정")]
    [InlineData("주", "정민", "주정")]
    [InlineData("함", "정우", "함정")]
    [InlineData("노", "인우", "노인")]
    [InlineData("노", "인서", "노인")]
    [InlineData("성", "형준", "성형")]
    [InlineData("성", "형우", "성형")]
    public async Task Cautions_1214_NotBlockedButOnCard(string lastName, string name, string reading)
    {
        Assert.Null(NamingPrinciples.SurnameWordRejectReason(lastName, name));
        Assert.Equal(reading, SurnameBoundaryData.BoundaryCautionFor(lastName, name)?.Reading);
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.Contains($"성 경계 — 성씨와 이어 읽으면 '{reading}'으로 들릴 수 있음", ex.Cautions);
        // 첫 음절이 흔한 실명이라 막지 않는다 — 정우·정민·인우·인서·형준·형우 모두 출생 1,000명 이상
        Assert.True(NameGenderData.NameCounts(name, 1) is { } c && c.m + c.f > 1000);
    }

    [Theory]
    [InlineData("이", "상형")]
    [InlineData("이", "태원")]
    [InlineData("지", "하철")] // 성명 전체 표가 먼저 — 세 글자(지 + 하철X)는 위 성 경계 쌍
    [InlineData("이", "태리")] // 같은 날 앞서 넣은 성명 — 세 글자 꼴(이 + 태리X)은 아래 앞부분 규칙
    // 둘째 결정: 성명 전체가 낱말(소형선 小型船·소원지 所願紙) + 반박 검토의 같은 기준(이용원 理容院·연수원 硏修院·경유지 經由地·경주용 競走用)
    [InlineData("소", "형선")] [InlineData("소", "원지")] [InlineData("이", "용원")] [InlineData("연", "수원")] [InlineData("경", "유지")] [InlineData("경", "주용")]
    public void FullNameWords_Blocked_EvenWhenUserPicksTheSyllable(string lastName, string name)
    {
        foreach (var g in new string?[] { "male", "female", "none", null })
            Assert.Equal("full-name-word", NamingPrinciples.SurnameWordRejectReason(lastName, name, gender: g));
        Assert.Equal("full-name-word", NamingPrinciples.SurnameWordRejectReason(lastName, name, fixedIndex: 0));
        // 필수 글자 엔진의 완성 이름 관문 — 사용자가 첫 음절을 골라도 성명 전체 표는 막는다
        Assert.NotNull(NamingPrinciples.CompletedNameRejectReason(lastName, name, "none", fixedIndex: 0));
        foreach (var s in new[] { "김", "박", "최" })
            Assert.Null(NamingPrinciples.SurnameWordRejectReason(s, name));
    }

    [Theory]
    [InlineData("박", "나래솔")] [InlineData("박", "나래윤")] [InlineData("박", "나래빛")]
    [InlineData("김", "건희윤")] [InlineData("이", "건희샘")] [InlineData("이", "건희준")]
    // 둘째 결정 — 대통령·악명 인물 성명(성명 완전 일치 표)으로 시작하는 세 글자(dump-gen 0줄, 3글자 50개 격자 박 + 정희강·정희동 3줄)
    [InlineData("박", "정희윤")] [InlineData("김", "정은솔")] [InlineData("노", "무현수")] [InlineData("이", "완용준")] [InlineData("박", "정희강")]
    public void KnownFullName_ThreeSyllables_Blocked(string lastName, string name)
        => Assert.Equal("full-name-prefix", NamingPrinciples.SurnameWordRejectReason(lastName, name));

    [Theory]
    // 둘째 결정 — 성명 전체 표(성별 무관 항목)로 시작하는 세 글자(3글자 50개 격자 소·유 + 원지세 25·27위, 이 + 상형은 50위)
    [InlineData("이", "태원수")] [InlineData("이", "태리아")] [InlineData("이", "상형은")] [InlineData("소", "원지세")] [InlineData("유", "원지세")] [InlineData("최", "대한솔")]
    public void FullNameWord_ThreeSyllables_Blocked(string lastName, string name)
    {
        foreach (var g in new string?[] { "male", "female", "none", null })
            Assert.Equal("full-name-word-prefix", NamingPrinciples.SurnameWordRejectReason(lastName, name, gender: g));
        foreach (var s in new[] { "김", "박" })
            Assert.Null(NamingPrinciples.SurnameWordRejectReason(s, name));
    }

    [Fact]
    public void FullNameWord_ThreeSyllables_GenderOnlyEntry_OnlyThatGender()
    {
        // 남성미 는 여아 요청에서만 막는 성명(성명 전체 표 값 female) — 세 글자 꼴도 같은 성별에서만
        Assert.Equal("full-name-word-prefix", NamingPrinciples.SurnameWordRejectReason("남", "성미아", gender: "female"));
        Assert.Null(NamingPrinciples.SurnameWordRejectReason("남", "성미아", gender: "male"));
        Assert.Null(NamingPrinciples.SurnameWordRejectReason("남", "성미아", gender: "none"));
        // 성 경계 쌍이 먼저 — 지 + 하철X 는 사용자가 정한 쌍(지, 하철)의 사유
        Assert.Equal("surname-boundary", NamingPrinciples.SurnameWordRejectReason("지", "하철수"));
    }

    [Theory]
    // 12/08 결정 9-4 — 대통령 밖 인물의 두 글자 성명은 막지 않는다(건희 5,167명·나래 957명). 필수 글자에서 '건'·'나'를 골라도 그대로
    [InlineData("김", "건희")]
    [InlineData("이", "건희")]
    [InlineData("박", "나래")]
    public void KnownFullName_TwoSyllables_StillAllowed(string lastName, string name)
    {
        Assert.Null(NamingPrinciples.SurnameWordRejectReason(lastName, name));
        Assert.Null(NamingPrinciples.SurnameWordRejectReason(lastName, name, fixedIndex: 0));
        Assert.DoesNotContain(lastName + name, SurnameBoundaryData.FullNameBlock);
    }

    [Theory]
    [InlineData("피", "바다|바람|보라")] [InlineData("도", "라온")] [InlineData("사", "라온")] [InlineData("안", "아라")] [InlineData("배", "채운")]
    [InlineData("소", "인")] [InlineData("마", "누리")] [InlineData("박", "나래")]
    public async Task ThreeSyllable_AllTypes_NoBlockedStart_StillThirty(string lastName, string prefixes)
    {
        var heads = prefixes.Split('|');
        var engine = new ThreeSyllableEngine();
        foreach (var g in new[] { "male", "female", "none" })
            foreach (var tone in new[] { "neutral", "soft", "strong" })
                foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                {
                    var list = await engine.GenerateCandidatesAsync(lastName, g, tone, type, 30);
                    Assert.Equal(30, list.Count);
                    Assert.DoesNotContain(list, c => heads.Any(h => c.Name.StartsWith(h, StringComparison.Ordinal)));
                }
    }

    [Theory]
    [InlineData("도", "라온")] [InlineData("사", "라온")] [InlineData("안", "아라")] [InlineData("마", "누리")]
    public async Task PureKorean_NoBlockedStart(string lastName, string prefix)
    {
        var engine = new PureKoreanNameEngine();
        foreach (var g in new[] { "male", "female", "none" })
            foreach (var tone in new[] { "neutral", "soft", "strong" })
            {
                var list = await engine.GenerateCandidatesAsync(lastName, g, tone, 30);
                Assert.NotEmpty(list);
                Assert.DoesNotContain(list, c => c.Name.StartsWith(prefix, StringComparison.Ordinal));
            }
    }
}
