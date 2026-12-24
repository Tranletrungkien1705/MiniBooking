using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace MiniBooking.Tests;

public class NoShowWaitlistTests
{
    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var uid) || string.IsNullOrWhiteSpace(uid))
                return Task.FromResult(AuthenticateResult.NoResult());

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r) ? r.ToString() : "LeTan";
            var claims = new List<Claim>
            {
                new("sub", uid.ToString()),
                new("name", uid.ToString()),
                new("email", $"{uid}@vinacore.vn")
            };
            foreach (var role in rolesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                claims.Add(new Claim("role", role));

            var identity = new ClaimsIdentity(claims, "TestScheme", "name", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "TestScheme")));
        }
    }

    private static WebApplicationFactory<Program> CreateFactory(string dbFile) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={dbFile}");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={dbFile}"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(opts =>
                {
                    opts.DefaultAuthenticateScheme = "TestScheme";
                    opts.DefaultChallengeScheme = "TestScheme";
                }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { });
            });
        });

    private static HttpClient CreateAuthedClient(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "letan-f19");
        client.DefaultRequestHeaders.Add("X-Test-Roles", "LeTan,Admin");
        return client;
    }

    [Fact]
    public async Task SummaryAndSeededLists_RequireAuth_AndReturnSeededData()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_nswl_seed_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);

            using var anon = factory.CreateClient();
            var unauth = await anon.GetAsync("/api/v1/noshow-waitlist/summary");
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

            using var client = CreateAuthedClient(factory);
            var summary = await client.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/summary");
            Assert.True(summary.GetProperty("totalCases").GetInt32() >= 8);
            Assert.True(summary.GetProperty("totalWaitlist").GetInt32() >= 8);
            Assert.True(summary.GetProperty("freedBaysAvailable").GetInt32() >= 1);

            var cases = await client.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/cases?page=1&pageSize=25");
            Assert.True(cases.GetProperty("items").GetArrayLength() >= 8);

            var wl = await client.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/waitlist?page=1&pageSize=25");
            Assert.True(wl.GetProperty("items").GetArrayLength() >= 8);

            // Top waiting entry has high priority score
            var firstWaiting = wl.GetProperty("items").EnumerateArray().First();
            Assert.Equal("Waiting", firstWaiting.GetProperty("status").GetString());
            Assert.True(firstWaiting.GetProperty("priorityScore").GetInt32() >= 90);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task SendRecovery_And_BatchRecover_RecordAuditDiff_AndLink()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_nswl_rec_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            var cases = await client.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/cases?status=Pending&page=1&pageSize=25");
            var pendingIds = cases.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64()).ToList();
            Assert.True(pendingIds.Count >= 3);

            // Single send-recovery
            var singleResp = await client.PostAsJsonAsync($"/api/v1/noshow-waitlist/cases/{pendingIds[0]}/send-recovery", new
            {
                channel = "ZNS+SMS",
                offerNote = "Miễn phí rửa xe + giảm 10% công KTV",
                rescheduleWindow = "48h"
            });
            Assert.Equal(HttpStatusCode.OK, singleResp.StatusCode);
            var singleJson = await singleResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("RecoverySent", singleJson.GetProperty("item").GetProperty("recoveryStatus").GetString());
            Assert.Contains("chưa nối cổng gửi tin", singleJson.GetProperty("message").GetString()); // không được báo đã gửi
            Assert.StartsWith("https://booking.vinacore.vn/r/", singleJson.GetProperty("recoveryLink").GetString());
            Assert.Equal("Pending", singleJson.GetProperty("auditEntry").GetProperty("before").GetProperty("recoveryStatus").GetString());
            Assert.Equal("RecoverySent", singleJson.GetProperty("auditEntry").GetProperty("after").GetProperty("recoveryStatus").GetString());

            // Batch recover empty -> 400
            var badBatch = await client.PostAsJsonAsync("/api/v1/noshow-waitlist/cases/batch-recover", new { ids = Array.Empty<long>() });
            Assert.Equal(HttpStatusCode.BadRequest, badBatch.StatusCode);

            // Batch recover 2 cases -> 200
            var batchResp = await client.PostAsJsonAsync("/api/v1/noshow-waitlist/cases/batch-recover", new
            {
                ids = new[] { pendingIds[1], pendingIds[2] },
                channel = "ZNS",
                offerNote = "Ưu tiên khoang Express 60 phút"
            });
            Assert.Equal(HttpStatusCode.OK, batchResp.StatusCode);
            var batchJson = await batchResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, batchJson.GetProperty("recoveredCount").GetInt32());
            Assert.Equal(2, batchJson.GetProperty("auditEntries").GetArrayLength());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task AutoFillBay_AssignsHighestPriorityWaitlist_AtomicallyMarksFreedBayFilled()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_nswl_fill_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            var wlRes = await client.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/waitlist?status=Waiting&page=1&pageSize=10");
            var topWl = wlRes.GetProperty("items").EnumerateArray().First();
            var topWlId = topWl.GetProperty("id").GetInt64();

            var casesRes = await client.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/cases?bayStatus=Freed&page=1&pageSize=10");
            var freedCase = casesRes.GetProperty("items").EnumerateArray().First();
            var freedCaseId = freedCase.GetProperty("id").GetInt64();
            var freedBayCode = freedCase.GetProperty("freedBayCode").GetString();

            var fillResp = await client.PostAsJsonAsync($"/api/v1/noshow-waitlist/waitlist/{topWlId}/auto-fill-bay", new
            {
                caseId = freedCaseId,
                note = "Ghép tự động vào khoang vừa nhả"
            });
            Assert.Equal(HttpStatusCode.OK, fillResp.StatusCode);
            var fillJson = await fillResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Assigned", fillJson.GetProperty("waitlistItem").GetProperty("status").GetString());
            Assert.Equal(freedBayCode, fillJson.GetProperty("assignedBayCode").GetString());
            Assert.StartsWith("AP-WL-", fillJson.GetProperty("assignedBookingCode").GetString());
            Assert.Equal("AutoFilled", fillJson.GetProperty("filledCase").GetProperty("bayStatus").GetString());
            Assert.Equal("Waiting", fillJson.GetProperty("auditEntry").GetProperty("before").GetProperty("status").GetString());
            Assert.Equal("Assigned", fillJson.GetProperty("auditEntry").GetProperty("after").GetProperty("status").GetString());

            // Second attempt on same waitlist customer returns 400
            var dupResp = await client.PostAsJsonAsync($"/api/v1/noshow-waitlist/waitlist/{topWlId}/auto-fill-bay", new { });
            Assert.Equal(HttpStatusCode.BadRequest, dupResp.StatusCode);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
