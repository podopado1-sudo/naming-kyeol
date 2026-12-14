using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using static NameForm.Application.Engines.Data.HanjaData;

namespace NameForm.Application.Engines;

/// <summary>
/// 조화 점수 계산 엔진 (실제 구현)
/// 자원오행 보완 30 + 획수 조화 20 + 음양 10 + 발음오행 25 + 전통 81수리 15 (+ 성별 보정)
/// gender/tone 반영, fallback 정책 명확화
/// 축 이름(2026-10-22 S4, 계획 §3-1·D7): 옛 '오행 30'은 배정 한자의 부수 기준 자원오행으로 사주를 보완하는 축이라 '자원오행 보완',
/// 옛 '자원오행 20'은 실제로 두 글자 획수 합의 구간 점수(오행 무관)라 '획수 조화'. 산식·DTO 필드명(fiveElement·resourceElement)은 그대로다.
/// </summary>
public class HarmonyEngine : IHarmonyEngine
{
    private readonly ISajuCalculationService _sajuCalculationService;
    private readonly IYongshinCalculationService? _yongshinCalculationService;

    public HarmonyEngine(ISajuCalculationService sajuCalculationService)
    {
        _sajuCalculationService = sajuCalculationService;
        _yongshinCalculationService = null;
    }

    /// <summary>
    /// 용신 보완 가산을 반영하는 생성자. DI는 이 시그니처를 우선 사용한다.
    /// </summary>
    public HarmonyEngine(
        ISajuCalculationService sajuCalculationService,
        IYongshinCalculationService yongshinCalculationService)
    {
        _sajuCalculationService = sajuCalculationService;
        _yongshinCalculationService = yongshinCalculationService;
    }

    // [2026-10-22 S4 삭제] StrokeToElement — 획수 끝자리 → 오행 대체값(자원오행 보완 30 에서 FiveElement 가 비었을 때). 계획 §3-1:
    // 자원오행이 없으면(등급 U) 오행 없음으로 둔다. 2026-10-22 결과 파일 기준 U 0자라 점수 영향 없음.

    public async Task<int> CalculateScoreAsync(
        string name,
        string lastName,
        DateTime birthDate,
        string gender,
        TimeSpan? birthTime = null)
    {
        var breakdown = await CalculateScoreWithBreakdownAsync(name, lastName, birthDate, gender, birthTime);
        return breakdown.TotalScore;
    }

