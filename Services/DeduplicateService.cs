using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;

namespace MiniBooking.Services;

public sealed record MergeCustomersDto(
    long SurvivorId,
    List<long> DuplicateIds,
    Dictionary<string, string?>? FieldOverrides = null,
    string? MergedBy = null);

public sealed record EnrichCustomerDto(
    string? Source = null,
    bool UpgradeTierIfEligible = true);

public sealed record DuplicateMemberDto(
    long Id,
    string CustomerCode,
    string FullName,
    string Phone,
    string NormalizedPhone,
    string? Email,
    string Plate,
    string NormalizedPlate,
    string Vin,
    string CustomerType,
    string Tier,
    string Brand,
    string Model,
    string FuelType,
    int OdometerLast,
    string PreferredChannel,
    int NoShowCount,
    int AppointmentCount,
    int WaitlistCount,
    int TestDriveCount,
    int RecallCount,
    int CareReminderCount,
    List<string> SampleAppointmentCodes,
    string? EnrichedMetadataJson,
    DateTime? EnrichedAtUtc);

public sealed record DuplicateClusterDto(
    string ClusterId,
    long SuggestedSurvivorId,
    List<string> MatchReasons,
    double ConfidenceScore,
    int MemberCount,
    int TotalLinkedRecords,
    List<string> DifferingFields,
    List<DuplicateMemberDto> Members);

public interface IDeduplicateService
{
    Task<object> DetectDuplicates(CancellationToken ct = default);
    Task<object> MergeDuplicate(MergeCustomersDto dto, string actor, CancellationToken ct = default);
    Task<object> MergeContact(MergeCustomersDto dto, string actor, CancellationToken ct = default);
    Task<object?> EnrichCustomer(long customerId, EnrichCustomerDto? dto, string actor, CancellationToken ct = default);
    Task<object> ListMergeAudits(int page = 1, int pageSize = 20, CancellationToken ct = default);
}

