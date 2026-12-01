using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 대표 훈 오버라이드(hanja-gloss-overrides.json + ReorderGloss) 회귀 테스트.
/// 소비처(CleanGloss/BuildCardMeaning/firstGloss)는 첫 훈만 취하므로
/// Meaning의 첫 토큰이 통용 대표 훈인지가 표시 품질의 계약이다.
/// </summary>
public class HanjaGlossOverrideTests
{
    [Fact]
    public void ReorderGloss_ExistingGloss_MovesToFront()
    {
        var result = HanjaData.ReorderGloss("불탈 연/그럴 연", "그럴 연");
        Assert.Equal("그럴 연, 불탈 연", result);
    }

    [Fact]
    public void ReorderGloss_NewGloss_PrependsAndPreservesAll()
    {
        var result = HanjaData.ReorderGloss("제비쑥 위, 답답할 울", "우거질 울");
        Assert.Equal("우거질 울, 제비쑥 위, 답답할 울", result);
    }

    [Fact]
    public void ReorderGloss_Idempotent()
    {
        var once = HanjaData.ReorderGloss("불탈 연/그럴 연", "그럴 연");
        var twice = HanjaData.ReorderGloss(once, "그럴 연");
        Assert.Equal(once, twice);
    }

    [Fact]
    public void ReorderGloss_CommaAndMiddleDotDelimiters()
    {
        Assert.Equal("주인 주, 임금 주", HanjaData.ReorderGloss("임금 주, 주인 주", "주인 주"));
        Assert.Equal("기쁠 태, 바꿀 태, 날카로울 예",
            HanjaData.ReorderGloss("바꿀 태 · 기쁠 태 · 날카로울 예", "기쁠 태"));
    }

    [Fact]
    public void ReorderGloss_EmptyMeaning_ReturnsPreferred()
    {
        Assert.Equal("그럴 연", HanjaData.ReorderGloss("", "그럴 연"));
    }

    [Fact]
    public void Override_Yeon_FirstGlossIsTongyong_OriginalPreserved()
    {
        // 然: 사전 원문 "불탈 연/그럴 연" → 오버라이드로 "그럴 연"이 첫 훈, 원 훈 보존
        var info = HanjaData.FindByCharacter("然");
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal("그럴 연", first);
        Assert.Contains("불탈", info.Meaning);
    }

    [Theory]
    [InlineData("潤", "윤택할 윤", "불을 윤")] // 원문 첫 훈 '불을'(붇다) — 서윤·하윤 1순위 카드에 '불을 윤'으로 보였다(감사 ND-1)
    [InlineData("荷", "연꽃 하", "멜 하")]     // 원문에 '연꽃' 훈이 없었다 — 하윤 荷潤 카드 '멜 하'에 뜻은 "연잎 같은"
    public void Override_RepresentativeGloss_2026_10_22(string ch, string expectedFirst, string preserved)
    {
        var info = HanjaData.FindByCharacter(ch);
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal(expectedFirst, first);
        Assert.Contains(preserved, info.Meaning); // 원 훈 보존
    }

    [Fact]
    public void Override_Ul_NewGlossInserted()
    {
        // 蔚: 원문에 없던 통용 훈 "우거질 울"을 신규 삽입, 기존 훈 보존
        var info = HanjaData.FindByCharacter("蔚");
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal("우거질 울", first);
        Assert.Contains("제비쑥", info.Meaning);
    }

    [Fact]
    public void Override_Sang_2026_10_27()
    {
        // 尙: 원문 훈은 '오히려 상' 하나 — 성별 표 전면 적용 뒤 1순위 47명(규상·기상·상구 …)에 '오히려 상'으로 보여 통용 훈 '숭상할 상'을 앞에 삽입
        var info = HanjaData.FindByCharacter("\u5C19");
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal("숭상할 상", first);
        Assert.Contains("오히려 상", info.Meaning);
    }

    [Theory]
    // 2026-12-01 이름 품질 묶음 — 사전에 있는 훈을 앞으로(尙·潤 선례). 옛 첫 훈은 그대로 남는다.
    [InlineData("允", "진실로 윤", "맏 윤")]   // 允: 지윤·아윤·가윤 1순위, 쌍둥이 두 아이 모두 允(맏이 둘)
    [InlineData("兌", "기쁠 태", "바꿀 태")]   // 兌: 태윤·태희·태양 1순위, 김 Top Pick 태유 兌由
    [InlineData("原", "근원 원", "언덕 원")]   // 原: 여원·려원 1순위, Top Pick 原珠·原周
    public void Override_RepresentativeGloss_2026_12_01(string ch, string expectedFirst, string preserved)
    {
        var info = HanjaData.FindByCharacter(ch);
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal(expectedFirst, first);
        Assert.Contains(preserved, info.Meaning);
        // 이름 음절의 훈(GlossForReading)도 새 대표 훈 — 카드·의미 메모·뜻 줄이 쓰는 값
        Assert.Equal(expectedFirst, HanjaData.GlossForReading(info.Meaning, expectedFirst[^1].ToString()));
    }
}