    public Task<HarmonyBreakdown> CalculateScoreWithBreakdownAsync(
        string name,
        string lastName,
        DateTime birthDate,
        string gender,
        TimeSpan? birthTime = null,
        HanjaPicks? picks = null)
    {
        // picks(2026-11 한자 입력) — 사용자가 /evaluate 에서 정한 한자. null 이면 지정 없음이고, 아래 모든 분기가 예전 문장·예전 값 그대로다
        // (Tests/HarmonyAutoPathPinTests 가 그때의 산식 사본과 격자로 대조한다). 있을 때 달라지는 곳은 넷: 배정 목록 덮어쓰기,
        // 수리의 성씨 획수·기준 노트, 사용자가 비운 칸 때문에 생기는 대체값 노트 세 문장. 배점·산식은 같다.
        bool userLeftBlank = picks?.AnyNone == true;
        var breakdown = new HarmonyBreakdown();

        // 용신을 먼저 계산해 한자 '배정'에 반영(단일 진실의 원천: HanjaSelector).
        // 같은 발음 이름도 사주에 따라 다른 한자 → 다른 자원오행/뜻. (이름 랭킹의 미학 7 : 조화 3 가중은 그대로)
        // 이 배정(SelectedHanja)은 화면에 보이는 한자라 미학 성별 보너스도 이 글자로 매긴다(ScoringService — 2026-10-26 결정 ③).
        // 그래서 미학 점수가 출생일에 따라 달라질 수 있다(지우(여) 출생일 없음 智瑀 +3 · 2024-03-15 智佑 0).
        string? yPrimary = null, yHee = null, yGi = null;
        NameForm.Domain.Models.Saju.SajuChart? chart0 = null;
        try
        {
            chart0 = _sajuCalculationService.CalculateChart(birthDate, birthTime);
            if (_yongshinCalculationService != null)
            {
                var y0 = _yongshinCalculationService.Calculate(chart0);
                yPrimary = y0.PrimaryYongshin; yHee = y0.Heeshin; yGi = y0.Gishin;
            }
        }
        catch { /* 용신 계산 실패 → 용신 없이 인명 빈출/성별 기준으로만 선택 */ }

        // 오행 쪽 사정(용신·희신·기신, 사주에 부족한·많은 오행, 사주 글자의 오행 개수) — 응답 hanjaSummary 가 글자마다 '이 한자가 무엇을 채우는지'를
        // 붙이는 데 쓴다(2026-11 한자 입력). 위에서 구한 값을 담을 뿐 용신을 다시 계산하지 않고, 점수·노트·한자 배정에는 닿지 않는다.
        // 사주를 못 구했으면 null, 용신 계산만 실패했으면(또는 용신 서비스 없이 만든 엔진이면) 세 값만 null 이다.
        breakdown.ElementFit = ElementFit.From(chart0?.FiveElementCount, yPrimary, yHee, yGi);

        // 각 음절에서 한자 선택 — 점수·표시·저장이 공유할 단일 결과
        // 자동 배정을 예전과 똑같이 먼저 구하고, 사용자가 정한 칸만 덮어쓴다(고름 → 그 글자, 한자 없음 → null). 자동 칸은 다른 칸에서
        // 무엇을 골랐는지 보지 않는다(다시 맞춰 고르지 않는다).
        var autoHanja = HanjaSelector.Select(name, gender, yPrimary, yHee, yGi);
        var selectedHanja = picks?.ApplyTo(autoHanja) ?? autoHanja;
        breakdown.SelectedHanja = selectedHanja;
        bool anyFallback = selectedHanja.Any(h => h == null);

        if (selectedHanja.All(h => h == null))
        {
            // 모든 음절에 배정할 한자가 없는 경우(순우리말 이름·글자가 모두 불용인 음절만 — 몰닉) → fallback 정책
            breakdown.UsedFallback = true;
            breakdown.FiveElementScore = 14;           // 45% of 30
            breakdown.ResourceElementScore = 10;        // 50% of 20
            breakdown.YinYangScore = 5;                 // 50% of 10
            breakdown.PronunciationElementScore = CalculatePronunciationElementScore(lastName, name, breakdown.Notes, breakdown.Explain);
            breakdown.SuriSagyeokScore = 7;             // fallback 중간값
            breakdown.GenderBonus = 0;
            breakdown.Explain.FiveElement = ScoreExplain.NoHanjaDefault(userLeftBlank, breakdown.FiveElementScore);
            breakdown.Explain.ResourceElement = ScoreExplain.NoHanjaDefault(userLeftBlank, breakdown.ResourceElementScore);
            breakdown.Explain.YinYang = ScoreExplain.NoHanjaDefault(userLeftBlank, breakdown.YinYangScore);
            breakdown.Explain.SuriSagyeok = ScoreExplain.NoHanjaDefault(userLeftBlank, breakdown.SuriSagyeokScore);
            // 사용자가 비운 칸이 있으면 '배정할 한자가 없어'는 맞지 않는 말이다(한자가 없는 것이 아니라 두지 않았다)
            breakdown.Notes.Add(userLeftBlank
                ? "한자를 두지 않아 기본값을 사용했습니다"
                : "배정할 한자가 없어 기본값을 사용했습니다");
            breakdown.TotalScore = Math.Max(0, Math.Min(100,
                breakdown.FiveElementScore + breakdown.ResourceElementScore +
                breakdown.YinYangScore + breakdown.PronunciationElementScore +
                breakdown.SuriSagyeokScore));
            return Task.FromResult(breakdown);
        }

        // 1. 자원오행 보완 (30점 만점) — 배정 한자의 부수 기준 자원오행 ↔ 사주 용신·부족/과다 오행
        breakdown.FiveElementScore = CalculateFiveElementScore(selectedHanja, chart0, breakdown.Notes, breakdown.Explain);

        // 2. 획수 조화 (20점 만점) — 이름 두 글자 획수 합의 구간 (필드명 ResourceElementScore 는 호환으로 유지)
        breakdown.ResourceElementScore = CalculateResourceElementScore(selectedHanja, name, breakdown.Notes, userLeftBlank, breakdown.Explain, picks);

        // 3. 음양 균형 평가 (10점 만점)
        breakdown.YinYangScore = CalculateYinYangScore(selectedHanja, breakdown.Notes, breakdown.Explain);

        // 4. 발음오행 (음령오행) 평가 (25점 만점)
        breakdown.PronunciationElementScore = CalculatePronunciationElementScore(lastName, name, breakdown.Notes, breakdown.Explain);

        // 5. 수리사격 (원형이정) 평가 (15점 만점)
        breakdown.SuriSagyeokScore = CalculateSuriSagyeokScore(lastName, selectedHanja, breakdown.Notes, picks, breakdown.Explain);

        // 6. gender 보정
        breakdown.GenderBonus = CalculateGenderBonus(selectedHanja, gender);
        if (breakdown.GenderBonus != 0)
        {
            string genderNote = breakdown.GenderBonus > 0
                ? $"성별 선호도 일치 (+{breakdown.GenderBonus})"
                : $"성별 선호도 불일치 ({breakdown.GenderBonus})";
            breakdown.Notes.Add(genderNote);
        }

        // fallback 표시 — 한자가 없는 음절(순우리말 음절 쁨·봄, 글자가 모두 불용인 음절 괵·몰 — 2026-10-26 '남긴 칸' 처리)이 하나라도 있을 때.
        //   옛 문구 '한자 정보를 찾지 못해'는 불용으로 뺀 음절(사전에는 있음)에 맞지 않아 '배정할 한자가 없어'로 바꿨다
        //   사용자가 '한자 없이 한글로' 비운 칸이 있으면(2026-11 한자 입력) 그 사실대로 적는다 — 극성 키워드 '추정'은 그대로다
        if (anyFallback)
        {
            breakdown.UsedFallback = true;
            breakdown.Notes.Add(userLeftBlank
                ? "한자를 두지 않은 음절이 있어 획수 기반 추정을 사용했습니다"
                : "일부 음절에 배정할 한자가 없어 획수 기반 추정을 사용했습니다");
        }

        int raw = breakdown.FiveElementScore
                + breakdown.ResourceElementScore
                + breakdown.YinYangScore
                + breakdown.PronunciationElementScore
                + breakdown.SuriSagyeokScore
                + breakdown.GenderBonus;

        breakdown.TotalScore = Math.Max(0, Math.Min(100, raw));
        return Task.FromResult(breakdown);
    }

    // ===== 한자 선택 → Utils/HanjaSelector.cs 로 이관 (용신-인지 단일 진실의 원천) =====

    private static GenderPreference ParseGenderPref(string gender) => gender?.ToLowerInvariant() switch
    {
        "male" => GenderPreference.Male,
        "female" => GenderPreference.Female,
        _ => GenderPreference.Neutral
    };

    // ===== 자원오행 보완 점수 (30점 만점 — 내부 100점 기준을 0.3 배) =====

