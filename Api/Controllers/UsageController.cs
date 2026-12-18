using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using NameForm.Application.Services;
using NameForm.Infrastructure.Data;

namespace NameForm.Api.Controllers;

[ApiController]
[Route("api/v1/usage")]
public class UsageController : ControllerBase
{
    private static readonly HashSet<string> AllowedTabKeys = new(StringComparer.Ordinal)
    {
        "standard", "pure-korean", "three-syllable", "creative",
        "parent-based", "required-char", "dual-name", "twin", "rare-surname",
    };

    /// <summary>
    /// 리포트 견본 화면(/report-sample) 관심 이벤트 키 — 종류 'interest'.
    /// 프런트 frontend/src/lib/report-sample.ts 의 키 목록과 같아야 한다(프런트 테스트가 이 소스를 읽어 대조).
    /// 화면이 '센다'고 말하는 범위 = 이 키들이다 — 키를 더하면 견본 안내 상자와 개인정보처리방침 1항도 함께 고칠 것.
    /// ops-check 는 배포 확인 curl 전용(화면은 보내지 않는다).
    /// </summary>
    public static readonly HashSet<string> AllowedInterestKeys = new(StringComparer.Ordinal)
    {
        "sample-card-evaluate", "sample-card-compare",
        "sample-open-evaluate", "sample-open-compare",
        "sample-view-in", "sample-view-out",
        "sample-end",
        "sample-want-top", "sample-want-end",
        "sample-enough-top", "sample-enough-end",
        "ops-check",
    };

    private readonly IUsageTracker _usageTracker;
    private readonly AppDbContext _db;

    public UsageController(IUsageTracker usageTracker, AppDbContext db)
    {
        _usageTracker = usageTracker;
        _db = db;
    }

    /// <summary>
    /// 프론트 사용 이벤트 수신 (fetch keepalive 대상) — 종류 'tab_view'(결과 탭 클릭)·'interest'(리포트 견본 화면).
    /// 저장하는 것은 종류·키·시각뿐이다(IP·UA 없음 — 개인정보처리방침 1항).
    /// </summary>
    [HttpPost("event")]
    public async Task<IActionResult> TrackEvent([FromBody] TrackEventRequest request)
    {
        if (request.EventType == "tab_view")
        {
            if (string.IsNullOrWhiteSpace(request.Key) || !AllowedTabKeys.Contains(request.Key))
                return BadRequest(new { error = $"탭 키는 다음 중 하나여야 합니다: {string.Join(", ", AllowedTabKeys)}" });

            await _usageTracker.TrackAsync("tab_view", request.Key);
            return NoContent();
        }

        if (request.EventType == "interest")
        {
            if (string.IsNullOrWhiteSpace(request.Key) || !AllowedInterestKeys.Contains(request.Key))
                return BadRequest(new { error = "알 수 없는 이벤트 키입니다." });

            await _usageTracker.TrackAsync("interest", request.Key);
            return NoContent();
        }

        return BadRequest(new { error = "이벤트 종류는 'tab_view'·'interest'만 허용됩니다." });
    }

    /// <summary>
    /// 기간별 사용량 집계 조회
    /// </summary>
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery][Range(1, 365, ErrorMessage = "조회 기간은 1~365일이어야 합니다.")] int days = 30)
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var rows = await _db.UsageEvents
            .Where(e => e.CreatedAt >= since)
            .GroupBy(e => new { e.EventType, e.Key })
            .Select(g => new { g.Key.EventType, g.Key.Key, Count = g.Count() })
            .OrderByDescending(r => r.Count)
            .ToListAsync();

        return Ok(rows);
    }
}

// 두 칸은 널 허용 꼴이다 — 널 불가면 [ApiController] 의 암묵적 [Required] 가 먼저 막아 빈 키·빠진 칸에 ASP.NET 기본 영문 400(errors.Key)이 나간다.
// 이 꼴이라야 위 검사가 한국어 {error} 로 답한다(HTTP 층 회귀 UsageTrackingTests.UsageEvent_Http_EmptyOrMissingFields_KoreanErrorShape).
public record TrackEventRequest(string? EventType, string? Key);
