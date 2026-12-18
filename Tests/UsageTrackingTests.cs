using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.Services;
using NameForm.Infrastructure.Data;
using NameForm.Infrastructure.Repositories;
using Xunit;

namespace NameForm.Tests;

public class UsageTrackingTests
{
    private static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        var db = new AppDbContext(options);
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        return db;
    }

    // ── 1. EfUsageTracker row 저장 확인 ──────────────────────────────────

    [Fact]
    public async Task EfUsageTracker_TrackAsync_SavesRow()
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);

        await tracker.TrackAsync("endpoint", "smart");

        var row = await db.UsageEvents.SingleAsync();
        Assert.Equal("endpoint", row.EventType);
        Assert.Equal("smart", row.Key);
    }

    // ── 2. DB 연결 실패 시 예외 미전파 확인 ──────────────────────────────

    [Fact]
    public async Task EfUsageTracker_WhenDbFails_DoesNotThrow()
    {
        // 이미 닫힌 connection으로 강제 실패 유도
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        var db = new AppDbContext(options);
        // connection을 열지 않으면 SaveChangesAsync에서 예외 발생
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);

        // 예외가 밖으로 새면 xUnit이 Fail로 잡음 — 통과하면 OK
        var ex = await Record.ExceptionAsync(() => tracker.TrackAsync("endpoint", "smart"));
        Assert.Null(ex);
    }

    // ── 3. UsageController POST — 화이트리스트 밖 key → 400 ─────────────

    [Fact]
    public async Task UsageController_Post_InvalidKey_Returns400()
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        var controller = new UsageController(tracker, db);

        var result = await controller.TrackEvent(new TrackEventRequest("tab_view", "hack"));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, badRequest.StatusCode);
    }

    [Fact]
    public async Task UsageController_Post_InvalidEventType_Returns400()
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        var controller = new UsageController(tracker, db);

        var result = await controller.TrackEvent(new TrackEventRequest("click", "standard"));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, badRequest.StatusCode);
    }

    [Fact]
    public async Task UsageController_Post_ValidRequest_Returns204()
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        var controller = new UsageController(tracker, db);

        var result = await controller.TrackEvent(new TrackEventRequest("tab_view", "creative"));

        Assert.IsType<NoContentResult>(result);
    }

    // ── 3-1. interest 종류 — 리포트 견본 화면 키만 ──────────────────────

    public static IEnumerable<object[]> InterestKeys() =>
        UsageController.AllowedInterestKeys.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(InterestKeys))]
    public async Task UsageController_Post_InterestKey_Returns204_AndSavesTypeKeyOnly(string key)
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        var controller = new UsageController(tracker, db);

        var result = await controller.TrackEvent(new TrackEventRequest("interest", key));

        Assert.IsType<NoContentResult>(result);
        var row = await db.UsageEvents.SingleAsync();
        Assert.Equal("interest", row.EventType);
        Assert.Equal(key, row.Key);
    }

    [Theory]
    [InlineData("interest", "hack")]
    [InlineData("interest", "standard")]          // 탭 키는 interest 로 받지 않는다
    [InlineData("interest", "")]                  // 컨트롤러 직접 — HTTP 층의 빈 키·빠진 칸은 UsageEvent_Http_EmptyOrMissingFields_KoreanErrorShape
    [InlineData("tab_view", "sample-want-top")]   // 견본 키는 tab_view 로 받지 않는다
    [InlineData("tab_view", "ops-check")]
    [InlineData("Interest", "sample-end")]        // 종류는 대소문자까지 그대로
    [InlineData("endpoint", "smart")]             // 서버가 쓰는 종류는 밖에서 받지 않는다
    public async Task UsageController_Post_WrongTypeKeyPair_Returns400_AndSavesNothing(string type, string key)
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        var controller = new UsageController(tracker, db);

        var result = await controller.TrackEvent(new TrackEventRequest(type, key));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(await db.UsageEvents.ToListAsync());
    }

    [Fact]
    public void InterestKeys_FitColumn_AndAreTwelve()
    {
        // AppDbContext — Key VARCHAR(40), EventType VARCHAR(30)
        Assert.Equal(12, UsageController.AllowedInterestKeys.Count);
        Assert.All(UsageController.AllowedInterestKeys, k => Assert.InRange(k.Length, 1, 40));
        Assert.Contains("ops-check", UsageController.AllowedInterestKeys);
    }

    // ── 4. GET summary — 기간 필터 + 카운트 정확성 ──────────────────────

    [Fact]
    public async Task UsageController_GetSummary_ReturnsGroupedCounts()
    {
        using var db = CreateInMemoryDb();
        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);

        // 3개 이벤트 삽입: smart×2, creative×1
        await tracker.TrackAsync("endpoint", "smart");
        await tracker.TrackAsync("endpoint", "smart");
        await tracker.TrackAsync("endpoint", "creative");

        var controller = new UsageController(tracker, db);
        var result = await controller.GetSummary(days: 7);

        var ok = Assert.IsType<OkObjectResult>(result);
        var rows = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value!);
        var list = rows.ToList();

        // smart count=2 가 첫 번째 (내림차순)
        var smartRow = list[0];
        var props = smartRow.GetType().GetProperties();
        int smartCount = (int)props.First(p => p.Name == "Count").GetValue(smartRow)!;
        string smartKey = (string)props.First(p => p.Name == "Key").GetValue(smartRow)!;

        Assert.Equal("smart", smartKey);
        Assert.Equal(2, smartCount);
        Assert.Equal(2, list.Count); // smart + creative
    }

    /// <summary>
    /// HTTP 층(Program.cs 그대로 — 모델 검증 포함): 빈 키·빠진 칸·null 도 컨트롤러의 한국어 {error} 400 이고 아무것도 저장하지 않는다(DB 를 읽어 확인).
    /// 요청 레코드가 널 불가 꼴이면 암묵적 [Required] 가 먼저 막아 ASP.NET 기본 영문 꼴(errors.Key)이 나갔다(2026-12-18 검토).
    /// 본문이 아예 비었거나 JSON 이 깨졌거나 칸의 형이 틀린 요청('key':5)은 바인딩에서 막혀 지금도 기본 영문 꼴이다 — 화면은 그런 요청을 보내지 않는다.
    /// </summary>
    [Fact]
    public async Task UsageEvent_Http_EmptyOrMissingFields_KoreanErrorShape()
    {
        using var factory = new ApiHostFactory("Development");
        var cases = new (string Json, string Error)[]
        {
            ("{\"eventType\":\"interest\",\"key\":\"\"}", "알 수 없는 이벤트 키입니다."),
            ("{\"eventType\":\"interest\"}", "알 수 없는 이벤트 키입니다."),
            ("{\"eventType\":\"interest\",\"key\":null}", "알 수 없는 이벤트 키입니다."),
            ("{\"eventType\":\"tab_view\",\"key\":\"\"}", "탭 키는 다음 중 하나여야 합니다: "),
            ("{\"key\":\"sample-end\"}", "이벤트 종류는 'tab_view'·'interest'만 허용됩니다."),
            ("{}", "이벤트 종류는 'tab_view'·'interest'만 허용됩니다."),
        };
        for (var i = 0; i < cases.Length; i++)
        {
            var (status, text) = await PostEventAsync(factory, $"203.0.113.{140 + i}", cases[i].Json);
            Assert.Equal(400, status);
            using var doc = System.Text.Json.JsonDocument.Parse(text);
            Assert.StartsWith(cases[i].Error, doc.RootElement.GetProperty("error").GetString());
            Assert.False(doc.RootElement.TryGetProperty("errors", out _), cases[i].Json);
        }
        Assert.Empty(await SavedEventsAsync(factory));

        // 맞는 요청은 204 — 배포 확인용 키, 저장은 종류·키 한 줄
        var (okStatus, _) = await PostEventAsync(factory, "203.0.113.150", "{\"eventType\":\"interest\",\"key\":\"ops-check\"}");
        Assert.Equal(204, okStatus);
        var saved = Assert.Single(await SavedEventsAsync(factory));
        Assert.Equal(("interest", "ops-check"), (saved.EventType, saved.Key));
    }

    private static async Task<List<NameForm.Domain.Models.UsageEvent>> SavedEventsAsync(ApiHostFactory factory)
    {
        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(factory.Services);
        var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<AppDbContext>(scope.ServiceProvider);
        return await db.UsageEvents.AsNoTracking().ToListAsync();
    }

    private static async Task<(int Status, string Body)> PostEventAsync(ApiHostFactory factory, string visitor, string json)
    {
        var ctx = await factory.Server.SendAsync(c =>
        {
            c.Request.Method = "POST";
            c.Request.Scheme = "https";
            c.Request.Host = new HostString("localhost");
            c.Request.Path = "/api/v1/usage/event";
            c.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.21.157.68");
            c.Request.Headers["CF-Connecting-IP"] = visitor;
            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            c.Request.ContentType = "application/json";
            c.Request.ContentLength = bytes.Length;
            c.Request.Body = new MemoryStream(bytes);
        });
        return (ctx.Response.StatusCode, await new StreamReader(ctx.Response.Body).ReadToEndAsync());
    }

    [Fact]
    public async Task UsageController_GetSummary_ExcludesOldEvents()
    {
        using var db = CreateInMemoryDb();
        // 오래된 이벤트 직접 삽입
        db.UsageEvents.Add(new NameForm.Domain.Models.UsageEvent
        {
            EventType = "endpoint",
            Key = "smart",
            CreatedAt = DateTime.UtcNow.AddDays(-40),
        });
        await db.SaveChangesAsync();

        var tracker = new EfUsageTracker(db, NullLogger<EfUsageTracker>.Instance);
        var controller = new UsageController(tracker, db);

        var result = await controller.GetSummary(days: 30);
        var ok = Assert.IsType<OkObjectResult>(result);
        var rows = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value!).ToList();

        Assert.Empty(rows);
    }
}
