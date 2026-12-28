using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NameForm.Application.DTOs;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 api-surface-hardening · parent-based-unbounded-input 의 HTTP 층 — Program.cs 를 그대로 띄워(미들웨어·모델 검증·리미터 포함) 본다.
/// Swagger 는 개발 환경에서만, 피드백 엔드포인트는 내렸고, 요청 DTO 길이 제한은 모델 검증 400, "expensive" 는 IP당 동시 4개(줄 4개).
/// 방문자 주소는 문서용 대역(203.0.113.x)이고 테스트마다 다르다.
/// </summary>
public class ApiSurfaceHardeningTests
{
    private const string RenderProxy = "10.21.157.68";

    private static async Task<HttpContext> SendAsync(ApiHostFactory factory, string method, string path, string visitor, object? body = null)
    {
        return await factory.Server.SendAsync(c =>
        {
            c.Request.Method = method;
            c.Request.Scheme = "https"; // UseHttpsRedirection 이 끼어들지 않게
            c.Request.Host = new HostString("localhost");
            c.Request.Path = path;
            c.Connection.RemoteIpAddress = IPAddress.Parse(RenderProxy);
            c.Request.Headers["CF-Connecting-IP"] = visitor;
            if (body != null)
            {
                var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body));
                c.Request.ContentType = "application/json";
                c.Request.ContentLength = bytes.Length;
                c.Request.Body = new MemoryStream(bytes);
            }
        });
    }

    private static async Task<string> BodyOf(HttpContext context)
    {
        // TestServer 의 응답 본문은 앞으로만 읽는 흐름이다(위치를 되돌리지 않는다)
        return await new StreamReader(context.Response.Body).ReadToEndAsync();
    }

    [Fact]
    public async Task Swagger_OnlyInDevelopment_ProductionHeadersWithoutInterestCohort()
    {
        using (var dev = new ApiHostFactory("Development"))
        {
            var ctx = await SendAsync(dev, "GET", "/swagger/v1/swagger.json", "203.0.113.41");
            Assert.Equal(200, ctx.Response.StatusCode);
        }

        using var prod = new ApiHostFactory("Production");
        foreach (var path in new[] { "/swagger/v1/swagger.json", "/swagger/index.html", "/swagger" })
        {
            var ctx = await SendAsync(prod, "GET", path, "203.0.113.42");
            Assert.Equal(404, ctx.Response.StatusCode);
            // 운영에서는 /swagger 도 가장 엄격한 CSP(Swagger 용 완화가 없다)
            Assert.Equal("default-src 'none'; frame-ancestors 'none'", ctx.Response.Headers["Content-Security-Policy"].ToString());
            // 폐지된 interest-cohort 는 뺐다 — 프런트 next.config.ts 와 같은 값
            Assert.Equal("camera=(), microphone=(), geolocation=(), payment=(), usb=()", ctx.Response.Headers["Permissions-Policy"].ToString());
        }
    }

    [Fact]
    public async Task FeedbackEndpoints_AreGone()
    {
        using var factory = new ApiHostFactory("Development");
        var post = await SendAsync(factory, "POST", "/api/v1/recommendations/feedback", "203.0.113.51",
            new { recommendationId = "abc123def456", name = "서윤", lastName = "김", feedbackType = "like" });
        Assert.Contains(post.Response.StatusCode, new[] { 404, 405 });   // POST 경로 없음(같은 모양의 GET {id} 만 있으면 405)
        Assert.Equal(404, (await SendAsync(factory, "GET", "/api/v1/recommendations/abc123def456/feedback", "203.0.113.51")).Response.StatusCode);
        Assert.Equal(404, (await SendAsync(factory, "GET", "/api/v1/recommendations/abc123def456/feedback/summary", "203.0.113.51")).Response.StatusCode);
    }

    [Fact]
    public async Task ParentBased_LongParentName_Is400ByModelValidation_Quickly()
    {
        using var factory = new ApiHostFactory("Development");
        var sw = Stopwatch.StartNew();
        var ctx = await SendAsync(factory, "POST", "/api/v1/recommendations/parent-based", "203.0.113.61", new
        {
            lastName = "김", birthDate = "2025-03-02", gender = "none", tone = "neutral",
            fatherName = new string('민', 21), motherName = "서연",
        });
        sw.Stop();
        Assert.Equal(400, ctx.Response.StatusCode);
        Assert.Contains("아버지 이름은 10자 이내여야 합니다.", await BodyOf(ctx));
        Assert.True(sw.ElapsedMilliseconds < 3000, $"{sw.ElapsedMilliseconds}ms — 옛 서버는 200자 요청 하나에 약 3초");

        // 다른 DTO 도 성씨 길이 제한(옛 순우리말·창의·3글자·희귀 성씨·이중 이름 DTO 에는 없었다 — 성씨 칸 하나로 응답이 51배로 불었다)
        foreach (var path in new[] { "pure-korean", "creative", "three-syllable", "rare-surname", "dual-name" })
        {
            var r = await SendAsync(factory, "POST", $"/api/v1/recommendations/{path}", "203.0.113.62",
                new { lastName = new string('김', 50), birthDate = "2025-03-02", gender = "none", tone = "neutral" });
            Assert.Equal(400, r.Response.StatusCode);
            Assert.Contains("성씨는 1~2자여야 합니다.", await BodyOf(r));
        }

        // 컨트롤러 한글 검사도 파이프라인 그대로 — 한자 성씨 한 글자는 DTO 길이를 지나 컨트롤러가 화면과 같은 문장으로 막는다
        var hanjaSurname = await SendAsync(factory, "POST", "/api/v1/recommendations/smart", "203.0.113.63",
            new { lastName = char.ConvertFromUtf32(0x91D1), birthDate = "2025-03-02", gender = "none", tone = "neutral" });
        Assert.Equal(400, hanjaSurname.Response.StatusCode);
        using (var doc = JsonDocument.Parse(await BodyOf(hanjaSurname)))
            Assert.Equal("성씨는 한글로만 입력해주세요.", doc.RootElement.GetProperty("error").GetString());

        // 로거를 더한 SmartRecommendationService 가 DI 로 만들어진다(선택 인자 ILogger)
        using var scope = factory.Services.CreateScope();
        Assert.IsType<SmartRecommendationService>(scope.ServiceProvider.GetRequiredService<ISmartRecommendationService>());
    }

    /// <summary>들어온 요청을 문 앞에 세워 두는 평가 서비스 — 동시 상한을 재려고</summary>
    private sealed class GateEvaluationService : INameEvaluationService
    {
        public readonly TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _entered;
        public int Entered => Volatile.Read(ref _entered);

        public async Task<NameEvaluationResultDto> EvaluateNameAsync(string name, string lastName, DateTime? birthDate, string gender, string tone,
            TimeSpan? birthTime = null, HanjaPicks? picks = null)
        {
            Interlocked.Increment(ref _entered);
            await Gate.Task;
            return new NameEvaluationResultDto { Name = name, LastName = lastName };
        }
    }

    [Fact]
    public async Task Expensive_ConcurrencyCap_FourRunning_FourQueued_RestRejected()
    {
        var gate = new GateEvaluationService();
        using var factory = new ApiHostFactory("Development", services =>
        {
            services.AddSingleton(gate);
            services.AddScoped<INameEvaluationService>(sp => sp.GetRequiredService<GateEvaluationService>());
        });
        const string visitor = "203.0.113.71";
        var body = new { name = "서윤", lastName = "김", gender = "none", tone = "neutral" };

        var running = Enumerable.Range(0, ExpensiveRateLimits.Concurrent)
            .Select(_ => SendAsync(factory, "POST", "/api/v1/recommendations/evaluate", visitor, body)).ToList();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (gate.Entered < ExpensiveRateLimits.Concurrent && DateTime.UtcNow < deadline) await Task.Delay(20);
        Assert.Equal(ExpensiveRateLimits.Concurrent, gate.Entered);

        // 동시 상한을 넘은 요청 — 줄 4개까지 기다리고 그 뒤는 429
        var extra = Enumerable.Range(0, ExpensiveRateLimits.ConcurrentQueue + 1)
            .Select(_ => SendAsync(factory, "POST", "/api/v1/recommendations/evaluate", visitor, body)).ToList();
        var rejected = await Task.WhenAny(extra);
        Assert.Equal(429, (await rejected).Response.StatusCode);
        Assert.Equal(ExpensiveRateLimits.Concurrent, gate.Entered);   // 줄에 선 요청은 아직 계산에 들어가지 않았다

        // 다른 방문자는 따로 센다
        var other = SendAsync(factory, "POST", "/api/v1/recommendations/evaluate", "203.0.113.72", body);
        while (gate.Entered < ExpensiveRateLimits.Concurrent + 1 && DateTime.UtcNow < deadline) await Task.Delay(20);
        Assert.Equal(ExpensiveRateLimits.Concurrent + 1, gate.Entered);

        gate.Gate.SetResult();
        var all = await Task.WhenAll(running.Concat(extra).Append(other));
        Assert.Equal(1, all.Count(c => c.Response.StatusCode == 429));
        Assert.Equal(ExpensiveRateLimits.Concurrent + ExpensiveRateLimits.ConcurrentQueue + 1, all.Count(c => c.Response.StatusCode == 200));
    }
}

