using NameForm.Api.Tools;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 사용자 결정 10-3('추천대로' — 희귀 성씨 탭의 음령오행 방향을 다른 화면과 맞추기).
/// 옛 희귀 성씨 발음 조화는 역방향(뒤가 앞을 낳거나 이기는 것)도 값 0.85 이상이면 '상생', 0.2 이하면 '상극'이라 써서,
/// 같은 성명이 standard 탭·/evaluate(ExplanationEngine — 성 + 이름 사슬의 정방향만)에서는 '상생', 희귀 탭에서는 '상극'이었다
/// (마영주·표영주 — 水 → 土 는 土克水 역방향. 12/08 덤프 /search 두 탭에 함께 나온 163성명 중 28).
/// 기대값은 검사 대상 함수(KoreanUtils.GetEumryeongRelation·NamingPrinciples.EvalOhaengSynergy)를 쓰지 않고 손 표로 센다 —
/// 초성 → 음령오행(ㄱㄲㅋ 木 · ㄴㄷㄸㄹㅌ 火 · ㅇㅎ 土 · ㅅㅆㅈㅉㅊ 金 · ㅁㅂㅃㅍ 水), 정방향 상생(木火·火土·土金·金水·水木)·상극(木土·土水·水火·火金·金木).
/// 성은 dump-gen 격자의 희귀·복성 24 + 결정 문서의 예(마·표), 이름은 지어낸 두 글자 목록이다.
/// </summary>
public class RareSurnameRank1208Tests
{
    public RareSurnameRank1208Tests() => HanjaData.LoadExternalData();

    private const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

    private static readonly Dictionary<char, string> ElementOfInitial = new()
    {
        ['ㄱ'] = "木", ['ㄲ'] = "木", ['ㅋ'] = "木",
        ['ㄴ'] = "火", ['ㄷ'] = "火", ['ㄸ'] = "火", ['ㄹ'] = "火", ['ㅌ'] = "火",
        ['ㅇ'] = "土", ['ㅎ'] = "土",
        ['ㅅ'] = "金", ['ㅆ'] = "金", ['ㅈ'] = "金", ['ㅉ'] = "金", ['ㅊ'] = "金",
        ['ㅁ'] = "水", ['ㅂ'] = "水", ['ㅃ'] = "水", ['ㅍ'] = "水",
    };

    private static readonly HashSet<string> Sheng = new() { "木火", "火土", "土金", "金水", "水木" };
    private static readonly HashSet<string> Ke = new() { "木土", "土水", "水火", "火金", "金木" };

    private static char InitialOf(char syllable) => Initials[(syllable - 0xAC00) / 588];
    private static string ElementOf(char syllable) => ElementOfInitial[InitialOf(syllable)];
    private static string Node(char syllable) => $"{ElementOf(syllable)}({InitialOf(syllable)})";

    private static readonly string[] Names =
    {
        "영주", "서윤", "하윤", "민서", "나연", "지호", "도윤", "수아", "하은", "태오", "유나", "준서", "시우", "라온", "보민",
        "소윤", "채원", "건우", "은호", "다인", "민준", "우진", "예준", "주원", "가온", "태린", "현우", "서나", "호연", "규리",
    };

    private static IEnumerable<string> Surnames => GenerationDump.RareSurnames.Concat(new[] { "마", "표" });

    private static List<string> RareReasons(string lastName, string name)
        => new RareSurnameEngine().ScoreCandidate(lastName, name).HarmonyReason.Split("; ").ToList();

    [Fact]
    public void ReasonLines_OhaengRelation_ForwardOnly_OnGrid()
    {
        // 성씨 끝 글자 → 이름 첫 글자, 이름 첫 글자 → 둘째 글자 — 근거 줄의 '상생'·'상극'은 정방향일 때만(역방향은 어느 쪽도 아님)
        int surnameSheng = 0, surnameKe = 0, nameSheng = 0, nameKe = 0, reverse = 0;
        foreach (var ln in Surnames)
            foreach (var nm in Names)
            {
                if (nm[0] == ln[0]) continue; // 성과 같은 첫 글자 — 엔진이 만들지 않는 꼴(문장은 그래도 같은 규칙이지만 격자를 실제 꼴로 둔다)
                var reasons = RareReasons(ln, nm);
                var where = $"{ln}{nm}: {string.Join(" | ", reasons)}";

                var sPair = ElementOf(ln[^1]) + ElementOf(nm[0]);
                var nPair = ElementOf(nm[0]) + ElementOf(nm[1]);
                Assert.True(Sheng.Contains(sPair) == reasons.Contains("성씨와 이름 첫 글자 음령오행 상생"), where);
                Assert.True(Ke.Contains(sPair) == reasons.Contains("성씨와 이름 첫 글자 음령오행 상극"), where);
                Assert.True(Sheng.Contains(nPair) == reasons.Contains("이름 두 글자 음령오행 상생"), where);
                Assert.True(Ke.Contains(nPair) == reasons.Contains("이름 두 글자 음령오행 상극"), where);

                if (Sheng.Contains(sPair)) surnameSheng++;
                if (Ke.Contains(sPair)) surnameKe++;
                if (Sheng.Contains(nPair)) nameSheng++;
                if (Ke.Contains(nPair)) nameKe++;
                string Rev(string p) => new string(new[] { p[1], p[0] });
                if (Sheng.Contains(Rev(sPair)) || Ke.Contains(Rev(sPair))) reverse++;
            }
        // 격자가 네 갈래와 역방향을 모두 지나는지(늘 참인 단언이 되지 않게)
        Assert.True(surnameSheng > 0 && surnameKe > 0 && nameSheng > 0 && nameKe > 0 && reverse > 0,
            $"성씨 상생 {surnameSheng} · 상극 {surnameKe} · 이름 상생 {nameSheng} · 상극 {nameKe} · 성씨 역방향 {reverse}");
    }

