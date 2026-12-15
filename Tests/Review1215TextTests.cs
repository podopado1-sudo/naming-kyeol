using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-15 점검(review1215)의 글 두 가지 — 유니크 점수가 출생 통계와 어긋나던 것, '성씨 연결' 문장이 소리 변화와 어긋나던 것.
/// </summary>
public class Review1215TextTests
{
    private readonly RarityScoringEngine _rarity = new();
    private readonly ExplanationEngine _explanation = new();

    public Review1215TextTests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ═══ 유니크 점수 ═══

    [Theory]
    [InlineData("유주")] // 출생 9,897명인데 옛 점수 90('흔치 않은 조합')
    [InlineData("예림")]
    public async Task Rarity_NameWithManyBirths_IsNotCalledRare(string name)
    {
        Assert.True(NameGenderData.NameCounts(name) is { } c && c.m + c.f >= 3000, name);
        int score = await _rarity.CalculateRarityScoreAsync(name);
        Assert.True(score <= 30, $"{name} {score}");
        var reasons = await _explanation.GenerateDetailedReasonsAsync(name, "김", 80, 70, score, "female", "neutral");
        Assert.DoesNotContain(reasons.Strengths, s => s.Contains("흔치 않은") || s.Contains("적정 희소성"));
    }

    /// <summary>통계에서 1,000명 이상인 이름은 하나도 70점(문장 '흔치 않은 조합'·'독창적이고 차별화된 이름'의 기준)에 닿지 않는다</summary>
    [Fact]
    public async Task Rarity_NoNameOverThousandBirths_ReachesRareWording()
    {
        var common = NameGenderData.DistinctiveNames(1000, long.MaxValue).ToList();
        Assert.True(common.Count > 700, $"{common.Count}");
        foreach (var (name, m, f) in common)
        {
            int score = await _rarity.CalculateRarityScoreAsync(name);
            Assert.True(score <= 50, $"{name}({m + f}명) {score}");
        }
    }

    /// <summary>통계는 2019년까지라 그 뒤 뜬 이름이 적게 잡힌다 — 손 목록이 흔하다고 한 이름을 통계로 올리지 않는다</summary>
    [Theory]
    [InlineData("이서")] // 921명 — 통계 구간만 보면 65점
    public async Task Rarity_StatisticsNeverRaiseTheHandList(string name)
        => Assert.True(await _rarity.CalculateRarityScoreAsync(name) <= 30, name);

    [Theory]
    [InlineData("서란")] // 통계에서 드문 이름은 그대로
    [InlineData("온누리")] // 통계는 두 글자 이름만 — 세 글자는 그대로
    public async Task Rarity_RareNames_Unchanged(string name)
        => Assert.True(await _rarity.CalculateRarityScoreAsync(name) >= 90, name);

    /// <summary>출생 300~999명 이름도 '흔치 않은 조합'(70점 이상)이라고 하지 않는다 — 옛 점수는 모두 90점</summary>
    [Theory]
    [InlineData("나예")] // 999명
    [InlineData("지욱")] // 998명
    [InlineData("민형")] // 989명
    public async Task Rarity_HundredsOfBirths_IsNotCalledRare(string name)
    {
        Assert.True(NameGenderData.NameCounts(name) is { } c && c.m + c.f is >= 300 and < 1000, name);
        int score = await _rarity.CalculateRarityScoreAsync(name);
        Assert.Equal(65, score);
        var reasons = await _explanation.GenerateDetailedReasonsAsync(name, "김", 80, 70, score, "none", "neutral");
        Assert.DoesNotContain(reasons.Strengths, s => s.Contains("흔치 않은"));
    }

    // ═══ 세대 중립 풀이 — 손으로 고른 음절 목록과 견준 것을 실명 통계처럼 말하지 않는다 ═══

    [Theory]
    [InlineData("예림", "이 기준의 이름 음절 목록에 없는 음절이 있어")] // 출생 6,470명
    [InlineData("아연", "이 기준이 이름에 흔한 음절로 꼽지 않는 음절이 있어")] // 3,152명
    [InlineData("다솜", "이 기준이 이름에 흔한 음절로 꼽지 않는 음절이 있어")] // 4,085명
    [InlineData("윤", "두 글자 이름이 아니라 음절 목록과는 견주지 않아")] // 외자는 음절을 보지 않는다
    [InlineData("온누리", "두 글자 이름이 아니라 음절 목록과는 견주지 않아")]
    public async Task Neutrality_SpeaksOfTheList_NotOfRealNames(string name, string reason)
    {
        var breakdown = await new AestheticEngine().CalculateScoreWithBreakdownAsync(name, "김", "neutral", "none");
        Assert.Contains(reason, breakdown.Explain.Neutrality);
        Assert.DoesNotContain("실제 이름에 덜", breakdown.Explain.Neutrality);
        Assert.DoesNotContain("보기 드문", breakdown.Explain.Neutrality);
    }

    // ═══ 성씨 연결 ═══

    private async Task<(string Note, List<string> Strengths)> Explain(string lastName, string name)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 80, 70, 50, "none", "neutral");
        return (ex.PronunciationNote, ex.Strengths);
    }

    [Theory]
    [InlineData("김", "도윤")] // 울림소리 받침 뒤 예사소리는 글자대로 난다
    [InlineData("김", "건우")]
    [InlineData("김", "다은")]
    [InlineData("정", "도윤")]
    [InlineData("안", "가은")]
    public async Task SurnameLink_SoundUnchanged_IsNotCalledStiff(string lastName, string name)
    {
        var (note, _) = await Explain(lastName, name);
        Assert.DoesNotContain("딱딱", note);
    }

    [Theory]
    [InlineData("박", "도윤")] // [박또윤]
    [InlineData("곽", "건우")] // [곽껀우]
    public async Task SurnameLink_NameOnsetTensed_IsStillCalledStiff(string lastName, string name)
    {
        var (note, _) = await Explain(lastName, name);
        Assert.Contains("성씨 연결 딱딱", note);
    }

    [Theory]
    [InlineData("김", "라온")] // [김나온]
    [InlineData("박", "라온")] // [방나온]
    [InlineData("설", "나은")] // [설라은]
    public async Task SurnameLink_NameOnsetChanged_IsNotCalledNatural(string lastName, string name)
    {
        var (note, strengths) = await Explain(lastName, name);
        Assert.DoesNotContain("성씨 연결 자연", note);
        Assert.DoesNotContain(strengths, s => s.StartsWith("성씨 "));
    }

    [Theory]
    [InlineData("김", "은서", true)]  // [기믄서] — 받침이 넘어간다
    [InlineData("이", "민준", false)] // 받침이 없어 넘어갈 것이 없다
    [InlineData("정", "예은", false)] // ㅇ 받침은 넘어가지 않는다
    public async Task SurnameLink_LiaisonOnlyWhenTheFinalMoves(string lastName, string name, bool liaison)
    {
        var (_, strengths) = await Explain(lastName, name);
        Assert.Equal(liaison, strengths.Any(s => s.StartsWith("성씨 연음 — ")));
        Assert.Equal(!liaison, strengths.Any(s => s.StartsWith("성씨 연결 — ")));
    }
}