public sealed class DeduplicateService(AppDbContext db, ITenantContext tenant) : IDeduplicateService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private Guid Org => tenant.OrgId;

    public async Task<object> DetectDuplicates(CancellationToken ct = default)
    {
        var customers = await db.CustomerVehicles.AsNoTracking()
            .Where(c => c.OrgId == Org && c.Active && c.MergedIntoId == null)
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

        var appts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org)
            .Select(a => new { a.Code, a.CustomerName, a.Phone, a.Plate, a.Vin, a.DealerCode, a.EstimatedCost, a.ActualCost })
            .ToListAsync(ct);

        var waitlists = await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.OrgId == Org)
            .Select(w => new { w.Code, w.Phone, w.Plate, w.Vin })
            .ToListAsync(ct);

        var testDrives = await db.TestDriveBookings.AsNoTracking()
            .Where(t => t.OrgId == Org)
            .Select(t => new { t.Code, t.Phone })
            .ToListAsync(ct);

        var recalls = await db.RecallBookingItems.AsNoTracking()
            .Where(r => r.OrgId == Org)
            .Select(r => new { r.Id, r.Phone, r.Plate, r.Vin })
            .ToListAsync(ct);

        var cares = await db.CareReminders.AsNoTracking()
            .Where(c => c.OrgId == Org)
            .Select(c => new { c.Id, c.Phone, c.Plate, c.Vin })
            .ToListAsync(ct);

        var n = customers.Count;
        var parent = Enumerable.Range(0, n).ToArray();
        var pairReasons = new Dictionary<(int, int), HashSet<string>>();

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        void Union(int a, int b, string reason)
        {
            var lo = Math.Min(a, b);
            var hi = Math.Max(a, b);
            if (!pairReasons.TryGetValue((lo, hi), out var set))
            {
                set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                pairReasons[(lo, hi)] = set;
            }
            set.Add(reason);

            var ra = Find(a);
            var rb = Find(b);
            if (ra != rb) parent[rb] = ra;
        }

        var normPhones = customers.Select(c => NormalizePhone(c.Phone)).ToArray();
        var normPlates = customers.Select(c => NormalizePlate(c.Plate)).ToArray();
        var normEmails = customers.Select(c => NormalizeEmail(c.Email)).ToArray();
        var normVins = customers.Select(c => NormalizeVin(c.Vin)).ToArray();
        var normNames = customers.Select(c => NormalizeName(c.FullName)).ToArray();

        for (var i = 0; i < n; i++)
        {
            for (var j = i + 1; j < n; j++)
            {
                if (!string.IsNullOrEmpty(normPhones[i]) && normPhones[i] == normPhones[j])
                    Union(i, j, "phone");

                if (!string.IsNullOrEmpty(normPlates[i]) && normPlates[i] == normPlates[j])
                    Union(i, j, "plateNumber");

                if (!string.IsNullOrEmpty(normEmails[i]) && normEmails[i] == normEmails[j])
                    Union(i, j, "email");

                if (!string.IsNullOrEmpty(normVins[i]) && normVins[i] == normVins[j])
                    Union(i, j, "vin");

                var sim = NameSimilarity(normNames[i], normNames[j]);
                if (sim >= 0.78 || (sim >= 0.65 && SharePhoneSuffixOrPlate(normPhones[i], normPhones[j], normPlates[i], normPlates[j])))
                    Union(i, j, "nameSimilarity");
            }
        }

        var groups = Enumerable.Range(0, n)
            .GroupBy(Find)
            .Where(g => g.Count() > 1)
            .ToList();

        var clusters = new List<DuplicateClusterDto>();
        foreach (var g in groups)
        {
            var indices = g.ToList();
            var reasons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var a = 0; a < indices.Count; a++)
            {
                for (var b = a + 1; b < indices.Count; b++)
                {
                    var lo = Math.Min(indices[a], indices[b]);
                    var hi = Math.Max(indices[a], indices[b]);
                    if (pairReasons.TryGetValue((lo, hi), out var set))
                    {
                        foreach (var r in set) reasons.Add(r);
                    }
                }
            }

            var members = new List<DuplicateMemberDto>();
            foreach (var idx in indices)
            {
                var c = customers[idx];
                var np = normPhones[idx];
                var npl = normPlates[idx];
                var nvin = normVins[idx];

                var matchingAppts = appts.Where(a =>
                    (!string.IsNullOrEmpty(np) && NormalizePhone(a.Phone) == np) ||
                    (!string.IsNullOrEmpty(npl) && NormalizePlate(a.Plate) == npl) ||
                    (!string.IsNullOrEmpty(nvin) && NormalizeVin(a.Vin) == nvin)).ToList();

                var wCount = waitlists.Count(w =>
                    (!string.IsNullOrEmpty(np) && NormalizePhone(w.Phone) == np) ||
                    (!string.IsNullOrEmpty(npl) && NormalizePlate(w.Plate) == npl) ||
                    (!string.IsNullOrEmpty(nvin) && NormalizeVin(w.Vin) == nvin));

                var tdCount = testDrives.Count(t =>
                    !string.IsNullOrEmpty(np) && NormalizePhone(t.Phone) == np);

                var rcCount = recalls.Count(r =>
                    (!string.IsNullOrEmpty(np) && NormalizePhone(r.Phone) == np) ||
                    (!string.IsNullOrEmpty(npl) && NormalizePlate(r.Plate) == npl) ||
                    (!string.IsNullOrEmpty(nvin) && NormalizeVin(r.Vin) == nvin));

                var crCount = cares.Count(cr =>
                    (!string.IsNullOrEmpty(np) && NormalizePhone(cr.Phone) == np) ||
                    (!string.IsNullOrEmpty(npl) && NormalizePlate(cr.Plate) == npl) ||
                    (!string.IsNullOrEmpty(nvin) && NormalizeVin(cr.Vin) == nvin));

                members.Add(new DuplicateMemberDto(
                    Id: c.Id,
                    CustomerCode: c.CustomerCode,
                    FullName: c.FullName,
                    Phone: c.Phone,
                    NormalizedPhone: np,
                    Email: c.Email,
                    Plate: c.Plate,
                    NormalizedPlate: npl,
                    Vin: c.Vin,
                    CustomerType: c.CustomerType,
                    Tier: c.Tier,
                    Brand: c.Brand,
                    Model: c.Model,
                    FuelType: c.FuelType,
                    OdometerLast: c.OdometerLast,
                    PreferredChannel: c.PreferredChannel,
                    NoShowCount: c.NoShowCount,
                    AppointmentCount: matchingAppts.Count,
                    WaitlistCount: wCount,
                    TestDriveCount: tdCount,
                    RecallCount: rcCount,
                    CareReminderCount: crCount,
                    SampleAppointmentCodes: matchingAppts.Select(x => x.Code).Take(5).ToList(),
                    EnrichedMetadataJson: c.EnrichedMetadataJson,
                    EnrichedAtUtc: c.EnrichedAtUtc));
            }

            // Pick survivor: most complete fields & lowest Id
            var survivor = members
                .OrderByDescending(m => ScoreCompleteness(m))
                .ThenBy(m => m.Id)
                .First();

            var differing = ComputeDifferingFields(members);
            var confidence = ComputeConfidence(reasons);
            var totalLinked = members.Sum(m => m.AppointmentCount + m.WaitlistCount + m.TestDriveCount + m.RecallCount + m.CareReminderCount);

            clusters.Add(new DuplicateClusterDto(
                ClusterId: $"CL-{survivor.Id}-{members.Count}",
                SuggestedSurvivorId: survivor.Id,
                MatchReasons: reasons.OrderBy(x => x).ToList(),
                ConfidenceScore: confidence,
                MemberCount: members.Count,
                TotalLinkedRecords: totalLinked,
                DifferingFields: differing,
                Members: members.OrderBy(m => m.Id == survivor.Id ? 0 : 1).ThenBy(m => m.Id).ToList()));
        }

        // Also detect appointment-level duplicates that share phone/plate/email with differing names
        var apptClusters = appts
            .GroupBy(a => !string.IsNullOrEmpty(NormalizePhone(a.Phone)) ? NormalizePhone(a.Phone) : NormalizePlate(a.Plate))
            .Where(g => !string.IsNullOrEmpty(g.Key) && g.Select(x => x.CustomerName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .Select(g => new
            {
                matchKey = g.Key,
                appointmentCount = g.Count(),
                codes = g.Select(x => x.Code).ToList(),
                names = g.Select(x => x.CustomerName).Distinct().ToList()
            })
            .ToList();

        var recentAudits = await db.MergeAuditRecords.AsNoTracking()
            .Where(m => m.OrgId == Org)
            .OrderByDescending(m => m.MergedAtUtc)
            .Take(10)
            .ToListAsync(ct);

        return new
        {
            totalCustomersScanned = customers.Count,
            clusterCount = clusters.Count,
            totalDuplicateRecords = clusters.Sum(c => c.MemberCount - 1),
            clusters,
            appointmentDiscrepancies = apptClusters,
            recentAudits
        };
    }

    public Task<object> MergeContact(MergeCustomersDto dto, string actor, CancellationToken ct = default) =>
        MergeDuplicate(dto, actor, ct);

    public async Task<object> MergeDuplicate(MergeCustomersDto dto, string actor, CancellationToken ct = default)
    {
        if (dto.SurvivorId <= 0)
            throw new InvalidOperationException("Cần chọn hồ sơ chính (SurvivorId) hợp lệ.");

        var dupIds = (dto.DuplicateIds ?? [])
            .Where(id => id > 0 && id != dto.SurvivorId)
            .Distinct()
            .ToList();
        if (dupIds.Count == 0)
            throw new InvalidOperationException("Cần chọn ít nhất 1 hồ sơ trùng lặp để gộp.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var survivor = await db.CustomerVehicles
            .FirstOrDefaultAsync(c => c.OrgId == Org && c.Id == dto.SurvivorId && c.Active && c.MergedIntoId == null, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy hồ sơ chính Id={dto.SurvivorId}.");

        var duplicates = await db.CustomerVehicles
            .Where(c => c.OrgId == Org && dupIds.Contains(c.Id) && c.Active && c.MergedIntoId == null)
            .ToListAsync(ct);
        if (duplicates.Count == 0)
            throw new InvalidOperationException("Không tìm thấy hồ sơ trùng lặp đang hoạt động để gộp.");

        // Collect all match keys across survivor + duplicates before applying field overrides
        var allCustomers = new List<CustomerVehicle> { survivor };
        allCustomers.AddRange(duplicates);

        var matchPhones = allCustomers.Select(c => NormalizePhone(c.Phone)).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matchPlates = allCustomers.Select(c => NormalizePlate(c.Plate)).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matchVins = allCustomers.Select(c => NormalizeVin(c.Vin)).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Merge non-overridden additive fields
        survivor.NoShowCount += duplicates.Sum(d => d.NoShowCount);
        survivor.CancelCount += duplicates.Sum(d => d.CancelCount);
        survivor.OdometerLast = Math.Max(survivor.OdometerLast, duplicates.Max(d => d.OdometerLast));
        survivor.ConsentAccepted = survivor.ConsentAccepted || duplicates.Any(d => d.ConsentAccepted);

        if (string.IsNullOrWhiteSpace(survivor.Email))
            survivor.Email = duplicates.Select(d => d.Email).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
        if (string.IsNullOrWhiteSpace(survivor.Vin))
            survivor.Vin = duplicates.Select(d => d.Vin).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
        if (string.IsNullOrWhiteSpace(survivor.Plate))
            survivor.Plate = duplicates.Select(d => d.Plate).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p)) ?? "";
        if (string.IsNullOrWhiteSpace(survivor.Model))
            survivor.Model = duplicates.Select(d => d.Model).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "";

        // Apply explicit FieldOverrides
        var overrides = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (dto.FieldOverrides is not null)
        {
            foreach (var kv in dto.FieldOverrides)
            {
                overrides[kv.Key] = kv.Value;
            }
        }

        ApplyFieldOverride(overrides, "fullName", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.FullName = v.Trim(); });
        ApplyFieldOverride(overrides, "phone", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.Phone = v.Trim(); });
        ApplyFieldOverride(overrides, "email", v => survivor.Email = string.IsNullOrWhiteSpace(v) ? survivor.Email : v.Trim());
        ApplyFieldOverride(overrides, "plate", v => survivor.Plate = string.IsNullOrWhiteSpace(v) ? survivor.Plate : v.Trim().ToUpperInvariant());
        ApplyFieldOverride(overrides, "vin", v => survivor.Vin = string.IsNullOrWhiteSpace(v) ? survivor.Vin : v.Trim().ToUpperInvariant());
        ApplyFieldOverride(overrides, "tier", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.Tier = v.Trim(); });
        ApplyFieldOverride(overrides, "customerType", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.CustomerType = v.Trim(); });
        ApplyFieldOverride(overrides, "brand", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.Brand = v.Trim(); });
        ApplyFieldOverride(overrides, "model", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.Model = v.Trim(); });
        ApplyFieldOverride(overrides, "fuelType", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.FuelType = v.Trim(); });
        ApplyFieldOverride(overrides, "preferredChannel", v => { if (!string.IsNullOrWhiteSpace(v)) survivor.PreferredChannel = v.Trim(); });
        ApplyFieldOverride(overrides, "odometerLast", v => { if (int.TryParse(v, out var odo) && odo >= 0) survivor.OdometerLast = odo; });

        // Relink & normalize Appointments
        var appts = await db.Appointments.Where(a => a.OrgId == Org).ToListAsync(ct);
        var relinkedAppts = 0;
        foreach (var a in appts)
        {
            if (IsLinked(a.Phone, a.Plate, a.Vin, matchPhones, matchPlates, matchVins))
            {
                a.CustomerName = survivor.FullName;
                a.Phone = survivor.Phone;
                if (!string.IsNullOrWhiteSpace(survivor.Plate)) a.Plate = survivor.Plate;
                if (!string.IsNullOrWhiteSpace(survivor.Vin)) a.Vin = survivor.Vin;
                relinkedAppts++;
            }
        }

        // Relink & normalize WaitlistEntries
        var waitlists = await db.WaitlistEntries.Where(w => w.OrgId == Org).ToListAsync(ct);
        var relinkedWaitlists = 0;
        foreach (var w in waitlists)
        {
            if (IsLinked(w.Phone, w.Plate, w.Vin, matchPhones, matchPlates, matchVins))
            {
                w.CustomerName = survivor.FullName;
                w.Phone = survivor.Phone;
                if (!string.IsNullOrWhiteSpace(survivor.Plate)) w.Plate = survivor.Plate;
                if (!string.IsNullOrWhiteSpace(survivor.Vin)) w.Vin = survivor.Vin;
                relinkedWaitlists++;
            }
        }

        // Relink & normalize TestDriveBookings
        var testDrives = await db.TestDriveBookings.Where(t => t.OrgId == Org).ToListAsync(ct);
        var relinkedTestDrives = 0;
        foreach (var t in testDrives)
        {
            if (!string.IsNullOrEmpty(NormalizePhone(t.Phone)) && matchPhones.Contains(NormalizePhone(t.Phone)))
            {
                t.CustomerName = survivor.FullName;
                t.Phone = survivor.Phone;
                relinkedTestDrives++;
            }
        }

        // Relink & normalize RecallBookingItems
        var recalls = await db.RecallBookingItems.Where(r => r.OrgId == Org).ToListAsync(ct);
        var relinkedRecalls = 0;
        foreach (var r in recalls)
        {
            if (IsLinked(r.Phone, r.Plate, r.Vin, matchPhones, matchPlates, matchVins))
            {
                r.CustomerName = survivor.FullName;
                r.Phone = survivor.Phone;
                if (!string.IsNullOrWhiteSpace(survivor.Plate)) r.Plate = survivor.Plate;
                if (!string.IsNullOrWhiteSpace(survivor.Vin)) r.Vin = survivor.Vin;
                relinkedRecalls++;
            }
        }

        // Relink & normalize CareReminders
        var cares = await db.CareReminders.Where(cr => cr.OrgId == Org).ToListAsync(ct);
        var relinkedCare = 0;
        foreach (var cr in cares)
        {
            if (IsLinked(cr.Phone, cr.Plate, cr.Vin, matchPhones, matchPlates, matchVins))
            {
                cr.CustomerName = survivor.FullName;
                cr.Phone = survivor.Phone;
                if (!string.IsNullOrWhiteSpace(survivor.Plate)) cr.Plate = survivor.Plate;
                if (!string.IsNullOrWhiteSpace(survivor.Vin)) cr.Vin = survivor.Vin;
                relinkedCare++;
            }
        }

        // Archive merged duplicates
        var mergedIds = duplicates.Select(d => d.Id).ToList();
        var mergedCodes = duplicates.Select(d => d.CustomerCode).ToList();
        foreach (var dup in duplicates)
        {
            dup.Active = false;
            dup.MergedIntoId = survivor.Id;
        }

        var relinkedCounts = new
        {
            appointments = relinkedAppts,
            waitlist = relinkedWaitlists,
            testDrives = relinkedTestDrives,
            recalls = relinkedRecalls,
            careReminders = relinkedCare
        };

        var mergedBy = string.IsNullOrWhiteSpace(dto.MergedBy) ? actor : dto.MergedBy.Trim();
        var audit = new MergeAuditRecord
        {
            OrgId = Org,
            SurvivorId = survivor.Id,
            MergedIdsJson = JsonSerializer.Serialize(mergedIds, JsonOpts),
            FieldOverridesJson = JsonSerializer.Serialize(overrides, JsonOpts),
            RelinkedCountsJson = JsonSerializer.Serialize(relinkedCounts, JsonOpts),
            MergedBy = mergedBy,
            MergedAtUtc = DateTime.UtcNow
        };
        db.MergeAuditRecords.Add(audit);

        db.BookingAuditLogs.Add(new BookingAuditLog
        {
            OrgId = Org,
            EntityType = "CustomerVehicle",
            EntityCode = survivor.CustomerCode,
            Action = "MergeDuplicate",
            FromStatus = string.Join(",", mergedCodes),
            ToStatus = survivor.CustomerCode,
            Actor = mergedBy,
            Reason = "CRM-DEDUPLICATE",
            Detail = $"Gộp {mergedIds.Count} hồ sơ [{string.Join(", ", mergedCodes)}] vào {survivor.CustomerCode} ({survivor.FullName}). Liên kết lại: {relinkedAppts} lịch hẹn, {relinkedWaitlists} waitlist, {relinkedTestDrives} lái thử, {relinkedRecalls} recall.",
            CreatedAt = DateTime.Now
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new
        {
            ok = true,
            auditId = audit.Id,
            survivor,
            mergedIds,
            mergedCodes,
            relinkedCounts,
            mergedBy,
            mergedAtUtc = audit.MergedAtUtc
        };
    }

    public async Task<object?> EnrichCustomer(long customerId, EnrichCustomerDto? dto, string actor, CancellationToken ct = default)
    {
        var customer = await db.CustomerVehicles
            .FirstOrDefaultAsync(c => c.OrgId == Org && c.Id == customerId, ct);
        if (customer is null) return null;

        var normPhone = NormalizePhone(customer.Phone);
        var normPlate = NormalizePlate(customer.Plate);

        var (carrier, e164Phone) = ResolveTelcoCarrier(normPhone);
        var (plateProvince, region, recommendedDealerCode) = ResolvePlateRegion(normPlate);

        var linkedAppts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org)
            .ToListAsync(ct);

        var matchedAppts = linkedAppts.Where(a =>
            (!string.IsNullOrEmpty(normPhone) && NormalizePhone(a.Phone) == normPhone) ||
            (!string.IsNullOrEmpty(normPlate) && NormalizePlate(a.Plate) == normPlate)).ToList();

        var lifetimeSpend = matchedAppts.Sum(a => a.ActualCost ?? a.EstimatedCost);
        var completedVisits = matchedAppts.Count(a => a.Status == ApptStatus.Done);
        var recommendedTier = DetermineDealerTier(customer.Tier, customer.CustomerType, lifetimeSpend, completedVisits, customer.OdometerLast);
        var noShowRisk = customer.NoShowCount >= 2 ? "High" : customer.NoShowCount == 1 ? "Medium" : "Low";

        var enrichedAt = DateTime.UtcNow;
        var metadata = new
        {
            source = string.IsNullOrWhiteSpace(dto?.Source) ? "VinaCore-GeoTelco-CRM" : dto!.Source!.Trim(),
            normalizedPhone = normPhone,
            e164Phone,
            carrier,
            normalizedPlate = normPlate,
            plateProvince,
            region,
            recommendedDealerCode,
            currentTier = customer.Tier,
            recommendedDealerTier = recommendedTier,
            serviceVisits = matchedAppts.Count,
            completedVisits,
            lifetimeSpendVnd = lifetimeSpend,
            noShowRisk,
            enrichedBy = actor,
            enrichedAtUtc = enrichedAt
        };

        if ((dto?.UpgradeTierIfEligible ?? true) && TierRank(recommendedTier) > TierRank(customer.Tier))
        {
            customer.Tier = recommendedTier;
        }

        customer.EnrichedMetadataJson = JsonSerializer.Serialize(metadata, JsonOpts);
        customer.EnrichedAtUtc = enrichedAt;

        db.BookingAuditLogs.Add(new BookingAuditLog
        {
            OrgId = Org,
            EntityType = "CustomerVehicle",
            EntityCode = customer.CustomerCode,
            Action = "EnrichCustomer",
            FromStatus = metadata.currentTier,
            ToStatus = customer.Tier,
            Actor = actor,
            Reason = "CRM-ENRICHMENT",
            Detail = $"Làm giàu dữ liệu KH {customer.FullName}: Nhà mạng {carrier}, Khu vực {plateProvince} ({region}), Hạng đề xuất {recommendedTier}.",
            CreatedAt = DateTime.Now
        });

        await db.SaveChangesAsync(ct);

        return new
        {
            ok = true,
            customer,
            enrichment = metadata
        };
    }

    public async Task<object> ListMergeAudits(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.MergeAuditRecords.AsNoTracking().Where(x => x.OrgId == Org);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.MergedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new { items, total, page, pageSize };
    }

    // ===== Normalization & Similarity Helpers =====

    public static string NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return string.Empty;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("84", StringComparison.Ordinal) && digits.Length >= 10)
            digits = "0" + digits[2..];
        return digits;
    }

    public static string NormalizePlate(string? plate)
    {
        if (string.IsNullOrWhiteSpace(plate)) return string.Empty;
        return new string(plate.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
    }

    public static string NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();

    public static string NormalizeVin(string? vin) =>
        string.IsNullOrWhiteSpace(vin) ? string.Empty : vin.Trim().ToUpperInvariant();

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var decomposed = name.Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat != UnicodeCategory.NonSpacingMark)
                sb.Append(char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch) ? char.ToLowerInvariant(ch) : ' ');
        }
        var tokens = sb.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t is not ("zalo" or "cty" or "cong" or "ty"));
        return string.Join(' ', tokens);
    }

    private static double NameSimilarity(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0;
        if (a == b) return 1.0;

        var ta = a.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var tb = b.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        if (ta.Count == 0 || tb.Count == 0) return 0;

        var inter = ta.Intersect(tb).Count();
        var union = ta.Union(tb).Count();
        var jaccard = (double)inter / union;
        var containment = (double)inter / Math.Min(ta.Count, tb.Count);
        var lev = 1.0 - (double)Levenshtein(a, b) / Math.Max(a.Length, b.Length);

        return Math.Max(jaccard, Math.Min(containment, 0.85) * 0.9 + lev * 0.1);
    }

    private static int Levenshtein(string s, string t)
    {
        var d = new int[s.Length + 1, t.Length + 1];
        for (var i = 0; i <= s.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= t.Length; j++) d[0, j] = j;
        for (var i = 1; i <= s.Length; i++)
        {
            for (var j = 1; j <= t.Length; j++)
            {
                var cost = s[i - 1] == t[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }
        return d[s.Length, t.Length];
    }

    private static bool SharePhoneSuffixOrPlate(string p1, string p2, string pl1, string pl2)
    {
        if (p1.Length >= 6 && p2.Length >= 6 && p1[^6..] == p2[^6..]) return true;
        if (pl1.Length >= 5 && pl2.Length >= 5 && pl1 == pl2) return true;
        return false;
    }

    private static int ScoreCompleteness(DuplicateMemberDto m)
    {
        var score = 0;
        if (!string.IsNullOrWhiteSpace(m.Email)) score += 2;
        if (!string.IsNullOrWhiteSpace(m.Vin)) score += 3;
        if (!string.IsNullOrWhiteSpace(m.Plate)) score += 2;
        if (!string.IsNullOrWhiteSpace(m.Model)) score += 1;
        score += m.AppointmentCount * 2;
        score += TierRank(m.Tier);
        return score;
    }

    private static List<string> ComputeDifferingFields(List<DuplicateMemberDto> members)
    {
        var diffs = new List<string>();
        if (members.Select(m => m.FullName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) diffs.Add("fullName");
        if (members.Select(m => m.Phone.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) diffs.Add("phone");
        if (members.Select(m => (m.Email ?? "").Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) diffs.Add("email");
        if (members.Select(m => m.Plate.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) diffs.Add("plate");
        if (members.Select(m => m.Vin.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) diffs.Add("vin");
        if (members.Select(m => m.Tier).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) diffs.Add("tier");
        if (members.Select(m => m.OdometerLast).Distinct().Count() > 1) diffs.Add("odometerLast");
        return diffs;
    }

    private static double ComputeConfidence(HashSet<string> reasons)
    {
        double score = 0.50;
        if (reasons.Contains("phone")) score += 0.25;
        if (reasons.Contains("plateNumber")) score += 0.20;
        if (reasons.Contains("vin")) score += 0.25;
        if (reasons.Contains("email")) score += 0.15;
        if (reasons.Contains("nameSimilarity")) score += 0.10;
        return Math.Min(0.99, Math.Round(score, 2));
    }

    private static void ApplyFieldOverride(Dictionary<string, string?> overrides, string key, Action<string?> setter)
    {
        if (overrides.TryGetValue(key, out var val))
            setter(val);
    }

    private static bool IsLinked(
        string? phone, string? plate, string? vin,
        HashSet<string> matchPhones, HashSet<string> matchPlates, HashSet<string> matchVins)
    {
        var np = NormalizePhone(phone);
        var npl = NormalizePlate(plate);
        var nvin = NormalizeVin(vin);
        return (!string.IsNullOrEmpty(np) && matchPhones.Contains(np))
            || (!string.IsNullOrEmpty(npl) && matchPlates.Contains(npl))
            || (!string.IsNullOrEmpty(nvin) && matchVins.Contains(nvin));
    }

    private static (string Carrier, string E164) ResolveTelcoCarrier(string normPhone)
    {
        if (string.IsNullOrEmpty(normPhone)) return ("Không xác định", "");
        var e164 = normPhone.StartsWith('0') ? "+84" + normPhone[1..] : "+" + normPhone;
        var p3 = normPhone.Length >= 3 ? normPhone[..3] : normPhone;
        var carrier = p3 switch
        {
            "090" or "093" or "089" or "070" or "076" or "077" or "078" or "079" => "MobiFone",
            "091" or "094" or "088" or "081" or "082" or "083" or "084" or "085" => "VinaPhone",
            "096" or "097" or "098" or "086" or "032" or "033" or "034" or "035" or "036" or "037" or "038" or "039" => "Viettel",
            "092" or "056" or "058" => "Vietnamobile",
            _ => "Di động VN"
        };
        return (carrier, e164);
    }

    private static (string Province, string Region, string RecommendedDealer) ResolvePlateRegion(string normPlate)
    {
        if (normPlate.Length < 2) return ("Chưa rõ địa phương", "Toàn quốc", "VN001");
        var prefix = normPlate[..2];
        return prefix switch
        {
            "29" or "30" or "31" or "32" or "33" or "40" => ("Hà Nội", "Miền Bắc", "VN001"),
            "15" or "16" => ("Hải Phòng", "Miền Bắc", "VN002"),
            "14" => ("Quảng Ninh", "Miền Bắc", "VN002"),
            "43" => ("Đà Nẵng", "Miền Trung", "VN001"),
            "50" or "51" or "52" or "53" or "54" or "55" or "56" or "57" or "58" or "59" or "41" => ("TP.HCM", "Miền Nam", "VN003"),
            "60" => ("Đồng Nai", "Miền Nam", "VN003"),
            "61" => ("Bình Dương", "Miền Nam", "VN003"),
            _ => ($"Đầu biển {prefix}", "Việt Nam", "VN001")
        };
    }

    private static string DetermineDealerTier(string currentTier, string customerType, decimal lifetimeSpend, int completedVisits, int odo)
    {
        if (string.Equals(customerType, "Doanh nghiệp", StringComparison.OrdinalIgnoreCase) && lifetimeSpend >= 5_000_000m)
            return "VIP";
        if (lifetimeSpend >= 10_000_000m || completedVisits >= 3 || odo >= 40_000)
            return "VIP";
        if (lifetimeSpend >= 3_500_000m || completedVisits >= 1 || odo >= 20_000)
            return "Gold";
        if (odo >= 10_000)
            return "Silver";
        return string.IsNullOrWhiteSpace(currentTier) ? "Standard" : currentTier;
    }

    private static int TierRank(string? tier) => (tier ?? "").ToUpperInvariant() switch
    {
        "VIP" => 4,
        "GOLD" => 3,
        "SILVER" => 2,
        "STANDARD" => 1,
        _ => 0
    };
}
