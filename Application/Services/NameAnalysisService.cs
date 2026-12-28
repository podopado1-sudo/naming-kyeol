using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Domain.Models.Saju;

namespace NameForm.Application.Services;

/// <summary>
/// 이름 분석/검증 서비스
/// 기존 엔진들을 조합하여 이름의 종합 분석 결과를 제공
/// </summary>
public class NameAnalysisService : INameAnalysisService
{
    private readonly IScoringService _scoringService;
    private readonly IAestheticEngine _aestheticEngine;
    private readonly IRarityScoringEngine _rarityScoringEngine;
    private readonly IExplanationEngine _explanationEngine;
    private readonly INameReversalEngine _nameReversalEngine;
    private readonly ISajuCalculationService _sajuCalculationService;
    private readonly IYongshinCalculationService _yongshinCalculationService;
    private readonly ILogger<NameAnalysisService> _logger;

    public NameAnalysisService(
        IScoringService scoringService,
        IAestheticEngine aestheticEngine,
        IRarityScoringEngine rarityScoringEngine,
        IExplanationEngine explanationEngine,
        INameReversalEngine nameReversalEngine,
        ISajuCalculationService sajuCalculationService,
        IYongshinCalculationService yongshinCalculationService,
        ILogger<NameAnalysisService> logger)
    {
        _scoringService = scoringService;
        _aestheticEngine = aestheticEngine;
        _rarityScoringEngine = rarityScoringEngine;
        _explanationEngine = explanationEngine;
        _nameReversalEngine = nameReversalEngine;
        _sajuCalculationService = sajuCalculationService;
        _yongshinCalculationService = yongshinCalculationService;
        _logger = logger;
    }

