using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Repositories;
using System.Linq;

namespace NameForm.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[EnableRateLimiting("expensive")] // 추천/평가/분석 — CPU 큰 작업이라 IP당 분당 20회로 제한
public class RecommendationsController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;
    // 피드백 엔드포인트를 내린 뒤(2026-11-27) 쓰는 곳이 없다 — 생성자 꼴(테스트·DI)을 지키려고 받아만 둔다. 피드백을 다시 열면 쓴다
    private readonly IRecommendationRepository _repository;
    private readonly ILogger<RecommendationsController> _logger;
    private readonly IParentBasedNamingEngine _parentBasedNamingEngine;
    private readonly IDualNameEngine _dualNameEngine;
    private readonly IRequiredCharEngine _requiredCharEngine;
    private readonly IPureKoreanNameEngine _pureKoreanNameEngine;
    private readonly IRareSurnameEngine _rareSurnameEngine;
    private readonly IThreeSyllableEngine _threeSyllableEngine;
    private readonly ICreativeNamingEngine _creativeNamingEngine;
    private readonly ISmartRecommendationService _smartRecommendationService;
    private readonly INameEvaluationService _nameEvaluationService;
    private readonly IUsageTracker _usageTracker;

    public RecommendationsController(
        IRecommendationService recommendationService,
        IRecommendationRepository repository,
        ILogger<RecommendationsController> logger,
        IParentBasedNamingEngine parentBasedNamingEngine,
        IDualNameEngine dualNameEngine,
        IRequiredCharEngine requiredCharEngine,
        IPureKoreanNameEngine pureKoreanNameEngine,
        IRareSurnameEngine rareSurnameEngine,
        IThreeSyllableEngine threeSyllableEngine,
        ICreativeNamingEngine creativeNamingEngine,
        ISmartRecommendationService smartRecommendationService,
        INameEvaluationService nameEvaluationService,
        IUsageTracker usageTracker)
    {
        _recommendationService = recommendationService;
        _repository = repository;
        _logger = logger;
        _parentBasedNamingEngine = parentBasedNamingEngine;
        _dualNameEngine = dualNameEngine;
        _requiredCharEngine = requiredCharEngine;
        _pureKoreanNameEngine = pureKoreanNameEngine;
        _rareSurnameEngine = rareSurnameEngine;
        _threeSyllableEngine = threeSyllableEngine;
        _creativeNamingEngine = creativeNamingEngine;
        _smartRecommendationService = smartRecommendationService;
        _nameEvaluationService = nameEvaluationService;
        _usageTracker = usageTracker;
    }

    /// <summary>
    /// 이름 추천 생성
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<RecommendationResponseDto>> CreateRecommendation(
        [FromBody] CreateRecommendationRequestDto request)
    {
        try
        {
            // 입력 검증 — 성·이름은 다듬은 값(NFC·앞뒤 공백)을 request 에 다시 넣는다(NameInput — 프런트 lib/name-input.ts 와 같은 규칙·문장)
            var surnameError = NameInput.CheckRequired(request.LastName, "성씨", NameInput.SurnameMaxLength, SurnameRequired, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            if (string.IsNullOrWhiteSpace(request.BirthDate))
            {
                return BadRequest(new { error = "생년월일은 필수입니다." });
            }

            // 엄격 날짜 파서 + 범위(1900-01-01 ~ 오늘 + 1년 — BirthInput). 옛 DateTime.TryParse 는 '2025/3/2'·'…Z'·0025 년도 받았다
            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)", out _);
            if (dateError != null) return BadRequest(new { error = dateError });

            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out _);
            if (timeError != null) return BadRequest(new { error = timeError });

            var parents = CheckParentFields(request.FatherSurname, request.FatherName, request.MotherSurname, request.MotherName, compoundSurnames: false);
            if (parents.Error != null) return BadRequest(new { error = parents.Error });
            (request.FatherSurname, request.FatherName, request.MotherSurname, request.MotherName) =
                (parents.FatherSurname, parents.FatherName, parents.MotherSurname, parents.MotherName);

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
            {
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });
            }

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
            {
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });
            }

            // 담고 싶은 의미 — 낱말마다 30자(MeaningKeywordHanja.LengthProblem). DTO 특성은 목록의 원소를 보지 않는다(2026-12-28)
            if (MeaningKeywordHanja.LengthProblem(request.PreferredMeanings) is { } meaningProblem)
                return BadRequest(new { error = meaningProblem });

            // 생년월일은 로그에 남기지 않는다 — 개인정보처리방침 '서버 로그' 항목(성씨·이름·영어 이름·성별·톤 등과 추천 1위 이름)에 출생일이 없다
            // (2026-11-19 D4 권고안 — 설계 docs/plan-ohaeng-2026-11.md §8·§16, frontend/tests/ohaeng-privacy.test.mjs 가 모든 컨트롤러 로그 템플릿을 본다)
            _logger.LogInformation("이름 추천 요청: 성={LastName}, 성별={Gender}, 톤={Tone}",
                request.LastName, request.Gender, request.Tone);

            var result = await _recommendationService.CreateRecommendationAsync(request);

            _logger.LogInformation("이름 추천 완료: ID={RecommendationId}, 후보수={CandidateCount}",
                result.Id, result.TopCandidates?.Count ?? 0);

            return Ok(result);
        }
        catch (InputValidationException ex)
        {
            // 서비스가 직접 막은 입력 오류만 400 — 그 밖의 ArgumentException(엔진 계산 오류)은 아래 500 으로 간다
            _logger.LogWarning(ex, "이름 추천 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            // 예외 문구를 응답에 싣지 않는다(영문 프레임워크 문구·내부 매개변수 이름이 나갔다 — SajuController 와 같게)
            _logger.LogError(ex, "이름 추천 생성 중 오류 발생");
            return StatusCode(500, new { error = "서버 오류가 발생했습니다." });
        }
    }

    // ── 입력 검사 공용 ──────────────────────────────────────────────────────────────

    /// <summary>성씨 칸이 비었을 때 — 모든 엔드포인트가 원래 쓰던 문장</summary>
    private const string SurnameRequired = "성씨는 필수입니다.";

    /// <summary>
    /// 성씨 칸 — 다듬기·한글 검사(NameInput)와, <paramref name="compoundSurnames"/> 이면 두 글자 복성 목록 검사(/rare-surname·/parent-based 화면과 같다).
    /// 문제가 있으면 400 문장, 없으면 null. <paramref name="cleaned"/> 는 다듬은 값.
    /// </summary>
    private static string? CheckSurname(string? raw, string label, bool compoundSurnames, out string cleaned)
    {
        var error = NameInput.CheckRequired(raw, label, NameInput.SurnameMaxLength, SurnameRequired, out cleaned);
        if (error != null || !compoundSurnames) return error;
        return NameInput.CompoundSurnameProblem(cleaned, label);
    }

    /// <summary>
    /// 부모 성·이름 네 칸(모두 선택) — 폼 순서(아버지 성씨 → 아버지 이름 → 어머니 성씨 → 어머니 이름)로 첫 문제 하나. 빈 칸은 null 로 다듬는다.
    /// 라벨은 /parent-based 화면과 같다. 부모 이름은 10자(NameInput.GivenNameMaxLength — 엔진 길이 가드와 같은 값).
    /// <paramref name="surnameInNameField"/> 는 /search 처럼 성까지 한 칸('아버지 이름' — 예: 김철수)에 받아 화면이 성·이름으로 나눠 보내는 경우다 —
    /// 그 화면에는 '아버지 성씨' 칸이 없으니 성 쪽 문제도 그 칸 이름('아버지 이름'·'어머니 이름')으로 알린다
    /// (2026-11-27 검토: 'Minsu' → 성 'M' + 'insu', '金民秀' → '金' + '民秀', 'a 김민호' → 'a' 가 없는 칸 이름 '아버지 성씨는 …'으로 막혔다).
    /// </summary>
    private static (string? Error, string? FatherSurname, string? FatherName, string? MotherSurname, string? MotherName) CheckParentFields(
        string? fatherSurname, string? fatherName, string? motherSurname, string? motherName, bool compoundSurnames,
        bool surnameInNameField = false)
    {
        string? Surname(string? raw, string label, out string? cleaned)
        {
            var error = NameInput.CheckOptional(raw, label, NameInput.SurnameMaxLength, out cleaned);
            return error ?? (compoundSurnames ? NameInput.CompoundSurnameProblem(cleaned, label) : null);
        }

        var fsError = Surname(fatherSurname, surnameInNameField ? "아버지 이름" : "아버지 성씨", out var fs);
        var fnError = NameInput.CheckOptional(fatherName, "아버지 이름", NameInput.GivenNameMaxLength, out var fn);
        var msError = Surname(motherSurname, surnameInNameField ? "어머니 이름" : "어머니 성씨", out var ms);
        var mnError = NameInput.CheckOptional(motherName, "어머니 이름", NameInput.GivenNameMaxLength, out var mn);
        var first = fsError ?? fnError ?? msError ?? mnError;
        return first != null ? (first, null, null, null, null) : (null, fs, fn, ms, mn);
    }

    /// <summary>
    /// 필수 글자 칸(선택) — 한글 음절 한 글자. 비었으면 문제 없음(null 값). 낱자모는 프런트 nameInputMessage('jamo', '필수 글자') 문장,
    /// 한글이 아닌 글자는 /search 화면 문장.
    /// </summary>
    private static string? CheckRequiredChar(string? raw, out string? cleaned)
    {
        var v = NameInput.Clean(raw);
        cleaned = v.Length == 0 ? null : v;
        if (cleaned == null) return null;
        if (cleaned.Length != 1) return "필수 글자는 한 글자여야 합니다.";
        if (NameInput.IsJamo(cleaned[0])) return NameInput.MessageFor(NameInput.Problem.Jamo, "필수 글자", 1);
        if (!HanjaInput.IsHangulSyllables(cleaned)) return "필수 글자는 한글 한 글자로 입력해주세요.";
        return null;
    }

    /// <summary>
    /// 한자 데이터 통계 조회 (디버깅/확인용)
    /// 향후 hanjadict, Unihan 데이터 통합 상태도 모니터링 가능
    /// </summary>
    [HttpGet("hanja-stats")]
    public ActionResult<object> GetHanjaStats()
    {
        try
        {
            var allHanja = HanjaData.GetAllHanja();
            var withCategory = allHanja.Where(h => !string.IsNullOrEmpty(h.Category) && h.Category != "기타").ToList();
            var withMeaning = allHanja.Where(h => !string.IsNullOrEmpty(h.Meaning)).ToList();
            var withFiveElement = allHanja.Where(h => !string.IsNullOrEmpty(h.FiveElement)).ToList();
            var withUnicode = allHanja.Where(h => !string.IsNullOrEmpty(h.Unicode)).ToList();
            var withStrokeCount = allHanja.Where(h => h.StrokeCount > 0).ToList();
            var withYinYang = allHanja.Where(h => !string.IsNullOrEmpty(h.YinYang)).ToList();
            var categorized = allHanja.Where(h => !string.IsNullOrEmpty(h.Category)).ToList();
            var uncategorized = allHanja.Where(h => string.IsNullOrEmpty(h.Category) || h.Category == "기타").ToList();

            // 카테고리별 상세 통계 (기존 형식)
            var categoryStats = allHanja
                .Where(h => !string.IsNullOrEmpty(h.Category))
                .GroupBy(h => h.Category)
                .ToDictionary(
                    g => g.Key, 
                    g => new
                    {
                        count = g.Count(),
                        withMeaning = g.Count(h => !string.IsNullOrEmpty(h.Meaning)),
                        withFiveElement = g.Count(h => !string.IsNullOrEmpty(h.FiveElement)),
                        withStrokeCount = g.Count(h => h.StrokeCount > 0)
                    }
                );
            
            // 확장된 카테고리 통계 (새 스키마)
            var withExtendedCategory = allHanja.Where(h => !string.IsNullOrEmpty(h.CategoryMajor)).ToList();
            var extendedCategoryStats = new
            {
                totalWithExtended = withExtendedCategory.Count,
                byMajor = allHanja
                    .Where(h => !string.IsNullOrEmpty(h.CategoryMajor))
                    .GroupBy(h => h.CategoryMajor)
                    .ToDictionary(
                        g => g.Key,
                        g => new
                        {
                            count = g.Count(),
                            byMinor = g
                                .Where(h => !string.IsNullOrEmpty(h.CategoryMinor))
                                .GroupBy(h => h.CategoryMinor)
                                .ToDictionary(
                                    mg => mg.Key,
                                    mg => mg.Count()
                                )
                        }
                    ),
                confidenceDistribution = new
                {
                    high = withExtendedCategory.Count(h => h.CategoryConfidence >= 0.8),
                    medium = withExtendedCategory.Count(h => h.CategoryConfidence >= 0.5 && h.CategoryConfidence < 0.8),
                    low = withExtendedCategory.Count(h => h.CategoryConfidence > 0 && h.CategoryConfidence < 0.5),
                    none = withExtendedCategory.Count(h => h.CategoryConfidence == 0)
                },
                averageConfidence = withExtendedCategory.Count > 0 
                    ? Math.Round(withExtendedCategory.Average(h => h.CategoryConfidence), 3)
                    : 0.0
            };

            // 데이터 완성도 점수 계산
            var completenessScore = CalculateCompletenessScore(allHanja);

            // 데이터 레벨별 분류 (L0 ~ L4)
            var level0 = allHanja.Where(h => 
                !string.IsNullOrEmpty(h.Character) && 
                !string.IsNullOrEmpty(h.Reading) && 
                !string.IsNullOrEmpty(h.Unicode) &&
                string.IsNullOrEmpty(h.Meaning) && 
                h.StrokeCount == 0).ToList(); // 한자/음/유니코드만
            
            var level1 = allHanja.Where(h => 
                !string.IsNullOrEmpty(h.Meaning) && 
                h.StrokeCount == 0 && 
                string.IsNullOrEmpty(h.FiveElement)).ToList(); // 뜻 있음
            
            var level2 = allHanja.Where(h => 
                h.StrokeCount > 0 && 
                (string.IsNullOrEmpty(h.FiveElement) || string.IsNullOrEmpty(h.YinYang))).ToList(); // 획수 있음
            
            var level3 = allHanja.Where(h => 
                !string.IsNullOrEmpty(h.FiveElement) && 
                !string.IsNullOrEmpty(h.YinYang) && 
                h.StrokeCount > 0 &&
                (h.GenderPref == HanjaData.GenderPreference.Neutral && h.TonePref == HanjaData.TonePreference.Neutral)).ToList(); // 오행/음양 있음
            
            var level4 = allHanja.Where(h => 
                !string.IsNullOrEmpty(h.FiveElement) && 
                !string.IsNullOrEmpty(h.YinYang) && 
                h.StrokeCount > 0 &&
                (h.GenderPref != HanjaData.GenderPreference.Neutral || h.TonePref != HanjaData.TonePreference.Neutral)).ToList(); // 톤/성별선호까지 있음 (작명용 풀셋)

            return Ok(new
            {
                summary = new
                {
                    totalCount = allHanja.Count,
                    categorizedCount = categorized.Count,
                    uncategorizedCount = uncategorized.Count,
                    categorizedPercentage = allHanja.Count > 0 ? Math.Round((double)categorized.Count / allHanja.Count * 100, 2) : 0
                },
                dataQuality = new
                {
                    withCategory = categorized.Count,
                    withMeaning = withMeaning.Count,
                    withFiveElement = withFiveElement.Count,
                    withUnicode = withUnicode.Count,
                    withStrokeCount = withStrokeCount.Count,
                    withYinYang = withYinYang.Count,
                    completenessScore = completenessScore
                },
                dataLevels = new
                {
                    L0_Basic = new
                    {
                        count = level0.Count,
                        percentage = allHanja.Count > 0 ? Math.Round((double)level0.Count / allHanja.Count * 100, 2) : 0,
                        description = "한자/음/유니코드만 있음"
                    },
                    L1_WithMeaning = new
                    {
                        count = level1.Count,
                        percentage = allHanja.Count > 0 ? Math.Round((double)level1.Count / allHanja.Count * 100, 2) : 0,
                        description = "뜻(meaning_ko) 있음"
                    },
                    L2_WithStrokeCount = new
                    {
                        count = level2.Count,
                        percentage = allHanja.Count > 0 ? Math.Round((double)level2.Count / allHanja.Count * 100, 2) : 0,
                        description = "획수 있음"
                    },
                    L3_WithFiveElement = new
                    {
                        count = level3.Count,
                        percentage = allHanja.Count > 0 ? Math.Round((double)level3.Count / allHanja.Count * 100, 2) : 0,
                        description = "오행/음양 있음"
                    },
                    L4_FullSet = new
                    {
                        count = level4.Count,
                        percentage = allHanja.Count > 0 ? Math.Round((double)level4.Count / allHanja.Count * 100, 2) : 0,
                        description = "톤/성별선호/설명 템플릿까지 있음 (작명용 풀셋)"
                    }
                },
                categories = categoryStats,
                extendedCategories = extendedCategoryStats,
                dataSources = new
                {
                    fromCsv = allHanja.Count(h => !string.IsNullOrEmpty(h.Unicode)),
                    fromDetailed = level4.Count, // L4 레벨 = 상세 데이터
                    fromJson = allHanja.Count - level4.Count, // JSON에서 로드된 데이터
                    // hanjadict, Unihan 데이터 통합 상태
                    fromHanjadict = withMeaning.Count(h => !string.IsNullOrEmpty(h.Meaning) && 
                        !h.Meaning.Contains("(same as") && !h.Meaning.Contains("capital form")), // Unihan definition 제외
                    fromUnihan = withStrokeCount.Count(h => h.StrokeCount > 0) // 획수 정보가 있는 한자
                },
                recommendations = new
                {
                    needsMeaningData = level0.Count,
                    needsCategoryClassification = uncategorized.Count,
                    needsFiveElementData = allHanja.Count - withFiveElement.Count,
                    needsStrokeCountData = allHanja.Count - withStrokeCount.Count
                },
                sampleHanja = new
                {
                    categorized = categorized.Take(5).Select(h => new
                    {
                        h.Character,
                        h.Reading,
                        h.Category,
                        h.Meaning,
                        hasUnicode = !string.IsNullOrEmpty(h.Unicode),
                        hasFiveElement = !string.IsNullOrEmpty(h.FiveElement)
                    }),
                    uncategorized = uncategorized.Take(5).Select(h => new
                    {
                        h.Character,
                        h.Reading,
                        h.Category,
                        hasUnicode = !string.IsNullOrEmpty(h.Unicode)
                    })
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "한자 데이터 통계 조회 중 오류 발생");
            return StatusCode(500, new { error = "한자 데이터 로드 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 추천 결과 조회 (공유용)
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<RecommendationResponseDto>> GetRecommendation(string id)
    {
        var result = await _recommendationService.GetRecommendationAsync(id);

        if (result == null)
        {
            _logger.LogWarning("추천 결과 조회 실패: ID={RecommendationId} 없음", id);
            return NotFound();
        }

        _logger.LogInformation("추천 결과 조회: ID={RecommendationId}", id);
        return Ok(result);
    }

    // 피드백 쓰기·읽기 엔드포인트(POST feedback · GET {id}/feedback · GET {id}/feedback/summary)는 2026-11-27 에 내렸다(api-surface-hardening —
    // 화면이 쓰지 않는데 인증 없이 열려 있어, 레거시 추천 ID 만 있으면 DB 에 임의 글을 쓸 수 있었다). 저장소 메서드와 DTO(CreateUserFeedbackDto — 길이·필수 제약)는
    // 남겨 두었으니 다시 열 때는 인증·리미터와 함께 연다.

    /// <summary>
    /// 필수 글자 포함 이름 추천 (돌림자/지정 글자)
    /// </summary>
    [HttpPost("required-char")]
    public async Task<ActionResult<List<RequiredCharCandidate>>> GenerateRequiredCharNames(
        [FromBody] RequiredCharRequest request)
    {
        try
        {
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            // RequiredChar 또는 RequiredHanja 둘 중 하나는 필수
            if (string.IsNullOrWhiteSpace(request.RequiredChar) && string.IsNullOrWhiteSpace(request.RequiredHanja))
                return BadRequest(new { error = "필수 글자 또는 항렬자 중 하나는 입력해야 합니다." });

            var requiredCharError = CheckRequiredChar(request.RequiredChar, out var requiredChar);
            if (requiredCharError != null) return BadRequest(new { error = requiredCharError });
            request.RequiredChar = requiredChar ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(request.RequiredHanja) && request.RequiredHanja.Length != 1)
                return BadRequest(new { error = "항렬자는 한자 한 글자여야 합니다." });

            // 글자와 항렬자를 함께 넣었으면 글자가 그 한자의 독음이어야 한다(2026-11-27 — '준' + 民 이 '있을 유 + 백성 민' 풀이를 냈다)
            if (RequiredCharEngine.RequiredReadingProblem(request.RequiredChar, request.RequiredHanja) is { } readingProblem)
                return BadRequest(new { error = readingProblem });

            var validPositions = new[] { "first", "last", "any" };
            if (!validPositions.Contains(request.Position?.ToLower()))
                return BadRequest(new { error = "위치는 'first', 'last', 'any' 중 하나여야 합니다." });

            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", out var birthDate);
            if (dateError != null) return BadRequest(new { error = dateError });

            // 시각은 카드 한자 배정(/evaluate 와 같은 용신)에 쓴다 — 2026-12-09 결정 3 안 S(옛 코드는 검사만 하고 버렸다)
            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out var birthTime);
            if (timeError != null) return BadRequest(new { error = timeError });

            var validGenders = new[] { "male", "female", "none" };
            if (!string.IsNullOrEmpty(request.Gender) && !validGenders.Contains(request.Gender.ToLower()))
                return BadRequest(new { error = "성별은 'male', 'female', 'none' 중 하나여야 합니다." });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!string.IsNullOrEmpty(request.Tone) && !validTones.Contains(request.Tone.ToLower()))
                return BadRequest(new { error = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다." });

            _logger.LogInformation("필수 글자 이름 요청: 성={LastName}, 글자={RequiredChar}, 위치={Position}",
                request.LastName, request.RequiredChar, request.Position);

            // 프론트가 "Male"/"Soft"처럼 대문자로 보내는데 엔진은 소문자로 비교한다 —
            // 스마트 서비스와 같은 정규화 (없으면 성별·톤 보너스가 통째로 빠진다).
            var candidates = await _requiredCharEngine.GenerateCandidatesAsync(
                request.LastName,
                request.RequiredChar,
                request.Position ?? "any",
                birthDate,
                (request.Gender ?? "none").ToLowerInvariant(),
                (request.Tone ?? "neutral").ToLowerInvariant(),
                requiredHanja: request.RequiredHanja,
                birthTime: birthTime);

            _logger.LogInformation("필수 글자 이름 완료: 후보수={CandidateCount}", candidates.Count);

            // 사용량은 결과를 만든 요청만 센다(옛 위치는 계산 앞이라 400·500 요청까지 셌다 — usage-tracking-counts-failures)
            await _usageTracker.TrackAsync("endpoint", "required-char");
            return Ok(candidates);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "필수 글자 이름 입력 오류");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "필수 글자 이름 생성 중 오류");
            return StatusCode(500, new { error = "필수 글자 이름 생성 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 부모 기반 이름 추천 생성
    /// </summary>
    [HttpPost("parent-based")]
    public async Task<ActionResult<List<ParentBasedNameCandidate>>> GenerateParentBasedNames(
        [FromBody] ParentBasedRequestDto request)
    {
        try
        {
            // 성·부모 성·이름 — /parent-based 화면과 같은 라벨·규칙(두 글자 성씨는 복성 목록, 부모 이름 10자). 옛 검사는 빈 값만 보아
            // 부모 이름 'Minsu'·'金 民秀'·자녀 성씨 'Kim'·'김민'이 그대로 엔진에 갔다
            var surnameError = CheckSurname(request.LastName, "자녀 성씨", compoundSurnames: true, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", out var birthDate);
            if (dateError != null) return BadRequest(new { error = dateError });

            // 출생 시각 — 부모 이름 뜻 잇기의 음절 한자를 '이 이름 평가하기'(/evaluate — 같은 생년월일·시각·성별)와 같은 용신 배정으로 고른다.
            // 엄격 파서(HH:mm·HH:mm:ss) — 옛 TimeSpan.TryParse 는 '25:00'을 조용히 버리고 '1.02:00'을 하루 뒤로 읽었다
            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out var birthTime);
            if (timeError != null) return BadRequest(new { error = timeError });

            var parents = CheckParentFields(request.FatherSurname, request.FatherName, request.MotherSurname, request.MotherName, compoundSurnames: true);
            if (parents.Error != null) return BadRequest(new { error = parents.Error });
            (request.FatherSurname, request.FatherName, request.MotherSurname, request.MotherName) =
                (parents.FatherSurname, parents.FatherName, parents.MotherSurname, parents.MotherName);

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });

            _logger.LogInformation("부모 기반 작명 요청: 성={LastName}, 성별={Gender}, 톤={Tone}",
                request.LastName, request.Gender, request.Tone);

            var candidates = await _parentBasedNamingEngine.GenerateCandidatesAsync(
                request.LastName,
                request.FatherSurname,
                request.FatherName,
                request.MotherSurname,
                request.MotherName,
                request.StoryKeyword,
                birthDate,
                request.Gender?.ToLower() ?? "none",
                request.Tone?.ToLower() ?? "neutral",
                birthTime);

            _logger.LogInformation("부모 기반 작명 완료: 후보수={CandidateCount}", candidates.Count);
            await _usageTracker.TrackAsync("endpoint", "parent-based");
            return Ok(candidates);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "부모 기반 작명 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "부모 기반 작명 중 오류 발생");
            return StatusCode(500, new { error = "부모 기반 작명 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 영어+한자 이중 이름 생성. 응답은 후보 배열 — 요청에 includeEmptyReason: true 가 있으면 DualNameResponseDto
    /// ({candidates, emptyReason} — 영어 이름을 넣었는데 0개면 그 까닭, 2026-12-02). 반환 형식(ActionResult&lt;List&lt;…&gt;&gt;)은 옛 호출부
    /// (dump-gen·테스트)가 그대로 컴파일되게 두었다 — 새 꼴은 Ok(object) 로 나간다
    /// </summary>
    [HttpPost("dual-name")]
    public async Task<ActionResult<List<DualNameCandidate>>> GenerateDualNames(
        [FromBody] DualNameRequestDto request)
    {
        try
        {
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", out var birthDate);
            if (dateError != null) return BadRequest(new { error = dateError });

            // 출생 시각도 엔진에 — 대표 한자가 같은 입력의 /evaluate 용신 배정과 같아야 해서('이 이름 평가하기' 링크는 시각을 싣는다).
            // 엄격 파서 — 형식이 틀리면 400(옛 TimeSpan.TryParse 는 '25:00'을 조용히 시각 없음으로 계산했다)
            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out var birthTime);
            if (timeError != null) return BadRequest(new { error = timeError });

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });

            request.PreferredEnglishName = DualNameEngine.CleanEnglishName(request.PreferredEnglishName);

            _logger.LogInformation("이중 이름 요청: 성={LastName}, 영어이름={EnglishName}, 성별={Gender}",
                request.LastName, request.PreferredEnglishName, request.Gender);

            var candidates = await _dualNameEngine.GenerateDualNamesAsync(
                request.LastName,
                request.PreferredEnglishName,
                birthDate,
                request.Gender?.ToLower() ?? "none",
                request.Tone?.ToLower() ?? "neutral",
                birthTime);

            _logger.LogInformation("이중 이름 생성 완료: 후보수={CandidateCount}", candidates.Count);
            await _usageTracker.TrackAsync("endpoint", "dual-name");
            if (!request.IncludeEmptyReason) return Ok(candidates);
            return Ok(new DualNameResponseDto
            {
                Candidates = candidates,
                // 까닭은 영어 이름 갈래의 0개에서만 — 엔진과 같은 판정(TransliterationRejectReason)이라 지어낸 까닭이 없다
                EmptyReason = candidates.Count == 0
                    ? DualNameEmptyReasonDto.From(DualNameEngine.ExplainEmptyResult(request.PreferredEnglishName))
                    : null,
            });
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "이중 이름 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "이중 이름 생성 중 오류 발생");
            return StatusCode(500, new { error = "이중 이름 생성 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 순우리말 이름 추천
    /// </summary>
    [HttpPost("pure-korean")]
    public async Task<ActionResult<PureKoreanResponseDto>> GeneratePureKoreanNames(
        [FromBody] PureKoreanRequestDto request)
    {
        try
        {
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });

            if (request.Count < 1 || request.Count > 50)
                return BadRequest(new { error = "개수는 1~50 사이여야 합니다." });

            _logger.LogInformation("순우리말 이름 요청: 성={LastName}, 성별={Gender}, 톤={Tone}, 개수={Count}",
                request.LastName, request.Gender, request.Tone, request.Count);

            var candidates = await _pureKoreanNameEngine.GenerateCandidatesAsync(
                request.LastName,
                request.Gender?.ToLower() ?? "none",
                request.Tone?.ToLower() ?? "neutral",
                request.Count);

            var response = new PureKoreanResponseDto
            {
                LastName = request.LastName,
                TotalCount = candidates.Count,
                Candidates = candidates.Select(c => new PureKoreanCandidateDto
                {
                    FullName = request.LastName + c.Name,
                    Name = c.Name,
                    Meaning = c.Meaning,
                    Origin = c.Origin,
                    GenderFit = c.GenderFit,
                    ToneFit = c.ToneFit,
                    PronunciationScore = c.PronunciationScore,
                    PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes)
                }).ToList()
            };

            _logger.LogInformation("순우리말 이름 완료: 후보수={CandidateCount}", candidates.Count);
            await _usageTracker.TrackAsync("endpoint", "pure-korean");
            return Ok(response);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "순우리말 이름 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "순우리말 이름 생성 중 오류 발생");
            return StatusCode(500, new { error = "순우리말 이름 생성 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 희귀 성씨 최적화 이름 추천
    /// </summary>
    [HttpPost("rare-surname")]
    public async Task<ActionResult<RareSurnameResponseDto>> GenerateRareSurnameNames(
        [FromBody] RareSurnameRequestDto request)
    {
        try
        {
            // 두 글자 성씨는 복성 목록 — /rare-surname 화면과 같다. 옛 검사는 빈 값만 보아 '金'·'김씨'·'남궁민'이 희귀 성씨(희귀도 3)로 판정됐다
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: true, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", out var birthDate);
            if (dateError != null) return BadRequest(new { error = dateError });

            // 출생 시각 — 종합 점수(출생 정보 조화)를 '이 이름 평가하기'(/evaluate — 같은 생년월일·시각)와 같은 원국으로 매긴다
            // (옛 코드는 생년월일·시각을 받기만 하고 읽지 않았다 — 2026-11-27 rare-surname-birthdate-unused). 형식이 틀리면 400(BirthInput — 다른 엔드포인트와 같다)
            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out var birthTime);
            if (timeError != null) return BadRequest(new { error = timeError });

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });

            if (request.Count < 1 || request.Count > 50)
                return BadRequest(new { error = "개수는 1~50 사이여야 합니다." });

            _logger.LogInformation("희귀 성씨 이름 요청: 성={LastName}, 성별={Gender}, 톤={Tone}, 개수={Count}",
                request.LastName, request.Gender, request.Tone, request.Count);

            var analysis = await _rareSurnameEngine.AnalyzeAndRecommendAsync(
                request.LastName,
                birthDate,
                request.Gender?.ToLower() ?? "none",
                request.Tone?.ToLower() ?? "neutral",
                request.Count,
                birthTime);

            var response = new RareSurnameResponseDto
            {
                LastName = analysis.LastName,
                IsRareSurname = analysis.IsRareSurname,
                RarityLevel = analysis.RarityLevel,
                PhoneticAnalysis = analysis.PhoneticAnalysis,
                TotalCount = analysis.Candidates.Count,
                Candidates = analysis.Candidates.Select(c => new RareSurnameCandidateDto
                {
                    FullName = request.LastName + c.Name,
                    Name = c.Name,
                    HarmonyScore = c.HarmonyScore,
                    HarmonyReason = c.HarmonyReason,
                    FinalScore = c.FinalScore,
                    AestheticScore = c.AestheticScore,
                    BirthHarmonyScore = c.BirthHarmonyScore,
                    Hanja = c.Hanja,
                    MeaningPhrase = c.MeaningPhrase,
                    HanjaOptions = c.HanjaOptions,
                    HanjaOptionsBySyllable = c.HanjaOptionsBySyllable.Select(s => new RareSurnameSyllableHanjaDto
                    {
                        Syllable = s.Syllable,
                        Options = s.Options.Select(o => new RareSurnameHanjaOptionDto { Char = o.Char, Gloss = o.Gloss }).ToList(),
                    }).ToList(),
                    PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes),
                }).ToList()
            };

            _logger.LogInformation("희귀 성씨 이름 완료: 후보수={CandidateCount}, 희귀도={RarityLevel}",
                response.TotalCount, response.RarityLevel);
            await _usageTracker.TrackAsync("endpoint", "rare-surname");
            return Ok(response);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "희귀 성씨 이름 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "희귀 성씨 이름 생성 중 오류 발생");
            return StatusCode(500, new { error = "희귀 성씨 이름 생성 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 3글자 이름 추천 (성씨+3글자 = 4음절)
    /// </summary>
    [HttpPost("three-syllable")]
    public async Task<ActionResult<List<ThreeSyllableCandidate>>> GenerateThreeSyllableNames(
        [FromBody] ThreeSyllableRequestDto request)
    {
        try
        {
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });

            var validNameTypes = new[] { "pure-korean", "hanja", "mixed" };
            if (!validNameTypes.Contains(request.NameType?.ToLower()))
                return BadRequest(new { error = $"이름 유형은 다음 중 하나여야 합니다: {string.Join(", ", validNameTypes)}" });

            if (request.Count < 1 || request.Count > 50)
                return BadRequest(new { error = "개수는 1~50 사이여야 합니다." });

            _logger.LogInformation("3글자 이름 요청: 성={LastName}, 성별={Gender}, 톤={Tone}, 유형={NameType}, 개수={Count}",
                request.LastName, request.Gender, request.Tone, request.NameType, request.Count);

            var candidates = await _threeSyllableEngine.GenerateCandidatesAsync(
                request.LastName,
                request.Gender?.ToLower() ?? "none",
                request.Tone?.ToLower() ?? "neutral",
                request.NameType?.ToLower() ?? "pure-korean",
                request.Count);

            _logger.LogInformation("3글자 이름 완료: 후보수={CandidateCount}", candidates.Count);
            await _usageTracker.TrackAsync("endpoint", "three-syllable");
            return Ok(candidates);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "3글자 이름 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "3글자 이름 생성 중 오류 발생");
            return StatusCode(500, new { error = "3글자 이름 생성 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 창의적 작명 (성씨 의미 활용)
    /// </summary>
    [HttpPost("creative")]
    public async Task<ActionResult<List<CreativeNameCandidate>>> GenerateCreativeNames(
        [FromBody] CreativeNamingRequestDto request)
    {
        try
        {
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var validGenders = new[] { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower()))
                return BadRequest(new { error = $"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}" });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower()))
                return BadRequest(new { error = $"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}" });

            if (request.Count < 1 || request.Count > 50)
                return BadRequest(new { error = "개수는 1~50 사이여야 합니다." });

            _logger.LogInformation("창의적 작명 요청: 성={LastName}, 성별={Gender}, 톤={Tone}, 개수={Count}",
                request.LastName, request.Gender, request.Tone, request.Count);

            var candidates = await _creativeNamingEngine.GenerateCandidatesAsync(
                request.LastName,
                request.Gender?.ToLower() ?? "none",
                request.Tone?.ToLower() ?? "neutral",
                request.Count);

            _logger.LogInformation("창의적 작명 완료: 후보수={CandidateCount}", candidates.Count);
            await _usageTracker.TrackAsync("endpoint", "creative");
            return Ok(candidates);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "창의적 작명 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "창의적 작명 중 오류 발생");
            return StatusCode(500, new { error = "창의적 작명 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 통합 스마트 추천 — 입력에 따라 관련 엔진 자동 선택 + 병렬 실행
    /// </summary>
    [HttpPost("smart")]
    public async Task<ActionResult<SmartRecommendationResponseDto>> GenerateSmartRecommendations(
        [FromBody] SmartRecommendationRequestDto request)
    {
        try
        {
            // 성씨 — 한글 1~2자(NameInput). 옛 검사는 빈 값만 보아 '金'·'ㅅ'·'K' 가 희귀 성씨 배너와 '특이 성씨 최적화' 탭을 받았다(contract/C10·rt-core/CF-05)
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            if (string.IsNullOrWhiteSpace(request.BirthDate))
                return BadRequest(new { error = "생년월일은 필수입니다." });

            // 형식 문장은 서비스가 던지던 것과 같다. 범위(1900-01-01 ~ 오늘 + 1년)는 새로 — 0025-03-02 가 서기 25년 사주로 추천됐다(fe-home-search/HS-15)
            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 YYYY-MM-DD 형식이어야 합니다.", out _);
            if (dateError != null) return BadRequest(new { error = dateError });

            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out _);
            if (timeError != null) return BadRequest(new { error = timeError });

            // 부모 칸 — /search 는 성 포함 전체 이름 칸('아버지 이름'·'어머니 이름')을 나눠 보낸다(성 칸이 빈 옛 꼴은 서비스가 나눈다).
            // 그래서 성 쪽 문제도 그 칸 이름으로 알린다(surnameInNameField). 복성 목록은 보지 않는다(그 화면은 보지 않는다)
            var parents = CheckParentFields(request.FatherSurname, request.FatherName, request.MotherSurname, request.MotherName,
                compoundSurnames: false, surnameInNameField: true);
            if (parents.Error != null) return BadRequest(new { error = parents.Error });
            (request.FatherSurname, request.FatherName, request.MotherSurname, request.MotherName) =
                (parents.FatherSurname, parents.FatherName, parents.MotherSurname, parents.MotherName);

            var requiredCharError = CheckRequiredChar(request.RequiredChar, out var requiredChar);
            if (requiredCharError != null) return BadRequest(new { error = requiredCharError });
            request.RequiredChar = requiredChar;

            var validGenders = new HashSet<string> { "male", "female", "none" };
            if (!validGenders.Contains(request.Gender?.ToLower() ?? "none"))
                return BadRequest(new { error = "성별은 'male', 'female', 'none' 중 하나입니다." });

            var validTones = new HashSet<string> { "neutral", "soft", "strong" };
            if (!validTones.Contains(request.Tone?.ToLower() ?? "neutral"))
                return BadRequest(new { error = "톤은 'neutral', 'soft', 'strong' 중 하나입니다." });

            // 필수 글자와 항렬자를 함께 넣었으면 글자가 그 한자의 독음이어야 한다 — 아니면 필수 글자 탭이 말없이 빠지지 않게 400(2026-11-27)
            if (RequiredCharEngine.RequiredReadingProblem(request.RequiredChar, request.RequiredHanja) is { } readingProblem)
                return BadRequest(new { error = readingProblem });

            // 담고 싶은 의미 — 낱말마다 30자(MeaningKeywordHanja.LengthProblem). DTO 특성은 목록의 원소를 보지 않는다(2026-12-28)
            if (MeaningKeywordHanja.LengthProblem(request.PreferredMeanings) is { } meaningProblem)
                return BadRequest(new { error = meaningProblem });

            var result = await _smartRecommendationService.GenerateSmartRecommendationsAsync(request);
            // 사용량은 결과를 만든 요청만 센다(옛 위치는 계산 앞 — 400·500 요청까지 셌다)
            await _usageTracker.TrackAsync("endpoint", "smart");
            return Ok(result);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "스마트 추천 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "스마트 추천 생성 실패");
            return StatusCode(500, new { error = "스마트 추천 생성 중 오류가 발생했습니다." });
        }
    }

    /// <summary>
    /// 데이터 완성도 점수 계산 (0~100)
    /// </summary>
    private double CalculateCompletenessScore(List<HanjaData.HanjaInfo> allHanja)
    {
        if (allHanja.Count == 0) return 0;

        var totalPossible = allHanja.Count * 6; // 6개 필드: Category, Meaning, FiveElement, Unicode, StrokeCount, YinYang
        var actual = 0;

        foreach (var hanja in allHanja)
        {
            if (!string.IsNullOrEmpty(hanja.Category) && hanja.Category != "기타") actual++;
            if (!string.IsNullOrEmpty(hanja.Meaning)) actual++;
            if (!string.IsNullOrEmpty(hanja.FiveElement)) actual++;
            if (!string.IsNullOrEmpty(hanja.Unicode)) actual++;
            if (hanja.StrokeCount > 0) actual++;
            if (!string.IsNullOrEmpty(hanja.YinYang)) actual++;
        }

        return Math.Round((double)actual / totalPossible * 100, 2);
    }

    /// <summary>
    /// 평가 요청 하나의 검사 — /evaluate 와 /compare 가 같은 차례·같은 문장으로 막는다(2026-12-16). 이름·성씨는 다듬은 값을 request 에 다시 넣는다.
    /// 문제가 없으면 Problem 이 null 이고 나머지는 평가 서비스에 넘길 값이다(Picks null = 한자를 정하지 않은 요청).
    /// </summary>
    private static (BadRequestObjectResult? Problem, DateTime? BirthDate, TimeSpan? BirthTime, HanjaPicks? Picks) CheckEvaluation(
        NameEvaluateRequestDto request)
    {
        static (BadRequestObjectResult?, DateTime?, TimeSpan?, HanjaPicks?) Fail(string message)
            => (new BadRequestObjectResult(new { error = message }), null, null, null);

        // 입력 검증
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Fail("이름은 필수입니다.");
        }

        if (string.IsNullOrWhiteSpace(request.LastName))
        {
            return Fail("성씨는 필수입니다.");
        }

        // 이름·성씨 다듬기(NFC·앞뒤 공백) — 한자를 정한 요청도 다듬은 값으로 한자 칸을 센다('서윤 ' 끝 공백이 name_not_hangul 이 되지 않게)
        request.Name = NameInput.Clean(request.Name);
        request.LastName = NameInput.Clean(request.LastName);

        // 한자를 정하지 않은 요청의 한글 검사(NameInput — 프런트 lib/name-input.ts 와 같은 문장). 옛 검사는 빈 값만 보아 이름 'ㅅ'·'瑞潤'·성 '金'이
        // 그대로 채점됐다(rt-core/CF-11·fe-evaluate/EA-01). 한자를 정한 요청은 아래 HanjaInput.Resolve 가 같은 입력을 code 'name_not_hangul'
        // (화면이 칸을 열지 않고 문장만 띄우는 slot -1)로 막는다 — 그 계약을 지키려고 여기서는 보지 않는다
        bool hanjaSpecified = HanjaInput.Strip(request.NameHanja).Length > 0 || HanjaInput.Strip(request.LastNameHanja).Length > 0;
        if (!hanjaSpecified)
        {
            var nameError = NameInput.CheckRequired(request.Name, "이름", NameInput.GivenNameMaxLength, "이름은 필수입니다.", out _);
            if (nameError != null) return Fail(nameError);
            var surnameError = CheckSurname(request.LastName, "성씨", compoundSurnames: false, out _);
            if (surnameError != null) return Fail(surnameError);
        }

        // 출생일은 선택 사항 — 없으면 미학 점수만 평가한다(평가 서비스가 처리).
        // 입력된 경우에만 형식(엄격 yyyy-MM-dd)과 범위(1900-01-01 ~ 오늘 + 1년)를 검증한다 — 옛 DateTime.TryParse 는 0025-03-02 를 서기 25년으로,
        // 0001-01-01 을 프레임워크 영문 문구 400 으로 돌려줬다(be-scoring/SE-14)
        DateTime? birthDate = null;
        if (!string.IsNullOrWhiteSpace(request.BirthDate))
        {
            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)", out var parsedBirth);
            if (dateError != null) return Fail(dateError);
            birthDate = parsedBirth;
        }

        var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out var birthTime);
        if (timeError != null) return Fail(timeError);

        var validGenders = new[] { "male", "female", "none" };
        if (!validGenders.Contains(request.Gender?.ToLower()))
        {
            return Fail($"성별은 다음 중 하나여야 합니다: {string.Join(", ", validGenders)}");
        }

        var validTones = new[] { "neutral", "soft", "strong" };
        if (!validTones.Contains(request.Tone?.ToLower()))
        {
            return Fail($"톤은 다음 중 하나여야 합니다: {string.Join(", ", validTones)}");
        }

        // 사용자가 정한 한자(2026-11 한자 입력) — 지정이 없으면 picks 가 null 이고 아래는 예전과 같은 경로다.
        // 문제가 있으면 예외를 던지지 않고 바로 400 으로 돌려준다: 아래 catch 의 LogWarning(ex, …) 에 사용자가 넣은 글자가 예외 문구로 남지 않게.
        // 화면은 code·target·slot 으로 어느 칸인지 안다(slot 은 칸 하나의 문제가 아니면 -1).
        var (picks, hanjaProblem) = HanjaInput.Resolve(
            request.Name, request.LastName, request.NameHanja, request.LastNameHanja);
        if (hanjaProblem != null)
        {
            return (new BadRequestObjectResult(new
            {
                error = hanjaProblem.Message,
                code = hanjaProblem.Code,
                target = hanjaProblem.Target,
                slot = hanjaProblem.Slot,
            }), null, null, null);
        }

        return (null, birthDate, birthTime, picks);
    }

    /// <summary>
    /// 이름 평가 — 미학/조화/희귀도 breakdown + 한자 후보 + 설명 통합 결과
    /// </summary>
    [HttpPost("evaluate")]
    public async Task<ActionResult<NameEvaluationResultDto>> EvaluateName(
        [FromBody] NameEvaluateRequestDto request)
    {
        try
        {
            var (problem, birthDate, birthTime, picks) = CheckEvaluation(request);
            if (problem != null) return problem;

            // 로그 템플릿에 한자를 넣지 않는다(이름·성씨 평문은 기존 그대로 — 개인정보처리방침 1항 '서버 로그')
            _logger.LogInformation("이름 평가 요청: 이름={Name}, 성={LastName}, 성별={Gender}, 톤={Tone}",
                request.Name, request.LastName, request.Gender, request.Tone);

            var result = await _nameEvaluationService.EvaluateNameAsync(
                request.Name, request.LastName, birthDate,
                request.Gender!.ToLower(), request.Tone!.ToLower(), birthTime, picks);

            _logger.LogInformation("이름 평가 완료: {FullName}, 최종점수={FinalScore}",
                result.FullName, result.FinalScore);

            // 사용량은 결과를 만든 요청만 센다. 한자를 정한 요청은 키를 따로 센다 — 한자를 바꿀 때마다 다시 부르는 재계산이 'evaluate' 수를 부풀리지 않고,
            // 이 기능이 쓰이는지 잴 수 있다
            await _usageTracker.TrackAsync("endpoint", picks != null ? "evaluate-hanja" : "evaluate");
            return Ok(result);
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning(ex, "이름 평가 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "이름 평가 중 오류 발생");
            return StatusCode(500, new { error = "서버 오류가 발생했습니다." });
        }
    }

    /// <summary>한 번에 견주는 이름 수</summary>
    private const int CompareMin = 2, CompareMax = 5;

    /// <summary>
    /// 이름 비교 — 후보 2~5개를 같은 성씨·출생 정보·성별·톤으로 평가해 나란히 돌려준다(/compare, 2026-12-16).
    /// 이름마다 /evaluate 와 같은 검사·같은 평가 서비스를 거치므로 점수·한자·문장이 /evaluate 와 같다(한자 후보 표만 뺀다 — 비교 화면이 그리지 않는다).
    /// 여러 이름을 한 요청으로 받아 분당 한도를 한 번만 쓴다. 서버 로그에는 개수만 남기고 이름·출생 정보를 적지 않는다.
    /// </summary>
    [HttpPost("compare")]
    public async Task<ActionResult<NameCompareResultDto>> CompareNames([FromBody] NameCompareRequestDto request)
    {
        try
        {
            var entries = request.Names ?? new();
            if (entries.Count < CompareMin || entries.Count > CompareMax || entries.Any(e => e is null))
                return BadRequest(new { error = $"이름은 {CompareMin}~{CompareMax}개를 넣어 주세요." });

            // 모두 검사한 뒤 평가한다 — 뒤쪽 이름이 틀리면 앞쪽 평가가 헛일이 된다
            var ready = new List<(NameEvaluateRequestDto Request, DateTime? BirthDate, TimeSpan? BirthTime, HanjaPicks? Picks)>(entries.Count);
            foreach (var entry in entries)
            {
                var one = new NameEvaluateRequestDto
                {
                    Name = entry.Name,
                    NameHanja = entry.NameHanja,
                    LastName = request.LastName,
                    LastNameHanja = request.LastNameHanja,
                    BirthDate = request.BirthDate,
                    BirthTime = request.BirthTime,
                    Gender = request.Gender,
                    Tone = request.Tone,
                };
                var (problem, birthDate, birthTime, picks) = CheckEvaluation(one);
                if (problem != null) return problem;
                ready.Add((one, birthDate, birthTime, picks));
            }

            _logger.LogInformation("이름 비교 요청: {Count}개", ready.Count);

            var items = new List<NameCompareItemDto>(ready.Count);
            foreach (var (one, birthDate, birthTime, picks) in ready)
            {
                var evaluation = await _nameEvaluationService.EvaluateNameAsync(
                    one.Name, one.LastName, birthDate, one.Gender.ToLower(), one.Tone.ToLower(), birthTime, picks);
                evaluation.HanjaCandidates = new();
                var births = NameGenderData.BirthCounts(one.Name);
                items.Add(new NameCompareItemDto
                {
                    Evaluation = evaluation,
                    Births = births is { } b ? new NameBirthCountDto { Male = b.m, Female = b.f } : null,
                });
            }

            await _usageTracker.TrackAsync("endpoint", "compare");
            return Ok(new NameCompareResultDto { Items = items });
        }
        catch (InputValidationException ex)
        {
            _logger.LogWarning("이름 비교 요청 검증 실패");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "이름 비교 중 오류 발생");
            return StatusCode(500, new { error = "서버 오류가 발생했습니다." });
        }
    }
}
