using NameForm.Api.Tools;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 사용자 결정 10-3('추천대로' — 희귀 성씨 탭의 음령오행 방향을 다른 화면과 맞추기)과 11-6(1~3위에 출생 30명 이상 먼저 — 파일 아래쪽).
/// 10-3:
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

    // ═══════════════════════════════════════════════════════════════
    // 결정 11-6 — 1~3위에 출생 통계 30명 이상인 이름 먼저(순서만)
    // ═══════════════════════════════════════════════════════════════

    private const int MinBirths = 30; // 결정 문구의 값(엔진 상수를 쓰지 않는다)

    /// <summary>출생 통계 남녀 합 — 통계에 없는 이름(10명 미만)은 0</summary>
    private static long Births(string name) => NameGenderData.NameCounts(name, 0) is { } v ? v.m + v.f : 0;

    [Fact]
    public async Task TopThree_KnownNamesFirst_OnDumpGrid()
    {
        // dump-gen 희귀 성씨 격자 그대로: 성 29(희귀·복성 24 + 김·이·박·최·정) × 성별 3 × 시각 없음·09:30, 2025-03-02, 중립 톤, 20개
        Assert.Equal(MinBirths, RareSurnameEngine.TopSlotMinBirths);
        var surnames = GenerationDump.RareSurnames.Concat(new[] { "김", "이", "박", "최", "정" }).ToList();
        Assert.Equal(29, surnames.Count);
        var engine = new RareSurnameEngine();
        var bad = new List<string>();
        int calls = 0, promoted = 0, rareBelow = 0;
        foreach (var ln in surnames)
            foreach (var gender in new[] { "male", "female", "none" })
            {
                var pool = RareSurnameEngine.ShortlistNames(ln, gender, "neutral", 20);
                int known = pool.Count(n => Births(n) >= MinBirths);
                foreach (var time in new TimeSpan?[] { null, new TimeSpan(9, 30, 0) })
                {
                    var c = (await engine.AnalyzeAndRecommendAsync(ln, new DateTime(2025, 3, 2), gender, "neutral", 20, time)).Candidates;
                    var where = $"{ln}/{gender}/{time}";
                    calls++;

                    // 거르지 않는다 — 개수 그대로, 겹치지 않고, 모두 앞쪽 후보에서 나온다. 첫 음절 다양성(서로 다름)·둘째 음절 3개 상한도 그대로
                    if (c.Count != 20 || c.Select(x => x.Name).Distinct().Count() != 20) bad.Add($"{where} 개수 {c.Count}");
                    if (c.Any(x => !pool.Contains(x.Name))) bad.Add($"{where} 앞쪽 후보 밖");
                    if (c.Select(x => x.Name[0]).Distinct().Count() != 20) bad.Add($"{where} 첫 음절 겹침");
                    if (c.GroupBy(x => x.Name[1]).Any(g => g.Count() > 3)) bad.Add($"{where} 둘째 음절 4개 이상");

                    // 1~3위 가운데 30명 이상의 수 = min(3, 앞쪽 후보의 30명 이상 수), 30명 미만이 있으면 그 뒤에만
                    int expected = Math.Min(3, known);
                    for (int i = 0; i < 3; i++)
                        if ((Births(c[i].Name) >= MinBirths) != (i < expected)) bad.Add($"{where} {i + 1}위 {c[i].Name} {Births(c[i].Name)}명(앞쪽 후보에 {known}개)");

                    // 1~3위 안·4위부터가 각각 순서 열쇠(종합 × 0.9 + 성씨 맞닿음 × 0.1) 내림차순
                    double Key(RareSurnameCandidate x) => x.FinalScore * 0.9 + RareSurnameEngine.SurnameFitScore(ln, x.Name) * 0.1;
                    for (int i = 1; i < c.Count; i++)
                        if (i != 3 && Key(c[i - 1]) < Key(c[i]) - 1e-9) bad.Add($"{where} {i + 1}위 {c[i].Name} 열쇠 순서");

                    // 규칙이 실제로 일하는가 — 4위 아래에 열쇠가 3위보다 높은 30명 미만 이름이 있는 호출(전 순서라면 1~3위에 올랐다)
                    if (c.Skip(3).Any(x => Births(x.Name) < MinBirths && Key(x) > Key(c[2]))) promoted++;
                    if (c.Skip(3).Any(x => Births(x.Name) < MinBirths)) rareBelow++;
                }
            }
        Assert.True(bad.Count == 0, $"{bad.Count}건: {string.Join(" | ", bad.Take(10))}");
        Assert.Equal(174, calls);
        // 30명 미만 이름도 4위 아래에는 그대로 나온다(거르기가 아니라 순서)
        Assert.True(promoted >= 50 && rareBelow >= 100, $"자리를 내준 호출 {promoted} · 4위 아래 30명 미만이 있는 호출 {rareBelow}");
    }

    [Theory]
    [InlineData("탁", "male")]
    [InlineData("봉", "none")]
    [InlineData("남궁", "female")]
    [InlineData("피", "male")]
    public async Task TopThree_AreBestKnownNamesOfShortlist(string lastName, string gender)
    {
        // 앞쪽 후보 전체를 /evaluate 와 같은 채점으로 다시 매겨 1~3위를 따로 고른다 — 30명 이상만, 열쇠 순, 첫 음절이 겹치면 다음 이름
        var birth = new DateTime(2025, 3, 2);
        var scoring = new ScoringService(new AestheticEngine(),
            new HarmonyEngine(new SajuCalculationService(), new YongshinCalculationService()), new RarityScoringEngine());
        var engine = new RareSurnameEngine(scoring);
        var rows = new List<(string Name, double Key, int Final, int Harmony)>();
        foreach (var name in RareSurnameEngine.ShortlistNames(lastName, gender, "neutral", 20).Where(n => Births(n) >= MinBirths))
        {
            int final = (await scoring.EvaluateAsync(name, lastName, birth, gender, "neutral", null)).FinalScore;
            rows.Add((name, final * 0.9 + RareSurnameEngine.SurnameFitScore(lastName, name) * 0.1, final, engine.ScoreCandidate(lastName, name).HarmonyScore));
        }
        var expected = new List<string>();
        foreach (var r in rows.OrderByDescending(r => r.Key).ThenByDescending(r => r.Final).ThenByDescending(r => r.Harmony))
            if (expected.Count < 3 && expected.All(n => n[0] != r.Name[0])) expected.Add(r.Name);

        var actual = (await engine.AnalyzeAndRecommendAsync(lastName, birth, gender, "neutral", 20)).Candidates;
        Assert.Equal(expected, actual.Take(3).Select(c => c.Name));
        // 카드 점수는 그대로다 — /evaluate 와 같은 값
        foreach (var c in actual.Take(3))
            Assert.Equal(rows.Single(r => r.Name == c.Name).Final, c.FinalScore);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)] // /search 특이 성씨 탭이 부르는 개수
    public async Task SmallCounts_KeepCount_KnownFirst(int count)
    {
        var c = (await new RareSurnameEngine().AnalyzeAndRecommendAsync("탁", new DateTime(2025, 3, 2), "male", "neutral", count)).Candidates;
        Assert.Equal(count, c.Count);
        Assert.All(c.Take(3), x => Assert.True(Births(x.Name) >= MinBirths, $"{x.Name} {Births(x.Name)}명"));
    }

    [Fact]
    public void PickTopSlots_FillsOnlyWhatExists()
    {
        static List<RareSurnameCandidate> Rank(string names) => names.Split(' ').Select(n => new RareSurnameCandidate { Name = n }).ToList();
        static string Top(string names) => string.Join(" ", RareSurnameEngine.PickTopSlots(Rank(names), 3).Select(c => c.Name));
        // 표본이 가정대로인지 — 우지 16 · 형지 28 · 예용 통계 없음은 30명 미만, 나머지는 30명 이상
        Assert.All(new[] { "우지", "형지", "예용" }, n => Assert.InRange(Births(n), 0, MinBirths - 1));
        Assert.All(new[] { "서윤", "서연", "민준", "지우", "하은" }, n => Assert.True(Births(n) >= MinBirths));

        Assert.Equal("민준 지우 하은", Top("우지 민준 형지 지우 하은 서윤")); // 열쇠 순으로 30명 이상 셋
        Assert.Equal("서윤 민준 지우", Top("서윤 서연 민준 지우"));          // 첫 음절이 겹치면 다음 이름
        Assert.Equal("서윤 서연 민준", Top("서윤 우지 서연 민준"));          // 그렇게 셋이 못 되면 겹쳐도 채운다(열쇠 순 그대로)
        Assert.Equal("민준", Top("우지 형지 민준 예용"));                  // 모자라면 있는 만큼만
        Assert.Equal("", Top("우지 형지 예용"));
    }
}
