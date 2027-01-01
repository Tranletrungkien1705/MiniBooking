using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniBooking.Data;
using MiniBooking.Endpoints;
using MiniBooking.Models;
using MiniBooking.Services;
using Npgsql;
using Xunit;

namespace MiniBooking.Tests;

// Prospective test-only source. Never launch Program, Seeder, SSO, Fleet or a real listener.
// Matched fixture uses separate fresh role/database in an explicitly isolated local PG cluster.
public sealed class PortalReceiptHttpDisposablePgFactAttribute : FactAttribute
{
    public PortalReceiptHttpDisposablePgFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_HTTP_PG_ALLOW")!="OFFLINE-DISPOSABLE-BLANK" ||
           string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_HTTP_PG_TEST")))
            Skip="Separate isolated matching HTTP PG fixture not authorized/configured. NOT a PASS.";
    }
}

public sealed class PortalBookingV2EndpointTests
{
    private const string Prefix=PortalBookingV2Endpoints.Prefix;
    private const string Guest="demo-booking", Customer="SYN-HTTP-CUSTOMER", Phone="SYN-HTTP-PHONE-0042";
    private const string Dealer="SYN HTTP DEALER", Svc="SYN-HTTP-SVC", ServiceName="SYN HTTP SERVICE", BayType="SYN HTTP TYPE";
    private static readonly DateTime Day=DateTime.SpecifyKind(DateTime.Today.AddDays(8),DateTimeKind.Unspecified);
    private static readonly string At=Day.AddHours(9).ToString("yyyy-MM-ddTHH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
    private sealed record Shop(Guid Org,string Key);
    private static Dictionary<string,object?> Draft(int hour=9)=>new()
    {
        ["customerName"]=Customer,["phone"]=Phone,["plate"]="SYN-PLATE",["vin"]="SYN-VIN",
        ["serviceType"]=ServiceName,["serviceCode"]=Svc,["dealerCode"]=Dealer,["note"]="SYN HTTP NOTE",
        ["preferredAt"]=Day.AddHours(hour).ToString("yyyy-MM-ddTHH:mm:ss",System.Globalization.CultureInfo.InvariantCulture),
        ["channelCode"]="Portal",["consentAccepted"]=true,["portalConsentConfirmed"]=true
    };
    private static Dictionary<string,object?> Staff(int hour=13)
    {
        var d=Draft(hour);d.Remove("portalConsentConfirmed");d["estimatedMinutes"]=60;d["estimatedCost"]=0;
        d["bayCode"]=null;d["advisorName"]=null;return d;
    }
    private static Dictionary<string,object?> WithProof(string proof,int hour=9)
    {var d=Draft(hour);d["portalScopeReceipt"]=proof;return d;}

    private sealed record Reply(HttpStatusCode Status,string Text,JsonElement? Json,bool NoStore);
    private static async Task<Reply> Send(HttpClient client,HttpMethod method,string path,object? body=null,
        string[]? keys=null,string? auth=null,string? cookie=null,bool wrongOrg=false,bool rawPadded=false)
    {
        using var req=new HttpRequestMessage(method,path);
        if(body is not null)req.Content=JsonContent.Create(body);
        if(keys is not null)req.Headers.TryAddWithoutValidation("X-Api-Key",keys);
        if(auth is not null)req.Headers.TryAddWithoutValidation("X-SYN-STAFF",auth);
        if(cookie is not null)req.Headers.TryAddWithoutValidation("Cookie",cookie);
        if(wrongOrg)req.Headers.TryAddWithoutValidation("X-SYN-WRONG-ORG","1");
        if(rawPadded)req.Headers.TryAddWithoutValidation("X-SYN-RAW-PADDED","1");
        using var r=await client.SendAsync(req);
        var text=await r.Content.ReadAsStringAsync();JsonElement? json=null;
        try{if(text.Length>0){using var doc=JsonDocument.Parse(text);json=doc.RootElement.Clone();}}catch(JsonException){}
        return new(r.StatusCode,text,json,r.Headers.CacheControl?.NoStore==true&&r.Headers.CacheControl.Private==true);
    }
    private static Reply JsonReply(Reply r,string state,string? proof=null)
    {
        Assert.True(r.NoStore);Assert.NotNull(r.Json);
        var j=r.Json!.Value;Assert.Equal(PortalBookingV2Endpoints.Protocol,j.GetProperty("protocol").GetString());
        Assert.Equal(state,j.GetProperty("result").GetProperty("state").GetString());
        if(proof is not null)
        {
            Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proof))),j.GetProperty("proofSha256").GetString());
            Assert.False(r.Text.Contains(proof,StringComparison.Ordinal));
        }
        Assert.False(r.Text.Contains(Customer,StringComparison.Ordinal)||r.Text.Contains(Phone,StringComparison.Ordinal));
        return r;
    }
    private static string PreviewProof(Reply r)
    {
        Assert.Equal(HttpStatusCode.OK,r.Status);JsonReply(r,"preview");
        var x=r.Json!.Value.GetProperty("result");
        Assert.Equal(2,x.GetProperty("version").GetInt32());Assert.Equal(120,x.GetProperty("expiresInSeconds").GetInt32());
        var proof=x.GetProperty("receipt").GetString()!;
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(proof))),r.Json.Value.GetProperty("proofSha256").GetString());
        Assert.Equal(JsonValueKind.Null,x.GetProperty("recorded").ValueKind);return proof;
    }
    private static string SubmittedCode(Reply r,string proof)
    {
        Assert.Equal(HttpStatusCode.OK,r.Status);JsonReply(r,"submitted",proof);
        var row=r.Json!.Value.GetProperty("result").GetProperty("recorded");
        Assert.Equal("Requested",row.GetProperty("submittedStatus").GetString());
        Assert.Equal(At,row.GetProperty("requestedAt").GetString());
        var code=row.GetProperty("code").GetString()!;Assert.Matches("^AP[0-9]{16}$",code);return code;
    }

    private static TestServer Host(DbContextOptions<AppDbContext> options,bool enabled,IDataProtectionProvider dp,
        CapturedLogs logs,IInterceptor? interceptor=null)
    {
        var gate=new PortalBookingV2Gate(enabled);
        var builder=new WebHostBuilder().UseEnvironment("Testing")
            .UseSetting(WebHostDefaults.ApplicationKey,typeof(PortalBookingV2EndpointTests).Assembly.GetName().Name)
            .ConfigureLogging(l=>{l.ClearProviders();l.AddProvider(logs);l.SetMinimumLevel(LogLevel.Information);
                l.AddFilter("Microsoft",LogLevel.Warning);l.AddFilter("System",LogLevel.Warning);})
            .ConfigureServices(s=>
            {
                s.AddRouting();s.AddAuthentication("synthetic").AddScheme<AuthenticationSchemeOptions,SyntheticAuth>("synthetic",_=>{});
                s.AddAuthorization();s.AddSingleton<IDataProtectionProvider>(dp);
                s.AddScoped(_=>
                {
                    if(interceptor is null)return new AppDbContext(options);
                    return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>(options).AddInterceptors(interceptor).Options);
                });
                s.AddScoped<ITenantContext,TenantContext>();s.AddScoped<IBookingService,BookingService>();
                s.AddScoped<PortalBookingAtomicReceiptService>();
            })
            .Configure(app=>
            {
                app.UseRouting();app.Use(PortalBookingV2Endpoints.NoStoreV2Async);
                app.UseAuthentication();app.UseAuthorization();app.Use(AccountGate.InvokeAsync);
                // Test-only raw padded value after HTTP OWS normalization; native scope must reject.
                app.Use(async (ctx,next)=>
                {
                    if(ctx.Request.Headers["X-SYN-RAW-PADDED"].ToString()=="1")
                        ctx.Request.Headers["X-Api-Key"]=" "+Guest;
                    await next(ctx);
                });
                app.Use((ctx,next)=>PortalBookingV2Endpoints.ResolveTenantKeyAsync(ctx,next,gate));app.Use(SessionTenant.InvokeAsync);
                // Fixture-only deliberate incorrect effective Org negative control, never production.
                app.Use(async (ctx,next)=>
                {
                    if(ctx.Request.Headers["X-SYN-WRONG-ORG"].ToString()=="1")
                        ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId=Guid.Empty;
                    await next();
                });
                app.UseEndpoints(e=>{var api=e.MapGroup("").AddEndpointFilter(RequestGuard.FilterAsync);e.MapPortalBookingEndpoints(api,gate);});
            });
        return new TestServer(builder);
    }
    private static async Task Seed(AppDbContext db,Shop shop)
    {
        db.Orgs.Add(new Org{Id=shop.Org,Name="SYN HTTP "+shop.Org.ToString("N"),ApiKey=shop.Key});
        db.Dealers.Add(new Dealer{OrgId=shop.Org,Code=Dealer,Name=Dealer,Active=true,OpenTime="07:30",CloseTime="17:30"});
        db.ServiceCatalogs.Add(new ServiceCatalog{OrgId=shop.Org,ServiceCode=Svc,Name=ServiceName,Active=true,
            RequiredBayType=BayType,StdDurationMinutes=60,BufferMinutes=15});
        db.ServiceBays.Add(new ServiceBay{OrgId=shop.Org,Code="SYN HTTP BAY",Name="SYN HTTP BAY",DealerCode=Dealer,
            BayType=BayType,CapacityPerSlot=1,Active=true,MaintenanceStatus="Ready"});
        await db.SaveChangesAsync();
    }
    private static async Task Verify(DbContextOptions<AppDbContext> options,Shop shop,int appts,int receipts,string? exact=null)
    {
        await using var db=new AppDbContext(options);
        var a=await db.Appointments.AsNoTracking().Where(x=>x.OrgId==shop.Org).ToListAsync();
        var b=await db.BookingAuditLogs.AsNoTracking().Where(x=>x.OrgId==shop.Org).ToListAsync();
        var d=await db.PortalBookingSubmissions.AsNoTracking().Where(x=>x.OrgId==shop.Org).ToListAsync();
        Assert.Equal(appts,a.Count);Assert.Equal(appts,b.Count);Assert.Equal(receipts,d.Count);
        Assert.Equal(0,await db.NotificationQueueItems.CountAsync(x=>x.OrgId==shop.Org));
        Assert.All(a,x=>Assert.Equal(ApptStatus.Requested,x.Status));
        if(exact is not null)
        {
            var appt=Assert.Single(a.Where(x=>x.Code==exact));var audit=Assert.Single(b.Where(x=>x.EntityCode==exact));
            var saved=Assert.Single(d.Where(x=>x.AppointmentCode==exact));
            Assert.Equal("Book",audit.Action);Assert.Equal("Requested",audit.ToStatus);Assert.Equal(appt.PreferredAt,saved.RequestedAt);
        }
    }

    [Fact]
    public async Task UnsupportedProviderAndDefaultOffCloseOnlyExplicitProtocol()
    {
        await using var conn=new SqliteConnection("Data Source=:memory:");await conn.OpenAsync();
        var options=new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var shop=new Shop(TenantContext.DefaultOrgId,Guest);
        await using(var db=new AppDbContext(options)){await db.Database.EnsureCreatedAsync();await Seed(db,shop);}
        var logs=new CapturedLogs();var dp=new EphemeralDataProtectionProvider();
        using(var server=Host(options,false,dp,logs))
        using(var client=server.CreateClient())
        {
            foreach(var endpoint in new[]{"preview","submit","reconcile"})
            {
                var r=await Send(client,HttpMethod.Post,Prefix+"/"+endpoint,Draft(),[Guest]);
                Assert.Equal(HttpStatusCode.ServiceUnavailable,r.Status);JsonReply(r,"unknown");
            }
            var oldOpt=await Send(client,HttpMethod.Post,"/api/book?portalAvailability=true",Draft(),[Guest]);
            Assert.Equal(HttpStatusCode.Conflict,oldOpt.Status);
            // Explicit default OFF retains historical anonymous staff-shaped legacy acceptance.
            var old=await Send(client,HttpMethod.Post,"/api/book",Staff(),[Guest]);
            Assert.Equal(HttpStatusCode.OK,old.Status);
        }
        await Verify(options,shop,1,0);
        using(var server=Host(options,true,dp,logs))
        using(var client=server.CreateClient())
        {
            var catalog=await Send(client,HttpMethod.Get,"/api/v1/public/catalog?portalAvailability=true&portalProtocol=receipt-v2",keys:[Guest]);
            Assert.Equal(HttpStatusCode.OK,catalog.Status);Assert.False(catalog.Json!.Value.GetProperty("bookingEnabled").GetBoolean());
            var unavailable=await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),[Guest]);
            JsonReply(unavailable,"unknown");
            var legacy=await Send(client,HttpMethod.Post,"/api/book",Staff(),[Guest]);
            Assert.Equal(HttpStatusCode.Unauthorized,legacy.Status);
            var blocked=await Send(client,HttpMethod.Post,"/api/book",Staff(),[Guest],"BLOCKED");
            Assert.Equal(HttpStatusCode.Forbidden,blocked.Status);
        }
        await Verify(options,shop,1,0);
        logs.AssertNoSensitive(Customer,Phone,"SYN HTTP NOTE");
    }

    private static async Task<DbContextOptions<AppDbContext>> BlankPgAsync()
    {
        var raw=Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_HTTP_PG_TEST");
        if(Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_HTTP_PG_ALLOW")!="OFFLINE-DISPOSABLE-BLANK" ||
           string.IsNullOrWhiteSpace(raw))throw new InvalidOperationException("HTTP isolated fixture not approved");
        NpgsqlConnectionStringBuilder b;
        try{b=new(raw);}catch(Exception){throw new InvalidOperationException("HTTP fixture connection invalid");}
        if(b.Host!="127.0.0.1"||b.Port is <49152 or >65535||
           !Regex.IsMatch(b.Database??"",@"^zztest_minibooking_http_[a-f0-9]{32}$")||b.Username!=b.Database||
           (!string.IsNullOrEmpty(b.SearchPath)&&b.SearchPath!="public"))
            throw new InvalidOperationException("HTTP fixture must use a fresh private high-port loopback role/database");
        b.Pooling=false;b.Enlist=false;b.Timeout=5;b.CommandTimeout=10;b.IncludeErrorDetail=false;
        b.PersistSecurityInfo=false;b.SslMode=SslMode.Disable;
        await using var conn=new NpgsqlConnection(b.ConnectionString);
        try
        {
            await conn.OpenAsync();await using var cmd=conn.CreateCommand();
            cmd.CommandText="""
              SELECT current_database()=@db AND current_user::text=@owner
                AND inet_server_addr()='127.0.0.1'::inet AND current_schema()='public'
                AND NOT EXISTS(SELECT 1 FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    WHERE c.relkind IN ('r','p','f','v','m','S') AND n.nspname NOT IN ('pg_catalog','information_schema','pg_toast')
                    AND n.nspname NOT LIKE 'pg_temp_%' AND n.nspname NOT LIKE 'pg_toast_temp_%')
              """;
            cmd.Parameters.AddWithValue("db",b.Database!);cmd.Parameters.AddWithValue("owner",b.Username!);
            if(await cmd.ExecuteScalarAsync() is not true)throw new InvalidOperationException("Nonempty fixture");
        }
        catch(Exception){throw new InvalidOperationException("HTTP disposable blank fixture verification failed");}
        return new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(b.ConnectionString).Options;
    }

    [PortalReceiptHttpDisposablePgFact]
    public async Task ActualMappedHttpScopeCardReceiptLegacyClosureAndReconciliation()
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior",true);
        var options=await BlankPgAsync();var logs=new CapturedLogs();var dp=new EphemeralDataProtectionProvider();
        var a=new Shop(TenantContext.DefaultOrgId,Guest);var b=new Shop(Guid.NewGuid(),"SYN-HTTP-"+Guid.NewGuid().ToString("N"));
        var lost=new Shop(Guid.NewGuid(),"SYN-HTTP-"+Guid.NewGuid().ToString("N"));
        await using(var db=new AppDbContext(options))
        {
            Assert.True(await db.Database.EnsureCreatedAsync());await Seed(db,a);await Seed(db,b);await Seed(db,lost);
            Assert.True(await new PortalBookingAtomicReceiptService(dp,db,new TenantContext()).IsStorageReadyAsync());
        }
        using var server=Host(options,true,dp,logs);using var client=server.CreateClient();
        var catalog=await Send(client,HttpMethod.Get,"/api/v1/public/catalog?portalAvailability=true&portalProtocol=receipt-v2",keys:[Guest]);
        Assert.True(catalog.NoStore);Assert.True(catalog.Json!.Value.GetProperty("bookingEnabled").GetBoolean());
        Assert.Equal(PortalBookingV2Endpoints.Protocol,catalog.Json.Value.GetProperty("bookingProtocol").GetString());
        var oldCatalog=await Send(client,HttpMethod.Get,"/api/v1/public/catalog?portalAvailability=true",keys:[Guest]);
        Assert.False(oldCatalog.Json!.Value.GetProperty("bookingEnabled").GetBoolean());
        var slots=await Send(client,HttpMethod.Get,"/api/slots?date="+Day.ToString("yyyy-MM-dd")+"&dealer="+Uri.EscapeDataString(Dealer)+"&serviceCode="+Svc+"&portalAvailability=true&portalProtocol=receipt-v2",keys:[Guest]);
        Assert.True(slots.Json!.Value.GetProperty("bookingEnabled").GetBoolean());

        // Preview only; malformed/unsupported/current effective scope negative controls never create.
        foreach(var k in new string[][]{[],[Guest,b.Key],[Guest+","+b.Key],["SYN-UNKNOWN"]})
            JsonReply(await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),k),"denied");
        JsonReply(await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),[Guest],rawPadded:true),"denied");
        var cookieOnly=await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),cookie:"org_key="+b.Key);
        JsonReply(cookieOnly,"denied");
        var wrong=await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),[Guest],wrongOrg:true);JsonReply(wrong,"denied");
        var missingProof=await Send(client,HttpMethod.Post,Prefix+"/submit",Draft(),[Guest]);JsonReply(missingProof,"denied");
        var unknownFields=Draft();unknownFields["estimatedMinutes"]=60;
        var extra=await Send(client,HttpMethod.Post,Prefix+"/preview",unknownFields,[Guest]);
        Assert.Equal(HttpStatusCode.BadRequest,extra.Status);JsonReply(extra,"denied");
        using(var malformed=new HttpRequestMessage(HttpMethod.Post,Prefix+"/preview"))
        {malformed.Headers.TryAddWithoutValidation("X-Api-Key",Guest);malformed.Content=new StringContent("{",Encoding.UTF8,"application/json");
         using var r=await client.SendAsync(malformed);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);Assert.True(r.Headers.CacheControl?.NoStore==true);}
        using(var duplicate=new HttpRequestMessage(HttpMethod.Post,Prefix+"/preview"))
        {
            duplicate.Headers.TryAddWithoutValidation("X-Api-Key",Guest);
            duplicate.Content=new StringContent("{\"customerName\":\"SYN FIRST\",\"customerName\":\"SYN SECOND\"}",Encoding.UTF8,"application/json");
            using var r=await client.SendAsync(duplicate);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);Assert.True(r.Headers.CacheControl?.NoStore==true);
        }
        await Verify(options,a,0,0);await Verify(options,b,0,0);

        // New disabled commands never invoke the key resolver. Enabled lookup exceptions
        // become generic no-store UNKNOWN, not a key/body/exception echo and not a write.
        var failedLookup=new FailTenantLookup();
        foreach(var enabled in new[]{false,true})
        {
            using var faultServer=Host(options,enabled,dp,logs,failedLookup);
            using var faultClient=faultServer.CreateClient();
            foreach(var endpoint in new[]{"preview","submit","reconcile"})
            {
                var response=await Send(faultClient,HttpMethod.Post,Prefix+"/"+endpoint,Draft(),[Guest]);
                Assert.Equal(enabled?HttpStatusCode.OK:HttpStatusCode.ServiceUnavailable,response.Status);
                JsonReply(response,"unknown");Assert.Equal(JsonValueKind.Null,response.Json!.Value.GetProperty("proofSha256").ValueKind);
                Assert.False(response.Text.Contains(FailTenantLookup.Message,StringComparison.Ordinal));
            }
            Assert.Equal(enabled?3:0,failedLookup.Reads);
        }
        await Verify(options,a,0,0);await Verify(options,b,0,0);

        // Active old endpoints: anonymous staff-shaped payload blocked even valid guest key; actual native authorization metadata.
        foreach(var body in new[]{Staff(),Draft()})
        {Assert.Equal(HttpStatusCode.Unauthorized,(await Send(client,HttpMethod.Post,"/api/book",body,[Guest])).Status);}
        Assert.Equal(HttpStatusCode.Forbidden,(await Send(client,HttpMethod.Post,"/api/book",Staff(),[Guest],"BLOCKED")).Status);
        Assert.Equal(HttpStatusCode.Forbidden,(await Send(client,HttpMethod.Post,"/api/book",Staff(),[Guest],"STAFF:"+Guid.NewGuid())).Status);
        Assert.Equal(HttpStatusCode.Conflict,(await Send(client,HttpMethod.Post,"/api/book?portalAvailability=true",Staff(),[Guest],"STAFF:"+b.Org)).Status);
        var marker=Staff();marker["portalConsentConfirmed"]=false;
        Assert.Equal(HttpStatusCode.Forbidden,(await Send(client,HttpMethod.Post,"/api/book",marker,[Guest],"STAFF:"+b.Org)).Status);
        var markerProof=Staff();markerProof["portalScopeReceipt"]="SYN";
        Assert.Equal(HttpStatusCode.Forbidden,(await Send(client,HttpMethod.Post,"/api/book",markerProof,[Guest],"STAFF:"+b.Org)).Status);
        await Verify(options,a,0,0);await Verify(options,b,0,0);
        // Non-home authenticated staff B with default guest header resolves B as on native internal APIs.
        var staff=await Send(client,HttpMethod.Post,"/api/book",Staff(),[Guest],"STAFF:"+b.Org);
        Assert.Equal(HttpStatusCode.OK,staff.Status);await Verify(options,b,1,0);await Verify(options,a,0,0);

        // Explicit B public key still resolves B even under A staff auth, because v2 is public.
        var bProof=PreviewProof(await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),[b.Key],"STAFF:"+a.Org));
        await Verify(options,b,1,0);await Verify(options,a,0,0);
        var cross=await Send(client,HttpMethod.Post,Prefix+"/submit",WithProof(bProof),[Guest]);JsonReply(cross,"denied",bProof);
        var p=PreviewProof(await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),[Guest]));
        // Both explicit true fields must be present on preview AND valid-proof submit.
        // Missing, false, null, or string values cannot inherit legacy DTO defaults.
        foreach(var kind in new[]{"preview","submit"})
        foreach(var field in new[]{"consentAccepted","portalConsentConfirmed"})
        foreach(var mode in new[]{"missing","false","null","string"})
        {
            var noConsent=kind=="preview"?Draft():WithProof(p);
            if(mode=="missing")noConsent.Remove(field);
            else noConsent[field]=mode=="false"?(object)false:mode=="null"?null:"true";
            var rejected=await Send(client,HttpMethod.Post,Prefix+"/"+kind,noConsent,[Guest]);
            Assert.Equal(HttpStatusCode.BadRequest,rejected.Status);JsonReply(rejected,"denied");
        }
        await Verify(options,a,0,0);
        var altered=WithProof(p);altered["note"]="SYN CHANGED";
        JsonReply(await Send(client,HttpMethod.Post,Prefix+"/submit",altered,[Guest]),"denied",p);
        await Verify(options,a,0,0);
        var first=await Send(client,HttpMethod.Post,Prefix+"/submit",WithProof(p),[Guest]);
        var code=SubmittedCode(first,p);
        var replay=await Send(client,HttpMethod.Post,Prefix+"/submit",WithProof(p),[Guest]);
        Assert.Equal(code,SubmittedCode(replay,p));await Verify(options,a,1,1,code);
        var reconciliation=await Send(client,HttpMethod.Post,Prefix+"/reconcile",new{receipt=p},[Guest]);
        Assert.Equal(code,SubmittedCode(reconciliation,p));await Verify(options,a,1,1,code);
        JsonReply(await Send(client,HttpMethod.Post,Prefix+"/reconcile",new{receipt=p},[b.Key]),"unknown",p);
        var queryBad=await Send(client,HttpMethod.Post,Prefix+"/reconcile?unexpected=1",new{receipt=p},[Guest]);
        Assert.Equal(HttpStatusCode.BadRequest,queryBad.Status);
        var getBad=await Send(client,HttpMethod.Get,Prefix+"/reconcile",keys:[Guest]);Assert.Equal(HttpStatusCode.MethodNotAllowed,getBad.Status);
        // Key rotation prevents old proof disclosure despite native submitted result remaining.
        await using(var db=new AppDbContext(options))
        {var org=await db.Orgs.SingleAsync(x=>x.Id==a.Org);org.ApiKey="SYN-HTTP-ROTATED";await db.SaveChangesAsync();}
        JsonReply(await Send(client,HttpMethod.Post,Prefix+"/reconcile",new{receipt=p},["SYN-HTTP-ROTATED"]),"unknown",p);

        // Actual HTTP unknown after successful commit via a test-only injected transaction interceptor.
        var lp=PreviewProof(await Send(client,HttpMethod.Post,Prefix+"/preview",Draft(),[lost.Key]));
        using(var ambiguousHost=Host(options,true,dp,logs,new LoseCommitReply()))
        using(var ambiguousClient=ambiguousHost.CreateClient())
            JsonReply(await Send(ambiguousClient,HttpMethod.Post,Prefix+"/submit",WithProof(lp),[lost.Key]),"unknown",lp);
        var rr=await Send(client,HttpMethod.Post,Prefix+"/reconcile",new{receipt=lp},[lost.Key]);
        var lostCode=SubmittedCode(rr,lp);await Verify(options,lost,1,1,lostCode);
        await Verify(options,a,1,1,code);await Verify(options,b,1,0);
        logs.AssertNoSensitive(p,bProof,lp,Guest,b.Key,lost.Key,Customer,Phone,"SYN HTTP NOTE");
    }

    private sealed class FailTenantLookup:DbCommandInterceptor
    {
        public const string Message="SYN HTTP resolver failed";
        public int Reads;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,
            InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
        {
            Interlocked.Increment(ref Reads);
            return ValueTask.FromException<InterceptionResult<DbDataReader>>(new InvalidOperationException(Message));
        }
    }
    private sealed class LoseCommitReply:DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction,TransactionEndEventData eventData,CancellationToken cancellationToken=default)
            =>Task.FromException(new InvalidOperationException("SYN HTTP lost commit reply"));
    }
    public sealed class SyntheticAuth(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
        :AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var s=Request.Headers["X-SYN-STAFF"].ToString();
            if(s=="BLOCKED")
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("tenant","CHUA-GAN"),new Claim("role","SYN-UNKNOWN")],Scheme.Name)),Scheme.Name)));
            if(!s.StartsWith("STAFF:",StringComparison.Ordinal)||!Guid.TryParse(s[6..],out var org))
                return Task.FromResult(AuthenticateResult.NoResult());
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("tenant",org.ToString("D")),new Claim("role","ServiceAdvisor")],Scheme.Name)),Scheme.Name)));
        }
    }
    private sealed class CapturedLogs:ILoggerProvider
    {
        private readonly ConcurrentQueue<string> entries=new();
        public ILogger CreateLogger(string categoryName)=>new Sink(entries);
        public void Dispose(){}
        public void AssertNoSensitive(params string[] values)
        {
            foreach(var entry in entries)
                foreach(var value in values)
                    Assert.False(!string.IsNullOrEmpty(value)&&entry.Contains(value,StringComparison.Ordinal),"Sensitive fixture value appeared in a captured log");
        }
        private sealed class Sink(ConcurrentQueue<string> entries):ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState:notnull=>null;
            public bool IsEnabled(LogLevel logLevel)=>true;
            public void Log<TState>(LogLevel level,EventId id,TState state,Exception? exception,Func<TState,Exception?,string> formatter)
                => entries.Enqueue(formatter(state,exception)+(exception is null?"":exception.ToString()));
        }
    }
}
