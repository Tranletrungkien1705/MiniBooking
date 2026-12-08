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
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Consent;
using VinaCore.Core.Copilot;

LowMemPdfWriter.EnsureFontResolver();
JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minibooking");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minibooking.db";
var usePostgres = DbUtil.IsPostgres(conn);
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (usePostgres) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IMasterAndBiService, MasterAndBiService>();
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
        ValidateIssuer = true,
        ValidIssuer = ssoAuthority,
        ValidateAudience = false,
        ValidateLifetime = true,
        NameClaimType = "name",
        RoleClaimType = "role"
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
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = conn;
    opts.SystemCode = "MiniBooking";
    opts.Persona = new VinaCopilotPersona(
        BotName: "BookingCopilot",
        SystemCode: "MiniBooking",
        RoleTitle: "Tổng đài viên · Lễ tân xưởng · Sales · Admin",
        WelcomeMessage: "Xin chào! Tôi là BookingCopilot (Gemini 3.5 Flash AI v1.2.0) — hỗ trợ trọn 7 bước Đặt lịch Xưởng & Lái thử: Tiếp nhận lịch/lái thử → Kiểm tra slot khoang/KTV → Xác nhận & nhắc ZNS → Check-in & Gantt → Xử lý trễ/No-Show & Waitlist → Kiểm tra Recall & mở RO → Hiệu suất khoang & Show-Up.",
        SuggestedPrompts:
        [
            "Kiểm tra khoang trống ngày mai tại xưởng VN001",
            "Danh sách hàng đợi No-Show và triệu hồi Recall",
            "Đặt lịch bảo dưỡng 10000km cho khách Trần Minh Tuấn 0903123456 ngày mai 09:00",
            "Đặt lịch lái thử IONIQ 5 cho khách Lê Thu Hà 0988776655 sáng mai"
        ],
        SystemInstruction: "Bạn vận hành theo Luồng Đặt lịch Xưởng & Lái thử 7 bước (B1 Tiếp nhận lịch/lái thử -> B2 Kiểm tra slot khoang & lịch KTV -> B3 Xác nhận & nhắc hẹn ZNS -> B4 Check-in & Gantt khoang -> B5 Xử lý trễ/No-Show & Waitlist -> B6 Kiểm tra Recall & mở RO -> B7 Hiệu suất khoang & Show-Up%). Luôn kiểm tra trùng khoang/KTV và xác nhận trước khi ghi DB.");
});
builder.Services.AddSingleton<IVinaCopilotTool, CheckAvailableBaysSlotsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateServiceBookingDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateTestDriveBookingDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListNoShowAndRecallQueueTool>();

var app = builder.Build();
app.UseForwardedHeaders();

