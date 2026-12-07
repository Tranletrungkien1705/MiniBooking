using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniBooking.Data;
using MiniBooking.Models;
using MiniBooking.Services;
using QuestPDF.Infrastructure;
using Serilog;

QuestPDF.Settings.License = LicenseType.Community;
JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minibooking");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minibooking.db";
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (DbUtil.IsPostgres(conn)) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddHttpClient();

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso.onrender.com";
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? "service-secret-demo";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddFleetObs();

var app = builder.Build();
app.UseForwardedHeaders();
using (var scope = app.Services.CreateScope())
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minibooking");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "minibooking",
    sub = u.FindFirst("sub")?.Value, name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value, tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

app.MapPost("/api/auth/login", async (LoginDto dto, HttpContext ctx, IHttpClientFactory httpFactory) =>
{
    if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
        return Results.BadRequest(new { error = "Vui lòng nhập đầy đủ email và mật khẩu." });

    var email = dto.Email.Trim();
    var tokenUrl = $"{ssoAuthority.TrimEnd('/')}/oauth/token";
    HttpResponseMessage? resp = null;
    string body = "";
    Exception? lastEx = null;

    for (var attempt = 0; attempt < 2; attempt++)
    {
        try
        {
            var client = httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(35);
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["username"] = email,
                ["password"] = dto.Password,
                ["client_id"] = "fleet-service",
                ["client_secret"] = ssoClientSecret,
                ["scope"] = "openid profile email roles api"
            });
            resp = await client.PostAsync(tokenUrl, form, ctx.RequestAborted);
            body = await resp.Content.ReadAsStringAsync(ctx.RequestAborted);
            if ((int)resp.StatusCode < 500) break;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            lastEx = ex;
        }
        if (attempt == 0) await Task.Delay(2000, ctx.RequestAborted);
    }

    if (resp is null)
        return Results.Json(new { error = $"Không kết nối được máy chủ xác thực SSO: {lastEx?.Message}" }, statusCode: 502);

    if (!resp.IsSuccessStatusCode)
        return Results.Json(new { error = "Sai email hoặc mật khẩu." }, statusCode: 401);

    string? accessToken = null;
    try
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("access_token", out var tokEl))
            accessToken = tokEl.GetString();
    }
    catch { }

    if (string.IsNullOrWhiteSpace(accessToken))
        return Results.Json(new { error = "Sai email hoặc mật khẩu." }, statusCode: 401);

    ctx.Response.Cookies.Append("vc_access_token", accessToken, new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Expires = DateTimeOffset.UtcNow.AddHours(8),
        Path = "/"
    });

    return Results.Ok(new { access_token = accessToken, token_type = "Bearer", email });
}).AllowAnonymous();

app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    ctx.Response.Cookies.Delete("vc_access_token", new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Path = "/"
    });
    return Results.Ok(new { ok = true });
}).AllowAnonymous();

app.MapGet("/api/auth/session", (ClaimsPrincipal u) =>
{
    var auth = u.Identity?.IsAuthenticated == true;
    return Results.Ok(new
    {
        authenticated = auth,
        name = auth ? (u.Identity?.Name ?? u.FindFirst("name")?.Value ?? u.FindFirst("email")?.Value) : null,
        email = auth ? u.FindFirst("email")?.Value : null,
        roles = auth ? u.FindAll("role").Select(c => c.Value).ToArray() : Array.Empty<string>()
    });
}).AllowAnonymous();