    /// <summary>사주를 계산하지 못해(범위 밖 날짜 등) 자원오행 보완을 기본값으로 매길 때의 노트 — 극성 키워드 '기본값'(중립)</summary>
    public const string ChartUnavailableNote = "사주를 계산하지 못해 자원오행 보완은 기본값을 사용했습니다";

    /// <summary>
    /// <paramref name="chart"/> 는 위 배정 단계에서 구한 원국(chart0) — 같은 (출생일, 시각)이라 다시 계산하지 않는다(값은 옛 두 번째 계산과 같다).
    /// null 이면(사주 계산 실패) 기본값 15(산식의 출발점 50 × 0.3)와 노트 — 옛 코드는 이 자리에서 CalculateChart 를 try 밖에서 다시 불러
    /// 0001-01-01 같은 날짜의 ArgumentOutOfRangeException 이 컨트롤러까지 올라가 영문 문구 400 이 됐다(2026-11-27 birthdate-range-unchecked —
    /// HTTP 로는 이제 컨트롤러의 날짜 범위 검사가 먼저 막는다).
    /// </summary>
    private int CalculateFiveElementScore(
        List<HanjaInfo?> selectedHanja,
        NameForm.Domain.Models.Saju.SajuChart? chart,
        List<string> notes,
        HarmonyExplain explain)
    {
        // 결과지 풀이(ScoreExplain.FiveElement) — 가감을 더하는 자리마다 같은 값을 parts 에 적는다(점수는 그대로)
        var parts = new List<(string Label, int Delta)>();
        var elements = new Dictionary<string, int>
        {
            { "木", 0 }, { "火", 0 }, { "土", 0 }, { "金", 0 }, { "水", 0 }
        };

        int resolvedCount = 0;
        foreach (var hanja in selectedHanja)
        {
            string element = GetFiveElement(hanja);
            if (!string.IsNullOrEmpty(element) && elements.ContainsKey(element))
            {
                elements[element]++;
                resolvedCount++;
            }
        }

        if (resolvedCount == 0)
        {
            explain.FiveElement = ScoreExplain.FiveElementDefault(chartMissing: false, 18);
            return 18; // 45% of 40 (unknown penalty)
        }

        // SajuCalculationService로 4기둥 오행 분포 계산 (연도만 쓰던 FortuneUtils 대체) — 배정 단계의 원국을 그대로 쓴다
        if (chart == null)
        {
            notes.Add(ChartUnavailableNote);
            explain.FiveElement = ScoreExplain.FiveElementDefault(chartMissing: true, 15);
            return 15; // 50 × 0.3 — 가점·감점 없는 출발점
        }
        var sajuElements = chart.FiveElementCount;
        // 평균 미만 = 부족, 평균의 1.5배 초과 = 과다 — 응답의 elementFit(부족·많은 오행)이 같은 식을 쓰도록 공용 헬퍼로 옮겼다(식·훑는 순서는 그대로)
        var (lackingElements, excessiveElements) = ElementFit.Balance(sajuElements);

        int score = 50; // 기본 점수 (100점 만점 기준)

        // 용신·희신·기신 — 아래 보조 부족/과다 계산에서 용신·희신을 과다 감점에서 빼고(S5b), 기신이 부족한 오행일 때 문구를 맞춘다.
        string? yongPrimary = null, yongHee = null, yongGi = null;

        // ── 용신 기반 가산 (가장 정확한 보완 평가) ──────────────────
        // 용신 = 일간 강약·조후를 종합해 도출한 "꼭 필요한 오행"
        // 단순 lacking 판단보다 우선
        if (_yongshinCalculationService != null)
        {
            try
            {
                var yongshin = _yongshinCalculationService.Calculate(chart);
                yongPrimary = yongshin.PrimaryYongshin;
                yongHee = yongshin.Heeshin;
                yongGi = yongshin.Gishin;

                // PrimaryYongshin: 가장 큰 가산
                if (!string.IsNullOrEmpty(yongshin.PrimaryYongshin)
                    && elements.ContainsKey(yongshin.PrimaryYongshin)
                    && elements[yongshin.PrimaryYongshin] > 0)
                {
                    score += 30;
                    parts.Add(($"용신 {yongshin.PrimaryYongshin}", 30));
                    notes.Add($"용신 '{yongshin.PrimaryYongshin}' 보완");
                }

                // Heeshin: 차선 가산
                if (!string.IsNullOrEmpty(yongshin.Heeshin)
                    && elements.ContainsKey(yongshin.Heeshin)
                    && elements[yongshin.Heeshin] > 0)
                {
                    score += 12;
                    parts.Add(($"희신 {yongshin.Heeshin}", 12));
                    notes.Add($"희신 '{yongshin.Heeshin}' 포함");
                }

                // Gishin: 큰 감점 (용신을 극하는 오행)
                if (!string.IsNullOrEmpty(yongshin.Gishin)
                    && elements.ContainsKey(yongshin.Gishin)
                    && elements[yongshin.Gishin] > 0)
                {
                    score -= 25;
                    parts.Add(($"기신 {yongshin.Gishin}", -25));
                    notes.Add($"기신 '{yongshin.Gishin}' 충돌 (감점)");
                }
            }
            catch
            {
                // 용신 계산 실패 시 lacking/excessive 기반으로만 점수 산출
            }
        }

        // ── 보조: 단순 부족/과다 보완 (용신 가산이 없는 케이스 보완) ──
        // 조후법 용신은 사주에 이미 많은 오행일 수 있어, 같은 오행이 "용신 보완"(가점)과
        // "과다한 오행 증가"(감점)로 나란히 떠 모순처럼 읽혔다(이서연·제갈하늘·남궁민 실측 — 감사 EV-5).
        // 2026-10-22 S5b(D9): 용신·희신은 과다 감점에서 뺀다 — 용신 판정이 이미 "이 사주에 필요한 오행"이라는 결론이라
        // 단순 개수 기준 과다 감점이 그 판단을 뒤집으면 안 된다. 그 전에는 점수는 두고 문구만 "가점 일부 상쇄 (감점)"으로 이었다.
        // 기신이 부족한 오행이면 +10 은 그대로 둔다(아래 문구 "감점 일부 상쇄").
        foreach (var el in lackingElements)
        {
            if (elements.ContainsKey(el) && elements[el] > 0)
            {
                score += 10; // 용신 가산보다 약하게 (기존 20 → 10)
                parts.Add(($"사주에 부족한 {el}", 10));
                notes.Add(el == yongGi
                    ? $"기신 '{el}' — 사주에 부족한 오행이라 감점 일부 상쇄"
                    : $"부족한 오행 '{el}' 보완");
            }
        }

        foreach (var el in excessiveElements)
        {
            if (el == yongPrimary || el == yongHee) continue; // 용신·희신은 과다 감점 제외 (S5b, EV-5)
            if (elements.ContainsKey(el) && elements[el] > 0)
            {
                score -= 10; // 기존 15 → 10
                parts.Add(($"사주에 많은 {el}", -10));
                notes.Add($"과다한 오행 '{el}' 증가 (감점)");
            }
        }

        // 오행 균형 평가 (이름 내 오행이 다양하면 가점)
        var usedElements = elements.Values.Where(v => v > 0).ToList();
        if (usedElements.Count >= 2)
        {
            score += 10; // 다양한 오행 사용
            parts.Add(("서로 다른 오행 둘 이상", 10));
        }

        score = Math.Max(0, Math.Min(100, score));
        explain.FiveElement = ScoreExplain.FiveElement(ScoreExplain.HanjaElements(selectedHanja), parts, score, (int)(score * 0.3));
        return (int)(score * 0.3); // 30점 만점으로 환산
    }