    public async Task<NameAnalysisResponseDto> AnalyzeNameAsync(NameAnalysisRequestDto request)
    {
        // 다듬은 값(NFC·앞뒤 공백 — NameInput)으로 채점한다. 컨트롤러가 다듬어 넘기지만, 서비스를 바로 부르는 경로에서도 끝 공백 '서윤 '이
        // 3음절(공백 한 칸)로 채점돼 유니크 10 → 90 이 되지 않게(contract/C5·rt-core/CF-01)
        var firstName = NameInput.Clean(request.FirstName);
        var lastName = NameInput.Clean(request.LastName);
        var fullName = lastName + firstName;
        // gender/tone 정규화 — ScoringService와 동일 규칙
        var tone = ScoringService.NormalizeTone(request.Tone);
        var gender = ScoringService.NormalizeGender(request.Gender);

        _logger.LogInformation("이름 분석 요청: {FullName}", fullName);

        // BirthTime 파싱 — HH:mm·HH:mm:ss 만(BirthInput). 형식이 틀린 값은 컨트롤러가 먼저 400 으로 막는다
        // (옛 TimeSpan.TryParse 는 '1.02:00'을 하루 뒤로 읽어 다른 날의 원국을 냈다)
        var birthTime = BirthInput.ParseOptionalTime(request.BirthTime);

        // 채점 — BirthDate 있으면 ScoringService 단일 진입점 (smart/evaluate와 동등성 보장),
        // 없으면 미학+희귀도만 별도 계산
        int aestheticScore;
        int? harmonyScore = null;
        int rarityScore;
        int finalScore;
        // 점수가 쓴 배정 한자(출생일이 있을 때만 — ScoringService.AssignedHanja). 큰 카드·이유의 한자 줄·용신 배지가 이 한자를 쓴다.
        IReadOnlyList<HanjaData.HanjaInfo?>? assignedHanja = null;

        // 출생일 — 엄격 yyyy-MM-dd(BirthInput). 옛 DateTime.TryParse 는 '…Z'·'+09:00' 이 붙으면 서버 지역 시간으로 바뀐 날짜를 썼다.
        // 비었으면 출생일 없이(미학·희귀도만), 형식이 틀리면 입력 검증 예외(컨트롤러가 형식·범위를 먼저 본다 — 서비스를 바로 부를 때의 방어)
        DateTime? birthDateParsed = null;
        if (!string.IsNullOrWhiteSpace(request.BirthDate))
        {
            if (!BirthInput.TryParseDate(request.BirthDate, out var bd))
                throw new InputValidationException("생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)");
            birthDateParsed = bd;
        }

        if (birthDateParsed.HasValue)
        {
            var score = await _scoringService.EvaluateAsync(
                firstName, lastName, birthDateParsed.Value, gender, tone, birthTime);
            aestheticScore = score.AestheticScore;
            harmonyScore = score.HarmonyScore;
            rarityScore = score.RarityScore;
            finalScore = score.FinalScore;
            assignedHanja = score.AssignedHanja;
        }
        else
        {
            aestheticScore = await _aestheticEngine.CalculateScoreAsync(firstName, lastName, tone);
            rarityScore = await _rarityScoringEngine.CalculateRarityScoreAsync(firstName);
            finalScore = aestheticScore;
        }

        // 5. 추천 이유 — 종합 줄은 히어로(FinalScore)와 같은 값으로, 출생일이 없으면 조화는 '미산정'.
        //    (전엔 조화를 50으로 메워 '종합 68점 — 미학 75 · 조화 50'이 히어로 '종합 75' 옆에 떴다.)
        //    엔진 인터페이스가 정수 조화를 받아 미학 값을 넘기지만, 그 값은 종합 줄에만 쓰이고 그 줄은 바로 다시 쓴다.
        //    출생일이 있으면 점수(조화 자원오행·성별, 미학 성별 보너스)가 쓴 배정 한자를 넘겨 '한자 뜻' 줄이 큰 카드와 같은 글자를 든다.
        //    출생일이 없으면 배정 한자가 없어(미학은 성별 없이 채점) '한자 뜻' 대신 '한자 예'(음절별 1순위 후보) 줄이 나온다.
        var reasons = await _explanationEngine.GenerateReasonsAsync(
            firstName, aestheticScore, harmonyScore ?? aestheticScore, assignedHanja, lastName);
        ExplanationEngine.AlignOverallReason(reasons, finalScore, aestheticScore, harmonyScore);

        // 6. 한자 분석 — 출생일이 있으면 점수가 쓴 배정 한자를 음절별 첫 후보(큰 카드)로
        var hanjaBreakdown = AnalyzeHanja(firstName, assignedHanja);

        // 7. 강점/약점
        var (strengths, weaknesses) = EvaluateStrengthsAndWeaknesses(
            aestheticScore, harmonyScore, rarityScore, firstName, lastName);

        // 8. 뒤집기 변형
        var reversalVariants = await _nameReversalEngine.GenerateVariantsAsync(firstName);

        // 9. 사주 원국 (생년월일 제공 시)
        SajuChartDto? sajuDto = null;
        if (birthDateParsed.HasValue)
        {
            var chart = _sajuCalculationService.CalculateChart(birthDateParsed.Value, birthTime, request.BirthplaceCode);
            var yongshinResult = _yongshinCalculationService.Calculate(chart);
            sajuDto = SajuDtoMapper.ToDto(chart, yongshinResult, hanjaBreakdown);
        }

        // 10. 음령오행 분석
        var eumryeongAnalysis = AnalyzeEumryeong(firstName);

        return new NameAnalysisResponseDto
        {
            FullName = fullName,
            AestheticScore = aestheticScore,
            HarmonyScore = harmonyScore,
            RarityScore = rarityScore,
            FinalScore = finalScore,
            HanjaBreakdown = hanjaBreakdown,
            Strengths = strengths,
            Weaknesses = weaknesses,
            Reasons = reasons,
            ReversalVariants = reversalVariants.Select(v => new NameVariantDto
            {
                Name = v.Name,
                VariationType = v.VariationType,
                Description = v.Description
            }).ToList(),
            Saju = sajuDto,
            EumryeongAnalysis = eumryeongAnalysis,
        };
    }

    // 사주 원국·용신 → DTO 매핑은 SajuDtoMapper(2026-11 /ohaeng 과 공용 — 옛 private MapToSajuDto·MapYongshinDto·MapPillar 를 본문 그대로 옮김)