    [Theory]
    [InlineData("마", "영주")] // 水 → 土(土克水 역방향) → 金 — 옛 희귀 탭 '성씨와 이름 첫 글자 음령오행 상극', standard '상생 — 土(ㅇ) → 金(ㅈ)'
    [InlineData("표", "영주")]
    public async Task MaYeongju_RareAndExplanation_SayTheSameRelation(string lastName, string name)
    {
        var reasons = RareReasons(lastName, name);
        Assert.DoesNotContain("성씨와 이름 첫 글자 음령오행 상극", reasons);
        Assert.DoesNotContain("성씨와 이름 첫 글자 음령오행 상생", reasons);
        Assert.Contains("이름 두 글자 음령오행 상생", reasons);

        var ex = await new ExplanationEngine().GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.Contains("음령오행 상생 — 土(ㅇ) → 金(ㅈ)", ex.Strengths);
        Assert.DoesNotContain(ex.Cautions, l => l.StartsWith("음령오행 상극", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RareReasons_AgreeWithExplanationEngine_OnSingleSurnames()
    {
        // 외자 성 — ExplanationEngine 은 성 + 이름 사슬에서 정방향 상극 첫 쌍을 참고 줄로, 상극이 없으면 상생 쌍을 강점 줄로 쓴다.
        // 희귀 카드가 성씨 쌍을 '상극'이라 하면 ExplanationEngine 의 참고 줄도 그 쌍이어야 하고(첫 쌍이라 늘 그것이 먼저), 아니면 그 쌍을 참고로 쓰지 않는다.
        // 복성은 성씨 두 글자 사이 쌍이 사슬 앞에 있어(결정 10-2 — 다른 갈래) 이 대조에서 뺀다
        var explanation = new ExplanationEngine();
        int compared = 0, keBoth = 0, shengBoth = 0;
        foreach (var ln in Surnames.Where(s => s.Length == 1))
            foreach (var nm in Names)
            {
                if (nm[0] == ln[0]) continue;
                var reasons = RareReasons(ln, nm);
                var ex = await explanation.GenerateDetailedReasonsAsync(nm, ln, 70, 70, 60, "none", "neutral", null);
                var where = $"{ln}{nm}: 희귀 [{string.Join(" | ", reasons)}] · 설명 강점 [{string.Join(" | ", ex.Strengths)}] 참고 [{string.Join(" | ", ex.Cautions)}]";

                bool rareKe = reasons.Contains("성씨와 이름 첫 글자 음령오행 상극");
                bool explKe = ex.Cautions.Contains($"음령오행 상극 — {Node(ln[0])} ✕ {Node(nm[0])}");
                Assert.True(rareKe == explKe, where);

                // ExplanationEngine 강점이 성씨 쌍을 상생이라 하면(사슬 전체 또는 그 쌍) 희귀 카드도 상생이라 한다
                bool explSheng = ex.Strengths.Any(l => l.StartsWith($"음령오행 상생 — {Node(ln[0])} → {Node(nm[0])}", StringComparison.Ordinal));
                bool rareSheng = reasons.Contains("성씨와 이름 첫 글자 음령오행 상생");
                if (explSheng) Assert.True(rareSheng, where);
                // 희귀 카드가 성씨 쌍을 상생이라 하는데 설명이 그 쌍을 말하지 않는 것은 이름 두 글자가 정방향 상극일 때뿐(설명은 상극을 먼저 쓴다 — 손 표로 확인)
                if (rareSheng && !explSheng)
                    Assert.True(Ke.Contains(ElementOf(nm[0]) + ElementOf(nm[1])), where);

                compared++;
                if (rareKe) keBoth++;
                if (rareSheng && explSheng) shengBoth++;
            }
        Assert.True(compared > 100 && keBoth > 0 && shengBoth > 0, $"대조 {compared} · 상극 {keBoth} · 상생 {shengBoth}");
    }
}