if (usePostgres && !app.Environment.IsEnvironment("Testing"))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    using var scope = app.Services.CreateScope();
                    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
                    app.Logger.LogInformation("PostgreSQL background seeding completed.");
                    break;
                }
                catch (Exception ex)
                {
                    app.Logger.LogWarning(ex, "PostgreSQL background seeding attempt {Attempt} failed.", attempt);
                    if (attempt < 3) await Task.Delay(3000);
                }
            }
        });
    });
}
else
{
    using var scope = app.Services.CreateScope();
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minibooking");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "minibooking",
    sub = u.FindFirst("sub")?.Value,
    name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value,
    tenant = u.FindFirst("tenant")?.Value,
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
app.MapGet("/healthz", () => "ok").AllowAnonymous();

// ---- Công khai: khách đặt lịch + tra trạng thái + danh mục dịch vụ công khai ----
app.MapGet("/api/v1/public/catalog", async (AppDbContext db, ITenantContext tc) =>
{
    var org = tc.OrgId;
    var dealers = await db.Dealers.AsNoTracking().Where(d => d.OrgId == org && d.Active).OrderBy(d => d.Code)
        .Select(d => new { d.Code, d.Name, d.Address, d.Province, d.OpenTime, d.CloseTime }).ToListAsync();
    var services = await db.ServiceCatalogs.AsNoTracking().Where(s => s.OrgId == org && s.Active).OrderBy(s => s.Category).ThenBy(s => s.ServiceCode)
        .Select(s => new { s.ServiceCode, s.Name, s.Category, s.StdDurationMinutes, s.EstimatedTotalCost, s.DepositRequired, s.DepositAmount }).ToListAsync();
    return Results.Ok(new { dealers, services });
}).AllowAnonymous();

app.MapPost("/api/book", async (BookDto dto, IBookingService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
        return Results.BadRequest(new { error = "Cần CustomerName và Phone." });
    if (dto.PreferredAt == default) return Results.BadRequest(new { error = "Cần PreferredAt (thời gian mong muốn)." });
    try { return Results.Ok(await svc.BookAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).AllowAnonymous();

app.MapGet("/api/book/{code}", async (string code, string? phoneLast4, IBookingService svc) =>
{
    var r = await svc.StatusAsync(code, phoneLast4);
    return r is null ? Results.NotFound(new { code, found = false }) : Results.Ok(r);
}).AllowAnonymous();

app.MapGet("/api/slots", async (string? date, string? dealer, string? serviceCode, IBookingService svc) =>
    Results.Ok(await svc.SlotsAsync(date ?? DateTime.Today.ToString("yyyy-MM-dd"), dealer, serviceCode))).AllowAnonymous();

// ---- Nội bộ (SSO): quản lý lịch hẹn & máy trạng thái ----
app.MapGet("/api/appointments", async (IBookingService svc, string? status, string? dealer, string? date, string? q, int? page, int? pageSize) =>
    Results.Ok(await svc.ListAsync(status, dealer, date, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();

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

app.MapPost("/api/appointments/{code}/assign", async (string code, AssignBayTechDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.AssignBayAndTechAsync(code, dto);
        return r is null ? Results.NotFound(new { code, error = "Không thể phân khoang/KTV ở trạng thái hiện tại." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/start-service", async (string code, IBookingService svc) =>
{
    var r = await svc.StartServiceAsync(code);
    return r is null ? Results.NotFound(new { code, error = "Lịch chưa sẵn sàng đưa vào khoang." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/quality-check", async (string code, QcDto dto, IBookingService svc) =>
{
    var r = await svc.QualityCheckAsync(code, dto);
    return r is null ? Results.NotFound(new { code, error = "Lịch chưa ở trạng thái đang sửa chữa." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/ready-pickup", async (string code, IBookingService svc) =>
{
    var r = await svc.ReadyForPickupAsync(code);
    return r is null ? Results.NotFound(new { code, error = "Lịch chưa qua kiểm tra chất lượng." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/done", async (string code, IBookingService svc, DoneDto? dto) =>
{
    var r = await svc.DoneAsync(code, dto);
    return r is null ? Results.NotFound(new { code, error = "Lịch chưa check-in." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/cancel", async (string code, IBookingService svc, bool? noShow, string? reason, string? reasonCode, string? faultAttribution) =>
{
    var r = await svc.CancelAsync(code, noShow ?? false, reason, reasonCode, faultAttribution);
    return r is null ? Results.NotFound(new { code, error = "Không hủy được (đã xong/đã hủy)." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/reschedule", async (string code, RescheduleDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.RescheduleAsync(code, dto);
        return r is null ? Results.NotFound(new { code, error = "Không tìm thấy lịch để dời." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/reopen", async (string code, ReopenDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.ReopenAsync(code, dto);
        return r is null ? Results.NotFound(new { code, error = "Không tìm thấy lịch hẹn." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/calendar", async (string date, IBookingService svc, string? dealer) =>
    Results.Ok(await svc.CalendarAsync(date, dealer))).RequireAuthorization();

app.MapGet("/api/v1/dispatch/board", async (string? date, string? dealer, IBookingService svc) =>
    Results.Ok(await svc.DispatchBoardAsync(date ?? DateTime.Today.ToString("yyyy-MM-dd"), dealer))).RequireAuthorization();

app.MapGet("/api/stats", async (IBookingService svc) => Results.Ok(await svc.StatsAsync())).RequireAuthorization();

// ---- Khoang dịch vụ (ServiceBay CRUD) ----
app.MapGet("/api/bays", async (IBookingService svc, string? dealer, string? q, int? page, int? pageSize) =>
    Results.Ok(await svc.ListBaysAsync(dealer, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();

app.MapPost("/api/bays", async (AddBayDto dto, IBookingService svc) =>
    string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name)
        ? Results.BadRequest(new { error = "Cần Code và Name." }) : Results.Ok(await svc.AddBayAsync(dto))).RequireAuthorization();

app.MapPut("/api/bays/{code}", async (string code, AddBayDto dto, IBookingService svc) =>
    Results.Ok(await svc.AddBayAsync(dto with { Code = code }))).RequireAuthorization();

app.MapDelete("/api/bays/{code}", async (string code, IBookingService svc) =>
{
    try { return await svc.DeleteBayAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound(); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ---- Kỹ thuật viên (Engineer CRUD + Workload) ----
app.MapGet("/api/engineers", async (IBookingService svc, string? dealer, string? q, int? page, int? pageSize) =>
    Results.Ok(await svc.ListEngineersAsync(dealer, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();

app.MapPost("/api/engineers", async (AddEngineerDto dto, IBookingService svc) =>
    string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name)
        ? Results.BadRequest(new { error = "Cần Code và Name." }) : Results.Ok(await svc.AddEngineerAsync(dto))).RequireAuthorization();

app.MapPut("/api/engineers/{code}", async (string code, AddEngineerDto dto, IBookingService svc) =>
    Results.Ok(await svc.AddEngineerAsync(dto with { Code = code }))).RequireAuthorization();

app.MapDelete("/api/engineers/{code}", async (string code, IBookingService svc) =>
    await svc.DeleteEngineerAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/engineers/workload", async (string date, IBookingService svc, string? dealer) =>
    Results.Ok(await svc.EngineerWorkloadAsync(date, dealer))).RequireAuthorization();

// ---- Chăm sóc KH dịch vụ ----
app.MapPost("/api/care", async (CreateReminderDto dto, IBookingService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
        return Results.BadRequest(new { error = "Cần CustomerName và Phone." });
    return Results.Ok(await svc.CreateReminderAsync(dto));
}).RequireAuthorization();

app.MapGet("/api/care", async (IBookingService svc, string? status, string? careType, string? dueBefore, string? q, int? page, int? pageSize) =>
    Results.Ok(await svc.ListRemindersAsync(status, careType, dueBefore, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();

app.MapPost("/api/care/{id:long}/contact", async (long id, ContactDto dto, IBookingService svc) =>
{
    var r = await svc.ContactReminderAsync(id, dto.Note, dto.Channel, dto.Outcome, dto.PromisedDate, dto.ContactedBy);
    return r is null ? Results.NotFound(new { id, error = "Không thấy nhắc hoặc đã đặt lịch/đóng." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/care/{id:long}/close", async (long id, CloseReminderDto dto, IBookingService svc) =>
{
    var r = await svc.CloseReminderAsync(id, dto);
    return r is null ? Results.NotFound(new { id, error = "Không thấy nhắc hoặc đã đặt lịch/đóng." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/care/{id:long}/convert", async (long id, ConvertDto dto, IBookingService svc) =>
{
    if (dto.PreferredAt == default) return Results.BadRequest(new { error = "Cần PreferredAt." });
    try
    {
        var r = await svc.ConvertReminderAsync(id, dto);
        return r is null ? Results.NotFound(new { id, error = "Không thấy nhắc hoặc đã đặt lịch." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/care/{id:long}/logs", async (long id, IBookingService svc) =>
    Results.Ok(await svc.GetReminderLogsAsync(id))).RequireAuthorization();

app.MapGet("/api/care-stats", async (IBookingService svc) => Results.Ok(await svc.CareStatsAsync())).RequireAuthorization();

// ---- Waitlist & Audit Logs ----
app.MapGet("/api/v1/waitlist", async (string? dealer, string? status, int? page, int? pageSize, IBookingService svc) =>
    Results.Ok(await svc.ListWaitlistAsync(dealer, status, page ?? 1, pageSize ?? 25))).RequireAuthorization();

app.MapPost("/api/v1/waitlist", async (CreateWaitlistDto dto, IBookingService svc) =>
    Results.Ok(await svc.CreateWaitlistAsync(dto))).RequireAuthorization();

app.MapPost("/api/v1/waitlist/{id:long}/promote", async (long id, PromoteWaitlistDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.PromoteWaitlistAsync(id, dto);
        return r is null ? Results.NotFound(new { id, error = "Không tìm thấy hàng chờ." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapDelete("/api/v1/waitlist/{id:long}", async (long id, IBookingService svc) =>
    await svc.CancelWaitlistAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/audit-logs", async (string? entityCode, int? page, int? pageSize, IBookingService svc) =>
    Results.Ok(await svc.ListAuditLogsAsync(entityCode, page ?? 1, pageSize ?? 25))).RequireAuthorization();

// ---- Master Data Full CRUD (/api/v1/masters/...) ----
app.MapGet("/api/v1/masters/dealers", async (string? q, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListDealersAsync(q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/dealers", async (UpsertDealerDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertDealerAsync(dto))).RequireAuthorization();
app.MapPut("/api/v1/masters/dealers/{code}", async (string code, UpsertDealerDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertDealerAsync(dto with { Code = code }))).RequireAuthorization();
app.MapDelete("/api/v1/masters/dealers/{code}", async (string code, IMasterAndBiService svc) =>
{
    try { return await svc.DeleteDealerAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound(); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/masters/service-catalogs", async (string? category, string? q, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListServiceCatalogsAsync(category, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/service-catalogs", async (UpsertServiceCatalogDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertServiceCatalogAsync(dto))).RequireAuthorization();
app.MapPut("/api/v1/masters/service-catalogs/{code}", async (string code, UpsertServiceCatalogDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertServiceCatalogAsync(dto with { ServiceCode = code }))).RequireAuthorization();
app.MapDelete("/api/v1/masters/service-catalogs/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteServiceCatalogAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/care-templates", async (string? careType, string? q, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListCareTemplatesAsync(careType, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/care-templates", async (UpsertCareTemplateDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertCareTemplateAsync(dto))).RequireAuthorization();
app.MapPut("/api/v1/masters/care-templates/{code}", async (string code, UpsertCareTemplateDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertCareTemplateAsync(dto with { RuleCode = code }))).RequireAuthorization();
app.MapDelete("/api/v1/masters/care-templates/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteCareTemplateAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/advisors", async (string? dealer, string? q, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListAdvisorsAsync(dealer, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/advisors", async (UpsertAdvisorDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertAdvisorAsync(dto))).RequireAuthorization();
app.MapPut("/api/v1/masters/advisors/{code}", async (string code, UpsertAdvisorDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertAdvisorAsync(dto with { Code = code }))).RequireAuthorization();
app.MapDelete("/api/v1/masters/advisors/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteAdvisorAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/customers", async (string? q, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListCustomerVehiclesAsync(q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/customers", async (UpsertCustomerVehicleDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertCustomerVehicleAsync(dto))).RequireAuthorization();
app.MapPut("/api/v1/masters/customers/{code}", async (string code, UpsertCustomerVehicleDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertCustomerVehicleAsync(dto with { CustomerCode = code }))).RequireAuthorization();
app.MapDelete("/api/v1/masters/customers/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteCustomerVehicleAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/shifts", async (string? date, string? dealer, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListShiftsAsync(date, dealer, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/shifts", async (UpsertShiftDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertShiftAsync(dto))).RequireAuthorization();
app.MapDelete("/api/v1/masters/shifts/{id:long}", async (long id, IMasterAndBiService svc) =>
    await svc.DeleteShiftAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/blocks", async (string? dealer, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListBlocksAsync(dealer, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/blocks", async (UpsertBlockDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertBlockAsync(dto))).RequireAuthorization();
app.MapDelete("/api/v1/masters/blocks/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteBlockAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/reason-codes", async (string? category, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListReasonCodesAsync(category, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/reason-codes", async (UpsertReasonCodeDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertReasonCodeAsync(dto))).RequireAuthorization();
app.MapDelete("/api/v1/masters/reason-codes/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteReasonCodeAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/channels", async (string? q, int? page, int? pageSize, IMasterAndBiService svc) =>
    Results.Ok(await svc.ListChannelsAsync(q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/masters/channels", async (UpsertChannelDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertChannelAsync(dto))).RequireAuthorization();
app.MapPut("/api/v1/masters/channels/{code}", async (string code, UpsertChannelDto dto, IMasterAndBiService svc) =>
    Results.Ok(await svc.UpsertChannelAsync(dto with { Code = code }))).RequireAuthorization();
app.MapDelete("/api/v1/masters/channels/{code}", async (string code, IMasterAndBiService svc) =>
    await svc.DeleteChannelAsync(code) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

// ---- Wave 2-3: Bay Breakdown, Deposits, Test-Drive Fleet, Recall Booking, SMS/ZNS Queue ----
app.MapPost("/api/v1/dispatch/bay-breakdown", async (EmergencyBayBreakdownDto dto, IBookingService svc) =>
{
    try { return Results.Ok(await svc.EmergencyBayBreakdownAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/appointments/{code}/deposit", async (string code, DepositActionDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.UpdateDepositAsync(code, dto);
        return r is null ? Results.NotFound(new { code, error = "Không tìm thấy lịch hẹn." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/test-drives/vehicles", async (string? dealer, string? q, IBookingService svc) =>
    Results.Ok(await svc.ListTestDriveVehiclesAsync(dealer, q))).RequireAuthorization();
app.MapPost("/api/v1/test-drives/vehicles", async (UpsertTestDriveVehicleDto dto, IBookingService svc) =>
    Results.Ok(await svc.UpsertTestDriveVehicleAsync(dto))).RequireAuthorization();

app.MapGet("/api/v1/test-drives", async (string? status, string? dealer, string? q, int? page, int? pageSize, IBookingService svc) =>
    Results.Ok(await svc.ListTestDriveBookingsAsync(status, dealer, q, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/test-drives", async (CreateTestDriveBookingDto dto, IBookingService svc) =>
{
    try { return Results.Ok(await svc.CreateTestDriveBookingAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/test-drives/{code}/{action}", async (string code, string action, TestDriveTransitionDto? dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.TransitionTestDriveAsync(code, action, dto);
        return r is null ? Results.NotFound(new { code, error = "Không tìm thấy lịch lái thử hoặc sai trạng thái." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/recall-campaigns", async (IBookingService svc) =>
    Results.Ok(await svc.ListRecallCampaignsAsync())).RequireAuthorization();
app.MapPost("/api/v1/recall-campaigns", async (CreateRecallCampaignDto dto, IBookingService svc) =>
{
    try { return Results.Ok(await svc.CreateRecallCampaignAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapGet("/api/v1/recall-campaigns/items", async (string? campaignCode, string? status, int? page, int? pageSize, IBookingService svc) =>
    Results.Ok(await svc.ListRecallBookingsAsync(campaignCode, status, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/recall-campaigns/items/{id:long}/book", async (long id, BookRecallSlotDto dto, IBookingService svc) =>
{
    try
    {
        var r = await svc.BookRecallSlotAsync(id, dto);
        return r is null ? Results.NotFound(new { id, error = "Không thấy xe cần triệu hồi hoặc đã hoàn tất." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/recall-campaigns/items/{id:long}/complete", async (long id, IBookingService svc) =>
{
    var r = await svc.CompleteRecallItemAsync(id);
    return r is null ? Results.NotFound(new { id, error = "Không thấy xe cần triệu hồi." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapGet("/api/v1/notifications", async (string? status, string? type, int? page, int? pageSize, IBookingService svc) =>
    Results.Ok(await svc.ListNotificationsAsync(status, type, page ?? 1, pageSize ?? 25))).RequireAuthorization();
app.MapPost("/api/v1/notifications/generate-due", async (IBookingService svc) =>
    Results.Ok(await svc.GenerateDueNotificationsAsync())).RequireAuthorization();
app.MapPost("/api/v1/notifications/{id:long}/{action}", async (long id, string action, QueueProcessDto? dto, IBookingService svc) =>
{
    var r = await svc.ProcessNotificationAsync(id, action, dto);
    return r is null ? Results.NotFound(new { id, error = "Không thấy tin nhắn hoặc sai thao tác." }) : Results.Ok(r);
}).RequireAuthorization();

// ---- Workshop Booking BI Reports ----
app.MapGet("/api/v1/reports/bi", async (string? from, string? to, string? dealer, IMasterAndBiService svc) =>
    Results.Ok(await svc.GetBiReportAsync(from, to, dealer))).RequireAuthorization();

// ---- Org & Import (secured) ----
app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "bok_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org);
    await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
}).RequireAuthorization();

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
        db.Engineers.Add(new Engineer { OrgId = orgId, Code = row.Code.Trim(), Name = row.Name?.Trim() ?? row.Code.Trim(), Skill = row.Skill, DealerCode = row.DealerCode ?? "VN001", Active = row.Active });
        existCodes.Add(row.Code.Trim());
        added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
}).RequireAuthorization();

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
            DealerCode = row.DealerCode ?? "VN001", Engineer = row.Engineer,
            Status = (ApptStatus)Math.Clamp(row.Status, 0, 11), Note = row.Note, RoNo = row.RoNo
        });
        existCodes.Add(row.Code.Trim());
        added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
}).RequireAuthorization();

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

app.MapVinaConsentEndpoints();
app.MapVinaCopilotEndpoints();
app.MapFallbackToFile("index.html");

app.Run();

record LoginDto(string? Email, string? Password);
record RegisterOrgDto(string Name);
record ImportEngineerDto(string? Code, string? Name, string? Skill, string? DealerCode, bool Active);
record ImportApptDto(string? Code, string? CustomerName, string? Phone, string? Vin, string? Plate, string? ServiceType, DateTime? PreferredAt, string? DealerCode, string? Engineer, int Status, string? Note, string? RoNo);

public partial class Program { }