    /// <summary>
    /// 한자의 자원오행(부수 기준 — HanjaData.FiveElement). 미상(U)이면 빈 문자열 — 획수 끝자리 대체값은 쓰지 않는다(2026-10-22 S4).
    /// </summary>
    private static string GetFiveElement(HanjaInfo? hanja) => hanja?.FiveElement ?? string.Empty;

    // ===== 획수 조화 점수 (20점 만점 — 옛 이름 '자원오행', 오행은 쓰지 않는다) =====

    private int CalculateResourceElementScore(
        List<HanjaInfo?> selectedHanja,
        string name,
        List<string> notes,
        bool userLeftBlank,
        HarmonyExplain explain,
        HanjaPicks? picks = null)
    {
        var strokeCounts = new List<int>();
        var hasUnknownStroke = false;
        // 결과지 풀이 — 음절마다 계산에 쓴 획수(모르면 5로 채운 것)
        var terms = new List<(char Syllable, string? Hanja, int Strokes, bool Assumed)>();
        // 음절마다 (5로 채웠나, 그 까닭이 사용자가 비운 칸인가) — 풀이 문장이 노트처럼 '한자를 두지 않은'과 '획수를 모르는'을 가른다(2026-12-14 반박 검토)
        var slots = new List<(bool Assumed, bool Blank)>();

        for (int i = 0; i < name.Length; i++)
        {
            var hanja = i < selectedHanja.Count ? selectedHanja[i] : null;
            if (hanja != null && hanja.StrokeCount > 0)
            {
                strokeCounts.Add(hanja.StrokeCount);
                terms.Add((name[i], hanja.Character, hanja.StrokeCount, false));
                slots.Add((false, false));
                // 옛 'Core 데이터가 아니면 획수 자료 미검수(×0.85)' 감산은 2026-10-26 폐기(B3 — 검증 API-4).
                // S5c-2 부터 모든 글자의 StrokeCount 가 data/hanja_strokes.json(kTotalStrokes) 한 출처라 Core 여부가 획수 신뢰도와 무관하고
                // (Core 로더는 KangxiStrokes 만 채운다), '미검수' 노트는 다른 글자의 획수는 검수됐다고 오해하게 했다.
            }
            else
            {
                strokeCounts.Add(5); // 기본값
                hasUnknownStroke = true;
                terms.Add((name[i], null, 5, true));
                slots.Add((true, picks != null && i < picks.Name.Count && picks.Name[i].Kind == HanjaPickKind.None));
            }
        }

        if (strokeCounts.Count < 2)
        {
            explain.ResourceElement = ScoreExplain.Strokes(terms, name.Length, 15, 15, slots);
            return 15; // 50% of 30
        }

        int rawScore = FortuneUtils.EvaluateStrokeCount(strokeCounts[0], strokeCounts[1]);
        int score = (int)(rawScore * 0.2); // 20점 만점으로 환산
        int bandScore = score;

        // 획수 자료 신뢰도 가중치 — 획수를 모르는 글자(기본값 5로 채운 음절)가 섞일 때만 감산한다.
        // 획수 있음: 1.0 (Core 여부 무관 — 옛 Core 아님 ×0.85 는 2026-10-26 폐기, 위 주석)
        // 획수 미상: 0.75 (큰 감산)
        // 사용자가 비운 칸(userLeftBlank)도 같은 길을 탄다 — 5획으로 채우고 ×0.75. 합산에 쓰는 것은 앞 두 글자뿐이라 셋째 칸을 비우면
        // 합은 그대로인데 ×0.75 만 걸린다(산식은 그대로 두고 노트 문장만 가른다 — 비운 칸에 '획수 정보 부족'은 맞지 않는 말).
        if (hasUnknownStroke)
        {
            score = (int)Math.Round(score * 0.75);
            notes.Add(userLeftBlank
                ? "한자를 두지 않은 음절이 있어 획수 조화를 낮춰 계산했습니다 (감산)"
                : "일부 한자 획수 정보 부족 — 획수 조화 신뢰도 감산");
        }

        explain.ResourceElement = ScoreExplain.Strokes(terms.Take(2).ToList(), name.Length, bandScore, score, slots);
        return score;
    }

