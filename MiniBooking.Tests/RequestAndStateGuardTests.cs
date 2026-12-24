using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

/// <summary>Khóa các lỗi đã sửa: dữ liệu thiếu gây 500, tiền cọc chưa thu, trạng thái lịch, lộ tên khách.</summary>
public class RequestAndStateGuardTests
{
    private static async Task RunAsync(Func<HttpClient, HttpClient, Task> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"bk_guard_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = DomainWorkflowE2ETests.CreateFactory(path);
            using var anon = factory.CreateClient();
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-User", "admin-guard");
            client.DefaultRequestHeaders.Add("X-Test-Roles", "Admin");
            await body(client, anon);
        }
        finally { SqliteConnection.ClearAllPools(); if (File.Exists(path)) File.Delete(path); }
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    [Theory]
    [InlineData("POST", "/api/v1/waitlist")]
    [InlineData("POST", "/api/v1/masters/dealers")]
    [InlineData("PUT", "/api/bays/KHOANG-01")]
    [InlineData("PUT", "/api/v1/masters/customers/KH-1")]
    [InlineData("POST", "/api/v1/masters/shifts")]
    [InlineData("POST", "/api/v1/test-drives")]
    [InlineData("POST", "/api/v1/waitlist/1/promote")]
    [InlineData("POST", "/api/v1/recall-campaigns")]
    public Task EmptyBody_Is400_WithReason(string method, string url) => RunAsync(async (c, _) =>
    {
        var r = await c.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await Json(r)).GetProperty("error").GetString()));
    });

    [Fact]
    public Task Booking_DepositPrivacyAndStates_AreHonest() => RunAsync(async (c, anon) =>
    {
        await c.PostAsJsonAsync("/api/v1/masters/service-catalogs", new { serviceCode = "COC-1", name = "Đồng sơn cọc", depositRequired = true, depositAmount = 700000 });
        var at = DateTime.Today.AddDays(6).AddHours(9);
        var code = (await Json(await anon.PostAsJsonAsync("/api/book", new { customerName = "Trần Văn Kín", phone = "0901234567", plate = "30A-11111", serviceCode = "COC-1", preferredAt = at }))).GetProperty("code").GetString();

        Assert.Equal("Pending", (await c.GetFromJsonAsync<JsonElement>($"/api/appointments/{code}")).GetProperty("depositStatus").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"/api/appointments/{code}/deposit", new { action = "Refund" })).StatusCode);

        Assert.DoesNotContain("Kín", await anon.GetStringAsync($"/api/book/{code}"));
        var wrong = await anon.GetStringAsync($"/api/book/{code}?phoneLast4=1");
        Assert.Equal(wrong, await anon.GetStringAsync($"/api/book/{code}?phoneLast4=7")); // số cuối đúng là 7, trả lời phải y như số sai
        Assert.Contains("30A-11111", await anon.GetStringAsync($"/api/book/{code}?phoneLast4=4567"));

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"/api/appointments/{code}/reschedule", new { newPreferredAt = DateTime.Today.AddDays(-2) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"/api/appointments/{code}/reopen", new { reason = "thử" })).StatusCode);

        Assert.True((await c.PostAsJsonAsync($"/api/appointments/{code}/confirm", new { })).IsSuccessStatusCode);
        Assert.True((await c.PostAsJsonAsync($"/api/appointments/{code}/checkin", new { })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync($"/api/appointments/{code}/cancel?noShow=true", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"/api/v1/bookings/{code}/mark-noshow", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync($"/api/appointments/{code}/ready-pickup", null)).StatusCode);
    });

    [Fact]
    public Task AutoFillBay_CreatesARealAppointment() => RunAsync(async (c, _) =>
    {
        var id = (await c.GetFromJsonAsync<JsonElement>("/api/v1/noshow-waitlist/waitlist?status=Waiting&page=1&pageSize=25")).GetProperty("items")[0].GetProperty("id").GetInt64();
        var r = await c.PostAsJsonAsync($"/api/v1/noshow-waitlist/waitlist/{id}/auto-fill-bay", new { });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var code = (await Json(r)).GetProperty("assignedBookingCode").GetString();
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/appointments/{code}")).StatusCode);
    });
}
