using NameForm.Application.Services;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace NameForm.Infrastructure.Repositories;

public class EfUsageTracker : IUsageTracker
{
    private readonly AppDbContext _db;
    private readonly ILogger<EfUsageTracker> _logger;

    public EfUsageTracker(AppDbContext db, ILogger<EfUsageTracker> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task TrackAsync(string eventType, string key)
    {
        var evt = new UsageEvent
        {
            EventType = eventType,
            Key = key,
            CreatedAt = DateTime.UtcNow,
        };
        try
        {
            _db.UsageEvents.Add(evt);
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // 실패한 이벤트를 컨텍스트에서 뗀다(2026-11-27 smart-swallows-engine-errors) — 요청 범위(Scoped) DbContext 를 추천 기록 저장소와 함께 쓰므로,
            // 옛 코드처럼 Added 로 남겨 두면 같은 요청의 다음 SaveChanges(추천 기록 저장)가 이 행까지 다시 넣으려다 함께 실패했다
            // (개발 DB 함정 — UsageEvents 만 있고 다른 표가 없을 때 /smart 의 한자 이름 탭이 말없이 빠진 경로의 한 갈래)
            try
            {
                var entry = _db.Entry(evt);
                if (entry.State != EntityState.Detached) entry.State = EntityState.Detached;
            }
            catch (Exception)
            {
                // 컨텍스트가 이미 버려졌으면 뗄 것도 없다 — 기록 실패는 요청을 막지 않는다
            }
            _logger.LogWarning("사용량 이벤트 기록 실패 (무시): {Error}", ex.Message);
        }
    }
}