    // ===== 음양 점수 (20점 만점) =====

    private int CalculateYinYangScore(
        List<HanjaInfo?> selectedHanja,
        List<string> notes,
        HarmonyExplain explain)
    {
        int yinCount = 0;
        int yangCount = 0;
        var counted = new List<(string Hanja, int Strokes, string YinYang)>();

        foreach (var hanja in selectedHanja)
        {
            if (hanja == null) continue;

            string yinYang = hanja.YinYang;
            if (string.IsNullOrEmpty(yinYang) && hanja.StrokeCount > 0)
            {
                // fallback: 획수 기반 음양 (홀수=양, 짝수=음)
                yinYang = hanja.StrokeCount % 2 == 1 ? "陽" : "陰";
            }

            if (yinYang == "陰") yinCount++;
            else if (yinYang == "陽") yangCount++;
            if (yinYang is "陰" or "陽") counted.Add((hanja.Character, hanja.StrokeCount, yinYang));
        }

        if (yinCount == 0 && yangCount == 0)
        {
            explain.YinYang = ScoreExplain.YinYang(counted, 0, 0, 10);
            return 10; // 50% of 20
        }

        if (yinCount > 0 && yangCount > 0)
        {
            notes.Add($"음양 균형: 陰 {yinCount} / 陽 {yangCount}");
        }
        else if (yinCount > 0)
        {
            notes.Add($"음양: 陰 편중 ({yinCount})");
        }
        else
        {
            notes.Add($"음양: 陽 편중 ({yangCount})");
        }

        int rawScore = FortuneUtils.EvaluateYinYangBalance(yinCount, yangCount);
        explain.YinYang = ScoreExplain.YinYang(counted, yinCount, yangCount, (int)(rawScore * 0.1));
        return (int)(rawScore * 0.1); // 10점 만점으로 환산
    }

    // ===== 성+이름 조화 (10점 만점) =====

    private int CalculateSurnameHarmonyScore(string lastName, string name)
    {
        int score = 70; // 기본 점수

        int lastNameLength = lastName.Length;
        int nameLength = name.Length;
        int totalLength = lastNameLength + nameLength;

        if (totalLength == 3)
        {
            score = 100; // 3음절 최적
        }
        else if (totalLength == 4 && lastNameLength <= 2)
        {
            score = lastNameLength == 2 ? 90 : 85;
        }
        else if (lastNameLength == 1 && nameLength == 3)
        {
            score = 60; // 1+3
        }
        else if (totalLength >= 5)
        {
            score = 40; // 5음절+ 부자연스러움
        }
        else
        {
            score = 50;
        }

        // 발음 리듬 평가
        string fullName = lastName + name;
        int rhythmScore = KoreanUtils.EvaluateRhythm(fullName);
        score = (score + rhythmScore) / 2;

        score = Math.Max(0, Math.Min(100, score));
        return (int)(score * 0.1); // 10점 만점으로 환산
    }

    // ===== 발음오행 (음령오행) — 25점 만점 =====

    // 오행 상생(木→火→土→金→水→木)·상극(木克土, 土克水, 水克火, 火克金, 金克木)의 앞 → 뒤 판정은 KoreanUtils.GetEumryeongRelation 하나 —
    // 설명 문장(ExplanationEngine 강점·참고의 음령오행 줄)이 같은 판정을 쓴다(2026-11-27). 배점은 그대로다.
    private static int EvalElementRelation(string? a, string? b) => KoreanUtils.GetEumryeongRelation(a, b) switch
    {
        KoreanUtils.EumryeongRelation.Unknown => 60,
        KoreanUtils.EumryeongRelation.Same => 65,          // 비화 (같음)
        KoreanUtils.EumryeongRelation.Generating => 100,   // 상생 (정방향)
        KoreanUtils.EumryeongRelation.Overcoming => 20,    // 상극 (정방향)
        _ => 55,                                           // 기타 무관 (역방향 포함)
    };

    private int CalculatePronunciationElementScore(string lastName, string name, List<string> notes, HarmonyExplain explain)
    {
        // 사슬은 성씨 끝 글자 + 이름(2026-12-08 결정 10-2 — 복성의 성씨 안 쌍은 세지 않는다). 설명 줄과 같은 함수다
        var chainText = KoreanUtils.EumryeongChain(lastName, name);
        bool compoundSurname = lastName is { Length: > 1 };
        var elements = chainText.Select(KoreanUtils.GetEumryeongFiveElement).ToList();

        if (elements.Count < 2)
        {
            explain.PronunciationElement = ScoreExplain.PronunciationElement(chainText, elements, Array.Empty<int>(), false, 13, compoundSurname);
            return 13; // 50% of 25
        }

        var relations = new List<int>();
        for (int i = 0; i < elements.Count - 1; i++)
            relations.Add(EvalElementRelation(elements[i], elements[i + 1]));

        double avg = relations.Average();

        // 전체 상생 보너스
        bool allSheng = relations.All(r => r == 100);
        if (allSheng)
        {
            notes.Add($"발음오행 전체 상생: {string.Join("→", elements.Select(e => e ?? "?"))}");
            avg = Math.Min(100, avg + 10);
        }
        else
        {
            var chain = string.Join("→", elements.Select(e => e ?? "?"));
            notes.Add($"발음오행: {chain}");
        }

        int score = (int)(avg * 0.25); // 25점 만점
        score = Math.Max(0, Math.Min(25, score));
        explain.PronunciationElement = ScoreExplain.PronunciationElement(chainText, elements, relations, allSheng, score, compoundSurname);
        return score;
    }

