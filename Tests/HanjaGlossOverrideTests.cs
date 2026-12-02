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

    [Theory]
    // 2026-12-02 사용자 결정('추천대로' — 12/01 결정 대기 8번): 사전에 없는 훈을 앞에 넣는다(蘇 '되살아날 소'·尙 '숭상할 상' 선례).
    // 사전 원문 첫 훈은 그대로 남는다. 옛 첫 훈으로 쓴 조합 뜻·대표 뜻·서사는 같은 날 손으로 고쳤다(至 '이르·닿·다다르' → '지극', 始 '비로소·비롯' → '처음').
    [InlineData("至", "지극할 지", "이를 지")]  // 至: 사전 '이를 지, 덜렁대는 모양 질' — 지민 至民(부모 뜻 잇기 '이를 지 · 백성 민')·지성·현지·지율 1순위
    [InlineData("始", "처음 시", "비로소 시")]  // 始: 사전 '비로소 시'(부사 훈) 하나 — 시우·시윤·시현·시은 1순위, 희귀 성씨 현시민 始民
    public void Override_RepresentativeGloss_2026_12_02_NewGloss(string ch, string expectedFirst, string preserved)
    {
        var info = HanjaData.FindByCharacter(ch);
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal(expectedFirst, first);
        Assert.Contains(preserved, info.Meaning);
        Assert.Equal(expectedFirst, HanjaData.GlossForReading(info.Meaning, expectedFirst[^1].ToString()));
    }

    /// <summary>
    /// 2026-12-02 至·始 대표 훈 뒤 손질의 회귀 — 조합 뜻(data/combo-meanings.json 전체, /name 에 안 보이는 쌍 포함)이 옛 첫 훈으로 쓴 결을 다시 갖지 않는다.
    /// 至 '이를'(이르·이른·닿·다다르·미치), 始 '비로소'(비로소·비롯). 새 쌍을 지을 때도 카드에 보이는 대표 훈(지극할·처음)으로 쓴다.
    /// </summary>
    [Fact]
    public void ComboMeanings_ZhiShi_NoOldGlossWording()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "combo-meanings.json");
        var meanings = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
        var oldZhi = new System.Text.RegularExpressions.Regex("이르|이른|닿|다다르|다다른|미치");
        var oldShi = new System.Text.RegularExpressions.Regex("비로소|비롯");
        var bad = meanings
            .Where(kv => (kv.Key.Contains('至') && oldZhi.IsMatch(kv.Value)) || (kv.Key.Contains('始') && oldShi.IsMatch(kv.Value)))
            .Select(kv => $"{kv.Key}: {kv.Value}")
            .ToList();
        Assert.True(meanings.Count(kv => kv.Key.Contains('至')) >= 100, "至 쌍 수가 비정상적으로 적다");
        Assert.True(bad.Count == 0, "옛 첫 훈 결이 남은 조합 뜻:\n" + string.Join("\n", bad));
    }
}
