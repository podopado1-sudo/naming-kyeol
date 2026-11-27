using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NameForm.Application.DTOs;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Api.Controllers;

[ApiController]
[Route("api/v1/name-analysis")]
[EnableRateLimiting("expensive")] // 사주 4기둥 + 용신 계산 — CPU 큰 작업
public class NameAnalysisController : ControllerBase
{
    private readonly INameAnalysisService _nameAnalysisService;
    private readonly ILogger<NameAnalysisController> _logger;
    private readonly IUsageTracker _usageTracker;

    public NameAnalysisController(
        INameAnalysisService nameAnalysisService,
        ILogger<NameAnalysisController> logger,
        IUsageTracker usageTracker)
    {
        _nameAnalysisService = nameAnalysisService;
        _logger = logger;
        _usageTracker = usageTracker;
    }

    /// <summary>
    /// 사용자가 원하는 이름을 분석/검증
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<NameAnalysisResponseDto>> AnalyzeName(
        [FromBody] NameAnalysisRequestDto request)
    {
        try
        {
            // 입력 검증 — 성·이름은 다듬은 값(NFC·앞뒤 공백)을 request 에 다시 넣는다(NameInput — 프런트 lib/name-input.ts 와 같은 규칙·문장).
            // 옛 검사는 빈 값만 보아 이름 '서윤 '(끝 공백)이 3음절로 채점되고 유니크 10 → 90 이 됐으며, '瑞潤'·'Seoyun'·'ㅅㅇ'도 점수를 냈다(contract/C5·rt-core/CF-01·be-scoring/SE-11)
            var surnameError = NameInput.CheckRequired(request.LastName, "성씨", NameInput.SurnameMaxLength, "성씨는 필수입니다.", out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            var nameError = NameInput.CheckRequired(request.FirstName, "이름", NameInput.GivenNameMaxLength, "이름은 필수입니다.", out var firstName);
            if (nameError != null) return BadRequest(new { error = nameError });
            request.FirstName = firstName;

            var validGenders = new[] { "male", "female", "none" };
            if (!string.IsNullOrEmpty(request.Gender) && !validGenders.Contains(request.Gender.ToLower()))
                return BadRequest(new { error = "성별은 'male', 'female', 'none' 중 하나여야 합니다." });

            var validTones = new[] { "neutral", "soft", "strong" };
            if (!string.IsNullOrEmpty(request.Tone) && !validTones.Contains(request.Tone.ToLower()))
                return BadRequest(new { error = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다." });

            // 출생일(선택) — 엄격 yyyy-MM-dd + 범위(1900-01-01 ~ 오늘 + 1년). 옛 DateTime.TryParse 는 0025-03-02 를 서기 25년으로 채점했다(be-scoring/SE-14)
            if (!string.IsNullOrWhiteSpace(request.BirthDate))
            {
                var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 YYYY-MM-DD 형식이어야 합니다. (예: 2024-01-15)", out _);
                if (dateError != null) return BadRequest(new { error = dateError });
            }

            // 출생 시각(선택) — HH:mm·HH:mm:ss 만. 옛 TimeSpan.TryParse 는 '25:00'을 조용히 버리고 '1.02:00'을 하루 뒤로 읽었다
            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out _);
            if (timeError != null) return BadRequest(new { error = timeError });

            // 출생지(선택) — /saju/elements 와 같은 검사. BirthplaceData.Find 는 모르는 코드를 조용히 서울로 바꿔 사주 카드를 서울 기준으로 냈다(BI-12).
            // 출생지는 지금 사주 카드(진태양시 보정)에만 쓰고 점수·배정 한자는 서울 기준이다 — 점수에도 쓸지, 이 엔드포인트에서 받지 않을지는 운영자 결정
            if (!string.IsNullOrWhiteSpace(request.BirthplaceCode))
            {
                var code = request.BirthplaceCode.Trim().ToLowerInvariant();
                if (!BirthplaceData.IsKnownCode(code))
                    return BadRequest(new { error = "출생지는 목록에 있는 시·도 가운데 하나여야 합니다." });
                request.BirthplaceCode = code;
            }
            else
            {
                request.BirthplaceCode = null;
            }

            _logger.LogInformation("이름 분석 요청: 성={LastName}, 이름={FirstName}",
                request.LastName, request.FirstName);

            var result = await _nameAnalysisService.AnalyzeNameAsync(request);
            // 사용량은 결과를 만든 요청만 센다(옛 위치는 계산 앞 — 400·500 요청까지 셌다)
            await _usageTracker.TrackAsync("endpoint", "analysis");
            return Ok(result);
        }
        catch (InputValidationException ex)
        {
            // 서비스가 직접 막은 입력 오류만 400 — 엔진 안의 ArgumentException 계열(계산 오류)은 아래 500 으로 간다
            _logger.LogWarning(ex, "이름 분석 입력 오류");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            // 예외 문구를 응답에 싣지 않는다(SajuController 와 같게)
            _logger.LogError(ex, "이름 분석 중 오류 발생");
            return StatusCode(500, new { error = "이름 분석 중 오류가 발생했습니다." });
        }
    }
}
