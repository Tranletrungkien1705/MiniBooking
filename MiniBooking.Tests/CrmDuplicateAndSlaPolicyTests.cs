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
using Xunit;

namespace MiniBooking.Tests;

public class CrmDuplicateAndSlaPolicyTests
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
        client.DefaultRequestHeaders.Add("X-Test-User", "crm-auditor");
        client.DefaultRequestHeaders.Add("X-Test-Roles", "LeTan,Admin");
        return client;
    }

    [Fact]
    public async Task CustomerDuplicates_DetectCluster_AtomicMergeRelinksAndCreatesAuditRecord()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_dup_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var anon = factory.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/customers/duplicates")).StatusCode);

            using var client = CreateAuthedClient(factory);

            // 1. Seeded duplicate clusters exist
            var dupRes = await client.GetFromJsonAsync<JsonElement>("/api/v1/customers/duplicates");
            Assert.True(dupRes.GetProperty("clusterCount").GetInt32() >= 3);

            var cluster1 = dupRes.GetProperty("clusters").EnumerateArray()
                .First(c => c.GetProperty("members").EnumerateArray().Any(m => m.GetProperty("customerCode").GetString() == "KH-0001"));

            var members = cluster1.GetProperty("members").EnumerateArray().ToList();
            Assert.True(members.Count >= 2);
            var survivor = members.First(m => m.GetProperty("customerCode").GetString() == "KH-0001");
            var duplicate = members.First(m => m.GetProperty("customerCode").GetString() == "KH-DUP-01");
            var survivorId = survivor.GetProperty("id").GetInt64();
            var duplicateId = duplicate.GetProperty("id").GetInt64();

            // Seed matching Waitlist, TestDrive, and Recall records using the duplicate formatting (+84 903 112 233 / 30K68888)
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.WaitlistEntries.Add(new WaitlistEntry
                {
                    OrgId = TenantContext.DefaultOrgId,
                    Code = "WL-DUP-TEST",
                    CustomerName = "Nguyễn Hoàng Nam (Zalo)",
                    Phone = "+84 903 112 233",
                    Plate = "30K68888",
                    DealerCode = "VN001",
                    DesiredDate = DateTime.Today.AddDays(1),
                    Status = "Waiting"
                });
                db.TestDriveBookings.Add(new TestDriveBooking
                {
                    OrgId = TenantContext.DefaultOrgId,
                    Code = "TDB-DUP-TEST",
                    VehicleCode = "TD-SF-01",
                    Model = "Santa Fe",
                    DealerCode = "VN001",
                    CustomerName = "Nguyễn Hoàng Nam (Zalo)",
                    Phone = "+84 903 112 233",
                    AdvisorName = "CVDV Lê Thị Hương",
                    StartAt = DateTime.Today.AddDays(2).AddHours(9),
                    EndAt = DateTime.Today.AddDays(2).AddHours(10),
                    Status = "Scheduled"
                });
                await db.SaveChangesAsync();
            }

            // 2. Atomic Merge with fieldOverrides
            var mergeResp = await client.PostAsJsonAsync("/api/v1/customers/merge", new
            {
                survivorId,
                duplicateIds = new[] { duplicateId },
                fieldOverrides = new Dictionary<string, string>
                {
                    ["fullName"] = "Nguyễn Hoàng Nam (Merged)",
                    ["phone"] = "0903112233",
                    ["plate"] = "30K-688.88",
                    ["tier"] = "VIP"
                }
            });
            Assert.Equal(HttpStatusCode.OK, mergeResp.StatusCode);
            var mergeJson = await mergeResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(mergeJson.GetProperty("ok").GetBoolean());
            Assert.True(mergeJson.GetProperty("auditId").GetInt64() > 0);
            Assert.True(mergeJson.GetProperty("relinkedCounts").GetProperty("appointments").GetInt32() >= 2);
            Assert.True(mergeJson.GetProperty("relinkedCounts").GetProperty("waitlist").GetInt32() >= 1);
            Assert.True(mergeJson.GetProperty("relinkedCounts").GetProperty("testDrives").GetInt32() >= 1);
            Assert.True(mergeJson.GetProperty("relinkedCounts").GetProperty("recalls").GetInt32() >= 1);

            // 3. Verify DB state: duplicate archived, MergeAuditRecord saved, relinked rows updated
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var archived = await db.CustomerVehicles.AsNoTracking().FirstAsync(x => x.Id == duplicateId);
                Assert.False(archived.Active);
                Assert.Equal(survivorId, archived.MergedIntoId);

                var audit = await db.MergeAuditRecords.AsNoTracking().FirstOrDefaultAsync(a => a.SurvivorId == survivorId);
                Assert.NotNull(audit);
                Assert.Contains(duplicateId.ToString(), audit.MergedIdsJson);
                var overridesJson = JsonSerializer.Deserialize<JsonElement>(audit.FieldOverridesJson);
                Assert.Equal("Nguyễn Hoàng Nam (Merged)", overridesJson.GetProperty("fullName").GetString());

                var apptDup = await db.Appointments.AsNoTracking().FirstAsync(a => a.Code == "AP26030125");
                Assert.Equal("Nguyễn Hoàng Nam (Merged)", apptDup.CustomerName);
                Assert.Equal("0903112233", apptDup.Phone);
                Assert.Equal("30K-688.88", apptDup.Plate);

                var wlDup = await db.WaitlistEntries.AsNoTracking().FirstAsync(w => w.Code == "WL-DUP-TEST");
                Assert.Equal("Nguyễn Hoàng Nam (Merged)", wlDup.CustomerName);

                var tdDup = await db.TestDriveBookings.AsNoTracking().FirstAsync(t => t.Code == "TDB-DUP-TEST");
                Assert.Equal("Nguyễn Hoàng Nam (Merged)", tdDup.CustomerName);
            }

            // 4. Re-scan shows merged cluster is gone
            var afterDup = await client.GetFromJsonAsync<JsonElement>("/api/v1/customers/duplicates");
            Assert.True(afterDup.GetProperty("clusterCount").GetInt32() < dupRes.GetProperty("clusterCount").GetInt32());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task CustomerEnrich_PopulatesGeoTelcoAndDealerTierMetadata()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_enr_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            long custId;
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                custId = (await db.CustomerVehicles.AsNoTracking().FirstAsync(c => c.CustomerCode == "KH-0001")).Id;
            }

            var resp = await client.PostAsJsonAsync($"/api/v1/customers/{custId}/enrich", new { });
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(json.GetProperty("ok").GetBoolean());
            var enr = json.GetProperty("enrichment");
            Assert.Equal("MobiFone", enr.GetProperty("carrier").GetString());
            Assert.Equal("Hà Nội", enr.GetProperty("plateProvince").GetString());
            Assert.Equal("Miền Bắc", enr.GetProperty("region").GetString());
            Assert.Equal("VN001", enr.GetProperty("recommendedDealerCode").GetString());
            Assert.Equal("+84903112233", enr.GetProperty("e164Phone").GetString());

            var notFound = await client.PostAsJsonAsync("/api/v1/customers/999999/enrich", new { });
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task SlaPoliciesEscalations_And_EscalationRules_WorkEndToEnd()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_slap_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = CreateAuthedClient(factory);

            // Create escalation rule via /api/v1/escalation-rules
            var createResp = await client.PostAsJsonAsync("/api/v1/escalation-rules", new
            {
                code = "ESC-POLICY-01",
                name = "Leo thang đa cấp CheckedIn > 15p",
                ruleType = "SlaEscalation",
                triggerEvent = "SlaBreach",
                targetStatus = "CheckedIn",
                slaThresholdMinutes = 15,
                conditionJson = "{\"conditions\":[{\"field\":\"dealerCode\",\"op\":\"eq\",\"value\":\"VN001\"}]}",
                actionType = "EscalateAndNotify",
                escalateToRole = "Quản đốc Xưởng",
                notifyChannel = "ZNS+SMS",
                priority = 1,
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
            var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
            var policyId = created.GetProperty("id").GetInt64();

            // GET /api/v1/sla-policies/{id}/escalations
            var getRes = await client.GetFromJsonAsync<JsonElement>($"/api/v1/sla-policies/{policyId}/escalations");
            Assert.Equal("ESC-POLICY-01", getRes.GetProperty("policy").GetProperty("code").GetString());
            Assert.True(getRes.GetProperty("escalationLevels").GetArrayLength() >= 2);

            // POST /api/v1/sla-policies/{id}/escalations (add tier 3 + manual escalation)
            var postTier = await client.PostAsJsonAsync($"/api/v1/sla-policies/{policyId}/escalations", new
            {
                level = 3,
                afterMinutes = 60,
                escalateToRole = "Tổng Giám đốc Đại lý",
                notifyChannel = "Call+SMS",
                entityCode = "AP26030101",
                overdueMinutes = 65,
                note = "Leo thang khẩn cấp cấp 3"
            });
            Assert.Equal(HttpStatusCode.OK, postTier.StatusCode);
            var postJson = await postTier.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(postJson.GetProperty("levelsUpdated").GetBoolean());
            Assert.Equal(1, postJson.GetProperty("createdCount").GetInt32());
            Assert.Equal(3, postJson.GetProperty("escalationLevels").GetArrayLength());

            // Verify GET returns the newly created escalation log
            var getAfter = await client.GetFromJsonAsync<JsonElement>($"/api/v1/sla-policies/{policyId}/escalations");
            Assert.True(getAfter.GetProperty("escalations").GetArrayLength() >= 1);

            // Dry-run via /api/v1/escalation-rules/{id}/dry-run
            var dryResp = await client.PostAsJsonAsync($"/api/v1/escalation-rules/{policyId}/dry-run", new { });
            Assert.Equal(HttpStatusCode.OK, dryResp.StatusCode);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
