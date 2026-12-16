using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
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
                reasons = WithPureKoreanMeaning(name, reasons, score.AssignedHanja);

                scoredNames.Add(new TwinCandidateDto
                {
                    Name = name,
                    AestheticScore = score.AestheticScore,
                    HarmonyScore = score.HarmonyScore,
                    FinalScore = score.FinalScore,
                    Hanja = PureKoreanNameEngine.IsPureKoreanSeoName(name) || score.AssignedHanja is not { Count: > 0 } assigned || assigned.Any(h => h == null)
                        ? null
                        : string.Concat(assigned.Select(h => h!.Character)),
                    MeaningPhrase = NameMeaningPhrase.ForCard(name, score.AssignedHanja),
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

        // 세트를 조화도 순으로 정렬, 상위 10개 — 한 이름은 두 세트까지만(2026-11-27 twin-duplicate-sets: '우선'이 세 세트에 나와 고를 수 있는 선택지가 줄었다)
        scoredSets = PickDiverseSets(scoredSets
            .OrderByDescending(s => s.CoherenceScore)
            .ThenByDescending(s => s.Names.Average(n => n.FinalScore)), 10);

        return new TwinNameResponseDto
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            NameSets = scoredSets
        };
    }

    /// <summary>
    /// 순우리말 이름(/name 의 pk 와 같은 판정 — <see cref="PureKoreanNameEngine.IsPureKoreanSeoName(string)"/>)의 이유 줄에서 '한자 뜻 — …' 한 줄을 두 줄로 바꾼다(2026-12-08 결정 8-2):
    /// '순우리말 — {/name 대표 뜻}' + '한자로 쓴다면(참고) — 娥凜(예쁠 아 + 찰 름)'. 옛 카드는 아름·여름·노을에 소리만 맞춘 한자의 훈('찰 름')을 이름 뜻처럼 적었다.
    /// 참고 줄의 글자는 옛 '한자 뜻' 줄과 같은 점수의 배정 한자이고 훈도 같은 <see cref="HanjaData.GlossForReading"/> 이다. 다른 이름은 그대로 돌려준다. 점수·세트·순서는 바꾸지 않는다.
    /// </summary>
    private static List<string> WithPureKoreanMeaning(string name, List<string> reasons, IReadOnlyList<HanjaData.HanjaInfo?> assigned)
    {
        if (PureKoreanNameEngine.SeoMeaning(name) is not { Length: > 0 } meaning) return reasons;

        var lines = new List<string> { $"순우리말 — {meaning}" };
        var hanja = assigned.OfType<HanjaData.HanjaInfo>().ToList();
        if (hanja.Count == name.Length) // 엔진이 모든 음절에 쓸 수 있는 한자가 있는 이름만 세트에 넣는다(TwinNameEngine.BuildCandidates)
            lines.Add($"한자로 쓴다면(참고) — {string.Concat(hanja.Select(h => h.Character))}"
                + $"({string.Join(" + ", hanja.Select((h, i) => HanjaData.GlossForReading(h.Meaning, name[i].ToString())))})");

        return reasons.SelectMany(r => r.StartsWith("한자 뜻 — ", StringComparison.Ordinal) ? lines : new List<string> { r }).ToList();
    }

    /// <summary>한 이름이 결과 세트에 나올 수 있는 최대 횟수.</summary>
    public const int MaxSetsPerName = 2;

    /// <summary>
    /// 정렬된 세트에서 앞에서부터 고르되, 이미 <see cref="MaxSetsPerName"/> 번 쓴 이름이 든 세트와 이름 구성이 같은 세트(순서 무관)는 건너뛴다(탐욕 선택).
    /// 엔진(TwinNameEngine.DistinctSets)이 같은 세트를 이미 하나로 줄이지만, 서비스 단에서도 한 번 더 막는다.
    /// </summary>
    public static List<TwinNameSetDto> PickDiverseSets(IEnumerable<TwinNameSetDto> ordered, int count)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        var picked = new List<TwinNameSetDto>();
        foreach (var set in ordered)
        {
            if (picked.Count >= count) break;
            var names = set.Names.Select(n => n.Name).ToList();
            var key = string.Join("|", names.OrderBy(n => n, StringComparer.Ordinal));
            if (!seenKeys.Add(key)) continue;
            if (names.Any(n => used.GetValueOrDefault(n) >= MaxSetsPerName)) continue;
            foreach (var n in names) used[n] = used.GetValueOrDefault(n) + 1;
            picked.Add(set);
        }
        return picked;
    }
}
