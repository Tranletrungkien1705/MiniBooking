using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniBooking.Data;
using MiniBooking.Models;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

public class CrmRoutingSlaNoShowTests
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

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r) ? r.ToString() : "LeTan,Admin";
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
        client.DefaultRequestHeaders.Add("X-Test-User", "dispatcher-biz");
        client.DefaultRequestHeaders.Add("X-Test-Roles", "LeTan,Admin");
        return client;
    }

    [Fact]
    public async Task RoutingForms_Evaluate_MatchesRulesAndPicksRoundRobinAssignment()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_rf_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var anon = factory.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/routing-forms")).StatusCode);

            using var client = CreateAuthedClient(factory);
            var listRes = await client.GetFromJsonAsync<JsonElement>("/api/v1/routing-forms");
            Assert.True(listRes.GetProperty("total").GetInt32() >= 2);

            var prequal = listRes.GetProperty("items").EnumerateArray()
                .First(x => x.GetProperty("code").GetString() == "RF-SERVICE-PREQUAL");
            var formId = prequal.GetProperty("id").GetInt64();

            // 1. EV answer -> routes to EV-CHECK & POOL-VN001-EV
            var evEval = await client.PostAsJsonAsync($"/api/v1/routing-forms/{formId}/evaluate", new
            {
                answers = new { fuelType = "EV", odometerKm = 15000, symptom = "Kiểm tra Pin EV / BMS" },
                preferredAt = DateTime.Today.AddDays(4).AddHours(10),
                commitAssignment = false
            });
            Assert.Equal(HttpStatusCode.OK, evEval.StatusCode);
            var evJson = await evEval.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(evJson.GetProperty("matched").GetBoolean());
            Assert.Equal("EV-CHECK", evJson.GetProperty("recommendation").GetProperty("serviceCode").GetString());
            Assert.Equal("POOL-VN001-EV", evJson.GetProperty("assignment").GetProperty("policyCode").GetString());

            // 2. ODO >= 40000 -> routes to BD-40K
            var odoEval = await client.PostAsJsonAsync($"/api/v1/routing-forms/{formId}/evaluate", new
            {
                answers = new { fuelType = "Xăng", odometerKm = 42000, symptom = "Bảo dưỡng định kỳ" },
                preferredAt = DateTime.Today.AddDays(4).AddHours(14),
                commitAssignment = false
            });
            Assert.Equal(HttpStatusCode.OK, odoEval.StatusCode);
            var odoJson = await odoEval.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("BD-40K", odoJson.GetProperty("recommendation").GetProperty("serviceCode").GetString());

            // 3. Create custom routing form
            var createResp = await client.PostAsJsonAsync("/api/v1/routing-forms", new
            {
                code = "RF-TEST-CUSTOM",
                name = "Form Kiểm thử",
                channelCode = "Portal",
                defaultDealerCode = "VN001",
                defaultPolicyCode = "POOL-VN001-ALL",
                questions = new[] { new { key = "vip", label = "VIP", type = "select", options = new[] { "Yes", "No" }, required = true } },
                rules = new[]
                {
                    new
                    {
                        id = "r1",
                        name = "VIP Express",
                        priority = 1,
                        conditions = new[] { new { field = "vip", op = "eq", value = "Yes" } },
                        targetDealerCode = "VN001",
                        targetBayType = "Bảo dưỡng nhanh",
                        targetServiceCode = "BD-10K",
                        assignmentPolicyCode = "POOL-VN001-ALL",
                        estimatedMinutes = 60,
                        autoConfirm = true
                    }
                },
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task WeightedRoundRobin_RespectsWeightsBufferMinutesAndActiveLoad()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_rr_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            // Ensure two dedicated capacity=1 bays exist
            await client.PostAsJsonAsync("/api/bays", new { code = "RR-BAY-1", name = "Khoang RR 1", bayType = "Bảo dưỡng nhanh", dealerCode = "VN001", capacityPerSlot = 1, active = true });
            await client.PostAsJsonAsync("/api/bays", new { code = "RR-BAY-2", name = "Khoang RR 2", bayType = "Bảo dưỡng nhanh", dealerCode = "VN001", capacityPerSlot = 1, active = true });

            var poolResp = await client.PostAsJsonAsync("/api/v1/assignment-policies", new
            {
                code = "POOL-TEST-RR",
                name = "Pool Test Weighted Round-Robin",
                dealerCode = "VN001",
                targetType = "AdvisorAndBay",
                strategy = "WeightedRoundRobin",
                respectBufferMinutes = true,
                defaultBufferMinutes = 15,
                maxConcurrentLoad = 3,
                active = true,
                weights = new[]
                {
                    new { memberCode = "ADV-A", memberName = "CVDV Alpha", memberType = "Advisor", weight = 2, bayCode = "RR-BAY-1", engineerCode = "KTV-A", engineerName = "KTV Alpha", maxLoad = 3, active = true },
                    new { memberCode = "ADV-B", memberName = "CVDV Beta", memberType = "Advisor", weight = 1, bayCode = "RR-BAY-2", engineerCode = "KTV-B", engineerName = "KTV Beta", maxLoad = 3, active = true }
                }
            });
            Assert.Equal(HttpStatusCode.OK, poolResp.StatusCode);

            var slotDay = DateTime.Today.AddDays(5).AddHours(9); // 09:00

            // First pick -> ADV-A (cursor 0, weight 2)
            var pick1 = await client.PostAsJsonAsync("/api/v1/assignments/round-robin/next", new
            {
                policyCode = "POOL-TEST-RR",
                dealerCode = "VN001",
                preferredAt = slotDay,
                estimatedMinutes = 60,
                bufferMinutes = 15,
                commitCursor = true
            });
            Assert.Equal(HttpStatusCode.OK, pick1.StatusCode);
            var p1Json = await pick1.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("ADV-A", p1Json.GetProperty("selectedAdvisorCode").GetString());
            Assert.Equal("RR-BAY-1", p1Json.GetProperty("selectedBayCode").GetString());
            Assert.Equal(15, p1Json.GetProperty("bufferMinutes").GetInt32());

            // Book & Confirm RR-BAY-1 at 09:00 (duration 60m + 15m buffer -> busy until 10:15)
            var bookResp = await client.PostAsJsonAsync("/api/book", new
            {
                customerName = "Khách RR Buffer",
                phone = "0905123456",
                preferredAt = slotDay,
                dealerCode = "VN001",
                bayCode = "RR-BAY-1",
                estimatedMinutes = 60
            });
            Assert.Equal(HttpStatusCode.OK, bookResp.StatusCode);
            var bookCode = (await bookResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
            await client.PostAsJsonAsync($"/api/appointments/{bookCode}/confirm", new { engineer = "KTV Alpha", bayCode = "RR-BAY-1", advisorName = "CVDV Alpha" });

            // Next pick at 10:05 (within 09:00 + 60m + 15m buffer = 10:15!) -> RR-BAY-1 is excluded by buffer overlap, must pick ADV-B / RR-BAY-2!
            var pick2 = await client.PostAsJsonAsync("/api/v1/assignments/round-robin/next", new
            {
                policyCode = "POOL-TEST-RR",
                dealerCode = "VN001",
                preferredAt = slotDay.AddMinutes(65), // 10:05
                estimatedMinutes = 60,
                bufferMinutes = 15,
                commitCursor = true
            });
            Assert.Equal(HttpStatusCode.OK, pick2.StatusCode);
            var p2Json = await pick2.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("ADV-B", p2Json.GetProperty("selectedAdvisorCode").GetString());
            Assert.Equal("RR-BAY-2", p2Json.GetProperty("selectedBayCode").GetString());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task MarkNoShow_EmitsWaitlistOfferAndRescheduleToken_AndAllowsTokenReschedule()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_ns_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            var slot = DateTime.Today.AddDays(2).AddHours(11);
            var bkResp = await client.PostAsJsonAsync("/api/book", new
            {
                customerName = "Trần Văn Trễ",
                phone = "0908111222",
                plate = "30K-777.88",
                serviceCode = "BD-10K",
                preferredAt = slot,
                dealerCode = "VN001",
                bayCode = "KHOANG-01"
            });
            Assert.Equal(HttpStatusCode.OK, bkResp.StatusCode);
            var bkCode = (await bkResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

            // Add a waiting customer in WaitlistEntries
            await client.PostAsJsonAsync("/api/v1/waitlist", new
            {
                customerName = "Lê Thị Chờ",
                phone = "0912333444",
                plate = "30H-111.22",
                dealerCode = "VN001",
                serviceCode = "BD-10K",
                serviceType = "Bảo dưỡng 10.000 km",
                desiredDate = slot.Date,
                desiredTimeRange = "10:00-12:00",
                priority = 1
            });

            var markResp = await client.PostAsJsonAsync($"/api/v1/bookings/{bkCode}/mark-noshow", new
            {
                reason = "Quá 30 phút chưa đến xưởng",
                channel = "ZNS+SMS",
                validityHours = 48
            });
            Assert.Equal(HttpStatusCode.OK, markResp.StatusCode);
            var markJson = await markResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("NoShow", markJson.GetProperty("appointment").GetProperty("status").GetString());
            var token = markJson.GetProperty("recovery").GetProperty("rescheduleToken").GetString()!;
            Assert.StartsWith($"NSR-{bkCode}-", token);
            Assert.True(markJson.GetProperty("waitlistOffers").GetArrayLength() >= 1);
            Assert.True(markJson.GetProperty("notificationsQueued").GetInt32() >= 2);

            // Token reschedule transitions back to Confirmed
            var reschedResp = await client.PostAsJsonAsync($"/api/v1/noshow-recoveries/{token}/reschedule", new
            {
                newPreferredAt = DateTime.Today.AddDays(6).AddHours(14),
                note = "Khách đặt lại qua link ZNS"
            });
            Assert.Equal(HttpStatusCode.OK, reschedResp.StatusCode);
            var reschedJson = await reschedResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Rescheduled", reschedJson.GetProperty("status").GetString());
            Assert.Equal("Confirmed", reschedJson.GetProperty("appointment").GetProperty("status").GetString());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task AutomationRules_Crud_DryRun_And_SlaBreachEscalationWorker_Work()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_sla_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            // Seed an overdue unconfirmed booking directly in DB (PreferredAt 2 hours ago)
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Appointments.Add(new Appointment
                {
                    OrgId = TenantContext.DefaultOrgId,
                    Code = "AP-SLA-TEST-01",
                    CustomerName = "Khách Quá Hạn SLA",
                    Phone = "0909555666",
                    DealerCode = "VN001",
                    ServiceType = "Bảo dưỡng 10.000 km",
                    PreferredAt = DateTime.Now.AddMinutes(-90),
                    CreatedAt = DateTime.Now.AddMinutes(-120),
                    Status = ApptStatus.Requested
                });
                await db.SaveChangesAsync();
            }

            // Create custom automation rule
            var createResp = await client.PostAsJsonAsync("/api/v1/automation-rules", new
            {
                code = "AUTO-SLA-TEST",
                name = "Test SLA Requested > 20 phút",
                ruleType = "SlaEscalation",
                triggerEvent = "SlaBreach",
                targetStatus = "Requested",
                slaThresholdMinutes = 20,
                actionType = "EscalateAndNotify",
                escalateToRole = "Trưởng Lễ tân",
                notifyChannel = "ZNS+SMS",
                priority = 1,
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
            var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
            var ruleId = created.GetProperty("id").GetInt64();

            // Dry-run finds AP-SLA-TEST-01 without mutating SlaEscalationLogs
            var dryResp = await client.PostAsJsonAsync($"/api/v1/automation-rules/{ruleId}/dry-run", new { });
            Assert.Equal(HttpStatusCode.OK, dryResp.StatusCode);
            var dryJson = await dryResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(dryJson.GetProperty("dryRun").GetBoolean());
            Assert.True(dryJson.GetProperty("matchedCount").GetInt32() >= 1);
            Assert.Contains(dryJson.GetProperty("matches").EnumerateArray(),
                m => m.GetProperty("entityCode").GetString() == "AP-SLA-TEST-01");

            // Update rule via PUT
            var putResp = await client.PutAsJsonAsync($"/api/v1/automation-rules/{ruleId}", new
            {
                code = "AUTO-SLA-TEST",
                name = "Test SLA Requested > 25 phút",
                ruleType = "SlaEscalation",
                triggerEvent = "SlaBreach",
                targetStatus = "Requested",
                slaThresholdMinutes = 25,
                actionType = "EscalateAndNotify",
                escalateToRole = "Quản đốc Xưởng",
                notifyChannel = "ZNS",
                priority = 1,
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);

            // Invoke SlaBreachEscalationWorker directly (and confirm idempotency)
            var worker = factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>()
                .OfType<SlaBreachEscalationWorker>()
                .Single();
            var scan1 = JsonSerializer.SerializeToElement(await worker.ScanOnceAsync());
            Assert.True(scan1.GetProperty("newEscalations").GetInt32() >= 1);

            var scan2 = JsonSerializer.SerializeToElement(await worker.ScanOnceAsync());
            Assert.Equal(0, scan2.GetProperty("newEscalations").GetInt32());

            // Verify SLA Escalations list + SavedViews endpoint
            var slaList = await client.GetFromJsonAsync<JsonElement>("/api/v1/sla-escalations?status=Escalated");
            Assert.True(slaList.GetProperty("total").GetInt32() >= 1);

            // Delete custom rule
            var delResp = await client.DeleteAsync($"/api/v1/automation-rules/{ruleId}");
            Assert.Equal(HttpStatusCode.OK, delResp.StatusCode);

            // Verify SavedViews endpoint is wired
            var svResp = await client.PostAsJsonAsync("/api/v1/saved-views", new
            {
                appCode = "minibooking",
                screenKey = "appointments",
                name = "Lịch VN001 Chờ xác nhận",
                filtersJson = "{\"status\":\"Requested\",\"dealer\":\"VN001\"}",
                isPinned = true
            });
            Assert.Equal(HttpStatusCode.Created, svResp.StatusCode);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
