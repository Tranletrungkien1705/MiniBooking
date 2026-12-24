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
using Xunit;

namespace MiniBooking.Tests;

public class PlatformCopilotConsentTests
{
    private sealed class HeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var uid) || string.IsNullOrWhiteSpace(uid))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r) ? r.ToString() : "User";
            var claims = new List<Claim>
            {
                new("sub", uid.ToString()),
                new("name", uid.ToString()),
                new("email", $"{uid}@vinacore.vn")
            };
            foreach (var role in rolesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                claims.Add(new Claim("role", role));
            }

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
                }).AddScheme<AuthenticationSchemeOptions, HeaderAuthHandler>("TestScheme", _ => { });
            });
        });

    [Fact]
    public async Task ConsentEndpoints_Enforce400And200_ViaAdoNet()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_consent_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-User", "u-book-1"); // đồng thuận chỉ chính chủ đọc được

            var policy = await client.GetFromJsonAsync<JsonElement>("/api/v1/consent/policy");
            Assert.Equal("2026.1", policy.GetProperty("policyVersion").GetString());

            var bad = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                userId = "u-book-1",
                email = "u-book-1@vinacore.vn",
                fullName = "Nguyễn Lễ Tân",
                consentProfileAndLogin = false,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

            var ok = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                userId = "u-book-1",
                email = "u-book-1@vinacore.vn",
                fullName = "Nguyễn Lễ Tân",
                role = "LeTan",
                consentProfileAndLogin = true,
                consentPreferencesAndAiHistory = false
            });
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

            var status = await client.GetFromJsonAsync<JsonElement>("/api/v1/consent/me?userId=u-book-1");
            Assert.True(status.GetProperty("hasAcceptedTier1").GetBoolean());
            Assert.False(status.GetProperty("hasAcceptedTier2").GetBoolean());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task BookingCopilot_EnforcesRbac_And_ConfirmsBeforeBookingMutations()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_copilot_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);

            // Guest gets 200 OK with empty tools
            using var guest = factory.CreateClient();
            var guestMeta = await guest.GetAsync("/api/v1/copilot/meta");
            Assert.Equal(HttpStatusCode.OK, guestMeta.StatusCode);
            var guestMetaJson = await guestMeta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(guestMetaJson.GetProperty("allowedTools").EnumerateArray());

            // Sales can check bays/slots & book test drive; blocked from service booking & noshow/recall queue
            using var salesClient = factory.CreateClient();
            salesClient.DefaultRequestHeaders.Add("X-Test-User", "sales-mb");
            salesClient.DefaultRequestHeaders.Add("X-Test-Roles", "Sales");

            var salesMeta = await salesClient.GetFromJsonAsync<JsonElement>("/api/v1/copilot/meta");
            Assert.Equal("BookingCopilot", salesMeta.GetProperty("persona").GetProperty("botName").GetString());
            var salesTools = salesMeta.GetProperty("allowedTools").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToList();
            Assert.Contains("check_available_bays_slots", salesTools);
            Assert.Contains("create_test_drive_booking_draft", salesTools);
            Assert.DoesNotContain("create_service_booking_draft", salesTools);

            // RBAC blocks Sales from creating workshop service booking
            var blockedSvc = await salesClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Đặt lịch bảo dưỡng 10000km cho khách Trần Minh Tuấn 0903123456"
            });
            Assert.Equal(HttpStatusCode.Forbidden, blockedSvc.StatusCode);

            // Sales checks available bays/slots
            var slotsResp = await salesClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Kiểm tra khoang trống ngày mai tại xưởng VN001"
            });
            Assert.Equal(HttpStatusCode.OK, slotsResp.StatusCode);
            var slotsJson = await slotsResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("check_available_bays_slots", slotsJson.GetProperty("toolExecuted").GetString());
            Assert.True(slotsJson.GetProperty("table").GetProperty("rows").GetArrayLength() >= 1);

            // Sales stages Test Drive booking -> PendingAction (not in DB yet)
            var tdDraft = await salesClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Đặt lịch lái thử IONIQ 5 cho khách Lê Thu Hà 0988776655 sáng mai"
            });
            Assert.Equal(HttpStatusCode.OK, tdDraft.StatusCode);
            var tdDraftJson = await tdDraft.Content.ReadFromJsonAsync<JsonElement>();
            var tdActionId = tdDraftJson.GetProperty("pendingAction").GetProperty("actionId").GetString()!;

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.False(await db.TestDriveBookings.AnyAsync(t => t.CustomerName == "Lê Thu Hà" && t.Phone == "0988776655"));
            }

            var tdConfirm = await salesClient.PostAsync($"/api/v1/copilot/confirm/{tdActionId}", null);
            Assert.Equal(HttpStatusCode.OK, tdConfirm.StatusCode);
            var tdConfirmJson = await tdConfirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("create_test_drive_booking_draft", tdConfirmJson.GetProperty("toolExecuted").GetString());
            Assert.StartsWith("TD", tdConfirmJson.GetProperty("entityCode").GetString());

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.True(await db.TestDriveBookings.AnyAsync(t => t.CustomerName == "Lê Thu Hà" && t.Phone == "0988776655"));
            }

            // TongDai/LeTan/Admin can query noshow/recall queue AND stage + confirm service booking
            using var receptionClient = factory.CreateClient();
            receptionClient.DefaultRequestHeaders.Add("X-Test-User", "letan-mb");
            receptionClient.DefaultRequestHeaders.Add("X-Test-Roles", "LeTan");

            var queueResp = await receptionClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Danh sách hàng đợi No-Show và triệu hồi Recall"
            });
            Assert.Equal(HttpStatusCode.OK, queueResp.StatusCode);
            var queueJson = await queueResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("list_noshow_and_recall_queue", queueJson.GetProperty("toolExecuted").GetString());
            Assert.True(queueJson.GetProperty("table").GetProperty("rows").GetArrayLength() >= 1);

            var svcDraft = await receptionClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Đặt lịch bảo dưỡng 10000km cho khách Trần Minh Tuấn 0903123456 ngày mai 09:00"
            });
            Assert.Equal(HttpStatusCode.OK, svcDraft.StatusCode);
            var svcActionId = (await svcDraft.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("pendingAction").GetProperty("actionId").GetString()!;

            var svcConfirm = await receptionClient.PostAsync($"/api/v1/copilot/confirm/{svcActionId}", null);
            Assert.Equal(HttpStatusCode.OK, svcConfirm.StatusCode);
            var svcConfirmJson = await svcConfirm.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("create_service_booking_draft", svcConfirmJson.GetProperty("toolExecuted").GetString());
            Assert.StartsWith("AP", svcConfirmJson.GetProperty("entityCode").GetString());

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.True(await db.Appointments.AnyAsync(a => a.CustomerName == "Trần Minh Tuấn" && a.Phone == "0903123456"));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task Copilot_KhachChuaDangNhap_KhongDocKhongGhiDuocGi()
    {
        await using var factory = CreateFactory(Path.Combine(Path.GetTempPath(), $"mb_guest_{Guid.NewGuid():N}.db"));
        using var guest = factory.CreateClient();
        using var staff = factory.CreateClient();
        staff.DefaultRequestHeaders.Add("X-Test-User", "letan");
        staff.DefaultRequestHeaders.Add("X-Test-Roles", "LeTan");
        var meta = await guest.GetFromJsonAsync<JsonElement>("/api/v1/copilot/meta");
        Assert.False(meta.GetProperty("authenticated").GetBoolean());
        Assert.Empty(meta.GetProperty("allowedTools").EnumerateArray());
        foreach (var message in new[] { "Danh sách hàng đợi No-Show và triệu hồi Recall", "Kiểm tra khoang trống ngày mai tại xưởng VN001", "Đặt lịch bảo dưỡng 10000km cho khách Trần Minh Tuấn 0903123456 ngày mai 09:00" })
        {
            var resp = await guest.PostAsJsonAsync("/api/v1/copilot/chat", new { message, role = "Admin" });
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            foreach (var field in new[] { "toolExecuted", "table", "pendingAction", "entityCode" })
                Assert.True(!body.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null, $"{message}: {field}");
        }
        foreach (var path in new[] { "apis", "history", "audit" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync($"/api/v1/copilot/{path}")).StatusCode);

        // Khách không xác nhận hay hủy hộ được thẻ của người đúng vai; người đó vẫn dùng bình thường.
        var draft = await staff.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Đặt lịch bảo dưỡng 10000km cho khách Trần Minh Tuấn 0903123456 ngày mai 09:00" });
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var id = (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingAction").GetProperty("actionId").GetString();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"/api/v1/copilot/confirm/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"/api/v1/copilot/cancel/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/v1/copilot/cancel/{id}", null)).StatusCode);
    }
}