/// <summary>
/// Program.cs 를 그대로 띄우는 호스트(환경·서비스 바꿔 끼우기). DB 는 임시 SQLite 파일만 쓴다 — RateLimitAppFactory 와 같은 방식으로
/// 호스트가 뜨는 동안만 환경변수로 주고 바로 되돌린다(DATABASE_URL 이 개발 PC 에 잡혀 있어도 쓰지 않는다).
/// </summary>
public sealed class ApiHostFactory : WebApplicationFactory<Program>
{
    private const string DatabaseUrlVar = "DATABASE_URL";
    private const string ConnectionVar = "ConnectionStrings__DefaultConnection";

    /// <summary>
    /// DB 주소를 프로세스 공용 환경변수로 넘기므로 서버는 한 번에 하나씩 띄운다 — 다른 클래스의 테스트가 함께 띄우면 남의 DB 를 잡아
    /// 사용 통계 기록이 섞였다(2026-12-28 — UsageEvent_Http_… 에 'evaluate' 8건)
    /// </summary>
    internal static readonly object StartLock = new();

    private readonly string _environment;
    private readonly Action<IServiceCollection>? _services;
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"nameform-api-test-{Guid.NewGuid():N}.db");

    public ApiHostFactory(string environment, Action<IServiceCollection>? services = null)
    {
        _environment = environment;
        _services = services;
        lock (StartLock)
        {
            var savedDatabaseUrl = Environment.GetEnvironmentVariable(DatabaseUrlVar);
            var savedConnection = Environment.GetEnvironmentVariable(ConnectionVar);
            try
            {
                Environment.SetEnvironmentVariable(DatabaseUrlVar, null);
                Environment.SetEnvironmentVariable(ConnectionVar, $"Data Source={_dbPath}");
                _ = Server;
            }
            finally
            {
                Environment.SetEnvironmentVariable(DatabaseUrlVar, savedDatabaseUrl);
                Environment.SetEnvironmentVariable(ConnectionVar, savedConnection);
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        if (_services != null) builder.ConfigureTestServices(_services);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-shm", _dbPath + "-wal" })
        {
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
