using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MiniBooking.Tests;

public class AuthEndpointTests
{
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
        });

    [Fact]
    public async Task Session_And_SsoLogin_And_LegacyValidation_Work()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mb_auth_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

            var sess = await client.GetAsync("/api/auth/session");
            Assert.Equal(HttpStatusCode.OK, sess.StatusCode);
            var json = await sess.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(json.GetProperty("authenticated").GetBoolean());
            Assert.Equal("/api/auth/sso/login", json.GetProperty("ssoLoginUrl").GetString());

            var sso = await client.GetAsync("/api/auth/sso/login?returnTo=/appointments");
            Assert.Equal(HttpStatusCode.Redirect, sso.StatusCode);
            var loc = sso.Headers.Location?.ToString() ?? "";
            Assert.Contains("/oauth/authorize", loc);
            Assert.Contains("client_id=vinacore-fleet-sso", loc);
            Assert.Contains("code_challenge_method=S256", loc);

            var badLogin = await client.PostAsJsonAsync("/api/auth/login", new { email = "", password = "" });
            Assert.True(badLogin.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.MethodNotAllowed);

            var logout = await client.PostAsync("/api/auth/logout", null);
            Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