    /// <summary>
    /// 음령오행 분석: 초성 기반 오행 분류
    /// </summary>
    private static EumryeongAnalysisDto AnalyzeEumryeong(string firstName)
    {
        var syllables = new List<EumryeongSyllableDto>();
        var elementCount = new Dictionary<string, int>
        {
            ["木"] = 0, ["火"] = 0, ["土"] = 0, ["金"] = 0, ["水"] = 0
        };

        foreach (var c in firstName)
        {
            var (initial, _, _) = KoreanUtils.Decompose(c);
            var element = KoreanUtils.GetEumryeongFiveElement(c);

            syllables.Add(new EumryeongSyllableDto
            {
                Syllable    = c.ToString(),
                Initial     = initial,
                FiveElement = element,
            });

            if (element != null && elementCount.ContainsKey(element))
                elementCount[element]++;
        }

        // 대표 오행 — 가장 많은 오행이 하나일 때만. 동률(서 金·윤 土 = 1:1)이면 null 이고 화면(DetailMid)은 그 줄을 그리지 않는다(2026-11-27).
        // 옛 코드는 개수 내림차순 안정 정렬의 첫 항목이라 동률이면 木火土金水 선언 순서의 앞이 '대표'로 찍혔다(서윤 → 土, 하늘 → 火).
        int maxCount = elementCount.Values.Max();
        var topElements = elementCount.Where(kv => maxCount > 0 && kv.Value == maxCount).Select(kv => kv.Key).ToList();
        string? dominantElement = topElements.Count == 1 ? topElements[0] : null;

        return new EumryeongAnalysisDto
        {
            Syllables      = syllables,
            ElementCount   = elementCount,
            DominantElement = dominantElement,
        };
    }

    /// <summary>음절별 후보 카드 수 (/analysis '쓸 수 있는 한자 후보')</summary>
    public const int HanjaOptionsPerSyllable = 10;

    /// <summary>
    /// 이름의 각 음절에 대해 쓸 수 있는 한자 후보를 조회 — 표시 후보 정렬(HanjaSelector.OrderForDisplay: 불용·뜻 없는 글자 제외,
    /// 빈출·비약자 우선) 상위 <see cref="HanjaOptionsPerSyllable"/>개. /evaluate 후보 표·ExplanationEngine 폴백('한자 예' 줄)과 같은
    /// 표시 경로라 큰 카드(첫 후보)가 '한자 예' 줄과 같은 글자다.
    /// 전엔 FindByReading(...).Take(10) 그대로라 서=西·우=雨·한=寒·별=別(weak)가 큰 카드에, 恨·愚·塵(불용)이 후보에 나왔다
    /// (2026-10-23 검증 API-3 → 10-26 B8).
    /// 출생일이 있으면 점수(ScoringService)가 쓴 배정 한자(<paramref name="assigned"/>)를 그 음절 첫 후보(큰 카드)로 앞세운다 —
    /// /evaluate 후보 표 첫 칸(NameEvaluationService.BuildHanjaCandidates)과 같은 방식. 조화의 자원오행·성별과 미학 성별 보너스가
    /// 이 글자로 매겨지므로, 화면에서 가장 크게 보이는 한자가 점수의 한자다(2026-10-26 결정 ③ — 성별 판정은 사용자가 보는 한자로).
    /// 쓸 수 없는 글자(불용·뜻 없음)는 앞세우지 않는다. 용신 적합(nameFitsYongshin)은 이 큰 카드로 계산한다.
    /// </summary>
    private List<HanjaBreakdownDto> AnalyzeHanja(string firstName, IReadOnlyList<HanjaData.HanjaInfo?>? assigned)
    {
        var breakdown = new List<HanjaBreakdownDto>();

        for (int i = 0; i < firstName.Length; i++)
        {
            var syllableStr = firstName[i].ToString();
            var hanjaList = HanjaSelector.OrderForDisplay(HanjaData.FindByReading(syllableStr)).ToList();

            var pick = assigned != null && i < assigned.Count ? assigned[i] : null;
            if (pick != null && HanjaSelector.IsUsableNameHanja(pick))
            {
                hanjaList.RemoveAll(h => h.Character == pick.Character);
                hanjaList.Insert(0, pick);
            }

            breakdown.Add(new HanjaBreakdownDto
            {
                Syllable = syllableStr,
                // 후보 0개 음절(글자가 모두 불용·순우리말 음절)에만 안내 — /evaluate 후보 표와 같은 문구(HanjaSelector.NoHanjaNoteFor)
                NoHanjaNote = hanjaList.Count == 0 ? HanjaSelector.NoHanjaNoteFor(syllableStr) : null,
                PossibleHanja = hanjaList.Take(HanjaOptionsPerSyllable).Select(h => new HanjaOptionDto
                {
                    Character       = h.Character,
                    Meaning         = h.Meaning ?? "",
                    FiveElement     = h.FiveElement,
                    Category        = h.Category,
                    StrokeCount     = h.StrokeCount > 0 ? h.StrokeCount : null,
                    KangxiStrokes   = h.KangxiStrokes > 0 ? h.KangxiStrokes : null,
                    ConfidenceGrade = h.ConfidenceGrade,
                    ResourceGrade   = h.ResourceGrade,
                    VReasons        = h.VReasons.ToList(),
                    Rationale       = string.IsNullOrEmpty(h.Rationale) ? null : h.Rationale,
                }).ToList()
            });
        }

        return breakdown;
    }

