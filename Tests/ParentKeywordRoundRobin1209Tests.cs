using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 결정 5-1(부모 키워드 두 자 카드를 첫 한자별로 돌려 담기) 회귀.
/// 옛 코드는 이중 고리 순서 그대로 담아 '빛'(키워드만, 김) 남아 상위 10장 중 8장이 明(명빈·명호·명현·명찬·명환·명철·명욱·명교)이고 여아·무관 첫 카드가 빈희(출생 20명)였다.
/// 기대값은 결과 카드의 Hanja 문자열, 출생 통계 원자료(NameGenderData), 손으로 적은 옛 목록으로 센다 — 엔진의 빈도 구간 함수를 쓰지 않는다.
/// </summary>
public class ParentKeywordRoundRobin1209Tests
{
    private readonly ParentBasedNamingEngine _engine = new(new NamePoolEngine(new FakeSajuCalculationService()), new NameReversalEngine());
    private static readonly DateTime Birth = new(2025, 3, 2);

    private Task<List<ParentBasedNameCandidate>> KeywordOnly(string surname, string keyword, string gender)
        => _engine.GenerateCandidatesAsync(surname, null, null, null, null, keyword, Birth, gender, "neutral");

    /// <summary>키워드 뜻 한자 두 자 카드 — 설명이 두 글자를 모두 풀이해 Hanja 가 두 글자인 keyword-meaning 카드 중 관용구가 아닌 것.</summary>
    private static List<ParentBasedNameCandidate> TwoCharCards(IEnumerable<ParentBasedNameCandidate> list)
        => list.Where(c => c.NamingModel == ParentNamingModels.KeywordMeaning && c.Hanja is { Length: 2 }
            && !c.Description.Contains("관용구", StringComparison.Ordinal)).ToList();

    private static long Births(string name) => NameGenderData.NameCounts(name) is { } n ? n.m + n.f : 0;

    private static string Show(IEnumerable<ParentBasedNameCandidate> cards) => string.Join(" ", cards.Select(c => $"{c.Name}({c.Hanja}, {Births(c.Name)})"));

    [Theory]
    [InlineData("김", "male")]
    [InlineData("김", "none")]
    [InlineData("이", "male")]
    [InlineData("이", "none")]
    [InlineData("김", "female")]
    public async Task Light_Top10_NoHanjaTakesOver(string surname, string gender)
    {
        var top10 = (await KeywordOnly(surname, "빛", gender)).Take(10).ToList();
        Assert.Equal(10, top10.Count);
        var two = TwoCharCards(top10);
        Assert.True(two.Count >= 8, $"두 자 카드 {two.Count}장");

        var ming = two.Count(c => c.Hanja![0] == '\u660E'); // 明 밝을 명 — 옛 목록은 남아 8장·무관 9장
        Assert.True(ming <= 4, $"明 으로 시작하는 카드 {ming}장: {Show(top10)}");
        // 뜻 한자가 10개 넘는 키워드라 첫 10장의 첫 한자가 모두 다르다
        Assert.Equal(two.Count, two.Select(c => c.Hanja![0]).Distinct().Count());
        // 첫 한자만 돌리면 첫 차례가 모두 같은 짝 彬 이라 10장이 다 '-빈'이 됐다(구현 중 실측) — 끝 자리도 한 글자가 차지하지 않는다
        var maxTail = two.GroupBy(c => c.Hanja![1]).Max(g => g.Count());
        Assert.True(maxTail <= 3, $"같은 둘째 한자 {maxTail}장: {Show(two)}");
    }

    [Theory]
    [InlineData("김", "female")]
    [InlineData("이", "female")]
    [InlineData("박", "female")]
    [InlineData("허", "female")]
    [InlineData("김", "none")] // 옛 무관 첫 카드도 빈희(20명)
    public async Task Light_FirstCard_HasAtLeast100Births(string surname, string gender)
    {
        var first = TwoCharCards(await KeywordOnly(surname, "빛", gender)).First();
        Assert.True(Births(first.Name) >= 100, $"첫 두 자 카드 {Show(new[] { first })}");
    }