    // ===== 수리사격 (원형이정) — 15점 만점 =====

    /// <summary>
    /// 81수리 등급. 대길(GreatFortune) ~ 대흉(GreatMisfortune) 5단계.
    /// </summary>
    private enum SuriGrade { GreatFortune, MediumFortune, Neutral, MinorMisfortune, GreatMisfortune }

    // 대길수(大吉) — 38개
    private static readonly HashSet<int> GreatFortuneNumbers = new()
    {
        1, 3, 5, 6, 7, 8, 11, 13, 15, 16, 17, 18, 21, 23, 24, 25, 29,
        31, 32, 33, 35, 37, 39, 41, 45, 47, 48, 52, 57, 58,
        61, 63, 65, 67, 68, 73, 81
    };
    // 중길수(中吉) — 추가 격려 의미
    private static readonly HashSet<int> MediumFortuneNumbers = new() { 38, 75 };
    // 평수(平) — 좋지도 나쁘지도 않음
    private static readonly HashSet<int> NeutralNumbers = new() { 27, 51 };
    // 대흉수(大凶) — 회피 권장
    private static readonly HashSet<int> GreatMisfortuneNumbers = new()
    {
        2, 4, 9, 10, 12, 14, 19, 20, 22, 28, 34, 42, 43, 44, 46, 49,
        53, 54, 56, 59, 62, 69, 70, 74, 76, 77, 78, 79, 80
    };

    private static SuriGrade GetSuriGrade(int n)
    {
        if (n <= 0) return SuriGrade.Neutral;
        int v = n > 81 ? n % 81 : n;
        if (v == 0) v = 81;

        if (GreatFortuneNumbers.Contains(v)) return SuriGrade.GreatFortune;
        if (MediumFortuneNumbers.Contains(v)) return SuriGrade.MediumFortune;
        if (NeutralNumbers.Contains(v)) return SuriGrade.Neutral;
        if (GreatMisfortuneNumbers.Contains(v)) return SuriGrade.GreatMisfortune;
        // 나머지는 소흉(小凶)
        return SuriGrade.MinorMisfortune;
    }

    /// <summary>
    /// 표시용 등급 말 — '대흉/대길' 같은 길흉 단정 대신 "전통적으로 어떻게 분류하는 수인지"로 쓴다.
    /// 수리 길흉은 전통 성명학의 분류일 뿐 검증된 주장이 아니어서(국민 다빈도 이름 김민준에도
    /// '대흉' 2개가 붙었다) 노트 머리에 '전통 81수리, 참고'를 함께 밝힌다. 점수(GradeScore)는 그대로.
    /// </summary>
    private static string GradeLabel(SuriGrade g) => g switch
    {
        SuriGrade.GreatFortune => "길한 수",
        SuriGrade.MediumFortune => "비교적 길한 수",
        SuriGrade.Neutral => "보통",
        SuriGrade.MinorMisfortune => "다소 꺼리는 수",
        SuriGrade.GreatMisfortune => "피하는 수",
        _ => "?"
    };

    private static int GradeScore(SuriGrade g) => g switch
    {
        SuriGrade.GreatFortune => 4,
        SuriGrade.MediumFortune => 3,
        SuriGrade.Neutral => 2,
        SuriGrade.MinorMisfortune => 1,
        SuriGrade.GreatMisfortune => 0,
        _ => 2
    };