    /// <summary>
    /// 점수 기반 강점/약점 분석
    /// </summary>
    private (List<string> strengths, List<string> weaknesses) EvaluateStrengthsAndWeaknesses(
        int aestheticScore, int? harmonyScore, int rarityScore, string firstName, string lastName)
    {
        var strengths = new List<string>();
        var weaknesses = new List<string>();

        // 미학 점수 분석
        // 미학 총점은 발음·리듬·음절·세대 중립·의미의 합이라 '발음과 리듬'만의 평으로 쓰지 않는다(2026-11-27 — 발음 30/30 인 이름도
        // 감점으로 총점이 낮으면 '발음이나 리듬에 개선 여지'라고 적었다). 발음·리듬 자체의 평은 설명 엔진의 발음 줄이 맡는다
        if (aestheticScore >= 80)
            strengths.Add($"미학 점수가 높습니다 (미학 {aestheticScore}점)");
        else if (aestheticScore >= 60)
            strengths.Add($"미학 점수가 양호합니다 (미학 {aestheticScore}점)");
        else
            weaknesses.Add($"미학 점수가 낮은 편입니다 — 항목별 점수는 이름 평가에서 볼 수 있어요 (미학 {aestheticScore}점)");

        // 조화 점수 분석
        if (harmonyScore.HasValue)
        {
            if (harmonyScore >= 80)
                strengths.Add($"출생 정보와 높은 조화를 보입니다 (조화 {harmonyScore}점)");
            else if (harmonyScore >= 60)
                strengths.Add($"출생 정보와 적절히 조화됩니다 (조화 {harmonyScore}점)");
            else
                weaknesses.Add($"출생 정보와의 조화도가 낮습니다 (조화 {harmonyScore}점)");
        }

        // 유니크 지수 분석
        if (rarityScore >= 70)
            strengths.Add($"독창적이고 차별화된 이름입니다 (유니크 {rarityScore}점)");
        else if (rarityScore >= 40)
            strengths.Add($"적당한 독창성을 가진 이름입니다 (유니크 {rarityScore}점)");
        else
            weaknesses.Add($"흔한 이름에 속합니다 (유니크 {rarityScore}점)");

        // 이름 길이 분석
        if (firstName.Length == 2)
            strengths.Add("2음절 이름으로 부르기 편합니다");
        else if (firstName.Length >= 4)
            weaknesses.Add($"이름이 {firstName.Length}음절로 다소 깁니다");

        // 성+이름 조합 길이
        var fullLength = lastName.Length + firstName.Length;
        if (fullLength == 3)
            strengths.Add("전체 3음절로 이상적인 길이입니다");
        else if (fullLength >= 5)
            weaknesses.Add($"전체 {fullLength}음절로 다소 깁니다");

        // 한자 의미 유무 — 후보 카드와 같은 기준(불용·뜻 없는 글자 제외). 사전 독음만 보면 글자가 모두 불용인 음절(몰=沒 등)도
        // '한자 의미를 부여할 수 있는 이름'으로 셌다(2026-10-26 불용 10차)
        var hasHanja = firstName.Any(c =>
            HanjaSelector.OrderForDisplay(HanjaData.FindByReading(c.ToString())).Any());
        if (hasHanja)
            strengths.Add("한자 의미를 부여할 수 있는 이름입니다");
        else
            weaknesses.Add("한자 매핑이 어려운 이름입니다");

        return (strengths, weaknesses);
    }
}
