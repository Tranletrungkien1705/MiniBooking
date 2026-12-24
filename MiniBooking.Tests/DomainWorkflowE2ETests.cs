using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace MiniBooking.Tests;

public class DomainWorkflowE2ETests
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

    internal static WebApplicationFactory<Program> CreateFactory(string dbFile) =>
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
        client.DefaultRequestHeaders.Add("X-Test-User", "coordinator-e2e");
        client.DefaultRequestHeaders.Add("X-Test-Roles", "LeTan,Admin");
        return client;
    }

    [Fact]
    public async Task BookingWorkflow_Slots_Book_Confirm_Conflict_CheckIn_Complete_Cancel_And_Exports_E2E()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_e2e_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var anon = factory.CreateClient();
            using var client = CreateAuthedClient(factory);

            // 1. Guest 401 enforcement on protected endpoints + anonymous access on public endpoints
            Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/healthz")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/api/v1/public/catalog")).StatusCode);

            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/appointments")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/appointments/AP001/confirm", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/appointments/AP001/checkin", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/appointments/AP001/done", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/appointments/AP001/cancel", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/export/bookings.xlsx")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/export/bookings.pdf")).StatusCode);

            // 2. Setup dedicated Service Bays & Engineer, then inspect available Service Slots
            var bay1Resp = await client.PostAsJsonAsync("/api/bays", new
            {
                code = "E2E-BAY-1",
                name = "Khoang E2E 01",
                bayType = "Bảo dưỡng",
                dealerCode = "VN001",
                capacityPerSlot = 1,
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, bay1Resp.StatusCode);

            var bay2Resp = await client.PostAsJsonAsync("/api/bays", new
            {
                code = "E2E-BAY-2",
                name = "Khoang E2E 02",
                bayType = "Bảo dưỡng",
                dealerCode = "VN001",
                capacityPerSlot = 1,
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, bay2Resp.StatusCode);

            var engResp = await client.PostAsJsonAsync("/api/engineers", new
            {
                code = "KTV-E2E-1",
                name = "Nguyễn Văn Kỹ Thuật E2E",
                skill = "Bảo dưỡng",
                dealerCode = "VN001",
                active = true
            });
            Assert.Equal(HttpStatusCode.OK, engResp.StatusCode);

            var slotDay = DateTime.Today.AddDays(5);
            var slotDateStr = slotDay.ToString("yyyy-MM-dd");
            var slotsResp = await anon.GetAsync($"/api/slots?date={slotDateStr}&dealer=VN001");
            Assert.Equal(HttpStatusCode.OK, slotsResp.StatusCode);
            var slotsJson = await slotsResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(slotsJson.GetProperty("hours").GetArrayLength() > 0);

            // 3. Public guest creates Appointment Booking
            var preferredAt = slotDay.AddHours(9);
            var book1Resp = await anon.PostAsJsonAsync("/api/book", new
            {
                customerName = "Trần Minh Khách E2E",
                phone = "0909887766",
                vin = "RLH1234567890E2E1",
                plate = "30K-999.01",
                serviceType = "Bảo dưỡng 10.000 km",
                preferredAt,
                dealerCode = "VN001",
                note = "Đặt lịch E2E kiểm tra phanh",
                estimatedMinutes = 60,
                estimatedCost = 1_950_000m,
                consentAccepted = true
            });
            Assert.Equal(HttpStatusCode.OK, book1Resp.StatusCode);
            var book1Json = await book1Resp.Content.ReadFromJsonAsync<JsonElement>();
            string code1 = book1Json.GetProperty("code").GetString()!;
            Assert.Equal("Requested", book1Json.GetProperty("status").GetString());

            // Guest status tracking check
            var trackResp = await anon.GetAsync($"/api/book/{code1}?phoneLast4=7766");
            Assert.Equal(HttpStatusCode.OK, trackResp.StatusCode);

            // 4. Confirm Appointment 1 on E2E-BAY-1 + KTV-E2E-1
            var confirm1Resp = await client.PostAsJsonAsync($"/api/appointments/{code1}/confirm", new
            {
                engineer = "Nguyễn Văn Kỹ Thuật E2E",
                bayCode = "E2E-BAY-1",
                advisorName = "CVDV E2E"
            });
            Assert.Equal(HttpStatusCode.OK, confirm1Resp.StatusCode);
            Assert.Equal("Confirmed", (await confirm1Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            // 5. Conflict Check: overlapping booking on same bay OR same engineer must be rejected (400)
            var bookConflictResp = await anon.PostAsJsonAsync("/api/book", new
            {
                customerName = "Khách Trùng Lịch",
                phone = "0901222333",
                plate = "30K-888.02",
                serviceType = "Bảo dưỡng 10.000 km",
                preferredAt = preferredAt.AddMinutes(15),
                dealerCode = "VN001",
                estimatedMinutes = 60,
                consentAccepted = true
            });
            Assert.Equal(HttpStatusCode.OK, bookConflictResp.StatusCode);
            string codeConflict = (await bookConflictResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

            var sameBayConflict = await client.PostAsJsonAsync($"/api/appointments/{codeConflict}/confirm", new
            {
                engineer = "KTV Khác",
                bayCode = "E2E-BAY-1"
            });
            Assert.Equal(HttpStatusCode.BadRequest, sameBayConflict.StatusCode);

            var sameEngConflict = await client.PostAsJsonAsync($"/api/appointments/{codeConflict}/confirm", new
            {
                engineer = "Nguyễn Văn Kỹ Thuật E2E",
                bayCode = "E2E-BAY-2"
            });
            Assert.Equal(HttpStatusCode.BadRequest, sameEngConflict.StatusCode);

            // Cancel the conflicting unconfirmed appointment cleanly
            var cancelConflictResp = await client.PostAsync($"/api/appointments/{codeConflict}/cancel?noShow=false&reason=KhachDoiLich", null);
            Assert.Equal(HttpStatusCode.OK, cancelConflictResp.StatusCode);
            Assert.Equal("Cancelled", (await cancelConflictResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            // 6. Check-in -> Assign -> StartService -> QualityCheck -> ReadyForPickup -> Done
            var checkInResp = await client.PostAsJsonAsync($"/api/appointments/{code1}/checkin", new { advisorName = "CVDV E2E" });
            Assert.Equal(HttpStatusCode.OK, checkInResp.StatusCode);
            var checkInJson = await checkInResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("CheckedIn", checkInJson.GetProperty("status").GetString());
            Assert.StartsWith("RO", checkInJson.GetProperty("roNo").GetString());

            var assignResp = await client.PostAsJsonAsync($"/api/appointments/{code1}/assign", new
            {
                bayCode = "E2E-BAY-1",
                engineer = "Nguyễn Văn Kỹ Thuật E2E",
                advisorName = "CVDV E2E"
            });
            Assert.Equal(HttpStatusCode.OK, assignResp.StatusCode);
            Assert.Equal("AssignedBayAndTech", (await assignResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            var startResp = await client.PostAsync($"/api/appointments/{code1}/start-service", null);
            Assert.Equal(HttpStatusCode.OK, startResp.StatusCode);
            Assert.Equal("InService", (await startResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            var qcResp = await client.PostAsJsonAsync($"/api/appointments/{code1}/quality-check", new { passed = true, qcPassedBy = "Tổ trưởng QC E2E", note = "Đạt chuẩn" });
            Assert.Equal(HttpStatusCode.OK, qcResp.StatusCode);
            Assert.Equal("QualityCheck", (await qcResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            var readyResp = await client.PostAsync($"/api/appointments/{code1}/ready-pickup", null);
            Assert.Equal(HttpStatusCode.OK, readyResp.StatusCode);
            Assert.Equal("ReadyForPickup", (await readyResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            var doneResp = await client.PostAsJsonAsync($"/api/appointments/{code1}/done", new { actualCost = 2_050_000m, actualMinutes = 58, odometer = 10_500 });
            Assert.Equal(HttpStatusCode.OK, doneResp.StatusCode);
            Assert.Equal("Done", (await doneResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            // Completed appointment cannot be cancelled
            var cancelDoneResp = await client.PostAsync($"/api/appointments/{code1}/cancel?noShow=false", null);
            Assert.Equal(HttpStatusCode.NotFound, cancelDoneResp.StatusCode);

            // 7. Cancel with Waitlist Auto-Backfill offer
            var cancelSlot = slotDay.AddHours(14);
            var book3Resp = await anon.PostAsJsonAsync("/api/book", new
            {
                customerName = "Khách Hủy Hẹn",
                phone = "0905556677",
                plate = "30K-777.03",
                serviceType = "Thay dầu nhanh",
                preferredAt = cancelSlot,
                dealerCode = "VN001",
                consentAccepted = true
            });
            Assert.Equal(HttpStatusCode.OK, book3Resp.StatusCode);
            string code3 = (await book3Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

            var conf3 = await client.PostAsJsonAsync($"/api/appointments/{code3}/confirm", new { bayCode = "E2E-BAY-2", engineer = "KTV-E2E-1" });
            Assert.Equal(HttpStatusCode.OK, conf3.StatusCode);

            var wlResp = await client.PostAsJsonAsync("/api/v1/waitlist", new
            {
                customerName = "Khách Hàng Chờ E2E",
                phone = "0908889900",
                plate = "30K-666.04",
                dealerCode = "VN001",
                serviceType = "Thay dầu nhanh",
                desiredDate = slotDay,
                desiredTimeRange = "13:00-16:00",
                priority = 1
            });
            Assert.Equal(HttpStatusCode.OK, wlResp.StatusCode);

            var cancel3Resp = await client.PostAsync($"/api/appointments/{code3}/cancel?noShow=false&reason=BanDotXuat", null);
            Assert.Equal(HttpStatusCode.OK, cancel3Resp.StatusCode);
            var cancel3Json = await cancel3Resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Cancelled", cancel3Json.GetProperty("status").GetString());
            Assert.True(cancel3Json.GetProperty("backfillOffered").GetArrayLength() >= 1);

            // 8. Excel (PK) & PDF (%PDF-) Exports
            var xlsxResp = await client.GetAsync("/api/v1/export/bookings.xlsx");
            Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", xlsxResp.Content.Headers.ContentType?.MediaType);
            var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
            Assert.True(xlsxBytes.Length > 100);
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);
            using (var wb = new XLWorkbook(new MemoryStream(xlsxBytes)))
            {
                Assert.True(wb.TryGetWorksheet("LichHen", out _));
                Assert.True(wb.TryGetWorksheet("KhoangDichVu", out _));
                Assert.True(wb.TryGetWorksheet("KyThuatVien", out _));
            }

            var pdfResp = await client.GetAsync("/api/v1/export/bookings.pdf");
            Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
            Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
            var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
            Assert.True(pdfBytes.Length > 100);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

            var slipResp = await client.GetAsync($"/api/v1/export/bookings/{code1}/slip.pdf");
            Assert.Equal(HttpStatusCode.OK, slipResp.StatusCode);
            Assert.Equal("application/pdf", slipResp.Content.Headers.ContentType?.MediaType);
            var slipBytes = await slipResp.Content.ReadAsByteArrayAsync();
            Assert.True(slipBytes.Length > 100);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(slipBytes, 0, 5));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