    /// <summary>
    /// 수리사격(원형이정) 네 격 — 통용 정의(2026-11-27 사용자 결정 '수리사격 = 통용 원형이정으로 바꾼다', 점수가 바뀐다).
    /// <paramref name="surnameStrokes"/> 는 성씨 획수(복성은 두 글자 합), <paramref name="nameStrokes"/> 는 이름 음절마다의 획수(한자를 두지 않은 칸은 0).
    /// <list type="bullet">
    /// <item>2음절(성 + 이름 두 글자 — 기본형): 원격 = 이름 두 글자 합 · 형격 = 성 + 이름 첫 글자 · 이격 = 성 + 이름 끝 글자 · 정격 = 성 + 이름 전체.
    ///   사주코드 '81수리와 사격'(sajucode.blog/81-suri-sagyeok-guide) 표, TAROT cafe '성명학(1)-수리론'(m.cafe.daum.net/TAROTcafe/94r3/1)의
    ///   '원격 이름첫자와 둘째자 합·형격 성과 이름 첫자의 합·이격 성과 이름 끝자의 합·정격 총 획수'와 박영수 예, 대전일보 칼럼 '[이름과 운명] 원형이정 법칙'
    ///   (2016-04-29 — 상·하명자), 인터넷 한국작명연구원 성명학(irum.com/Resource/Theory/10131)이 모두 이 셈이다.</item>
    /// <item>외자(이름 한 글자): 원격 = 이름 글자 · 형격 = 정격 = 성 + 이름 · 이격 = 성씨 획수만. TAROT cafe 수리론의 鄭雄 예(이격 = 鄭 19)와
    ///   인터넷 한국작명연구원의 외자 예(원격 5 · 형격 13 · 이격 8 · 정격 13 — 형격 − 원격으로 보면 성 8획, 이격이 그 8)가 이 셈이고, 미소 한국작명원 상담 답변
    ///   (miso.co.kr/Support/QaView/1016 — '성씨 姜의 획수가 9획인 관계로' 외자 사격 중 둘이 좋지 않다)도 성씨 획수가 그대로 한 격이 된다는 전제다.
    ///   옛 코드는 이격 = 이름 글자(원격과 같은 수)였다.</item>
    /// <item>복성: 성 두 글자 획수를 합해 성씨 획수 하나로 쓴다(<see cref="SurnameData.ResolveStrokes"/> — 그대로). TAROT cafe 수리론의 南宮錫(성 19)·乙支文德,
    ///   인터넷 한국작명연구원의 복성 외자 예(이격 19 = 南宮), 신비사주 카페 오격 예(황보 = 9 + 7)가 모두 합으로 센다.</item>
    /// <item>이름 세 글자 이상: 첫 글자를 상명자, 나머지를 묶어 하명자로 본다 — 원격 = 이름 전체 합 · 형격 = 성 + 첫 글자 · 이격 = 성 + 첫 글자를 뺀 나머지 합 ·
    ///   정격 = 전체 합. 이 경우를 숫자로 보인 자료는 신비사주 카페 오격 글(m.cafe.daum.net/sinbisaju/ZuRA/81 — 김마리아: 성 + 마 12 · 마리아 11 · 성 + 리아 15 · 19)
    ///   하나뿐이었다(다른 자료는 성 1 + 이름 2 만 다룬다). 이격 = 정격 − 첫 글자라 2음절 셈(성 + 끝 글자)을 그대로 넓힌 꼴이다.
    ///   옛 코드는 이격 = 이름 앞 두 글자라 셋째 글자가 정격에만 들어갔다.</item>
    /// </list>
    /// 81수리 길흉 표(<see cref="GetSuriGrade"/>)와 배점은 그대로다. 테스트(HarmonyAutoPathPinTests 사본·EvaluateUserHanjaTests)가 이 정의를 따로 센다.
    /// </summary>
    public static (int Won, int Hyeong, int I, int Jeong) SuriSagyeok(int surnameStrokes, IReadOnlyList<int> nameStrokes)
    {
        int first = nameStrokes.Count > 0 ? nameStrokes[0] : 0;
        int nameSum = nameStrokes.Sum();
        int s = surnameStrokes;

        if (nameStrokes.Count <= 1)
            return (first, s + first, s, s + first);   // 외자 — 이격은 성씨 획수만

        return (nameSum, s + first, s + (nameSum - first), s + nameSum);
    }

    private int CalculateSuriSagyeokScore(string lastName, List<HanjaInfo?> selectedHanja, List<string> notes, HanjaPicks? picks, HarmonyExplain explain)
    {
        // 성씨 획수 — 성씨 대표 한자 표(이 → 李 7획, 복성은 두 글자 합). 2026-10-22 S5a 전에는 성씨 첫 글자 독음의
        // 관련도 1순위 한자를 썼다(이 → 11획, 박 → 16획, 남궁 → '남' 한 글자만 — 감사 BT-3). 표에 없는 성씨만 그 방식으로 추정한다.
        var surname = SurnameData.ResolveStrokes(lastName);
        int s = surname.Strokes;
        // 사용자가 성씨 한자를 골랐으면(2026-11 한자 입력) 그 글자들의 획수 합 — 한 글자라도 못 정했으면 0(ResolveStrokes 와 같은 규칙).
        // 사용자가 비운 이름 칸은 아래에서 0획으로 센다(2음절 첫 칸을 비우면 원격 = 끝 글자, 형격 = 성씨 획수) — 획수 조화의 5획 가정과 다르지만 그대로 둔다.
        if (picks?.Surname is { } pickedSurname)
            s = pickedSurname.Any(h => h == null || h.StrokeCount <= 0) ? 0 : pickedSurname.Sum(h => h!.StrokeCount);
        var nameStrokes = selectedHanja.Select(h => h?.StrokeCount ?? 0).ToList();

        // 획수 불명 글자가 과반이면 스킵
        int unknown = nameStrokes.Count(x => x == 0) + (s == 0 ? 1 : 0);
        if (unknown > nameStrokes.Count / 2 + 1)
        {
            notes.Add("수리사격: 획수 정보 부족으로 계산 생략");
            explain.SuriSagyeok = ScoreExplain.SuriSkipped(7);
            return 7; // 중간값
        }

        var (won, hyeong, i, jeong) = SuriSagyeok(s, nameStrokes);

        // 81수리 5단계 분류 — 각 격당 0~4점 가산, 최대 16점 → 15점 만점 환산
        var wonGrade = GetSuriGrade(won);
        var hyeongGrade = GetSuriGrade(hyeong);
        var iGrade = GetSuriGrade(i);
        var jeongGrade = GetSuriGrade(jeong);

        int totalPoints = GradeScore(wonGrade) + GradeScore(hyeongGrade)
                        + GradeScore(iGrade) + GradeScore(jeongGrade);

        notes.Add($"수리사격(전통 81수리, 참고): 원격 {won}({GradeLabel(wonGrade)}) · 형격 {hyeong}({GradeLabel(hyeongGrade)}) · " +
                  $"이격 {i}({GradeLabel(iGrade)}) · 정격 {jeong}({GradeLabel(jeongGrade)})");

        // 한자를 지정하지 않은 요청(picks == null)의 한자는 모두 HanjaSelector가 자동 배정한 것이다 —
        // 순우리말 이름(제갈하늘 → 荷+乻)에도 획수 수리가 매겨지므로, 기준 한자와 달라질 수 있음을 함께 알린다.
        // 성씨는 대표 한자 표에 있으면 그 한자를 밝히고(가장 흔한 한자로 본 것이라 다른 본관 한자면 달라진다),
        // 표에 없으면 독음으로 고른 추정이라고 말한다. 두 문장 모두 '추정'을 담아 화면 노트 극성(주의)이 그대로다.
        // 한자를 지정한 요청(2026-11 한자 입력)은 무엇을 고르고 무엇이 자동인지에 맞춰 세 조각을 이어 쓴다(SuriBasisNoteForPicks).
        if (selectedHanja.Any(h => h != null))
        {
            if (picks == null)
                notes.Add(surname.FromTable && s > 0
                    ? $"획수는 성씨의 가장 흔한 한자({surname.Hanja})와 이름 음절에 자동으로 고른 한자로 추정했어요. " +
                      "실제 한자가 다르면 수리가 달라질 수 있어요."
                    : "획수는 성씨와 이름 음절에 자동으로 고른 한자 기준이에요(성씨 한자도 추정이에요). " +
                      "실제 한자가 다르면 수리가 달라질 수 있어요.");
            else
                notes.Add(SuriBasisNoteForPicks(picks, selectedHanja, surname, s));
        }

        // 16점 만점 → 15점 만점 환산 (Math.Round로 일관성)
        int suriScore = (int)Math.Round(totalPoints * (15.0 / 16.0));
        explain.SuriSagyeok = ScoreExplain.Suri(totalPoints, suriScore);
        return suriScore;
    }

