using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MiniBooking.Data;
using MiniBooking.Models;

namespace MiniBooking.Services;

// PROSPECTIVE, UNREGISTERED, LOCAL REVIEW ONLY. No HTTP route or production schema change.
// A submitted request is Requested, NOT confirmed or reserved. The non-blocking Org lock
// only serializes this public protocol. It does not constrain any legacy management writer.
public sealed class PortalBookingAtomicReceiptService(IDataProtectionProvider protection,
    AppDbContext db, ITenantContext tenant)
{
    public const string Purpose = "MiniBooking.PortalBookingIntent.v2";
    public const int LifetimeSeconds = 120;
    public const int ReconcileHours = 24;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private BookingService Native => new(db, tenant); // exactly the same scoped DbContext and transaction
    private sealed record Scope(int Version, Guid OrgId, byte[] Nonce, byte[] KeyDigest, byte[] IntentDigest,
        PortalBookingSelection Selection);

    // A result describes only this protocol's historical submission, NOT live appointment status.
    public sealed record Submission(string Code, DateTime RequestedAt, string SubmittedStatus);
    public sealed record Outcome(string State, string? Reason = null, string? Receipt = null,
        int? Version = null, int? ExpiresInSeconds = null, Submission? Recorded = null);
    private static Outcome Unknown() => new("unknown", "reconcile-or-contact-staff");
    private static Outcome Denied(string reason) => new("denied", reason);
    private static bool HasProof(string? proof)
    {
        if (proof is not { Length: > 0 and <= 8192 } ||
            proof.Any(c => !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_')))
            return false;
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(proof);
            return bytes.Length > 0 && string.Equals(WebEncoders.Base64UrlEncode(bytes), proof, StringComparison.Ordinal);
        }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
    }
    private static byte[] Digest(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes);
    private static byte[] Intent(BookDto draft) =>
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(draft with { PortalScopeReceipt = null }, Web));
    private static bool Same(byte[]? stored, byte[] expected) =>
        stored is { Length: 32 } && expected.Length == 32 &&
        CryptographicOperations.FixedTimeEquals(stored, expected);
    private static string NonceHash(byte[] bytes) => Hex(SHA256.HashData(bytes));
    private static string ProofHash(string proof) => Hex(Digest(proof));
    private ITimeLimitedDataProtector Protector() => protection.CreateProtector(Purpose).ToTimeLimitedDataProtector();
    private bool IsMatchedProvider => db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL";
    private bool CleanContext => !db.ChangeTracker.HasChanges();
    private bool SameOrg(Guid org) => org != Guid.Empty && tenant.OrgId == org;

    // Actual PG constraints (not just EF metadata or /health). Both keys must be validated,
    // nondeferrable, have usable unique backing indexes and contain exactly the expected columns.
    // The fixed quoted table lookup follows the same search_path as the EF DbSet.
    private const string PkReadySql = """
        WITH expected_tables(name) AS (
          VALUES ('PortalBookingSubmissions'), ('Orgs'), ('Appointments'), ('BookingAuditLogs')
        ), expected_receipt(name, sqltype) AS (
          VALUES ('OrgId','uuid'),
                 ('NonceSha256','character varying(64)'),
                 ('ProofSha256','character varying(64)'),
                 ('KeyDigest','bytea'),
                 ('IntentDigest','bytea'),
                 ('AppointmentCode','character varying(32)'),
                 ('RequestedAt','timestamp without time zone'),
                 ('RecordedAtUtc','timestamp with time zone'),
                 ('ReconcileUntilUtc','timestamp with time zone')
        ), expected_core(tab, name, sqltype, is_required) AS (
          VALUES ('Orgs','Id','uuid',true),
                 ('Orgs','ApiKey','text',true),
                 ('Appointments','OrgId','uuid',true),
                 ('Appointments','Code','text',true),
                 ('Appointments','PreferredAt','timestamp without time zone',true),
                 ('Appointments','Status','integer',true),
                 ('BookingAuditLogs','OrgId','uuid',true),
                 ('BookingAuditLogs','EntityCode','text',true),
                 ('BookingAuditLogs','Action','text',true),
                 ('BookingAuditLogs','ToStatus','text',false)
        ), actual AS (
          SELECT t.relname::text AS tab, a.attname::text AS name,
                 pg_catalog.format_type(a.atttypid,a.atttypmod) AS sqltype,
                 a.attnotnull AS is_required, a.attgenerated AS generated_kind, a.attidentity AS identity_kind
          FROM pg_catalog.pg_class t
          JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace AND n.nspname='public'
          JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum>0 AND NOT a.attisdropped
          WHERE t.relname::text IN (SELECT name FROM expected_tables)
            AND t.relkind='r' AND t.relpersistence='p'
        ), keys AS (
          SELECT c.contype, array_agg(a.attname::text ORDER BY k.ord) AS names
          FROM pg_catalog.pg_constraint c
          JOIN pg_catalog.pg_class t ON t.oid = c.conrelid AND t.relkind = 'r' AND t.relpersistence='p'
          JOIN pg_catalog.pg_index i ON i.indexrelid = c.conindid
          CROSS JOIN LATERAL unnest(c.conkey) WITH ORDINALITY AS k(attnum,ord)
          JOIN pg_catalog.pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.attnum
          WHERE c.conrelid = to_regclass('public."PortalBookingSubmissions"')
            AND c.contype IN ('p','u') AND c.convalidated AND NOT c.condeferrable
            AND i.indisvalid AND i.indisready AND i.indisunique AND i.indislive
          GROUP BY c.oid,c.contype
          HAVING bool_and(a.attnotnull)
        )
        SELECT current_schema()='public' AND current_schemas(false)=ARRAY['public']::name[]
           AND NOT EXISTS (
               SELECT 1 FROM expected_tables e
               WHERE NOT EXISTS (
                   SELECT 1 FROM pg_catalog.pg_class t
                   JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace AND n.nspname='public'
                   WHERE t.relname::text=e.name AND t.relkind='r' AND t.relpersistence='p'
                     AND t.oid=to_regclass(pg_catalog.quote_ident(e.name))
               )
           )
           AND (SELECT count(*) FROM actual WHERE tab='PortalBookingSubmissions')=9
           AND NOT EXISTS (
               SELECT 1 FROM expected_receipt e
               WHERE NOT EXISTS (SELECT 1 FROM actual a WHERE a.tab='PortalBookingSubmissions'
                   AND a.name=e.name AND a.sqltype=e.sqltype AND a.is_required
                   AND a.generated_kind='' AND a.identity_kind='')
           )
           AND NOT EXISTS (
               SELECT 1 FROM expected_core e
               WHERE NOT EXISTS (SELECT 1 FROM actual a WHERE a.tab=e.tab AND a.name=e.name
                   AND a.sqltype=e.sqltype AND a.is_required=e.is_required)
           )
           AND EXISTS (SELECT 1 FROM keys WHERE contype='p' AND names=ARRAY['OrgId','NonceSha256']::text[])
           AND EXISTS (SELECT 1 FROM keys WHERE contype='u' AND names=ARRAY['OrgId','ProofSha256']::text[])
           AND EXISTS (
               SELECT 1 FROM pg_catalog.pg_index i
               JOIN pg_catalog.pg_class t ON t.oid=i.indrelid AND t.relkind='r' AND t.relpersistence='p'
               JOIN pg_catalog.pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=i.indkey[0]
               WHERE i.indrelid=to_regclass('public."Orgs"') AND a.attname='ApiKey' AND a.attnotnull
                 AND i.indisunique AND i.indisvalid AND i.indisready AND i.indislive AND i.indimmediate
                 AND i.indnkeyatts=1 AND i.indnatts=1 AND i.indpred IS NULL AND i.indexprs IS NULL
           )
           AND EXISTS (
               SELECT 1 FROM pg_catalog.pg_index i
               JOIN pg_catalog.pg_attribute a0 ON a0.attrelid=i.indrelid AND a0.attnum=i.indkey[0]
               JOIN pg_catalog.pg_attribute a1 ON a1.attrelid=i.indrelid AND a1.attnum=i.indkey[1]
               WHERE i.indrelid=to_regclass('public."Appointments"')
                 AND a0.attname='OrgId' AND a1.attname='Code'
                 AND i.indisunique AND i.indisvalid AND i.indisready AND i.indislive AND i.indimmediate
                 AND i.indnkeyatts=2 AND i.indnatts=2 AND i.indpred IS NULL AND i.indexprs IS NULL
           )
           AND EXISTS (
               SELECT 1 FROM pg_catalog.pg_constraint c
               JOIN pg_catalog.pg_index i ON i.indexrelid=c.conindid
               JOIN pg_catalog.pg_attribute a ON a.attrelid=c.conrelid AND a.attname='Id'
               WHERE c.conrelid=to_regclass('public."Orgs"') AND c.contype='p'
                 AND c.conkey=ARRAY[a.attnum]::smallint[] AND c.convalidated AND NOT c.condeferrable
                 AND i.indisunique AND i.indisvalid AND i.indisready AND i.indislive AND i.indimmediate
           )
        """;

    private async Task<bool> SchemaReadyAsync(CancellationToken ct)
    {
        if (!IsMatchedProvider) return false;
        var connection = db.Database.GetDbConnection();
        var openHere = connection.State == ConnectionState.Closed;
        if (openHere) await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandTimeout = 3;
            cmd.CommandText = PkReadySql;
            return await cmd.ExecuteScalarAsync(ct) is true;
        }
        finally { if (openHere) await db.Database.CloseConnectionAsync(); }
    }

    // Internal application-readiness probe for a separately reviewed future gate/fixture only;
    // do not map this service/probe to HTTP. Returns no schema details.
    public async Task<bool> IsStorageReadyAsync(CancellationToken ct=default)
    {
        try { return await SchemaReadyAsync(ct); }
        catch (Exception) { return false; }
    }

    // Do not key by service, hour or calendar date: the native portal projection subtracts
    // *all* overlapping unassigned requests in one dealer; catalog changes may cross dealers.
    // A 64-bit key collision only causes extra contention, never another Org's access.
    public static long OrgLockKey(Guid org) => BinaryPrimitives.ReadInt64BigEndian(
        Digest("MiniBooking.PortalBookingIntent.v2:" + org.ToString("D")));

    private async Task<bool> TryOrgLockAsync(Guid org, CancellationToken ct)
    {
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        cmd.CommandText = "SELECT pg_try_advisory_xact_lock(@lock_key)";
        cmd.CommandTimeout = 3;
        var p = cmd.CreateParameter(); p.ParameterName = "lock_key"; p.DbType = DbType.Int64; p.Value = OrgLockKey(org);
        cmd.Parameters.Add(p);
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    // Preserve the exact authenticated Org/key row through submission. NOWAIT on this one
    // row prevents hanging behind concurrent key rotation; there is no table-wide lock.
    private async Task<bool> LockOrgIdentityAsync(Guid org, CancellationToken ct)
    {
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        cmd.CommandText = "SELECT \"Id\" FROM \"Orgs\" WHERE \"Id\" = @org_id FOR SHARE NOWAIT";
        cmd.CommandTimeout = 3;
        var p = cmd.CreateParameter(); p.ParameterName = "org_id"; p.DbType = DbType.Guid; p.Value = org;
        cmd.Parameters.Add(p);
        return await cmd.ExecuteScalarAsync(ct) is Guid id && id == org;
    }

    private bool Readable(PortalBookingSubmission row, string key, DateTimeOffset now) =>
        Same(row.KeyDigest, Digest(key)) &&
        row.RecordedAtUtc <= now && now <= row.ReconcileUntilUtc &&
        row.ReconcileUntilUtc == row.RecordedAtUtc.AddHours(ReconcileHours) &&
        row.AppointmentCode.Length == 18 && row.AppointmentCode.StartsWith("AP", StringComparison.Ordinal) &&
        row.AppointmentCode.Skip(2).All(c => c is >= '0' and <= '9');

    private static Outcome Recorded(PortalBookingSubmission row) =>
        new("submitted", Recorded: new(row.AppointmentCode, row.RequestedAt, "Requested"));

    private Task<PortalBookingSubmission?> FindProofAsync(Guid org, string proofHash, CancellationToken ct) =>
        db.PortalBookingSubmissions.AsNoTracking().SingleOrDefaultAsync(x =>
            x.OrgId == org && x.ProofSha256 == proofHash, ct);

    public async Task<Outcome> PreviewAsync(BookDto draft, string? key, int headerCount, CancellationToken ct = default)
    {
        try
        {
            if (!IsMatchedProvider || db.Database.CurrentTransaction is not null || !CleanContext) return Unknown();
            var org = tenant.OrgId;
            if (draft is null || draft.PortalScopeReceipt is not null || RequestGuard.Check(draft) is not null ||
                !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount) || !SameOrg(org))
                return Denied("scope-recheck");
            if (!await SchemaReadyAsync(ct)) return Unknown();
            var selection = await Native.PreparePortalAsync(draft);
            if (selection is null) return Denied("availability-recheck");
            if (!SameOrg(org) || !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount) || !SameOrg(org)) return Unknown();
            var scope = new Scope(2, org, RandomNumberGenerator.GetBytes(32), Digest(key!), Intent(draft), selection);
            var proof = Protector().Protect(JsonSerializer.Serialize(scope, Web), TimeSpan.FromSeconds(LifetimeSeconds));
            return HasProof(proof) && SameOrg(org) ?
                new("preview", Receipt: proof, Version: 2, ExpiresInSeconds: LifetimeSeconds) : Unknown();
        }
        catch (Exception) { return Unknown(); } // no receipt, key, request or exception logging
    }

    public async Task<Outcome> SubmitAsync(BookDto draft, string? key, int headerCount, CancellationToken ct = default)
    {
        var touched = false;
        var committed = false;
        try
        {
            if (!IsMatchedProvider || db.Database.CurrentTransaction is not null || !CleanContext) return Unknown();
            var org = tenant.OrgId;
            if (draft is null || !HasProof(draft.PortalScopeReceipt) || RequestGuard.Check(draft) is not null ||
                !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount) || !SameOrg(org))
                return Denied("scope-recheck"); // says nothing about any previous attempt
            var proof = draft.PortalScopeReceipt!;
            var proofHash = ProofHash(proof);
            var intent = Intent(draft);

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            if (!await TryOrgLockAsync(org, ct)) return Unknown(); // other attempt may commit; never auto-retry
            if (!await SchemaReadyAsync(ct) || !await LockOrgIdentityAsync(org, ct)) return Unknown();
            if (!SameOrg(org) || !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount)) return Unknown();

            // Check the durable exact token first, independently of DP expiry/key-ring rotation.
            // A mismatched draft/key or expired reconciliation window never exposes the recorded code.
            var previous = await FindProofAsync(org, proofHash, ct);
            if (previous is not null)
                return Readable(previous, key!, DateTimeOffset.UtcNow) && Same(previous.IntentDigest, intent)
                    ? Recorded(previous) : Unknown();

            Scope? scope;
            DateTimeOffset expires;
            try
            {
                scope = JsonSerializer.Deserialize<Scope>(Protector().Unprotect(proof, out expires), Web);
            }
            catch (Exception e) when (e is CryptographicException or JsonException or ArgumentException or FormatException)
            { return Denied("scope-recheck"); }
            if (expires <= DateTimeOffset.UtcNow || scope is null || scope.Version != 2 || scope.OrgId != org ||
                scope.Nonce is not { Length: 32 } || !Same(scope.KeyDigest, Digest(key!)) || !Same(scope.IntentDigest, intent) ||
                scope.Selection is null || scope.Selection.DealerId <= 0 || scope.Selection.ServiceId <= 0)
                return Denied("scope-recheck");

            var nonceHash = NonceHash(scope.Nonce);
            // Alternate encodings/reprotections may decrypt to the same nonce. Never turn one
            // confirmed intent into another row. Only the exact original proof may read its result.
            if (await db.PortalBookingSubmissions.AsNoTracking().AnyAsync(x =>
                    x.OrgId == org && x.NonceSha256 == nonceHash, ct)) return Unknown();
            var cleared = draft with { PortalScopeReceipt = null };
            var selected = await Native.PreparePortalAsync(cleared);
            if (selected is null || selected != scope.Selection) return Denied("availability-recheck");
            if (!SameOrg(org) || !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount) || !SameOrg(org) || expires <= DateTimeOffset.UtcNow)
                return Denied("scope-recheck");
            ct.ThrowIfCancellationRequested();

            touched = true;
            var native = JsonSerializer.SerializeToElement(await Native.BookAsync(cleared), Web);
            var code = native.GetProperty("code").GetString() ?? throw new InvalidOperationException("No submission result");
            // Native BookAsync saved Requested + audit using OUR transaction; verify the actual row.
            var appt = await db.Appointments.AsNoTracking().SingleAsync(x => x.OrgId == org && x.Code == code, ct);
            if (appt.Status != ApptStatus.Requested || appt.PreferredAt != cleared.PreferredAt ||
                appt.DealerCode != selected.Dealer || appt.ServiceCode != selected.ServiceCode || !SameOrg(org))
                throw new InvalidOperationException("Native submission mismatch");
            var recorded = DateTimeOffset.UtcNow;
            var durable = new PortalBookingSubmission
            {
                OrgId = org, NonceSha256 = nonceHash, ProofSha256 = proofHash,
                KeyDigest = Digest(key!), IntentDigest = intent, AppointmentCode = code,
                RequestedAt = appt.PreferredAt, RecordedAtUtc = recorded, ReconcileUntilUtc = recorded.AddHours(ReconcileHours)
            };
            if (!Readable(durable, key!, recorded)) throw new InvalidOperationException("Invalid native correlation");
            db.PortalBookingSubmissions.Add(durable);
            await db.SaveChangesAsync(ct);
            // All durable relation reads/writes now hold ordinary PG relation locks until
            // commit. Recheck after actual touch, not just the preflight catalog snapshot.
            if (!await SchemaReadyAsync(ct)) throw new InvalidOperationException("Durable storage changed");
            await tx.CommitAsync(ct);
            committed = true;
            return Recorded(durable);
        }
        catch (Exception) { return Unknown(); } // ambiguous commit, unique/deadlock/error: do not imply no-write
        finally
        {
            // If SaveChanges succeeded but the transaction rolled back (or commitment is ambiguous),
            // do not leave dirty tracked state that a later use of this scoped context could persist.
            if (touched && !committed) db.ChangeTracker.Clear();
        }
    }

    // READ ONLY; no decrypt, extension of expiry or writes. Use a proof in protected
    // request data, NEVER a URL/log/browser persistent store. Missing proof = unknown/hold.
    public async Task<Outcome> ReconcileAsync(string? proof, string? key, int headerCount, CancellationToken ct = default)
    {
        try
        {
            if (!IsMatchedProvider || db.Database.CurrentTransaction is not null || !CleanContext) return Unknown();
            var org = tenant.OrgId;
            if (!HasProof(proof) || !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount) ||
                !SameOrg(org)) return Unknown();
            // No durable write; temporary scoped auth-row read lock only. Pending key
            // rotation is unknown/hold rather than disclosing using the last committed key.
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
            if (!await SchemaReadyAsync(ct) || !await LockOrgIdentityAsync(org,ct) ||
                !SameOrg(org) || !await PortalReadScope.MatchesAsync(db,tenant,key,headerCount)) return Unknown();
            var row = await FindProofAsync(org, ProofHash(proof!), ct);
            if (row is null || !SameOrg(org) || !await PortalReadScope.MatchesAsync(db, tenant, key, headerCount) ||
                !SameOrg(org) || !Readable(row, key!, DateTimeOffset.UtcNow) ||
                !await SchemaReadyAsync(ct)) return Unknown();
            return Recorded(row);
        }
        catch (Exception) { return Unknown(); }
    }
}