app.Use(async (ctx, next) =>
{
    var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
    if (!string.IsNullOrWhiteSpace(key))
    {
        using var lookup = app.Services.CreateScope();
        var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
        if (org != null) ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/healthz", () => "ok");

// ---- Công khai: khách đặt lịch + tra trạng thái ----
app.MapPost("/api/book", async (BookDto dto, IBookingService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
        return Results.BadRequest(new { error = "Cần CustomerName và Phone." });
    if (dto.PreferredAt == default) return Results.BadRequest(new { error = "Cần PreferredAt (thời gian mong muốn)." });
    try { return Results.Ok(await svc.BookAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
});

app.MapGet("/api/book/{code}", async (string code, IBookingService svc) =>
{
    var r = await svc.StatusAsync(code);
    return r is null ? Results.NotFound(new { code, found = false }) : Results.Ok(r);
});

// ---- Nội bộ (SSO): quản lý lịch hẹn ----
app.MapGet("/api/appointments", async (IBookingService svc, string? status, string? dealer, string? date, string? q) =>
    Results.Ok(await svc.ListAsync(status, dealer, date, q))).RequireAuthorization();

app.MapGet("/api/appointments/{code}", async (string code, IBookingService svc) =>
{
    var r = await svc.DetailAsync(code);
    return r is null ? Results.NotFound(new { code, error = "Không thấy lịch hẹn." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/confirm", async (string code, ConfirmDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.ConfirmAsync(code, dto);
        return r is null ? Results.NotFound(new { code, error = "Không thấy lịch chờ xác nhận." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/checkin", async (string code, CheckInDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.CheckInAsync(code, dto);
        return r is null ? Results.NotFound(new { code, error = "Không thấy lịch để tiếp nhận." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/done", async (string code, IBookingService svc) =>
{
    var r = await svc.DoneAsync(code);
    return r is null ? Results.NotFound(new { code, error = "Lịch chưa check-in." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/cancel", async (string code, IBookingService svc, bool? noShow, string? reason) =>
{
    var r = await svc.CancelAsync(code, noShow ?? false, reason);
    return r is null ? Results.NotFound(new { code, error = "Không hủy được (đã xong/đã hủy)." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapGet("/api/calendar", async (string date, IBookingService svc, string? dealer) =>
    Results.Ok(await svc.CalendarAsync(date, dealer))).RequireAuthorization();

app.MapGet("/api/slots", async (string? date, IBookingService svc, string? dealer) =>
    Results.Ok(await svc.SlotsAsync(date ?? DateTime.Today.ToString("yyyy-MM-dd"), dealer)));

app.MapGet("/api/stats", async (IBookingService svc) => Results.Ok(await svc.StatsAsync())).RequireAuthorization();

// ---- Khoang dịch vụ (ServiceBay) ----
app.MapGet("/api/bays", async (IBookingService svc, string? dealer) =>
    Results.Ok(await svc.ListBaysAsync(dealer))).RequireAuthorization();

app.MapPost("/api/bays", async (AddBayDto dto, IBookingService svc) =>
    string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name)
        ? Results.BadRequest(new { error = "Cần Code và Name." }) : Results.Ok(await svc.AddBayAsync(dto))).RequireAuthorization();

// ---- Kỹ thuật viên (Ser_Engineer): roster + tải công việc ----
app.MapGet("/api/engineers", async (IBookingService svc, string? dealer) =>
    Results.Ok(await svc.ListEngineersAsync(dealer))).RequireAuthorization();

app.MapPost("/api/engineers", async (AddEngineerDto dto, IBookingService svc) =>
    string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name)
        ? Results.BadRequest(new { error = "Cần Code và Name." }) : Results.Ok(await svc.AddEngineerAsync(dto))).RequireAuthorization();

app.MapGet("/api/engineers/workload", async (string date, IBookingService svc, string? dealer) =>
    Results.Ok(await svc.EngineerWorkloadAsync(date, dealer))).RequireAuthorization();

// ---- Chăm sóc KH dịch vụ (Ser_CustomerCare): nhắc bảo dưỡng/sinh nhật → liên hệ → đặt lịch ----
app.MapPost("/api/care", async (CreateReminderDto dto, IBookingService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
        return Results.BadRequest(new { error = "Cần CustomerName và Phone." });
    return Results.Ok(await svc.CreateReminderAsync(dto));
}).RequireAuthorization();

app.MapGet("/api/care", async (IBookingService svc, string? status, string? careType, string? dueBefore) =>
    Results.Ok(await svc.ListRemindersAsync(status, careType, dueBefore))).RequireAuthorization();

app.MapPost("/api/care/{id:long}/contact", async (long id, ContactDto dto, IBookingService svc) =>
{
    var r = await svc.ContactReminderAsync(id, dto.Note);
    return r is null ? Results.NotFound(new { id, error = "Không thấy nhắc hoặc đã đặt lịch/đóng." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/care/{id:long}/convert", async (long id, ConvertDto dto, IBookingService svc) =>
{
    if (dto.PreferredAt == default) return Results.BadRequest(new { error = "Cần PreferredAt." });
    var r = await svc.ConvertReminderAsync(id, dto);
    return r is null ? Results.NotFound(new { id, error = "Không thấy nhắc hoặc đã đặt lịch." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapGet("/api/care-stats", async (IBookingService svc) => Results.Ok(await svc.CareStatsAsync())).RequireAuthorization();

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "bok_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
});

// Import kỹ thuật viên thật từ Ser_Engineer (dedupe theo Code)
app.MapPost("/api/import/engineers", async (List<ImportEngineerDto> rows, AppDbContext db, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu." });
    int added = 0, skipped = 0;
    var orgId = tc.OrgId;
    var existCodes = db.Engineers.Where(e => e.OrgId == orgId).Select(e => e.Code).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Code)) { skipped++; continue; }
        if (existCodes.Contains(row.Code.Trim())) { skipped++; continue; }
        db.Engineers.Add(new Engineer { OrgId = orgId, Code = row.Code.Trim(), Name = row.Name?.Trim() ?? row.Code.Trim(), Skill = row.Skill, DealerCode = row.DealerCode ?? "", Active = row.Active });
        existCodes.Add(row.Code.Trim()); added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
});

// Import lịch hẹn thật từ Ser_App/Ser_RO (dedupe theo Code)
app.MapPost("/api/import/appointments", async (List<ImportApptDto> rows, AppDbContext db, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu." });
    int added = 0, skipped = 0;
    var orgId = tc.OrgId;
    var existCodes = db.Appointments.Where(a => a.OrgId == orgId).Select(a => a.Code).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Code)) { skipped++; continue; }
        if (existCodes.Contains(row.Code.Trim())) { skipped++; continue; }
        db.Appointments.Add(new Appointment
        {
            OrgId = orgId, Code = row.Code.Trim(),
            CustomerName = row.CustomerName?.Trim() ?? "Khách hàng",
            Phone = row.Phone ?? "", Vin = row.Vin, Plate = row.Plate,
            ServiceType = row.ServiceType ?? "Bảo dưỡng",
            PreferredAt = row.PreferredAt ?? DateTime.Now,
            DealerCode = row.DealerCode ?? "", Engineer = row.Engineer,
            Status = (ApptStatus)Math.Clamp(row.Status, 0, 5), Note = row.Note, RoNo = row.RoNo
        });
        existCodes.Add(row.Code.Trim()); added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
});

// ---- Export Excel (.xlsx) & PDF (.pdf) ----
app.MapGet("/api/v1/export/bookings.xlsx", async (IExportService exp, string? status, string? dealer, string? date, string? q, CancellationToken ct) =>
{
    var bytes = await exp.ExportBookingsExcelAsync(status, dealer, date, q, ct);
    return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"lich-hen-xuong-{DateTime.Now:yyyyMMdd}.xlsx");
}).RequireAuthorization();

app.MapGet("/api/v1/export/bookings.pdf", async (IExportService exp, string? status, string? dealer, string? date, string? q, CancellationToken ct) =>
{
    var bytes = await exp.ExportBookingsPdfAsync(status, dealer, date, q, ct);
    return Results.File(bytes, "application/pdf", $"lich-hen-xuong-{DateTime.Now:yyyyMMdd}.pdf");
}).RequireAuthorization();

app.MapGet("/api/v1/export/bookings/{id}/slip.pdf", async (string id, IExportService exp, CancellationToken ct) =>
{
    var bytes = await exp.ExportBookingSlipPdfAsync(id, ct);
    return bytes is null ? Results.NotFound(new { id, error = "Không tìm thấy lịch hẹn." })
        : Results.File(bytes, "application/pdf", $"phieu-hen-{id}.pdf");
}).RequireAuthorization();

app.MapPost("/api/v1/export/table.xlsx", (ExportTableRequest req, IExportService exp) =>
{
    if (req.Columns is null || req.Columns.Count == 0) return Results.BadRequest(new { error = "Cần danh sách Columns." });
    return Results.File(exp.ExportTableExcel(req), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "du-lieu.xlsx");
}).RequireAuthorization();

app.MapPost("/api/v1/export/table.pdf", (ExportTableRequest req, IExportService exp) =>
{
    if (req.Columns is null || req.Columns.Count == 0) return Results.BadRequest(new { error = "Cần danh sách Columns." });
    return Results.File(exp.ExportTablePdf(req), "application/pdf", "du-lieu.pdf");
}).RequireAuthorization();

app.Run();

record LoginDto(string? Email, string? Password);
record RegisterOrgDto(string Name);
record ImportEngineerDto(string? Code, string? Name, string? Skill, string? DealerCode, bool Active);
record ImportApptDto(string? Code, string? CustomerName, string? Phone, string? Vin, string? Plate, string? ServiceType, DateTime? PreferredAt, string? DealerCode, string? Engineer, int Status, string? Note, string? RoNo);

public partial class Program { }