    [Theory]
    [InlineData("빛", "male")]
    [InlineData("빛", "female")]
    [InlineData("빛", "none")]
    [InlineData("하늘", "male")]
    [InlineData("지혜", "female")]
    public async Task EachRound_OneCardPerLead_BandOrderInside(string keyword, string gender)
    {
        // 차례마다 첫 한자 하나당 한 장이면 k번째로 나온 첫 한자의 카드끼리 한 차례다 — 차례 번호는 목록에서 줄지 않고, 같은 차례 안은 빈도 구간 순
        static int Band(long n) => n is >= 100 and < 2500 ? 0 : n >= 2500 ? 1 : 2; // [100, 2500) → 2500 이상 → 20~99 (손으로 적은 구간)
        var two = TwoCharCards(await KeywordOnly("김", keyword, gender));
        Assert.True(two.Count >= 3, $"두 자 카드 {two.Count}장");
        var used = new Dictionary<char, int>();
        var keys = two.Select(c => (Round: used[c.Hanja![0]] = used.GetValueOrDefault(c.Hanja[0]) + 1, Band: Band(Births(c.Name)))).ToList();
        Assert.Equal(keys.OrderBy(k => k.Round).ThenBy(k => k.Band).ToList(), keys);
    }

    [Theory]
    [InlineData("하늘", "male", 2)]
    [InlineData("하늘", "female", 4)]
    [InlineData("은혜", "none", 4)]
    [InlineData("순수", "female", 2)]
    public async Task Idiom_EachRound_OneCardPerLead_BandOrderInside(string keyword, string gender, int leads)
    {
        // 관용구 카드(설명에 '관용구')도 같은 돌려 담기 — 위 테스트들은 관용구 카드를 빼고 본다(2026-12-11 합친 뒤 검토에서 빈 자리로 나왔다)
        static int Band(long n) => n is >= 100 and < 2500 ? 0 : n >= 2500 ? 1 : 2;
        var all = await KeywordOnly("김", keyword, gender);
        var idiom = all.Where(c => c.NamingModel == ParentNamingModels.KeywordMeaning && c.Hanja is { Length: 2 }
            && c.Description.Contains("관용구", StringComparison.Ordinal)).ToList();
        Assert.Equal(leads, idiom.Select(c => c.Hanja![0]).Distinct().Count());
        var used = new Dictionary<char, int>();
        var keys = idiom.Select(c => (Round: used[c.Hanja![0]] = used.GetValueOrDefault(c.Hanja[0]) + 1, Band: Band(Births(c.Name)))).ToList();
        Assert.True(keys.OrderBy(k => k.Round).ThenBy(k => k.Band).SequenceEqual(keys), Show(idiom));
        var two = TwoCharCards(all);
        if (two.Count > 0) Assert.True(all.IndexOf(two[^1]) < all.IndexOf(idiom[0]), Show(all)); // 단계 차례(두 자 → 관용구)
    }

    [Fact]
    public async Task UnderCap_SameNamesAsBefore_OnlyOrderChanges()
    {
        // 상한(15장)에 닿지 않는 키워드는 거르는 카드가 없다 — 고치기 전 목록(64a0cf4, 김·2025-03-02)의 이름과 같다
        var before = new Dictionary<(string, string), string>
        {
            [("하늘", "male")] = "건호 건민 호건 호민 민건 민호 천호 은호 은민 호은 건후 윤건 건율 태건 하늘",
            [("지혜", "female")] = "혜지 지혜 지예 예지 혜빈 주혜 혜윤 나혜 지희 유지 지나 승지 예람 다예",
            [("평화", "none")] = "영수 수영 영우 건녕 영서 호영 수안 이수 수환 희수 온율 예온 온유 리온",
        };
        foreach (var ((keyword, gender), names) in before)
        {
            var now = (await KeywordOnly("김", keyword, gender)).Select(c => c.Name).ToList();
            Assert.Equal(names.Split(' ').OrderBy(n => n, StringComparer.Ordinal), now.OrderBy(n => n, StringComparer.Ordinal));
        }
    }

    [Fact]
    public async Task MultiKeyword_StillAlternatesWords()
    {
        // 11/27 다중 키워드 번갈아 담기 계약 그대로 — 첫 세 장은 '사랑'·'희망'·'빛' 낱말이 한 장씩, 그 순서로
        var list = await KeywordOnly("김", "사랑, 희망, 빛", "female");
        Assert.Contains("키워드 '사랑'", list[0].Description, StringComparison.Ordinal);
        Assert.Contains("키워드 '희망'", list[1].Description, StringComparison.Ordinal);
        Assert.Contains("키워드 '빛'", list[2].Description, StringComparison.Ordinal);
        Assert.True(Births(list[2].Name) >= 100, $"'빛' 첫 카드 {Show(new[] { list[2] })}"); // 옛 카드는 빈희(20명)
    }

    [Theory]
    [InlineData(20, 20)]
    [InlineData(99, 20)]
    [InlineData(100, 0)]
    [InlineData(2499, 0)]
    [InlineData(2500, 10)]
    [InlineData(80000, 10)]
    public void BandRank_Boundaries(long births, int expected) => Assert.Equal(expected, RealNamePartners.BandRank(births));
}
