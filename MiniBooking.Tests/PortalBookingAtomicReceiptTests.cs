using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using MiniBooking.Data;
using MiniBooking.Models;
using MiniBooking.Services;
using Npgsql;
using Xunit;

namespace MiniBooking.Tests;

// Source preparation only. Not executed. A separately approved, isolated, EMPTY PostgreSQL
// database and local network-isolation evidence are mandatory before running the matched fixture.
// Never point at an existing service, a shared database, production or a forwarded port.
// No startup host, Seeder, schema healer, customer data or notification provider is involved.
public sealed class PortalReceiptDisposablePgFactAttribute : FactAttribute
{
    public PortalReceiptDisposablePgFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_PG_ALLOW") != "OFFLINE-DISPOSABLE-BLANK" ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_PG_TEST")))
            Skip = "Matching isolated PostgreSQL fixture not authorized/configured. NOT a PASS.";
    }
}

public sealed class PortalBookingAtomicReceiptTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private const string DealerCode = "SYN-DEALER", BayType = "SYN-TYPE";
    private static readonly DateTime Day = DateTime.SpecifyKind(DateTime.Today.AddDays(7), DateTimeKind.Unspecified);
    private sealed record Shop(Guid Org, string Key);
    private static TenantContext Tenant(Shop shop) => new() { OrgId = shop.Org };
    private static BookDto Draft(string service = "A", int hour = 9) =>
        new("SYN CUSTOMER", "SYN-PHONE-0042", "SYN VIN", "SYN PLATE", "SYN SERVICE " + service,
            Day.AddHours(hour), DealerCode, "SYN NOTE", ServiceCode: "SYN-" + service,
            ChannelCode: "Portal", ConsentAccepted: true, PortalConsentConfirmed: true);

    [Fact]
    public async Task NonMatchingProviderDoesNotOpenDatabaseOrMintOrSubmit()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:").Options);
        var shop = new Shop(Guid.NewGuid(), "SYN TEST KEY");
        var svc = new PortalBookingAtomicReceiptService(new EphemeralDataProtectionProvider(), db, Tenant(shop));
        Assert.False(await svc.IsStorageReadyAsync());
        Assert.Equal("unknown", (await svc.PreviewAsync(Draft(), shop.Key, 1)).State);
        Assert.Equal("unknown", (await svc.SubmitAsync(Draft() with { PortalScopeReceipt = "SYN" }, shop.Key, 1)).State);
        Assert.Equal("unknown", (await svc.ReconcileAsync("SYN", shop.Key, 1)).State);
        Assert.Equal(ConnectionState.Closed, db.Database.GetDbConnection().State);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    private static async Task<NpgsqlConnectionStringBuilder> VerifyBlankDisposableDatabaseAsync()
    {
        // Additional operator proof of an isolated, private, throwaway server is required outside
        // this fixture. Loopback alone does not prove a connection isn't tunneled.
        var raw = Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_PG_TEST");
        if (Environment.GetEnvironmentVariable("MINIBOOKING_RECEIPT_PG_ALLOW") != "OFFLINE-DISPOSABLE-BLANK" ||
            string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Fixture authorization missing");
        NpgsqlConnectionStringBuilder b;
        try { b = new(raw); }
        catch (Exception) { throw new InvalidOperationException("Fixture configuration invalid"); }
        if (b.Host != "127.0.0.1" || b.Port is < 49152 or > 65535 ||
            !Regex.IsMatch(b.Database ?? "", @"^zztest_minibooking_receipt_[a-f0-9]{32}$") ||
            b.Username != "zztest_minibooking_receipt" ||
            (!string.IsNullOrEmpty(b.SearchPath) && b.SearchPath != "public"))
            throw new InvalidOperationException("Only a named disposable loopback fixture on a private high port is allowed");
        b.Pooling = false; b.Enlist = false; b.Timeout = 5; b.CommandTimeout = 10;
        b.IncludeErrorDetail = false; b.PersistSecurityInfo = false; b.SslMode = SslMode.Disable;
        await using var conn = new NpgsqlConnection(b.ConnectionString);
        try
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT current_database() = @db AND current_user::text = @owner
                  AND inet_server_addr() = '127.0.0.1'::inet
                  AND current_schema() = 'public'
                  AND NOT EXISTS (
                    SELECT 1 FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    WHERE c.relkind IN ('r','p','f','v','m','S')
                      AND n.nspname NOT IN ('pg_catalog','information_schema','pg_toast')
                      AND n.nspname NOT LIKE 'pg_temp_%' AND n.nspname NOT LIKE 'pg_toast_temp_%'
                  )
                """;
            cmd.Parameters.AddWithValue("db", b.Database!);
            cmd.Parameters.AddWithValue("owner", b.Username!);
            if (await cmd.ExecuteScalarAsync() is not true) throw new InvalidOperationException("Unexpected or nonempty database");
        }
        catch (Exception) { throw new InvalidOperationException("Isolated blank fixture verification failed"); }
        return b;
    }

    [PortalReceiptDisposablePgFact]
    public async Task MatchedPostgresPublicRequestsReplayLossAndTransactionOnly()
    {
        // Match the native Program setting before constructing any Npgsql model.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var config = await VerifyBlankDisposableDatabaseAsync();
        var dp = new EphemeralDataProtectionProvider();
        AppDbContext Open(IInterceptor? interceptor = null)
        {
            var o = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(config.ConnectionString);
            if (interceptor is not null) o.AddInterceptors(interceptor);
            return new AppDbContext(o.Options);
        }
        PortalBookingAtomicReceiptService Service(AppDbContext db, Shop shop, IDataProtectionProvider? provider = null) =>
            new(provider ?? dp, db, Tenant(shop));

        // In this future approved disposable fixture ONLY: create the EF schema once, without
        // invoking application initialization. No destructive cleanup, DROP or shared database.
        await using (var setup = Open())
        {
            Assert.True(await setup.Database.EnsureCreatedAsync());
            Assert.True(await Service(setup,new Shop(Guid.Empty,"SYN")).IsStorageReadyAsync());
        }

        async Task<Shop> NewShop()
        {
            var shop = new Shop(Guid.NewGuid(), "SYN-" + Guid.NewGuid().ToString("N"));
            await using var db = Open();
            db.Orgs.Add(new Org { Id = shop.Org, Name = "SYN ORG", ApiKey = shop.Key });
            db.Dealers.Add(new Dealer { OrgId = shop.Org, Code = DealerCode, Name = "SYN DEALER", Active = true,
                OpenTime = "07:30", CloseTime = "17:30" });
            foreach (var service in new[] { "A", "B" })
                db.ServiceCatalogs.Add(new ServiceCatalog { OrgId = shop.Org, ServiceCode = "SYN-" + service,
                    Name = "SYN SERVICE " + service, RequiredBayType = BayType, Active = true,
                    StdDurationMinutes = 120, BufferMinutes = 15 });
            db.ServiceBays.Add(new ServiceBay { OrgId = shop.Org, Code = "SYN BAY", Name = "SYN BAY",
                BayType = BayType, DealerCode = DealerCode, Active = true, MaintenanceStatus = "Ready", CapacityPerSlot = 1 });
            await db.SaveChangesAsync();
            return shop;
        }
        async Task<string> Issue(Shop shop, BookDto draft)
        {
            await using var db = Open();
            var x = await Service(db,shop).PreviewAsync(draft,shop.Key,1);
            Assert.Equal("preview",x.State); Assert.Equal(2,x.Version); Assert.Equal(120,x.ExpiresInSeconds);
            Assert.NotNull(x.Receipt); Assert.Null(x.Recorded); Assert.False(db.ChangeTracker.HasChanges());
            return x.Receipt!;
        }
        async Task<PortalBookingAtomicReceiptService.Outcome> Submit(Shop shop, BookDto draft, string proof, IInterceptor? intercept = null)
        {
            await using var db = Open(intercept);
            return await Service(db,shop).SubmitAsync(draft with { PortalScopeReceipt = proof },shop.Key,1);
        }
        async Task<PortalBookingAtomicReceiptService.Outcome> Read(Shop shop, string proof, IDataProtectionProvider? provider = null)
        {
            await using var db = Open();
            var r = await Service(db,shop,provider).ReconcileAsync(proof,shop.Key,1);
            Assert.False(db.ChangeTracker.HasChanges());
            return r;
        }
        async Task Verify(Shop shop, int expected, PortalBookingAtomicReceiptService.Submission? recorded=null)
        {
            await using var db = Open();
            var appointments=await db.Appointments.AsNoTracking().Where(x=>x.OrgId==shop.Org).ToListAsync();
            var audit=await db.BookingAuditLogs.AsNoTracking().Where(x=>x.OrgId==shop.Org).ToListAsync();
            var submissions=await db.PortalBookingSubmissions.AsNoTracking().Where(x=>x.OrgId==shop.Org).ToListAsync();
            Assert.Equal(expected,appointments.Count);Assert.Equal(expected,audit.Count);Assert.Equal(expected,submissions.Count);
            Assert.Equal(0,await db.NotificationQueueItems.CountAsync(x=>x.OrgId==shop.Org));
            Assert.Equal(expected,submissions.Select(x=>x.NonceSha256).Distinct().Count());
            Assert.Equal(expected,submissions.Select(x=>x.ProofSha256).Distinct().Count());
            foreach(var row in submissions)
            {
                Assert.Matches("^[A-F0-9]{64}$",row.NonceSha256);
                Assert.Matches("^[A-F0-9]{64}$",row.ProofSha256);
                var appointment=Assert.Single(appointments.Where(a=>a.Code==row.AppointmentCode));
                Assert.Equal(row.RequestedAt,appointment.PreferredAt);
                Assert.Equal(ApptStatus.Requested,appointment.Status);
                var log=Assert.Single(audit.Where(a=>a.EntityCode==row.AppointmentCode));
                Assert.Equal("Book",log.Action);Assert.Equal("Requested",log.ToStatus);
            }
            Assert.Equal(expected,submissions.Select(x=>x.AppointmentCode).Distinct().Count());
            if(recorded is not null)
            {
                var row=Assert.Single(submissions.Where(x=>x.AppointmentCode==recorded.Code));
                Assert.Equal(recorded.RequestedAt,row.RequestedAt);Assert.Equal("Requested",recorded.SubmittedStatus);
            }
        }
        // First transaction actually reaches the native SaveChanges interceptor (it holds
        // the Org lock and has passed preflight); only then start the competing connection.
        async Task<(PortalBookingAtomicReceiptService.Outcome First,PortalBookingAtomicReceiptService.Outcome Second)> HeldOverlap(
            Shop firstShop,BookDto firstDraft,string firstProof,Shop secondShop,BookDto secondDraft,string secondProof)
        {
            var hold=new PauseBeforeNativeSave();
            var first=Submit(firstShop,firstDraft,firstProof,hold);
            PortalBookingAtomicReceiptService.Outcome second;
            try
            {
                await hold.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
                second=await Submit(secondShop,secondDraft,secondProof).WaitAsync(TimeSpan.FromSeconds(15));
                await Verify(firstShop,0);
            }
            finally { hold.Release.TrySetResult(true); }
            return(await first,second);
        }
        // Alias FIRST (before any valid submission). An unpadded canonical round trip is
        // mandatory; if a decoder accepts a different unused trailing bit, the service still rejects it.
        var replayShop = await NewShop(); var draft = Draft(); var proof = await Issue(replayShop,draft);
        await Verify(replayShop,0);
        Assert.Equal("denied",(await Submit(replayShop,draft,proof+"=")).State);
        const string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
        if(proof.Length%4 is 2 or 3)
        {
            var aliasBits=proof[..^1]+alphabet[alphabet.IndexOf(proof[^1])^1];
            Assert.NotEqual(proof,aliasBits);
            // Some decoders accept nonzero unused trailing bits. If accepted, these are
            // the same raw ciphertext bytes, still not the exact canonical proof.
            byte[]? aliasBytes=null;
            try { aliasBytes=WebEncoders.Base64UrlDecode(aliasBits); }
            catch(FormatException) { }
            catch(ArgumentException) { }
            if(aliasBytes is not null)Assert.Equal(WebEncoders.Base64UrlDecode(proof),aliasBytes);
            Assert.Equal("denied",(await Submit(replayShop,draft,aliasBits)).State);
            Assert.Equal("unknown",(await Read(replayShop,aliasBits)).State);
        }
        await Verify(replayShop,0);
        var replayOverlap=await HeldOverlap(replayShop,draft,proof,replayShop,draft,proof);
        Assert.Equal("submitted",replayOverlap.First.State);Assert.NotNull(replayOverlap.First.Recorded);
        Assert.Equal("unknown",replayOverlap.Second.State);Assert.Null(replayOverlap.Second.Recorded);
        var recovered = await Read(replayShop,proof,new EphemeralDataProtectionProvider());
        Assert.Equal("submitted",recovered.State); Assert.Equal("Requested",recovered.Recorded!.SubmittedStatus);
        Assert.Equal(draft.PreferredAt,recovered.Recorded.RequestedAt);
        Assert.Equal(replayOverlap.First.Recorded,recovered.Recorded);

        // Start two further exact replays only after both independent contexts have opened
        // their own connections. Every acknowledged success must equal the one durable code.
        var bothReady=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var go=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int readyCount=0;
        async Task<PortalBookingAtomicReceiptService.Outcome> ConcurrentReplay()
        {
            await using var db=Open();await db.Database.OpenConnectionAsync();
            if(Interlocked.Increment(ref readyCount)==2)bothReady.TrySetResult(true);
            await go.Task.WaitAsync(TimeSpan.FromSeconds(15));
            return await Service(db,replayShop).SubmitAsync(draft with{PortalScopeReceipt=proof},replayShop.Key,1);
        }
        var replayOne=ConcurrentReplay();var replayTwo=ConcurrentReplay();
        try {await bothReady.Task.WaitAsync(TimeSpan.FromSeconds(15));}
        finally{go.TrySetResult(true);}
        var replies=await Task.WhenAll(replayOne,replayTwo);
        Assert.Contains(replies,r=>r.State=="submitted");
        Assert.All(replies,r=>
        {
            Assert.Contains(r.State,new[]{"submitted","unknown"});
            if(r.State=="submitted")Assert.Equal(recovered.Recorded,r.Recorded);else Assert.Null(r.Recorded);
        });
        Assert.Null((await Submit(replayShop,draft with { Note="SYN CHANGED" },proof)).Recorded);
        await Verify(replayShop,1,recovered.Recorded);

        // Different raw token, same protected nonce: no second mutation, no read by alias.
        var protector=dp.CreateProtector(PortalBookingAtomicReceiptService.Purpose).ToTimeLimitedDataProtector();
        var alias=protector.Protect(protector.Unprotect(proof,out _),TimeSpan.FromSeconds(120));
        Assert.NotEqual(proof,alias); Assert.Null((await Submit(replayShop,draft,alias)).Recorded);
        Assert.Equal("unknown",(await Read(replayShop,alias)).State);
        var other = await NewShop();
        Assert.Equal("unknown",(await Read(other,proof)).State);
        await Verify(replayShop,1); await Verify(other,0);

        // Nonblocking transaction lock is shared across overlapping public intervals/services within
        // the Org. Hold it on a separate connection; a competing caller must not claim rejection
        // of the other attempt, must not block indefinitely, must not save.
        var pooled = await NewShop();var a = Draft("A",9);var b = Draft("B",10);
        var pa = await Issue(pooled,a);var pb = await Issue(pooled,b);
        await using (var blocker = Open())
        {
            await using var tx = await blocker.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            await using var cmd = blocker.Database.GetDbConnection().CreateCommand();
            cmd.Transaction = tx.GetDbTransaction();
            cmd.CommandText = "SELECT pg_try_advisory_xact_lock(@key)";
            var p = cmd.CreateParameter();p.ParameterName="key";p.DbType=DbType.Int64;
            p.Value=PortalBookingAtomicReceiptService.OrgLockKey(pooled.Org);cmd.Parameters.Add(p);
            Assert.True(await cmd.ExecuteScalarAsync() is true);
            Assert.Equal("unknown",(await Submit(pooled,a,pa)).State);
            await Verify(pooled,0);
            await tx.RollbackAsync(); // transaction owned by this isolated test, no data saved
        }
        var competing=await HeldOverlap(pooled,a,pa,pooled,b,pb);
        Assert.Equal("submitted",competing.First.State);Assert.Equal("unknown",competing.Second.State);
        Assert.Null(competing.Second.Recorded);
        var full=await Submit(pooled,b,pb);Assert.Equal("denied",full.State);
        Assert.Equal("availability-recheck",full.Reason);Assert.Null(full.Recorded);
        await Verify(pooled,1,competing.First.Recorded); // native public availability currently counts Requested; NOT a reservation/global management invariant

        var independentA = await NewShop(); var independentB = await NewShop();
        var ia = await Issue(independentA,draft); var ib = await Issue(independentB,draft);
        var separated=await HeldOverlap(independentA,draft,ia,independentB,draft,ib);
        Assert.Equal("submitted",separated.First.State);Assert.Equal("submitted",separated.Second.State);
        Assert.Equal(separated.First.Recorded,(await Read(independentA,ia)).Recorded);
        Assert.Equal(separated.Second.Recorded,(await Read(independentB,ib)).Recorded);
        await Verify(independentA,1,separated.First.Recorded);await Verify(independentB,1,separated.Second.Recorded);

        // A concurrent auth-row change must not permit the former credential to submit while
        // the newer value is pending; scoped FOR SHARE NOWAIT fails closed without blocking.
        var rotating=await NewShop();var rotationProof=await Issue(rotating,draft);
        await using(var db=Open())
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var org=await db.Orgs.SingleAsync(x=>x.Id==rotating.Org);
            org.ApiKey="SYN-ROTATION-FIRST";await db.SaveChangesAsync();
            Assert.Equal("unknown",(await Submit(rotating,draft,rotationProof)).State);
            await Verify(rotating,0);
            await tx.RollbackAsync();
        }
        Assert.Equal("submitted",(await Submit(rotating,draft,rotationProof)).State);
        await using(var db=Open())
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var org=await db.Orgs.SingleAsync(x=>x.Id==rotating.Org);
            org.ApiKey="SYN-ROTATION-DONE";await db.SaveChangesAsync();
            // Old key still appears in committed visibility, but the auth row lock is busy.
            Assert.Equal("unknown",(await Read(rotating,rotationProof)).State);
            await tx.CommitAsync();
        }
        Assert.Equal("unknown",(await Read(rotating,rotationProof)).State);
        Assert.Equal("unknown",(await Read(rotating with {Key="SYN-ROTATION-DONE"},rotationProof)).State);
        await Verify(rotating,1);

        // Fault between native SaveChanges and durable outcome: rollback entire local transaction.
        var fail = await NewShop();var failProof=await Issue(fail,draft);
        Assert.Equal("unknown",(await Submit(fail,draft,failProof,new FailBeforeReceiptSave())).State);
        await Verify(fail,0); Assert.Equal("unknown",(await Read(fail,failProof)).State);

        // Simulate an exception *after* DB commit, ambiguous to caller: never label no-write.
        var lost = await NewShop();var lostProof=await Issue(lost,draft);
        Assert.Equal("unknown",(await Submit(lost,draft,lostProof,new LoseCommitReply())).State);
        var lostRecorded=await Read(lost,lostProof);Assert.Equal("submitted",lostRecorded.State);
        await Verify(lost,1,lostRecorded.Recorded);

        // Create a short-lived exact protocol envelope using only the isolated synthetic DP provider.
        // Exercise actual DP expiry separately from past recorded proof lookup.
        var expShop = await NewShop();string expProof;DateTimeOffset expiry;
        await using(var db=Open())
        {
            var selected=await new BookingService(db,Tenant(expShop)).PreparePortalAsync(draft);
            Assert.NotNull(selected);
            expiry=DateTimeOffset.UtcNow.AddSeconds(10);
            expProof=protector.Protect(JsonSerializer.Serialize(new { version=2,orgId=expShop.Org,
                nonce=RandomNumberGenerator.GetBytes(32),keyDigest=SHA256.HashData(Encoding.UTF8.GetBytes(expShop.Key)),
                intentDigest=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(draft with { PortalScopeReceipt=null },Web)),
                selection=selected },Web),expiry);
        }
        Assert.Equal("submitted",(await Submit(expShop,draft,expProof)).State);
        var remaining=expiry-DateTimeOffset.UtcNow+TimeSpan.FromMilliseconds(150);
        if(remaining>TimeSpan.Zero) await Task.Delay(remaining);
        Assert.ThrowsAny<CryptographicException>(()=>protector.Unprotect(expProof,out _));
        Assert.Equal("submitted",(await Read(expShop,expProof,new EphemeralDataProtectionProvider())).State);
        await Verify(expShop,1);

        // Artificially age this synthetic record only to exercise the disclosure TTL, not a
        // production update/deletion. Retain its uniqueness tombstone; no further booking.
        await using(var db=Open())
        {
            var row=await db.PortalBookingSubmissions.SingleAsync(x=>x.OrgId==expShop.Org);
            row.RecordedAtUtc=DateTimeOffset.UtcNow.AddHours(-25);row.ReconcileUntilUtc=row.RecordedAtUtc.AddHours(24);
            await db.SaveChangesAsync();
        }
        Assert.Equal("unknown",(await Read(expShop,expProof)).State);
        Assert.Null((await Submit(expShop,draft,expProof)).Recorded);
        await Verify(expShop,1);

        // All schema-negative controls below are transactional and rolled back on the same
        // explicitly blank, disposable PG fixture already verified above. No DROP, no live DDL.
        // A valid replacement and a final original probe must both be true, so an arbitrary
        // SQL error cannot make every negative control look like a pass.
        const string receiptRename="ALTER TABLE public.\"PortalBookingSubmissions\" RENAME TO \"zztest_saved_receipts\";";
        const string receiptCols="""
            "OrgId" uuid NOT NULL,
            "NonceSha256" varchar(64) NOT NULL,
            "ProofSha256" varchar(64) NOT NULL,
            "KeyDigest" bytea NOT NULL,
            "IntentDigest" bytea NOT NULL,
            "AppointmentCode" varchar(32) NOT NULL,
            "RequestedAt" timestamp without time zone NOT NULL,
            "RecordedAtUtc" timestamp with time zone NOT NULL,
            "ReconcileUntilUtc" timestamp with time zone NOT NULL
            """;
        const string pk=", PRIMARY KEY (\"OrgId\",\"NonceSha256\")";
        const string unique=", UNIQUE (\"OrgId\",\"ProofSha256\")";
        string ReceiptReplacement(string cols,string keys,bool unlogged=false) =>
            receiptRename+"CREATE "+(unlogged?"UNLOGGED ":"")+"TABLE public.\"PortalBookingSubmissions\" ("+cols+keys+");";

        async Task ProbeDdl(string ddl,bool expected=false)
        {
            await using var db=Open();
            var svc=Service(db,new Shop(Guid.Empty,"SYN"));
            Assert.True(await svc.IsStorageReadyAsync());
            await using var tx=await db.Database.BeginTransactionAsync();
            try
            {
                // Static test-only DDL fragments and names above; not available via a route.
                await db.Database.ExecuteSqlRawAsync(ddl);
                Assert.Equal(expected,await svc.IsStorageReadyAsync());
            }
            finally{await tx.RollbackAsync();}
            // Query in a fresh context: no persistent changes or stale EF transaction.
            await using var after=Open();Assert.True(await Service(after,new Shop(Guid.Empty,"SYN")).IsStorageReadyAsync());
        }
        await ProbeDdl(ReceiptReplacement(receiptCols,pk+unique),true);
        await ProbeDdl(receiptRename); // missing relation
        await ProbeDdl(ReceiptReplacement(receiptCols,unique)); // missing PK
        await ProbeDdl(ReceiptReplacement(receiptCols,", PRIMARY KEY (\"NonceSha256\",\"OrgId\")"+unique));
        await ProbeDdl(ReceiptReplacement(receiptCols,pk)); // missing unique proof
        await ProbeDdl(ReceiptReplacement(receiptCols,pk+", UNIQUE (\"OrgId\",\"ProofSha256\",\"NonceSha256\")"));
        await ProbeDdl(ReceiptReplacement(receiptCols.Replace("\"IntentDigest\" bytea NOT NULL,",""),pk+unique));
        await ProbeDdl(ReceiptReplacement(receiptCols.Replace("\"KeyDigest\" bytea NOT NULL","\"KeyDigest\" bytea"),pk+unique));
        await ProbeDdl(ReceiptReplacement(receiptCols.Replace("\"ProofSha256\" varchar(64)","\"ProofSha256\" varchar(63)"),pk+unique));
        await ProbeDdl(ReceiptReplacement(receiptCols.Replace("\"RequestedAt\" timestamp without time zone","\"RequestedAt\" timestamp with time zone"),pk+unique));
        await ProbeDdl(ReceiptReplacement(receiptCols+", \"WrongExtra\" text NOT NULL",pk+unique));
        await ProbeDdl(ReceiptReplacement(receiptCols,pk+unique,true)); // unlogged cannot preserve dedup on crash

        const string orgRename="ALTER TABLE public.\"Orgs\" RENAME TO \"zztest_saved_orgs\";";
        const string orgCreate="CREATE TABLE public.\"Orgs\" (\"Id\" uuid PRIMARY KEY, \"ApiKey\" text NOT NULL);";
        await ProbeDdl(orgRename+orgCreate); // unique index missing
        await ProbeDdl(orgRename+orgCreate+"CREATE INDEX \"zztest_key_nonunique\" ON public.\"Orgs\" (\"ApiKey\");");
        await ProbeDdl(orgRename+orgCreate+"CREATE UNIQUE INDEX \"zztest_key_partial\" ON public.\"Orgs\" (\"ApiKey\") WHERE \"ApiKey\" <> '';");
        await ProbeDdl(orgRename+orgCreate.Replace("text NOT NULL","text")+"CREATE UNIQUE INDEX \"zztest_key_nullable\" ON public.\"Orgs\" (\"ApiKey\");");

        await ProbeDdl(orgRename+"CREATE UNLOGGED TABLE public.\"Orgs\" (LIKE public.\"zztest_saved_orgs\" INCLUDING ALL);");
        await ProbeDdl("ALTER TABLE public.\"Appointments\" RENAME TO \"zztest_saved_appts\";CREATE UNLOGGED TABLE public.\"Appointments\" (LIKE public.\"zztest_saved_appts\" INCLUDING ALL);");
        await ProbeDdl("ALTER TABLE public.\"BookingAuditLogs\" RENAME TO \"zztest_saved_audit\";CREATE UNLOGGED TABLE public.\"BookingAuditLogs\" (LIKE public.\"zztest_saved_audit\" INCLUDING ALL);");
        await ProbeDdl("CREATE TEMP TABLE \"PortalBookingSubmissions\" (LIKE public.\"PortalBookingSubmissions\" INCLUDING ALL);");
        await ProbeDdl("SET LOCAL search_path TO pg_catalog,public;");
        await Verify(replayShop,1,recovered.Recorded); // DDL negative controls rolled back
    }

    private sealed class PauseBeforeNativeSave : SaveChangesInterceptor
    {
        public TaskCompletionSource<bool> Entered {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Release {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result,CancellationToken cancellationToken=default)
        {
            if(eventData.Context?.ChangeTracker.Entries<Appointment>().Any(x=>x.State==EntityState.Added)==true)
            {
                Entered.TrySetResult(true);
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(20),cancellationToken);
            }
            return await base.SavingChangesAsync(eventData,result,cancellationToken);
        }
    }

    private sealed class FailBeforeReceiptSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result,CancellationToken cancellationToken=default)
        {
            if(eventData.Context?.ChangeTracker.Entries<PortalBookingSubmission>().Any(x=>x.State==EntityState.Added)==true)
                throw new InvalidOperationException("SYN receipt fault");
            return base.SavingChangesAsync(eventData,result,cancellationToken);
        }
    }
    private sealed class LoseCommitReply : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction,TransactionEndEventData eventData,
            CancellationToken cancellationToken=default) => Task.FromException(new InvalidOperationException("SYN commit reply lost"));
    }
}
