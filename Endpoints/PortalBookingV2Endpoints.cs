using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Services;

namespace MiniBooking.Endpoints;

// Prospective exact public HTTP protocol. Disabled by default in Program; not activated here.
public sealed record PortalBookingV2Gate(bool Enabled);

public static class PortalBookingV2Endpoints
{
    public const string Protocol = "receipt-v2";
    public const string Prefix = "/api/v2/public/booking";
    private const int MaxBodyBytes = 24 * 1024;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> DraftFields = new(StringComparer.Ordinal)
    {
        "customerName","phone","plate","vin","serviceType","preferredAt","dealerCode","note",
        "serviceCode","channelCode","consentAccepted","portalConsentConfirmed"
    };
    private enum Kind { Preview, Submit, Reconcile }

    // Preserve former Program key/cookie resolver outside new v2 command paths.
    // For v2, disabled/unsupported paths stop before the Org lookup. Any lookup failure
    // is generic UNKNOWN (not a successful read or a guarantee of no prior write).
    public static async Task ResolveTenantKeyAsync(HttpContext ctx, RequestDelegate next, PortalBookingV2Gate gate)
    {
        var v2 = ctx.Request.Path.StartsWithSegments(Prefix);
        if (v2 && !gate.Enabled)
        {
            NoStore(ctx.Response);
            await Envelope(Unknown(),status:StatusCodes.Status503ServiceUnavailable).ExecuteAsync(ctx);
            return;
        }
        try
        {
            var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
            if (!string.IsNullOrWhiteSpace(key))
            {
                using var lookup = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
                var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
                if (v2 && ldb.Database.ProviderName != "Npgsql.EntityFrameworkCore.PostgreSQL")
                {
                    NoStore(ctx.Response);
                    await Envelope(Unknown()).ExecuteAsync(ctx);
                    return;
                }
                var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
                if (org != null) ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
            }
        }
        catch (Exception) when (v2)
        {
            NoStore(ctx.Response);
            await Envelope(Unknown()).ExecuteAsync(ctx);
            return;
        }
        await next(ctx);
    }
    private static void NoStore(HttpResponse response)
    {
        response.Headers.CacheControl = "private, no-store";
        response.Headers.Pragma = "no-cache";
    }
    // Before auth/model binding and OnStarting, including malformed/unmapped v2 requests.
    public static async Task NoStoreV2Async(HttpContext ctx, RequestDelegate next)
    {
        if (ctx.Request.Path.StartsWithSegments(Prefix))
        {
            NoStore(ctx.Response);
            ctx.Response.OnStarting(() => { NoStore(ctx.Response); return Task.CompletedTask; });
        }
        await next(ctx);
    }

    private static bool RequestedV2(HttpContext ctx)
    {
        var values=ctx.Request.Query["portalProtocol"];
        return values.Count==1 && string.Equals(values[0],Protocol,StringComparison.Ordinal);
    }

