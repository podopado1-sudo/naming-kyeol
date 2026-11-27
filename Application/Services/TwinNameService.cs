using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Services;

/// <summary>
/// 쌍둥이/형제 이름 서비스
/// TwinNameEngine으로 세트 생성 후 개별 채점
/// </summary>
public class TwinNameService : ITwinNameService
{
    private readonly ITwinNameEngine _twinNameEngine;
    private readonly IScoringService _scoringService;
    private readonly IExplanationEngine _explanationEngine;
    private readonly ILogger<TwinNameService> _logger;

    public TwinNameService(
        ITwinNameEngine twinNameEngine,
        IScoringService scoringService,
        IExplanationEngine explanationEngine,
        ILogger<TwinNameService> logger)
    {
        _twinNameEngine = twinNameEngine;
        _scoringService = scoringService;
        _explanationEngine = explanationEngine;
        _logger = logger;
    }

    public async Task<TwinNameResponseDto> GenerateTwinNamesAsync(TwinNameRequestDto request)
    {
        _logger.LogInformation("쌍둥이 이름 요청: 성={LastName}, 자녀수={ChildCount}",
            request.LastName, request.ChildCount);

        // 생년월일 — 엄격 yyyy-MM-dd. 옛 코드는 파싱이 실패하면 서버 시계(운영 = UTC)의 오늘로 대신해 오늘 날짜의 사주를 오류 없이 냈다(BI-12 —
        // 컨트롤러가 먼저 막아 화면에서는 닿지 않았다). 이제 입력 검증 예외 — 컨트롤러가 400 으로 돌려준다
        if (!BirthInput.TryParseDate(request.BirthDate, out var birthDate))
            throw new InputValidationException("생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.");

        // 성별·톤 소문자(11/26 쌍둥이 수정의 남은 것) — 엔진은 "male"·"soft" 로 비교한다. 대문자로 온 'Female'·'Soft' 가 거르기·톤 가점을 빠뜨리지 않게
        // ScoringService 와 같은 정규화(모르는 값은 none·neutral)
        var gender = ScoringService.NormalizeGender(request.Gender);
        var tone = ScoringService.NormalizeTone(request.Tone);

        // 출생 시각 — HH:mm·HH:mm:ss 만(형식이 틀린 값은 컨트롤러가 먼저 400)
        var birthTime = BirthInput.ParseOptionalTime(request.BirthTime);

        // 세트 생성
        var twinSets = await _twinNameEngine.GenerateTwinSetsAsync(
            request.LastName, birthDate, gender, tone,
            request.ChildCount, request.ExistingSiblingNames);

        // 각 이름 개별 채점
        var scoredSets = new List<TwinNameSetDto>();
        foreach (var set in twinSets)
        {
            var scoredNames = new List<TwinCandidateDto>();
            foreach (var name in set.Names)
            {
                // ScoringService 단일 진입점 — smart/evaluate와 점수 동등성 보장
                var score = await _scoringService.EvaluateAsync(
                    name, request.LastName, birthDate, gender, tone, birthTime);
                // 이유의 한자 줄도 점수가 쓴 배정 한자로(미학 성별 판정·조화와 같은 목록 — 2026-10-26 결정 ③).
                // 옛 호출은 한자를 넘기지 않아 음절별 표시 1순위 '한자 예'가 나와, 카드에 보인 한자와 점수의 한자가 달랐다.
                var reasons = await _explanationEngine.GenerateReasonsAsync(
                    name, score.AestheticScore, score.HarmonyScore, score.AssignedHanja, request.LastName);

                scoredNames.Add(new TwinCandidateDto
                {
                    Name = name,
                    AestheticScore = score.AestheticScore,
                    HarmonyScore = score.HarmonyScore,
                    FinalScore = score.FinalScore,
                    Reasons = reasons
                });
            }

            scoredSets.Add(new TwinNameSetDto
            {
                Theme = set.Theme,
                ThemeDescription = set.ThemeDescription,
                Names = scoredNames,
                CoherenceScore = set.CoherenceScore
            });
        }

        // 세트를 조화도 순으로 정렬, 상위 10개
        scoredSets = scoredSets
            .OrderByDescending(s => s.CoherenceScore)
            .ThenByDescending(s => s.Names.Average(n => n.FinalScore))
            .Take(10)
            .ToList();

        return new TwinNameResponseDto
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            NameSets = scoredSets
        };
    }
}
