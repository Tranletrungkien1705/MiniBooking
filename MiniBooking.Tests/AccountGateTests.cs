using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

/// <summary>Tài khoản chưa gán tổ chức, vai máy, vai lạ bị chặn; vai đang dùng và trang công khai giữ nguyên.</summary>
public class AccountGateTests
{
    private sealed class HeaderAuth(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e) : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Gate", out var raw)) return Task.FromResult(AuthenticateResult.NoResult());
            var part = raw.ToString().Split('|');
            var claims = new List<Claim> { new("sub", "gate"), new("name", "gate"), new("email", "gate@example.invalid") };
            if (part[0] != "") claims.Add(new("role", Uri.UnescapeDataString(part[0])));
            if (part[1] != "") claims.Add(new("tenant", part[1]));
            return Task.FromResult(AuthenticateResult.Success(new(new(new ClaimsIdentity(claims, "Gate", "name", "role")), "Gate")));
        }
    }

    [Fact]
    public async Task OnlyKnownRolesWithAnOrg_ReachInternalApi_AndPublicPagesStayOpen()
    {
        var db = Path.Combine(Path.GetTempPath(), $"minibooking_gate_{Guid.NewGuid():N}.db");
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={db}");
            b.ConfigureTestServices(s => s.AddAuthentication(o => o.DefaultScheme = o.DefaultAuthenticateScheme = o.DefaultChallengeScheme = "Gate")
                .AddScheme<AuthenticationSchemeOptions, HeaderAuth>("Gate", _ => { }));
        });
        using var http = app.CreateClient();
        async Task<HttpResponseMessage> Call(string? who, string path, string? body = null)
        {
            using var req = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path);
            if (who is not null) req.Headers.Add("X-Gate", who);
            if (body is not null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
            return await http.SendAsync(req);
        }
        const string read = "/api/stats", write = "/api/bays", open = "/api/slots", body = "{\"code\":\"ZZTEST-B1\",\"name\":\"Khoang thử\"}";

        var guestOpen = (await Call(null, open)).StatusCode;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Call(null, read)).StatusCode);
        foreach (var who in new[] { "User|CHUA-GAN", "Admin|chua-gan", "service|", "VaiLa|ACME", "|ACME" })
        {
            foreach (var res in new[] { await Call(who, read), await Call(who, write, body), await Call(who, "/api/v1/copilot/chat", "{\"message\":\"xin chào\"}") })
            {
                Assert.True(res.StatusCode == HttpStatusCode.Forbidden, $"{who}: {res.StatusCode}");
                Assert.Contains("nhờ quản trị cấp quyền", System.Text.RegularExpressions.Regex.Unescape(await res.Content.ReadAsStringAsync()));
            }
            Assert.Equal(guestOpen, (await Call(who, open)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Call(who, "/healthz")).StatusCode);
        }
        foreach (var who in new[] { "User|VinaCore", "Sales|VinaCore", "Dealer|VinaCore", "User|", "Sales,VaiLa|", "tongdai|" })
            Assert.True((await Call(who, read)) is { StatusCode: HttpStatusCode.OK }, who);
        var saved = await Call("User|VinaCore", write, body);
        Assert.True(saved.IsSuccessStatusCode, $"{saved.StatusCode} {await saved.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public void Guest_IsNotTheGatesBusiness() => Assert.False(AccountGate.IsBlocked(new ClaimsPrincipal(new ClaimsIdentity())));
}