    // Same mappings used by Program and the isolated TestServer fixture. No app workers/startup.
    public static void MapPortalBookingEndpoints(this IEndpointRouteBuilder app, RouteGroupBuilder api, PortalBookingV2Gate gate)
    {
        app.MapGet("/api/v1/public/catalog", async (AppDbContext db, ITenantContext tc, bool? portalAvailability, HttpContext http,
            PortalBookingAtomicReceiptService v2) =>
        {
            if (portalAvailability == true)
            {
                http.Response.Headers.CacheControl = "private, no-store";
                var keys = http.Request.Headers["X-Api-Key"];
                if (!await PortalReadScope.MatchesAsync(db, tc, keys.FirstOrDefault(), keys.Count))
                    return Results.Json(new { error = "Không xác minh được phạm vi xưởng." }, statusCode: StatusCodes.Status403Forbidden);
            }
            var org = tc.OrgId;
            var dealers = await db.Dealers.AsNoTracking().Where(d => d.OrgId == org && d.Active).OrderBy(d => d.Code)
                .Select(d => new { d.Code, d.Name, d.Address, d.Province, d.OpenTime, d.CloseTime }).ToListAsync();
            var services = await db.ServiceCatalogs.AsNoTracking().Where(s => s.OrgId == org && s.Active).OrderBy(s => s.Category).ThenBy(s => s.ServiceCode)
                .Select(s => new { s.ServiceCode, s.Name, s.Category, s.StdDurationMinutes, s.EstimatedTotalCost, s.DepositRequired, s.DepositAmount }).ToListAsync();
            if (portalAvailability == true)
            {
                if (RequestedV2(http)) return Results.Ok(new { dealers, services, scopeVerified = true,
                    bookingEnabled = gate.Enabled && await v2.IsStorageReadyAsync(http.RequestAborted), bookingProtocol = Protocol });
                return Results.Ok(new { dealers, services, scopeVerified = true, bookingEnabled = false });
            }
            return Results.Ok(new { dealers, services });
        }).AllowAnonymous();

        // Default flag false: same historical route/handler/AllowAnonymous metadata.
        // Explicit flag true: actual authenticated staff endpoint; no AllowAnonymous override.
        // Closure of the old anonymous bypass is independent of new storage readiness.
        var oldBook = api.MapPost("/api/book", async (BookDto dto, IBookingService svc, bool? portalAvailability, HttpContext http) =>
        {
            if (portalAvailability == true)
            {
                http.Response.Headers.CacheControl = "private, no-store";
                return Results.Json(new { accepted = false, reason = "scope-unverified", error = "Chưa thể xác minh phạm vi gửi yêu cầu." }, statusCode: StatusCodes.Status409Conflict);
            }
            if (gate.Enabled && (http.User.Identity?.IsAuthenticated != true || AccountGate.IsBlocked(http.User) ||
                                 dto.PortalScopeReceipt is not null || dto.PortalConsentConfirmed.HasValue))
            {
                NoStore(http.Response);
                return Results.Json(new { error = "Yêu cầu công khai cần theo luồng xác nhận mới." }, statusCode: StatusCodes.Status403Forbidden);
            }
            if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
                return Results.BadRequest(new { error = "Cần CustomerName và Phone." });
            if (dto.PreferredAt == default) return Results.BadRequest(new { error = "Cần PreferredAt (thời gian mong muốn)." });
            if (dto.PreferredAt < DateTime.Today) return Results.BadRequest(new { error = "Giờ hẹn đã qua, chọn thời gian khác." });
            try { return Results.Ok(await svc.BookAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });
        if (gate.Enabled) oldBook.RequireAuthorization();
        else oldBook.AllowAnonymous();

        api.MapGet("/api/slots", async (string? date, string? dealer, string? serviceCode, IBookingService svc, bool? portalAvailability,
            HttpContext http, AppDbContext db, ITenantContext tc, PortalBookingAtomicReceiptService v2) =>
        {
            if (portalAvailability == true)
            {
                http.Response.Headers.CacheControl = "private, no-store";
                var keys = http.Request.Headers["X-Api-Key"];
                if (!await PortalReadScope.MatchesAsync(db, tc, keys.FirstOrDefault(), keys.Count))
                    return Results.Json(new { error = "Không xác minh được phạm vi xưởng." }, statusCode: StatusCodes.Status403Forbidden);
                var availability = await svc.PortalSlotsAsync(date, dealer, serviceCode);
                if (RequestedV2(http)) return Results.Ok(new { availability.Date, availability.Dealer, availability.ServiceCode,
                    availability.ServiceName, availability.RequiredBayType, availability.TotalCapacityPerSlot, availability.Hours,
                    availability.State, scopeVerified = true, bookingEnabled = gate.Enabled && await v2.IsStorageReadyAsync(http.RequestAborted),
                    bookingProtocol = Protocol });
                return Results.Ok(new { availability.Date, availability.Dealer, availability.ServiceCode, availability.ServiceName,
                    availability.RequiredBayType, availability.TotalCapacityPerSlot, availability.Hours, availability.State,
                    scopeVerified = true, bookingEnabled = false });
            }
            return Results.Ok(await svc.SlotsAsync(date ?? DateTime.Today.ToString("yyyy-MM-dd"), dealer, serviceCode));
        }).AllowAnonymous();

        var group = app.MapGroup(Prefix);
        group.MapPost("/preview", (HttpContext ctx, PortalBookingAtomicReceiptService svc) => ExecuteAsync(ctx,svc,gate,Kind.Preview)).AllowAnonymous();
        group.MapPost("/submit", (HttpContext ctx, PortalBookingAtomicReceiptService svc) => ExecuteAsync(ctx,svc,gate,Kind.Submit)).AllowAnonymous();
        group.MapPost("/reconcile", (HttpContext ctx, PortalBookingAtomicReceiptService svc) => ExecuteAsync(ctx,svc,gate,Kind.Reconcile)).AllowAnonymous();
    }

    private static PortalBookingAtomicReceiptService.Outcome Unknown() => new("unknown","reconcile-or-contact-staff");
    private static PortalBookingAtomicReceiptService.Outcome Bad() => new("denied","scope-recheck");
    private static string? Tag(string? proof) => proof is {Length:>0 and <=8192}
        ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proof))) : null;
    private static IResult Envelope(PortalBookingAtomicReceiptService.Outcome result,string? tag=null,int status=200) =>
        Results.Json(new { protocol=Protocol,proofSha256=tag,result },Web,statusCode:status);

    // Bounded manual binding: no request body/error echo, no query-shaped proof, no redirects.
    // Only public intent fields can arrive; duplicate/case aliases and hidden staff fields deny.
    private static async Task<JsonDocument?> ReadBodyAsync(HttpContext ctx)
    {
        if (ctx.Request.QueryString.HasValue || !ctx.Request.HasJsonContentType() ||
            ctx.Request.ContentLength is > MaxBodyBytes) return null;
        using var bytes=new MemoryStream();
        var chunk=new byte[4096];
        while(true)
        {
            var n=await ctx.Request.Body.ReadAsync(chunk.AsMemory(),ctx.RequestAborted);
            if(n==0)break;
            if(bytes.Length+n>MaxBodyBytes)return null;
            bytes.Write(chunk,0,n);
        }
        return JsonDocument.Parse(bytes.ToArray());
    }

    private static async Task<IResult> ExecuteAsync(HttpContext ctx, PortalBookingAtomicReceiptService svc, PortalBookingV2Gate gate, Kind kind)
    {
        NoStore(ctx.Response);
        if(!gate.Enabled)return Envelope(Unknown(),status:StatusCodes.Status503ServiceUnavailable);
        string? tag=null;
        try
        {
            using var doc=await ReadBodyAsync(ctx);
            if(doc is null || doc.RootElement.ValueKind!=JsonValueKind.Object)
                return Envelope(Bad(),status:StatusCodes.Status400BadRequest);
            var root=doc.RootElement;
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var field in root.EnumerateObject())
            {
                if(!seen.Add(field.Name))return Envelope(Bad(),status:StatusCodes.Status400BadRequest);
                var allowed=kind==Kind.Reconcile ? field.Name=="receipt" :
                    DraftFields.Contains(field.Name) || kind==Kind.Submit && field.Name=="portalScopeReceipt";
                if(!allowed)return Envelope(Bad(),status:StatusCodes.Status400BadRequest);
            }
            var keys=ctx.Request.Headers["X-Api-Key"];
            PortalBookingAtomicReceiptService.Outcome outcome;
            if(kind==Kind.Reconcile)
            {
                if(seen.Count!=1 || !root.TryGetProperty("receipt",out var receipt) || receipt.ValueKind!=JsonValueKind.String)
                    return Envelope(Bad(),status:StatusCodes.Status400BadRequest);
                var proof=receipt.GetString(); tag=Tag(proof);
                outcome=await svc.ReconcileAsync(proof,keys.FirstOrDefault(),keys.Count,ctx.RequestAborted);
            }
            else
            {
                // Both explicit booleans are required. Never inherit BookDto's legacy ConsentAccepted default.
                if(!root.TryGetProperty("consentAccepted",out var consent) || consent.ValueKind!=JsonValueKind.True ||
                   !root.TryGetProperty("portalConsentConfirmed",out var portalConsent) || portalConsent.ValueKind!=JsonValueKind.True)
                    return Envelope(Bad(),status:StatusCodes.Status400BadRequest);
                var draft=JsonSerializer.Deserialize<BookDto>(root.GetRawText(),Web);
                if(draft is null)return Envelope(Bad(),status:StatusCodes.Status400BadRequest);
                if(kind==Kind.Preview)
                {
                    outcome=await svc.PreviewAsync(draft,keys.FirstOrDefault(),keys.Count,ctx.RequestAborted);
                    tag=Tag(outcome.Receipt);
                }
                else
                {
                    tag=Tag(draft.PortalScopeReceipt);
                    outcome=await svc.SubmitAsync(draft,keys.FirstOrDefault(),keys.Count,ctx.RequestAborted);
                }
            }
            return Envelope(outcome,tag);
        }
        catch(JsonException){ return Envelope(Bad(),status:StatusCodes.Status400BadRequest); }
        catch(Exception){ return Envelope(Unknown(),tag); } // no proof/key/PII/exception logging
    }
}
