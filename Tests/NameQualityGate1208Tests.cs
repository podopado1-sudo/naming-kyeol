using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 사용자 결정 9-1·9-2(결정-1208 '추천대로') — 놀림·성 경계: 추 + 하X '추하' 막음(탁 + 하X 는 그대로), 염 + 라X '염라' 주의만.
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
    public void SurnameRejectReason_Decision1208(string lastName, string name, int fixedIndex, string? gender, string? expected)
        => Assert.Equal(expected, NamingPrinciples.SurnameRejectReason(lastName, name, fixedIndex: fixedIndex, gender: gender));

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