    /// <summary>
    /// 한자를 지정한 요청의 수리 기준 노트 — 이름 조각 + 성씨 조각 + 획수 조각을 빈칸 하나로 잇는다(설계서 §9-5 (1)).
    /// 경우 수(이름 3 × 성씨 3)를 문장 아홉 개로 쓰지 않으려는 꼴이다. 획수 조각에 늘 '참고'가 들어가 화면 노트 극성이 중립이고,
    /// 길흉을 단정하는 말은 쓰지 않는다. 문장은 이 파일에 리터럴로 둔다 — 프런트 tests/note-polarity.test.mjs 가 이 파일의 문자열을 직접 읽는다.
    /// </summary>
    private static string SuriBasisNoteForPicks(
        HanjaPicks picks, List<HanjaInfo?> selectedHanja, SurnameData.SurnameStrokes surname, int surnameStrokes)
    {
        // 계산에 쓴 이름 글자(한자가 있는 칸)가 고른 것인지 자동인지 — 비운 칸은 글자가 없어 세지 않는다
        bool usedPicked = false, usedAuto = false;
        for (int i = 0; i < selectedHanja.Count; i++)
        {
            if (selectedHanja[i] == null) continue;
            if (i < picks.Name.Count && picks.Name[i].Kind == HanjaPickKind.Picked) usedPicked = true;
            else usedAuto = true;
        }

        string namePart = usedPicked && !usedAuto
            ? "이름 획수는 고른 한자로 셌어요."
            : usedPicked
                ? "이름 획수는 고른 한자와 자동으로 고른 한자를 함께 셌어요. 자동으로 고른 글자는 추정이라 실제 한자가 다르면 수리가 달라질 수 있어요."
                : "이름 획수는 자동으로 고른 한자로 추정했어요. 실제 한자가 다르면 수리가 달라질 수 있어요.";

        string surnamePart;
        if (picks.Surname != null)
            // 복성에서 한 글자만 골랐는데 나머지 자리의 한자를 정하지 못하면(표 밖 성씨의 한자 독음 없는 음절) 성씨 획수는 0 이다
            surnamePart = surnameStrokes > 0
                ? $"성씨 획수는 고른 한자({picks.SurnameText})로 셌어요."
                : "성씨는 한자를 정하지 못한 글자가 있어 성씨 획수를 빼고 셌어요.";
        else
            surnamePart = surname.FromTable && surnameStrokes > 0
                ? $"성씨는 기본으로 두는 한자({surname.Hanja})로 추정했어요."
                : "성씨 한자는 추정이에요.";

        return $"{namePart} {surnamePart} 획수는 유니코드 총획 기준이라 작명소의 원획과 다를 수 있으니 수리는 참고로 봐 주세요.";
    }

    // ===== gender 보정 =====

    private static int CalculateGenderBonus(List<HanjaInfo?> selectedHanja, string gender)
    {
        if (string.IsNullOrEmpty(gender) || gender.Equals("none", StringComparison.OrdinalIgnoreCase))
            return 0;

        var genderPref = ParseGenderPref(gender);
        if (genderPref == GenderPreference.Neutral)
            return 0;

        int bonus = 0;
        foreach (var hanja in selectedHanja)
        {
            if (hanja == null) continue;
            // 쓸 수 없는 글자(불용·뜻 없음)의 성별 값은 세지 않는다 — 미학 성별 보너스(AestheticEngine.EvaluateGenderBonus)와 같은 조건이고
            // 2026-10-26 점수 정책('불용 글자는 어디서도 세지 않는다')과 맞춘 것이다(2026-11 한자 입력 — 사용자가 불용 글자를 고를 수 있게 되면서
            // 같은 글자를 미학은 0, 조화는 +5/−3 으로 세게 됐다: 여아 '미' 칸의 媚). 자동 배정 결과는 그대로다 — HanjaSelector.Select 는 불용 글자를
            // 고르지 않고, 뜻 없는 글자는 모두 성별 Neutral 이다(EvaluateUserHanjaTests 가 이 두 데이터 사실을 단언한다).
            if (!HanjaSelector.IsUsableNameHanja(hanja)) continue;
            if (hanja.GenderPref == GenderPreference.Neutral) continue;

            if (hanja.GenderPref == genderPref)
                bonus += 5; // 일치 가점
            else
                bonus -= 3; // 불일치 감점
        }

        return bonus;
    }
}
