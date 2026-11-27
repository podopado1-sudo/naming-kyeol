using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NameForm.Application.DTOs;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Api.Controllers;

[ApiController]
[Route("api/v1/twin-names")]
[EnableRateLimiting("expensive")] // 쌍둥이 세트 — 각 후보마다 사주/채점 → CPU 큰 작업
public class TwinNameController : ControllerBase
{
    private readonly ITwinNameService _twinNameService;
    private readonly ILogger<TwinNameController> _logger;
    private readonly IUsageTracker _usageTracker;

    public TwinNameController(
        ITwinNameService twinNameService,
        ILogger<TwinNameController> logger,
        IUsageTracker usageTracker)
    {
        _twinNameService = twinNameService;
        _logger = logger;
        _usageTracker = usageTracker;
    }

    /// <summary>
    /// 쌍둥이/형제 이름 세트 생성
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<TwinNameResponseDto>> GenerateTwinNames(
        [FromBody] TwinNameRequestDto request)
    {
        try
        {
            // 성씨 — 한글 1~2자(NameInput — 프런트 lib/name-input.ts 와 같은 규칙·문장), 다듬은 값을 request 에 다시 넣는다
            var surnameError = NameInput.CheckRequired(request.LastName, "성씨", NameInput.SurnameMaxLength, "성씨는 필수입니다.", out var lastName);
            if (surnameError != null) return BadRequest(new { error = surnameError });
            request.LastName = lastName;

            // 엄격 yyyy-MM-dd + 범위(1900-01-01 ~ 오늘 + 1년)
            var dateError = BirthInput.CheckDate(request.BirthDate, "생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다.", out _);
            if (dateError != null) return BadRequest(new { error = dateError });

            var timeError = BirthInput.CheckOptionalTime(request.BirthTime, out _);
            if (timeError != null) return BadRequest(new { error = timeError });

            if (request.ChildCount < 2 || request.ChildCount > 3)
                return BadRequest(new { error = "자녀 수는 2 또는 3이어야 합니다." });

            var validGenders = new[] { "male", "female", "none" };
            if (!string.IsNullOrEmpty(request.Gender) && !validGenders.Contains(request.Gender.ToLower()))
                return BadRequest(new { error = "성별은 'male', 'female', 'none' 중 하나여야 합니다." });

            // 톤도 다른 엔드포인트와 같이 본다 — 옛 검사는 성별만 보아 모르는 톤이 그대로 엔진에 갔다(서비스는 소문자로 맞춘다 — 11/26 쌍둥이 수정의 남은 것)
            var validTones = new[] { "neutral", "soft", "strong" };
            if (!string.IsNullOrEmpty(request.Tone) && !validTones.Contains(request.Tone.ToLower()))
                return BadRequest(new { error = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다." });

            // 기존 형제자매 이름(선택, 최대 5개) — 이름 칸과 같은 규칙(10자). 빈 칸은 뺀다
            if (request.ExistingSiblingNames != null)
            {
                var siblings = new List<string>();
                foreach (var raw in request.ExistingSiblingNames)
                {
                    var siblingError = NameInput.CheckOptional(raw, "형제자매 이름", NameInput.GivenNameMaxLength, out var sibling);
                    if (siblingError != null) return BadRequest(new { error = siblingError });
                    if (sibling != null) siblings.Add(sibling);
                }
                request.ExistingSiblingNames = siblings;
            }

            _logger.LogInformation("쌍둥이 이름 요청: 성={LastName}, 자녀수={ChildCount}",
                request.LastName, request.ChildCount);

            var result = await _twinNameService.GenerateTwinNamesAsync(request);
            // 사용량은 결과를 만든 요청만 센다(옛 위치는 계산 앞 — 400·500 요청까지 셌다)
            await _usageTracker.TrackAsync("endpoint", "twin");
            return Ok(result);
        }
        catch (InputValidationException ex)
        {
            // 서비스가 직접 막은 입력 오류만 400 — 엔진 안의 ArgumentException 계열(계산 오류)은 아래 500 으로 간다
            _logger.LogWarning(ex, "쌍둥이 이름 입력 오류");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "쌍둥이 이름 생성 중 오류");
            return StatusCode(500, new { error = "쌍둥이 이름 생성 중 오류가 발생했습니다." });
        }
    }
}
