using NameForm.Application.Engines;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-01 이름 품질 묶음 여섯 갈래를 합친 뒤 런타임 검증에서 찾아 고친 것 — 출생 10~19명 이름의 생성 관문 성별 판정,
/// 순우리말 사전의 관형형·어간 조각. 기대값은 출생 통계(data/name-gender-stats.json)를 손으로 읽어 적었다.
/// </summary>
public class NameQualityMerge1201Tests
{
    [Theory]
    // 자령 남 2·여 14 — 필수 글자 '령' 끝 남아 상위에 올라왔다(실명 먼저 순서가 10명 이상을 앞으로)
    [InlineData("자령", "male", true)]
    [InlineData("자령", "female", false)]
    // 윤령 남 1·여 9 — (9+2)/(10+4) = 0.79
    [InlineData("윤령", "male", true)]
    // 우령 남 15·여 12, 주령 남 5·여 6 — 어느 쪽으로도 뚜렷하지 않다
    [InlineData("우령", "male", false)]
    [InlineData("우령", "female", false)]
    [InlineData("주령", "male", false)]
    public void LeansOppositeGender_SmallSampleNames_UseOwnStats(string name, string gender, bool expected)
        => Assert.Equal(expected, NamingPrinciples.LeansOppositeGender(name, gender));

    [Fact]
    public void LeansOppositeGender_SmallSample_LastSyllableChosen_KeepsPartnerRule()
    {
        // 사용자가 끝 음절을 고르면 11/27 원칙(짝 음절 통계)대로 — 이름 자체 통계(10~19명)로 넓히면 여아 + '준' 끝처럼 고른 음절이 성별로 기운 요청이 비었다
        Assert.Equal(
            NamingPrinciples.LeansOppositeGender("자령", "male", fixedIndex: 1),
            NameForm.Application.Engines.Data.NameGenderData.FemaleRatioForFirstSyllable("자") is { } r && r >= 0.70);
    }

    [Theory]
    [InlineData("높은")]
    [InlineData("넓은")]
    [InlineData("나설")]
    [InlineData("깊은")]
    [InlineData("밝은")]
    [InlineData("맑은")]
    [InlineData("든든")]
    [InlineData("듬직")]
    [InlineData("씩씩")]
    [InlineData("해맑")]
    public async Task PureKorean_AdjectiveFormsNotRecommended(string name)
    {
        Assert.False(PureKoreanNameEngine.IsDictionaryName(name));
        var engine = new PureKoreanNameEngine();
        foreach (var gender in new[] { "male", "female", "none" })
        foreach (var tone in new[] { "neutral", "soft", "strong" })
        {
            var r = await engine.GenerateCandidatesAsync("김", gender, tone, 50);
            Assert.DoesNotContain(r, c => c.Name == name);
        }
    }
}
