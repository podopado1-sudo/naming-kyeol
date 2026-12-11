using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 사용자 결정 9-1·9-2·9-4(결정-1208 '추천대로') — 놀림·성 경계: 추 + 하X '추하' 막음(탁 + 하X 는 그대로), 염 + 라X '염라' 주의만, 현직·전직 대통령 성명 막음.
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

    [Fact]
    public void FullNameBlock_Presidents_AreTheFourteenHeldOffice()
    {
        // 제1~21대 대통령(권한대행 제외) — 손으로 적은 목록. 악명 인물 11명은 2026-12-01·12-08 그대로
        var presidents = new[] { "이승만", "윤보선", "박정희", "최규하", "전두환", "노태우", "김영삼", "김대중", "노무현", "이명박", "박근혜", "문재인", "윤석열", "이재명" };
        var notorious = new[] { "김정은", "김정일", "김일성", "이완용", "고유정", "이영학", "정유정", "조주빈", "이은해", "최원종", "최윤종" };
        Assert.Equal(presidents.Concat(notorious).ToHashSet(), SurnameBoundaryData.FullNameBlock.ToHashSet());
        Assert.DoesNotContain("김건희", SurnameBoundaryData.FullNameBlock);
    }

    [Theory]
    [InlineData("박", "정희", "full-name-block")]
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
    public void BoundaryCaution_YeomRa_NotBlockedButOnCard()
    {
        Assert.Equal("염라", SurnameBoundaryData.BoundaryCautionFor("염", "라온")?.Reading);
        Assert.Null(SurnameBoundaryData.BoundaryCautionFor("염", "온라"));
        Assert.Null(SurnameBoundaryData.BoundaryWordFor("염", "라온"));
    }

    [Theory]
    [InlineData("염", "라온", "성 경계 — 성씨와 이어 읽으면 '염라'로 들릴 수 있음")]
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
