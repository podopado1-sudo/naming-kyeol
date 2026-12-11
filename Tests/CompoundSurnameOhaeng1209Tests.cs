using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 결정 10-2 — 복성의 음령오행 사슬은 성씨 끝 글자에서 시작한다(성씨 안 쌍은 점수·설명에서 뺀다).
///   옛 사슬(성 전체 + 이름)은 제갈·황보·사공이면 어떤 이름을 지어도 '상극 — 金(ㅈ) ✕ 木(ㄱ)'·'土(ㅎ) ✕ 水(ㅂ)'·'金(ㅅ) ✕ 木(ㄱ)'을, 서문이면 거의 늘
///   '상생 — 金(ㅅ) → 水(ㅁ)'을 달았고(12/08 덤프 standard 60/60줄), 조화의 발음오행 25점도 그 쌍을 셌다.
/// 기대값은 아래 손 표(첫소리 → 오행, 상생·상극 쌍, 배점)로 테스트 안에서 따로 센다 — KoreanUtils 의 음령오행 함수를 부르지 않는다.
/// </summary>
public class CompoundSurnameOhaeng1209Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly ExplanationEngine _explanation = new();

    public CompoundSurnameOhaeng1209Tests()
    {
        HanjaData.LoadExternalData();
    }

    private static readonly DateTime Birth = new(2025, 3, 2);

    private static readonly string[] CompoundSurnames = { "남궁", "황보", "제갈", "선우", "독고", "사공", "서문", "동방" };
    private static readonly string[] SingleSurnames = { "김", "이", "박", "최", "허", "편" };

    private static readonly string[] Names =
    {
        "동하", "서윤", "민준", "나연", "지호", "하은", "보민", "가온", "라온", "태민", "수아", "도윤", "민호", "나은", "은서", "건우",
        "준", "린", "윤", "서아린", "하늘빛", "라온하",
    };

    // ── 손 표 ───────────────────────────────────────────────────────────

    private const string InitialJamo = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private const string InitialElement = "木木火火火火水水水金金土金金金木火水土";
    private static readonly HashSet<string> Sheng = new() { "木火", "火土", "土金", "金水", "水木" };
    private static readonly HashSet<string> Ke = new() { "木土", "土水", "水火", "火金", "金木" };

    private static int InitialIndex(char c) => (c - 0xAC00) / 588;
    private static string Element(char c) => InitialElement[InitialIndex(c)].ToString();
    private static string Node(char c) => $"{Element(c)}({InitialJamo[InitialIndex(c)]})";

    private static int PairScore(char a, char b)
    {
        string p = Element(a) + Element(b);
        return p[0] == p[1] ? 65 : Sheng.Contains(p) ? 100 : Ke.Contains(p) ? 20 : 55;
    }

    /// <summary>사슬의 발음오행 25점 — 이음 평균(모두 상생이면 +10, 100 까지) × 0.25 버림</summary>
    private static int ExpectedScore(string chain)
    {
        var pairs = Enumerable.Range(0, chain.Length - 1).Select(i => PairScore(chain[i], chain[i + 1])).ToList();
        double avg = pairs.Average();
        if (pairs.All(p => p == 100)) avg = Math.Min(100, avg + 10);
        return Math.Clamp((int)(avg * 0.25), 0, 25);
    }

    // ── 사슬 ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("제갈", "동하", "갈동하")]
    [InlineData("서문", "서윤", "문서윤")]
    [InlineData("남궁", "준", "궁준")]
    [InlineData("김", "민준", "김민준")]
    [InlineData("", "민준", "민준")]
    [InlineData(null, "민준", "민준")]
    public void EumryeongChain_StartsAtTheLastSurnameSyllable(string? lastName, string name, string expected)
        => Assert.Equal(expected, KoreanUtils.EumryeongChain(lastName, name));

    // ── 설명 줄(강점·참고·추천 이유) ─────────────────────────────────────

    [Theory]
    [InlineData("제갈", "동하", "음령오행 상생 — 木(ㄱ) → 火(ㄷ) → 土(ㅎ)", null)]        // 옛 참고 '상극 — 金(ㅈ) ✕ 木(ㄱ)'
    [InlineData("사공", "나은", "음령오행 상생 — 木(ㄱ) → 火(ㄴ) → 土(ㅇ)", null)]        // 옛 참고 '상극 — 金(ㅅ) ✕ 木(ㄱ)'
    [InlineData("황보", "서윤", null, null)]                                               // 옛 참고 '상극 — 土(ㅎ) ✕ 水(ㅂ)' — 水→金→土 는 무관
    [InlineData("황보", "나연", null, "음령오행 상극 — 水(ㅂ) ✕ 火(ㄴ)")]                  // 성씨 끝 → 이름 첫소리의 상극은 그대로 말한다
    [InlineData("서문", "서윤", null, null)]                                               // 옛 강점 '상생 — 金(ㅅ) → 水(ㅁ)'
    [InlineData("서문", "지호", null, null)]
    [InlineData("서문", "서아", null, null)]
    [InlineData("김", "민준", null, null)]                                                 // 외자 성은 그대로 — 木→水→金 모두 무관
    [InlineData("김", "나연", "음령오행 상생 — 木(ㄱ) → 火(ㄴ) → 土(ㅇ)", null)]
    [InlineData("이", "민호", null, "음령오행 상극 — 土(ㅇ) ✕ 水(ㅁ)")]
    public async Task Lines_DoNotReadThePairInsideTheSurname(string lastName, string name, string? strength, string? caution)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.Equal(strength == null ? Array.Empty<string>() : new[] { strength }, ex.Strengths.Where(l => l.StartsWith("음령오행")).ToArray());
        Assert.Equal(caution == null ? Array.Empty<string>() : new[] { caution }, ex.Cautions.Where(l => l.StartsWith("음령오행")).ToArray());

        // 카드 이유(standard·쌍둥이 탭이 성을 넘긴다)도 같은 줄
        var reasons = await _explanation.GenerateReasonsAsync(name, 70, 70, null, lastName);
        Assert.Equal((strength ?? caution) is { } line ? new[] { line } : Array.Empty<string>(), reasons.Where(l => l.StartsWith("음령오행")).ToArray());
    }

    [Fact]
    public async Task Lines_OnCompoundGrid_NeverStartAtTheFirstSurnameSyllable()
    {
        int withLine = 0;
        foreach (var lastName in CompoundSurnames)
            foreach (var name in Names)
            {
                string chain = lastName[1] + name;
                var pairs = Enumerable.Range(0, chain.Length - 1).Select(i => (A: chain[i], B: chain[i + 1])).ToList();
                var ke = pairs.Where(p => Ke.Contains(Element(p.A) + Element(p.B))).ToList();
                var sheng = pairs.Where(p => Sheng.Contains(Element(p.A) + Element(p.B))).ToList();

                string? expected = ke.Count > 0 ? $"음령오행 상극 — {Node(ke[0].A)} ✕ {Node(ke[0].B)}"
                    : sheng.Count == pairs.Count ? $"음령오행 상생 — {string.Join(" → ", chain.Select(Node))}"
                    : sheng.Count > 0 ? $"음령오행 상생 — {Node(sheng[0].A)} → {Node(sheng[0].B)}"
                    : null;
                var line = (await _explanation.GenerateReasonsAsync(name, 70, 70, null, lastName)).SingleOrDefault(l => l.StartsWith("음령오행"));
                if (expected == null && line?.StartsWith("음령오행 동일") == true)
                {
                    Assert.All(chain, c => Assert.Equal(Element(chain[0]), Element(c)));   // '동일'은 사슬의 오행이 모두 같을 때만
                    Assert.DoesNotContain(Node(lastName[0]), line);
                    continue;
                }
                Assert.True(expected == line, $"{lastName}{name}: 기대 {expected ?? "(없음)"} · 실제 {line ?? "(없음)"}");
                if (line != null) withLine++;
            }
        Assert.True(withLine >= 50, $"음령오행 줄이 있는 이름 {withLine} — 대조가 비지 않는다");
    }

    // ── 조화 발음오행 25 ─────────────────────────────────────────────────

    [Fact]
    public async Task HarmonyPronunciationElement_Compound_CountsFromTheLastSurnameSyllable()
    {
        var harmony = new HarmonyEngine(_saju, _yongshin);
        int movedFromOldChain = 0;
        foreach (var lastName in CompoundSurnames.Concat(SingleSurnames))
            foreach (var name in Names)
            {
                var b = await harmony.CalculateScoreWithBreakdownAsync(name, lastName, Birth, "none");
                string chain = lastName[lastName.Length - 1] + name;
                Assert.True(ExpectedScore(chain) == b.PronunciationElementScore, $"{lastName}{name}: 기대 {ExpectedScore(chain)} · 실제 {b.PronunciationElementScore}");

                // 노트·풀이 문장도 같은 사슬 — 복성의 첫 글자는 나오지 않고, 머리말이 성씨 끝 글자에서 시작한다고 말한다
                string elements = string.Join("→", chain.Select(Element));
                Assert.Contains(b.Notes, n => n == $"발음오행: {elements}" || n == $"발음오행 전체 상생: {elements}");
                string explain = b.Explain.PronunciationElement!;
                string head = lastName.Length > 1 ? "성씨 끝 글자와 이름의 첫소리 오행을 이으면 " : "성과 이름의 첫소리 오행을 이으면 ";
                Assert.StartsWith(head + string.Join(" → ", chain.Select(c => $"{c} {Element(c)}")), explain);

                int old = ExpectedScore(lastName + name);   // 옛 사슬(성 전체 + 이름)
                if (lastName.Length == 1) Assert.Equal(old, b.PronunciationElementScore);
                else if (old != b.PronunciationElementScore) movedFromOldChain++;
            }
        // 옛 사슬로 되돌리면 실패한다 — 복성 표본 176(8 × 22) 가운데 점수가 실제로 갈리는 이름이 많다
        Assert.True(movedFromOldChain >= 100, $"옛 사슬과 점수가 다른 복성 이름 {movedFromOldChain}/{CompoundSurnames.Length * Names.Length}");
    }

    [Fact]
    public async Task HarmonyPronunciationElement_SameForCompoundAndItsLastSyllable()
    {
        // 발음오행만 보면 제갈 + X 는 갈 + X 와 같다(다른 축 — 수리·획수 — 은 성씨 획수가 달라 같지 않다)
        var harmony = new HarmonyEngine(_saju, _yongshin);
        foreach (var (compound, single) in new[] { ("제갈", "갈"), ("남궁", "궁"), ("선우", "우") })
            foreach (var name in Names)
            {
                var a = await harmony.CalculateScoreWithBreakdownAsync(name, compound, Birth, "male");
                var b = await harmony.CalculateScoreWithBreakdownAsync(name, single, Birth, "male");
                Assert.Equal(b.PronunciationElementScore, a.PronunciationElementScore);
            }
    }
}
