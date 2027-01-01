using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;

namespace MiniBooking.Services;

public record BookDto(
    string CustomerName,
    string Phone,
    string? Vin,
    string? Plate,
    string? ServiceType,
    DateTime PreferredAt,
    string? DealerCode,
    string? Note,
    string? BayCode = null,
    string? AdvisorName = null,
    int? EstimatedMinutes = null,
    decimal? EstimatedCost = null,
    string? ServiceCode = null,
    int? OdometerAtBooking = null,
    string? ChannelCode = null,
    bool IsWalkIn = false,
    bool ConsentAccepted = true,
    long? CareReminderId = null,
    bool? PortalConsentConfirmed = null,
    string? PortalScopeReceipt = null);

public sealed record PortalSlotHour(string Hour, int Capacity, int Booked, int Available);
public sealed record PortalSlotAvailability(string Date, string Dealer, string ServiceCode, string? ServiceName,
    string? RequiredBayType, int TotalCapacityPerSlot, IReadOnlyList<PortalSlotHour> Hours, string State, long? DealerId = null, long? ServiceId = null);
public sealed record PortalBookingSelection(long DealerId, long ServiceId, string Dealer, string ServiceCode, string ServiceName, string Date, string Hour);
public record ConfirmDto(string? Engineer, string? BayCode = null, string? AdvisorName = null);
public record CheckInDto(string? RoNo, string? BayCode = null, string? AdvisorName = null);
public record AssignBayTechDto(string BayCode, string Engineer, string? AdvisorName = null);
public record QcDto(bool Passed = true, string? QcPassedBy = null, string? Note = null);
public record DoneDto(decimal? ActualCost = null, int? ActualMinutes = null, int? Odometer = null);
public record RescheduleDto(DateTime NewPreferredAt, string? BayCode = null, string? Engineer = null, string? ReasonCode = null, string? Reason = null);
public record ReopenDto(string Reason, string? Actor = null);

public record CreateReminderDto(string CustomerName, string Phone, string? Vin, string? Plate, string? CareType, DateTime DueDate, string? Note, string? DealerCode = null, int? IntervalKm = null, string? RuleCode = null);
public record ContactDto(string? Note, string? Channel = "Call", string? Outcome = "Nghe máy - Hẹn ngày", DateTime? PromisedDate = null, string? ContactedBy = null);
public record CloseReminderDto(string ReasonCode, string? Note = null);
public record ConvertDto(DateTime PreferredAt, string? ServiceType, string? DealerCode, string? ServiceCode = null, string? BayCode = null, string? Engineer = null);

public record AddEngineerDto(
    string Code, string Name, string? Skill, string? DealerCode,
    string? Phone = null, string? Email = null, string? TeamCode = null,
    string? SkillLevel = null, string? SkillTags = null, string? CertificationNo = null,
    decimal? EfficiencyRate = null, int? DailyStdMinutes = null, string? DefaultBayCode = null, bool Active = true);

public record AddBayDto(
    string Code, string Name, string? BayType, string? DealerCode,
    int? CapacityPerSlot = 1, string? BayGroup = null, string? SupportedServiceCodes = null,
    decimal? LiftCapacityTon = null, bool EvHighVoltageReady = false, string? MaintenanceStatus = null,
    int? SortOrder = null, bool Active = true);

public record CreateWaitlistDto(string CustomerName, string Phone, string? Plate, string? Vin, string? DealerCode, string? ServiceCode, string? ServiceType, DateTime DesiredDate, string? DesiredTimeRange, int Priority = 2, string? Note = null);
public record PromoteWaitlistDto(DateTime PreferredAt, string? BayCode, string? Engineer, string? AdvisorName = null);
public record EmergencyBayBreakdownDto(string BayCode, string Date, string MaintenanceStatus = "Broken", string? Reason = null);
public record DepositActionDto(string Action, decimal Amount = 0m, string? Note = null); // Hold | Apply | Refund | Forfeit
public record UpsertTestDriveVehicleDto(string Code, string DealerCode, string Model, string SpecName, string Plate, string FuelType = "Xăng", string Color = "Trắng", int OdoKm = 0, string Status = "Ready", bool Active = true);
public record CreateTestDriveBookingDto(string VehicleCode, string CustomerName, string Phone, string? DriverLicenseNo, string AdvisorName, DateTime StartAt, int DurationMinutes = 60, string? Note = null);
public record TestDriveTransitionDto(int? OdoKm = null, int? FeedbackRating = null, string? Note = null);
public record CreateRecallCampaignDto(string CampaignCode, string Title, string ModelScope, string Severity = "Safety", int EstimatedMinutes = 60, string? PartsKitCode = null, DateTime? DueDate = null);
public record BookRecallSlotDto(DateTime PreferredAt, string? DealerCode = null, string? BayCode = null, string? Engineer = null, string? Note = null);
public record QueueProcessDto(bool BypassQuietHours = false, string? Note = null);

public interface IBookingService
{
    Task<object> BookAsync(BookDto dto, string? fixedCode = null);
    Task<object?> StatusAsync(string code, string? phoneLast4 = null);
    Task<object> ListAsync(string? status, string? dealer, string? date, string? q = null, int page = 1, int pageSize = 25);
    Task<object?> DetailAsync(string code);
    Task<object?> ConfirmAsync(string code, ConfirmDto dto);
    Task<object?> CheckInAsync(string code, CheckInDto dto);
    Task<object?> AssignBayAndTechAsync(string code, AssignBayTechDto dto);
    Task<object?> StartServiceAsync(string code);
    Task<object?> QualityCheckAsync(string code, QcDto dto);
    Task<object?> ReadyForPickupAsync(string code);
    Task<object?> DoneAsync(string code, DoneDto? dto = null);
    Task<object?> CancelAsync(string code, bool noShow, string? reason = null, string? reasonCode = null, string? faultAttribution = null);
    Task<object?> RescheduleAsync(string code, RescheduleDto dto);
    Task<object?> ReopenAsync(string code, ReopenDto dto);
    Task<object> CalendarAsync(string date, string? dealer);
    Task<object> DispatchBoardAsync(string date, string? dealer);
    Task<object> SlotsAsync(string date, string? dealer, string? serviceCode = null);
    Task<PortalSlotAvailability> PortalSlotsAsync(string? date, string? dealer, string? serviceCode);
    Task<PortalBookingSelection?> PreparePortalAsync(BookDto dto);
    Task<object> BookPortalAsync(BookDto dto, PortalBookingSelection? expected = null);
    Task<object> StatsAsync();

    Task<object> CreateReminderAsync(CreateReminderDto dto);
    Task<object> ListRemindersAsync(string? status, string? careType, string? dueBefore, string? q = null, int page = 1, int pageSize = 25);
    Task<object?> ContactReminderAsync(long id, string? note, string? channel = null, string? outcome = null, DateTime? promisedDate = null, string? contactedBy = null);
    Task<object?> CloseReminderAsync(long id, CloseReminderDto dto);
    Task<object?> ConvertReminderAsync(long id, ConvertDto dto);
    Task<object> GetReminderLogsAsync(long id);
    Task<object> CareStatsAsync();

    Task<object> AddEngineerAsync(AddEngineerDto dto);
    Task<bool> DeleteEngineerAsync(string code);
    Task<object> ListEngineersAsync(string? dealer, string? q = null, int page = 1, int pageSize = 25);
    Task<object> EngineerWorkloadAsync(string date, string? dealer);

    Task<object> AddBayAsync(AddBayDto dto);
    Task<bool> DeleteBayAsync(string code);
    Task<object> ListBaysAsync(string? dealer, string? q = null, int page = 1, int pageSize = 25);

    Task<object> ListWaitlistAsync(string? dealer, string? status, int page = 1, int pageSize = 25);
    Task<object> CreateWaitlistAsync(CreateWaitlistDto dto);
    Task<object?> PromoteWaitlistAsync(long id, PromoteWaitlistDto dto);
    Task<bool> CancelWaitlistAsync(long id);
    Task<object> ListAuditLogsAsync(string? entityCode = null, int page = 1, int pageSize = 25);

    Task<object> EmergencyBayBreakdownAsync(EmergencyBayBreakdownDto dto);
    Task<object?> UpdateDepositAsync(string code, DepositActionDto dto);

    Task<object> ListTestDriveVehiclesAsync(string? dealer, string? q = null);
    Task<object> UpsertTestDriveVehicleAsync(UpsertTestDriveVehicleDto dto);
    Task<object> ListTestDriveBookingsAsync(string? status, string? dealer, string? q = null, int page = 1, int pageSize = 25);
    Task<object> CreateTestDriveBookingAsync(CreateTestDriveBookingDto dto);
    Task<object?> TransitionTestDriveAsync(string code, string action, TestDriveTransitionDto? dto = null);

    Task<object> ListRecallCampaignsAsync();
    Task<object> CreateRecallCampaignAsync(CreateRecallCampaignDto dto);
    Task<object> ListRecallBookingsAsync(string? campaignCode, string? status, int page = 1, int pageSize = 25);
    Task<object?> BookRecallSlotAsync(long itemId, BookRecallSlotDto dto);
    Task<object?> CompleteRecallItemAsync(long itemId);

    Task<object> ListNotificationsAsync(string? status, string? type, int page = 1, int pageSize = 25);
    Task<object> GenerateDueNotificationsAsync();
    Task<object?> ProcessNotificationAsync(long id, string action, QueueProcessDto? dto = null);
}

// Exact configured key and resolved Org proof for opted public reads only. No caller key/Org is returned.
public static class PortalReadScope
{
    public static async Task<bool> MatchesAsync(AppDbContext db, ITenantContext tenant, string? key, int headerCount)
    {
        if (headerCount != 1 || string.IsNullOrWhiteSpace(key) || key != key.Trim() || tenant.OrgId == Guid.Empty) return false;
        // Existing public guest key is seeded only for the native default org. Never remap it.
        if (string.Equals(key, "demo-booking", StringComparison.Ordinal) && tenant.OrgId != TenantContext.DefaultOrgId) return false;
        var matches = await db.Orgs.AsNoTracking().Where(o => o.ApiKey == key)
            .Select(o => new { o.Id, o.ApiKey }).Take(2).ToListAsync();
        return matches.Count == 1 && matches[0].Id == tenant.OrgId &&
            string.Equals(matches[0].ApiKey, key, StringComparison.Ordinal);
    }
}
public sealed class BookingService(AppDbContext db, ITenantContext tenant) : IBookingService
{
    private Guid Org => tenant.OrgId;

    private static string Text(ApptStatus s) => ExportService.StatusLabel(s);

    private static DateTime PlannedEnd(Appointment a) =>
        a.PlannedEndAt ?? a.PreferredAt.AddMinutes(Math.Max(15, a.EstimatedMinutes) + Math.Max(0, a.BufferMinutes));

    private static bool IntervalsOverlap(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) =>
        aStart < bEnd && bStart < aEnd;

    private async Task ValidateBayAndEngineerOverlapAsync(
        string? bayCode,
        string? engineerNameOrCode,
        DateTime start,
        int estimatedMinutes,
        int bufferMinutes,
        string dealerCode,
        string? excludeCode = null)
    {
        var end = start.AddMinutes(Math.Max(15, estimatedMinutes) + Math.Max(0, bufferMinutes));
        var dayStart = start.Date.AddDays(-1);
        var dayEnd = start.Date.AddDays(2);

        if (!string.IsNullOrWhiteSpace(bayCode))
        {
            var code = bayCode.Trim().ToUpperInvariant();
            var bay = await db.ServiceBays.FirstOrDefaultAsync(b => b.OrgId == Org && b.Code == code && b.Active);
            if (bay is null)
                throw new InvalidOperationException($"Không tìm thấy khoang dịch vụ '{code}' hoặc khoang đang khóa.");
            if (!string.Equals(bay.MaintenanceStatus, "Ready", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Khoang {code} đang ở trạng thái '{bay.MaintenanceStatus}', không thể tiếp nhận xe.");

            // Check CalendarBlock
            var blocks = await db.CalendarBlocks.AsNoTracking()
                .Where(blk => blk.OrgId == Org && blk.Active && blk.DealerCode == dealerCode
                              && blk.StartDateTime < end && blk.EndDateTime > start
                              && (blk.BlockScope == "Toàn xưởng" || blk.BayCode == code))
                .ToListAsync();
            if (blocks.Count > 0)
                throw new InvalidOperationException($"Khoang {code} bị chặn lịch ({blocks[0].BlockType}: {blocks[0].Reason}).");

            var candidates = await db.Appointments
                .Where(a => a.OrgId == Org && a.BayCode == code && a.Code != excludeCode
                            && a.PreferredAt >= dayStart && a.PreferredAt < dayEnd
                            && (a.Status == ApptStatus.Confirmed
                                || a.Status == ApptStatus.CheckedIn
                                || a.Status == ApptStatus.AssignedBayAndTech
                                || a.Status == ApptStatus.InService
                                || a.Status == ApptStatus.QualityCheck
                                || a.Status == ApptStatus.ReadyForPickup
                                || (a.Status == ApptStatus.Requested && a.BayCode != null)))
                .AsNoTracking()
                .ToListAsync();

            var overlapping = candidates.Where(a => IntervalsOverlap(start, end, a.PreferredAt, PlannedEnd(a))).ToList();
            if (overlapping.Count >= Math.Max(1, bay.CapacityPerSlot))
            {
                var first = overlapping[0];
                throw new InvalidOperationException(
                    $"Khoang {code} đã kín lịch khung {start:HH:mm}–{end:HH:mm} ({overlapping.Count}/{bay.CapacityPerSlot} xe · trùng {first.Code} {first.PreferredAt:HH:mm}–{PlannedEnd(first):HH:mm}).");
            }
        }

        if (!string.IsNullOrWhiteSpace(engineerNameOrCode))
        {
            var engKey = engineerNameOrCode.Trim();
            var eng = await db.Engineers.AsNoTracking()
                .FirstOrDefaultAsync(e => e.OrgId == Org && (e.Name == engKey || e.Code == engKey));
            var resolvedName = eng?.Name ?? engKey;
            var resolvedCode = eng?.Code ?? engKey;

            var engCandidates = await db.Appointments
                .Where(a => a.OrgId == Org && a.Code != excludeCode
                            && a.PreferredAt >= dayStart && a.PreferredAt < dayEnd
                            && (a.Engineer == resolvedName || a.Engineer == resolvedCode)
                            && (a.Status == ApptStatus.Confirmed
                                || a.Status == ApptStatus.CheckedIn
                                || a.Status == ApptStatus.AssignedBayAndTech
                                || a.Status == ApptStatus.InService
                                || a.Status == ApptStatus.QualityCheck))
                .AsNoTracking()
                .ToListAsync();

            var engConflict = engCandidates.FirstOrDefault(a => IntervalsOverlap(start, end, a.PreferredAt, PlannedEnd(a)));
            if (engConflict != null)
            {
                throw new InvalidOperationException(
                    $"Kỹ thuật viên {resolvedName} đang bận lịch {engConflict.Code} ({engConflict.PreferredAt:HH:mm}–{PlannedEnd(engConflict):HH:mm}).");
            }
        }
    }

    private void AddAudit(string entityCode, string action, string? fromStatus, string? toStatus, string? actor, string? reason, string? detail)
    {
        db.BookingAuditLogs.Add(new BookingAuditLog
        {
            OrgId = Org,
            EntityType = "Appointment",
            EntityCode = entityCode,
            Action = action,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Actor = actor ?? "Điều phối Xưởng",
            Reason = reason,
            Detail = detail,
            CreatedAt = DateTime.Now
        });
    }

    public async Task<object> BookAsync(BookDto dto, string? fixedCode = null)
    {
        var dealer = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim().ToUpperInvariant();
        ServiceCatalog? catalog = null;
        if (!string.IsNullOrWhiteSpace(dto.ServiceCode))
            catalog = await db.ServiceCatalogs.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == Org && s.ServiceCode == dto.ServiceCode.Trim());

        var estMin = dto.EstimatedMinutes is > 0 ? dto.EstimatedMinutes.Value : catalog?.StdDurationMinutes ?? 60;
        var bufMin = catalog?.BufferMinutes ?? 15;
        var estCost = dto.EstimatedCost ?? catalog?.EstimatedTotalCost ?? 0m;
        var serviceName = !string.IsNullOrWhiteSpace(dto.ServiceType) ? dto.ServiceType.Trim() : catalog?.Name ?? "Bảo dưỡng";

        if (!string.IsNullOrWhiteSpace(dto.BayCode))
            await ValidateBayAndEngineerOverlapAsync(dto.BayCode, null, dto.PreferredAt, estMin, bufMin, dealer);

        string code;
        do
        {
            code = fixedCode ?? "AP" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(1000, 9999);
        } while (fixedCode is null && await db.Appointments.AsNoTracking().AnyAsync(x => x.OrgId == Org && x.Code == code));
        var a = new Appointment
        {
            OrgId = Org,
            Code = code,
            CustomerName = dto.CustomerName.Trim(),
            Phone = dto.Phone.Trim(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(),
            Plate = dto.Plate?.Trim().ToUpperInvariant(),
            ServiceCode = catalog?.ServiceCode ?? dto.ServiceCode?.Trim(),
            ServiceType = serviceName,
            PreferredAt = dto.PreferredAt,
            PlannedEndAt = dto.PreferredAt.AddMinutes(estMin + bufMin),
            DealerCode = dealer,
            BayCode = dto.BayCode?.Trim().ToUpperInvariant(),
            AdvisorName = dto.AdvisorName?.Trim(),
            EstimatedMinutes = estMin,
            BufferMinutes = bufMin,
            EstimatedCost = estCost,
            OdometerAtBooking = dto.OdometerAtBooking,
            ChannelCode = string.IsNullOrWhiteSpace(dto.ChannelCode) ? (dto.IsWalkIn ? "WalkIn" : "Portal") : dto.ChannelCode.Trim(),
            IsWalkIn = dto.IsWalkIn,
            ConsentAccepted = dto.ConsentAccepted,
            ConsentAcceptedAt = dto.ConsentAccepted ? DateTime.Now : null,
            CareReminderId = dto.CareReminderId,
            DepositAmount = catalog is { DepositRequired: true } ? catalog.DepositAmount : 0m,
            DepositStatus = catalog is { DepositRequired: true } ? "Pending" : "None", // chờ thu, chưa có tiền thật
            PartsPreCheckStatus = catalog is { RequiresPartsPreCheck: true } ? "Ready" : "NotRequired",
            Note = dto.Note,
            Status = ApptStatus.Requested
        };
        db.Appointments.Add(a);
        AddAudit(a.Code, "Book", null, a.Status.ToString(), a.AdvisorName ?? "Portal", null, $"Đặt lịch {a.ServiceType} lúc {a.PreferredAt:dd/MM/yyyy HH:mm}");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.PreferredAt, plannedEndAt = a.PlannedEndAt, a.BayCode, a.EstimatedMinutes, a.EstimatedCost };
    }

    public async Task<object?> StatusAsync(string code, string? phoneLast4 = null)
    {
        // Public status is only disclosed after exact lookup proof. Every unsuccessful
        // request returns the same two fields, including missing and ambiguous codes.
        var denied = new { verified = false, error = "Không thể xác minh mã lịch hẹn và 4 số cuối điện thoại." };
        if (string.IsNullOrWhiteSpace(code) || phoneLast4 is null || phoneLast4.Length != 4 ||
            phoneLast4.Any(ch => ch < '0' || ch > '9'))
            return denied;

        // Printed booking codes are visible ASCII: trim only ASCII spaces at the edges.
        // Do not widen access to noncanonical imported records or depend on DB/OS locale.
        var trimmed = code.Trim(' ');
        if (trimmed.Length == 0 || trimmed.Any(ch => ch < '!' || ch > '~')) return denied;
        var normalized = trimmed.ToUpperInvariant();
        // Appointment codes are unique per Org, not globally. Include ASCII case/space
        // aliases in duplicate detection using explicit replacements, not locale UPPER.
        // Never disambiguate duplicates by phone suffix or disclose noncanonical rows.
        var matches = await db.Appointments.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Code.Trim(' ')
                .Replace("a", "A").Replace("b", "B").Replace("c", "C")
                .Replace("d", "D").Replace("e", "E").Replace("f", "F")
                .Replace("g", "G").Replace("h", "H").Replace("i", "I")
                .Replace("j", "J").Replace("k", "K").Replace("l", "L")
                .Replace("m", "M").Replace("n", "N").Replace("o", "O")
                .Replace("p", "P").Replace("q", "Q").Replace("r", "R")
                .Replace("s", "S").Replace("t", "T").Replace("u", "U")
                .Replace("v", "V").Replace("w", "W").Replace("x", "X")
                .Replace("y", "Y").Replace("z", "Z") == normalized)
            .Take(2).ToListAsync();
        if (matches.Count != 1) return denied;

        var a = matches[0];
        if (!string.Equals(a.Code, normalized, StringComparison.Ordinal) ||
            string.IsNullOrEmpty(a.Phone) || !a.Phone.EndsWith(phoneLast4, StringComparison.Ordinal))
            return denied;

        var maskedPhone = new string('*', a.Phone.Length - 4) + a.Phone[^4..];
        return new
        {
            a.Code,
            verified = true,
            a.CustomerName,
            phoneMasked = maskedPhone,
            a.Plate,
            a.ServiceType,
            a.PreferredAt,
            plannedEndAt = PlannedEnd(a),
            a.DealerCode,
            status = a.Status.ToString(),
            statusText = Text(a.Status),
            a.Engineer,
            a.BayCode,
            a.AdvisorName,
            a.RoNo,
            a.EstimatedMinutes,
            a.EstimatedCost
        };
    }

    public async Task<object> ListAsync(string? status, string? dealer, string? date, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;

        var query = db.Appointments.AsNoTracking().Where(a => a.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ApptStatus>(status, true, out var st)) query = query.Where(a => a.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(a => a.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var d)) query = query.Where(a => a.PreferredAt.Date == d.Date);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            var isPg = db.Database.IsNpgsql();
            query = isPg
                ? query.Where(a => EF.Functions.ILike(a.Code, kw) || EF.Functions.ILike(a.CustomerName, kw) || EF.Functions.ILike(a.Phone, kw) || (a.Plate != null && EF.Functions.ILike(a.Plate, kw)) || EF.Functions.ILike(a.ServiceType, kw) || (a.RoNo != null && EF.Functions.ILike(a.RoNo, kw)))
                : query.Where(a => EF.Functions.Like(a.Code, kw) || EF.Functions.Like(a.CustomerName, kw) || EF.Functions.Like(a.Phone, kw) || (a.Plate != null && EF.Functions.Like(a.Plate, kw)) || EF.Functions.Like(a.ServiceType, kw) || (a.RoNo != null && EF.Functions.Like(a.RoNo, kw)));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var items = await query.OrderByDescending(a => a.PreferredAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                a.Id, a.Code, a.CustomerName, a.Phone, a.Vin, a.Plate, a.ServiceCode, a.ServiceType,
                a.PreferredAt, plannedEndAt = a.PlannedEndAt ?? a.PreferredAt.AddMinutes(a.EstimatedMinutes + a.BufferMinutes),
                a.DealerCode, a.Engineer, a.BayCode, a.AdvisorName, a.EstimatedMinutes, a.BufferMinutes, a.EstimatedCost,
                a.ActualCost, a.ActualMinutes, a.OdometerAtBooking, a.ChannelCode, a.IsWalkIn,
                a.DepositAmount, a.DepositStatus, a.PartsPreCheckStatus, a.RescheduleCount,
                status = a.Status.ToString(), statusText = Text(a.Status),
                a.RoNo, a.Note, a.CancelReason, a.ReasonCode, a.FaultAttribution,
                a.CreatedAt, a.ConfirmedAt, a.CheckedInAt, a.AssignedAt, a.WorkStartedAt, a.QcPassedAt, a.ReadyAt, a.DoneAt
            }).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    private async Task<Appointment?> Get(string code)
    {
        code = code.Trim().ToUpperInvariant();
        return await db.Appointments.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
    }

    public async Task<object?> DetailAsync(string code)
    {
        var a = await Get(code);
        if (a is null) return null;
        var logs = await db.BookingAuditLogs.AsNoTracking()
            .Where(l => l.OrgId == Org && l.EntityCode == a.Code)
            .OrderByDescending(l => l.CreatedAt).Take(20).ToListAsync();
        return new
        {
            a.Id, a.Code, a.CustomerName, a.Phone, a.Vin, a.Plate, a.ServiceCode, a.ServiceType, a.PreferredAt,
            plannedEndAt = PlannedEnd(a), a.DealerCode, a.Engineer, a.BayCode, a.AdvisorName,
            a.EstimatedMinutes, a.BufferMinutes, a.EstimatedCost, a.ActualCost, a.ActualMinutes,
            a.OdometerAtBooking, a.ChannelCode, a.IsWalkIn, a.DepositAmount, a.DepositStatus,
            a.PartsPreCheckStatus, a.RescheduleCount, a.RescheduledFromCode, a.RescheduledToCode,
            status = a.Status.ToString(), statusText = Text(a.Status),
            a.RoNo, a.Note, a.CancelReason, a.ReasonCode, a.FaultAttribution, a.QcPassedBy, a.ReworkCount,
            a.CreatedAt, a.ConfirmedAt, a.ArrivedAt, a.CheckedInAt, a.AssignedAt, a.WorkStartedAt, a.QcPassedAt, a.ReadyAt, a.DoneAt,
            auditLogs = logs
        };
    }

    public async Task<object?> ConfirmAsync(string code, ConfirmDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.Requested or ApptStatus.Waitlisted)) return null;
        var bay = string.IsNullOrWhiteSpace(dto.BayCode) ? a.BayCode : dto.BayCode.Trim().ToUpperInvariant();
        var eng = string.IsNullOrWhiteSpace(dto.Engineer) ? a.Engineer : dto.Engineer.Trim();

        await ValidateBayAndEngineerOverlapAsync(bay, eng, a.PreferredAt, a.EstimatedMinutes, a.BufferMinutes, a.DealerCode, a.Code);

        var prev = a.Status.ToString();
        a.Status = ApptStatus.Confirmed;
        a.Engineer = eng;
        a.BayCode = bay;
        if (!string.IsNullOrWhiteSpace(dto.AdvisorName)) a.AdvisorName = dto.AdvisorName.Trim();
        a.ConfirmedAt = DateTime.Now;
        a.PlannedEndAt ??= PlannedEnd(a);
        AddAudit(a.Code, "Confirm", prev, a.Status.ToString(), a.AdvisorName, null, $"Xác nhận SMS/ZNS · Khoang {bay ?? "—"} · KTV {eng ?? "—"}");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.Engineer, a.BayCode, a.AdvisorName, a.ConfirmedAt };
    }

    public async Task<object?> CheckInAsync(string code, CheckInDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.Confirmed or ApptStatus.Requested)) return null;
        if (!string.IsNullOrWhiteSpace(dto.BayCode))
        {
            var bay = dto.BayCode.Trim().ToUpperInvariant();
            await ValidateBayAndEngineerOverlapAsync(bay, a.Engineer, a.PreferredAt, a.EstimatedMinutes, a.BufferMinutes, a.DealerCode, a.Code);
            a.BayCode = bay;
        }
        var prev = a.Status.ToString();
        a.Status = ApptStatus.CheckedIn;
        a.ArrivedAt ??= DateTime.Now;
        a.CheckedInAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(dto.AdvisorName)) a.AdvisorName = dto.AdvisorName.Trim();
        a.RoNo = string.IsNullOrWhiteSpace(dto.RoNo) ? "RO" + DateTime.Now.ToString("yyMMddHHmmss") : dto.RoNo!.Trim();
        AddAudit(a.Code, "CheckIn", prev, a.Status.ToString(), a.AdvisorName, null, $"Check-in mở lệnh {a.RoNo}");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.RoNo, a.BayCode, a.CheckedInAt };
    }

    public async Task<object?> AssignBayAndTechAsync(string code, AssignBayTechDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.CheckedIn or ApptStatus.Confirmed or ApptStatus.AssignedBayAndTech)) return null;
        var bay = dto.BayCode.Trim().ToUpperInvariant();
        var eng = dto.Engineer.Trim();
        await ValidateBayAndEngineerOverlapAsync(bay, eng, a.PreferredAt, a.EstimatedMinutes, a.BufferMinutes, a.DealerCode, a.Code);

        var prev = a.Status.ToString();
        a.BayCode = bay;
        a.Engineer = eng;
        if (!string.IsNullOrWhiteSpace(dto.AdvisorName)) a.AdvisorName = dto.AdvisorName.Trim();
        a.AssignedAt = DateTime.Now;
        a.Status = ApptStatus.AssignedBayAndTech;
        AddAudit(a.Code, "AssignBayAndTech", prev, a.Status.ToString(), a.AdvisorName, null, $"Điều phối Khoang {bay} + KTV {eng}");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.BayCode, a.Engineer, a.AssignedAt };
    }

    public async Task<object?> StartServiceAsync(string code)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.AssignedBayAndTech or ApptStatus.CheckedIn)) return null;
        var prev = a.Status.ToString();
        a.Status = ApptStatus.InService;
        a.WorkStartedAt ??= DateTime.Now;
        AddAudit(a.Code, "StartService", prev, a.Status.ToString(), a.Engineer ?? "KTV", null, $"Xe vào cầu nâng {a.BayCode}");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.WorkStartedAt };
    }

    public async Task<object?> QualityCheckAsync(string code, QcDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.InService or ApptStatus.QualityCheck)) return null;
        var prev = a.Status.ToString();
        if (dto.Passed)
        {
            a.Status = ApptStatus.QualityCheck;
            a.QcPassedAt = DateTime.Now;
            a.QcPassedBy = dto.QcPassedBy ?? "Tổ trưởng QC";
            AddAudit(a.Code, "QualityCheck", prev, a.Status.ToString(), a.QcPassedBy, null, dto.Note ?? "Đang kiểm tra chất lượng QC");
        }
        else
        {
            a.Status = ApptStatus.InService;
            a.ReworkCount += 1;
            AddAudit(a.Code, "QcReturn", prev, a.Status.ToString(), dto.QcPassedBy ?? "Tổ trưởng QC", "QC_FAIL", dto.Note ?? "Trả lại KTV xử lý bổ sung");
        }
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.QcPassedAt, a.ReworkCount };
    }

    public async Task<object?> ReadyForPickupAsync(string code)
    {
        var a = await Get(code);
        if (a is null || a.Status is not ApptStatus.QualityCheck) return null;
        var prev = a.Status.ToString();
        a.Status = ApptStatus.ReadyForPickup;
        a.QcPassedAt ??= DateTime.Now;
        a.ReadyAt = DateTime.Now;
        AddAudit(a.Code, "ReadyForPickup", prev, a.Status.ToString(), a.AdvisorName ?? "CVDV", null, "Xe đạt QC, sẵn sàng bàn giao");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.ReadyAt };
    }

    public async Task<object?> DoneAsync(string code, DoneDto? dto = null)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.CheckedIn or ApptStatus.AssignedBayAndTech or ApptStatus.InService or ApptStatus.QualityCheck or ApptStatus.ReadyForPickup))
            return null;

        var prev = a.Status.ToString();
        a.Status = ApptStatus.Done;
        a.DoneAt = DateTime.Now;
        a.QcPassedAt ??= a.DoneAt;
        a.ReadyAt ??= a.DoneAt;
        a.ActualCost = dto?.ActualCost ?? (a.ActualCost ?? a.EstimatedCost);
        a.ActualMinutes = dto?.ActualMinutes ?? (a.ActualMinutes ?? (a.WorkStartedAt.HasValue ? Math.Max(15, (int)(a.DoneAt.Value - a.WorkStartedAt.Value).TotalMinutes) : a.EstimatedMinutes));
        if (a.DepositStatus == "Held") a.DepositStatus = "Applied";
        if (dto?.Odometer is > 0) a.OdometerAtBooking = dto.Odometer;

        // Auto-generate next periodic maintenance CareReminder (5k/10k/20k km rule) + CSAT 72h
        var nextKm = (a.OdometerAtBooking ?? 10000) + 5000;
        var ruleCode = nextKm % 40000 == 0 ? "CARE-40K" : nextKm % 20000 == 0 ? "CARE-20K" : nextKm % 10000 == 0 ? "CARE-10K" : "CARE-5K";
        bool hasNextMaint = await db.CareReminders.AnyAsync(r => r.OrgId == Org && r.SourceBookingCode == a.Code && r.CareType == "Maintenance");
        if (!hasNextMaint)
        {
            db.CareReminders.Add(new CareReminder
            {
                OrgId = Org,
                CustomerName = a.CustomerName,
                Phone = a.Phone,
                Vin = a.Vin,
                Plate = a.Plate,
                CareType = "Maintenance",
                RuleCode = ruleCode,
                SourceBookingCode = a.Code,
                IntervalKm = 5000,
                OdometerAtService = nextKm,
                DueDate = DateTime.Today.AddDays(180),
                Status = "Scheduled",
                DealerCode = a.DealerCode,
                Note = $"Tự động sinh từ {a.Code} · Mốc kỳ tới ~{nextKm:N0} km"
            });
            db.CareReminders.Add(new CareReminder
            {
                OrgId = Org,
                CustomerName = a.CustomerName,
                Phone = a.Phone,
                Vin = a.Vin,
                Plate = a.Plate,
                CareType = "CSAT72h",
                RuleCode = "CARE-CSAT72",
                SourceBookingCode = a.Code,
                DueDate = DateTime.Today.AddDays(3),
                Status = "Pending",
                DealerCode = a.DealerCode,
                Note = $"Khảo sát hài lòng 72h sau dịch vụ {a.Code} ({a.ServiceType})"
            });
        }

        AddAudit(a.Code, "Complete", prev, a.Status.ToString(), a.AdvisorName ?? "CVDV", null, $"Hoàn tất bàn giao · Thực thu {a.ActualCost:N0} đ");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.DoneAt, a.ActualCost, a.ActualMinutes };
    }

    public async Task<object?> CancelAsync(string code, bool noShow, string? reason = null, string? reasonCode = null, string? faultAttribution = null)
    {
        var a = await Get(code);
        if (a is null || a.Status is ApptStatus.Done or ApptStatus.Cancelled or ApptStatus.NoShow or ApptStatus.Rescheduled) return null;

        if (noShow && a.Status is not (ApptStatus.Requested or ApptStatus.Waitlisted or ApptStatus.Confirmed)) return null; // xe đã vào xưởng thì không phải vắng mặt

        var prev = a.Status.ToString();
        a.Status = noShow ? ApptStatus.NoShow : ApptStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason)) a.CancelReason = reason.Trim();
        a.ReasonCode = reasonCode ?? (noShow ? "NOSHOW-TIMEOUT" : "CAN-CUST-BUSY");
        a.FaultAttribution = faultAttribution ?? "Khách hàng";
        if (a.DepositStatus == "Held")
            a.DepositStatus = noShow ? "Forfeited" : "Refunded";

        // Update CustomerVehicle NoShow / Cancel count
        var cv = await db.CustomerVehicles.FirstOrDefaultAsync(x => x.OrgId == Org && x.Phone == a.Phone);
        if (cv != null)
        {
            if (noShow) cv.NoShowCount += 1;
            else cv.CancelCount += 1;
        }

        // Check waitlist candidates for Auto-Backfill
        var waitlistCandidates = await db.WaitlistEntries
            .Where(w => w.OrgId == Org && w.Status == "Waiting" && w.DealerCode == a.DealerCode && w.DesiredDate.Date == a.PreferredAt.Date)
            .OrderBy(w => w.Priority).Take(3).ToListAsync();
        foreach (var w in waitlistCandidates)
        {
            w.Status = "Offered";
            w.OfferedAt = DateTime.Now;
        }

        AddAudit(a.Code, noShow ? "NoShow" : "Cancel", prev, a.Status.ToString(), "Điều phối", a.ReasonCode, a.CancelReason ?? "Hủy lịch hẹn");
        await db.SaveChangesAsync();
        return new
        {
            a.Code, status = a.Status.ToString(), statusText = Text(a.Status),
            a.CancelReason, a.ReasonCode,
            backfillOffered = waitlistCandidates.Select(w => new { w.Code, w.CustomerName, w.Phone }).ToList()
        };
    }

    public async Task<object?> RescheduleAsync(string code, RescheduleDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status is ApptStatus.Done or ApptStatus.Cancelled or ApptStatus.NoShow or ApptStatus.Rescheduled) return null;
        if (a.Status is not (ApptStatus.Requested or ApptStatus.Waitlisted or ApptStatus.Confirmed))
            throw new InvalidOperationException($"Xe của lịch {a.Code} đã vào xưởng, không dời được.");
        if (dto.NewPreferredAt < DateTime.Now)
            throw new InvalidOperationException("Giờ hẹn mới đã qua, chọn thời gian khác.");
        if (a.RescheduleCount >= 2)
            throw new InvalidOperationException($"Lịch {a.Code} đã dời {a.RescheduleCount}/2 lần (đạt giới hạn tối đa).");

        var newBay = string.IsNullOrWhiteSpace(dto.BayCode) ? a.BayCode : dto.BayCode.Trim().ToUpperInvariant();
        var newEng = string.IsNullOrWhiteSpace(dto.Engineer) ? a.Engineer : dto.Engineer.Trim();

        await ValidateBayAndEngineerOverlapAsync(newBay, newEng, dto.NewPreferredAt, a.EstimatedMinutes, a.BufferMinutes, a.DealerCode, a.Code);

        var prevTime = a.PreferredAt;
        var prevStatus = a.Status.ToString();
        a.PreferredAt = dto.NewPreferredAt;
        a.PlannedEndAt = dto.NewPreferredAt.AddMinutes(a.EstimatedMinutes + a.BufferMinutes);
        a.BayCode = newBay;
        a.Engineer = newEng;
        a.RescheduleCount += 1;
        a.ReasonCode = dto.ReasonCode ?? "RESCH-CUST-REQ";
        a.Status = string.IsNullOrWhiteSpace(newBay) ? ApptStatus.Requested : ApptStatus.Confirmed;
        if (a.Status == ApptStatus.Confirmed) a.ConfirmedAt ??= DateTime.Now;
        a.Note = string.IsNullOrWhiteSpace(dto.Reason) ? a.Note : $"{a.Note} [Dời lịch: {dto.Reason}]".Trim();

        AddAudit(a.Code, "Reschedule", prevStatus, a.Status.ToString(), "CVDV", a.ReasonCode, $"Dời từ {prevTime:dd/MM HH:mm} -> {dto.NewPreferredAt:dd/MM HH:mm}");
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.PreferredAt, plannedEndAt = a.PlannedEndAt, a.BayCode, a.Engineer, a.RescheduleCount };
    }

    public async Task<object?> ReopenAsync(string code, ReopenDto dto)
    {
        var a = await Get(code);
        if (a is null) return null;
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new InvalidOperationException("Bắt buộc nhập lý do mở lại lịch hẹn.");

        if (a.Status is not (ApptStatus.Done or ApptStatus.Cancelled or ApptStatus.NoShow))
            throw new InvalidOperationException($"Lịch {a.Code} đang chạy, không cần mở lại.");
        await ValidateBayAndEngineerOverlapAsync(a.BayCode, a.Engineer, a.PreferredAt, a.EstimatedMinutes, a.BufferMinutes, a.DealerCode, a.Code);

        var prev = a.Status.ToString();
        a.Status = ApptStatus.Confirmed;
        a.ConfirmedAt ??= DateTime.Now;
        AddAudit(a.Code, "ManagerReopen", prev, a.Status.ToString(), dto.Actor ?? "Quản đốc Xưởng", "OVERRIDE", dto.Reason);
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status) };
    }

    public async Task<object> CalendarAsync(string date, string? dealer)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var q = db.Appointments.AsNoTracking().Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(a => a.DealerCode == dealer);
        var slots = await q.OrderBy(a => a.PreferredAt).Select(a => new
        {
            time = a.PreferredAt, plannedEndAt = a.PlannedEndAt ?? a.PreferredAt.AddMinutes(a.EstimatedMinutes + a.BufferMinutes),
            a.Code, a.CustomerName, a.Plate, a.ServiceType, a.Engineer, a.BayCode, a.AdvisorName,
            a.EstimatedMinutes, status = a.Status.ToString(), statusText = Text(a.Status)
        }).ToListAsync();
        return new { date = d.ToString("yyyy-MM-dd"), count = slots.Count, slots };
    }

    public async Task<object> DispatchBoardAsync(string date, string? dealer)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var dealerCode = string.IsNullOrWhiteSpace(dealer) ? null : dealer.Trim();

        var bayQuery = db.ServiceBays.AsNoTracking().Where(b => b.OrgId == Org && b.Active);
        if (dealerCode != null) bayQuery = bayQuery.Where(b => b.DealerCode == dealerCode);
        var bays = await bayQuery.OrderBy(b => b.SortOrder).ThenBy(b => b.Code).ToListAsync();

        var engQuery = db.Engineers.AsNoTracking().Where(e => e.OrgId == Org && e.Active);
        if (dealerCode != null) engQuery = engQuery.Where(e => e.DealerCode == dealerCode);
        var engineers = await engQuery.OrderBy(e => e.Code).ToListAsync();

        var shifts = await db.TechnicianShifts.AsNoTracking()
            .Where(s => s.OrgId == Org && s.WorkDate.Date == d.Date && (dealerCode == null || s.DealerCode == dealerCode))
            .ToListAsync();

        var blocks = await db.CalendarBlocks.AsNoTracking()
            .Where(blk => blk.OrgId == Org && blk.Active && blk.StartDateTime < d.Date.AddDays(1) && blk.EndDateTime > d.Date
                          && (dealerCode == null || blk.DealerCode == dealerCode))
            .ToListAsync();

        var appts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date && (dealerCode == null || a.DealerCode == dealerCode)
                        && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow && a.Status != ApptStatus.Rescheduled)
            .OrderBy(a => a.PreferredAt)
            .ToListAsync();

        var hours = Enumerable.Range(8, 10).ToArray(); // 08:00..17:00
        const int workMinutesPerDay = 540; // 08:00-17:00

        var bayRows = bays.Select(b =>
        {
            var bayAppts = appts.Where(a => a.BayCode == b.Code).ToList();
            int bookedMin = bayAppts.Sum(a => a.EstimatedMinutes);
            int capMin = Math.Max(1, b.CapacityPerSlot) * workMinutesPerDay;
            double utilPct = Math.Min(100, Math.Round(bookedMin * 100.0 / capMin, 1));
            return new
            {
                b.Code, b.Name, b.BayType, b.BayGroup, b.DealerCode, b.CapacityPerSlot,
                b.MaintenanceStatus, b.EvHighVoltageReady,
                bookedCount = bayAppts.Count,
                bookedMinutes = bookedMin,
                utilizationPct = utilPct,
                appointments = bayAppts.Select(a => new
                {
                    a.Code, a.CustomerName, a.Phone, a.Plate, a.ServiceType, a.Engineer, a.BayCode, a.AdvisorName,
                    a.PreferredAt, plannedEndAt = PlannedEnd(a), a.EstimatedMinutes, a.RoNo,
                    status = a.Status.ToString(), statusText = Text(a.Status)
                })
            };
        }).ToList();

        var techRows = engineers.Select(e =>
        {
            var shift = shifts.FirstOrDefault(s => s.EngineerCode == e.Code);
            var engAppts = appts.Where(a => a.Engineer == e.Name || a.Engineer == e.Code).ToList();
            int assignedMin = engAppts.Sum(a => a.EstimatedMinutes);
            int stdMin = Math.Max(60, e.DailyStdMinutes);
            return new
            {
                e.Code, e.Name, e.Skill, e.SkillLevel, e.TeamCode, e.DefaultBayCode, e.EfficiencyRate,
                dailyStdMinutes = stdMin,
                assignedMinutes = assignedMin,
                allocationPct = Math.Min(150, Math.Round(assignedMin * 100.0 / stdMin, 1)),
                shiftStatus = shift?.ShiftStatus ?? "Working",
                shiftTime = shift != null ? $"{shift.StartTime}-{shift.EndTime}" : "07:30-17:30",
                jobs = engAppts.Count,
                appointments = engAppts.Select(a => new
                {
                    a.Code, a.CustomerName, a.Plate, a.ServiceType, a.BayCode,
                    a.PreferredAt, plannedEndAt = PlannedEnd(a), a.EstimatedMinutes,
                    status = a.Status.ToString(), statusText = Text(a.Status)
                })
            };
        }).ToList();

        var unassigned = appts.Where(a => string.IsNullOrWhiteSpace(a.BayCode) || string.IsNullOrWhiteSpace(a.Engineer))
            .Select(a => new
            {
                a.Code, a.CustomerName, a.Phone, a.Plate, a.ServiceType, a.PreferredAt, plannedEndAt = PlannedEnd(a),
                a.BayCode, a.Engineer, a.EstimatedMinutes, status = a.Status.ToString(), statusText = Text(a.Status)
            }).ToList();

        var hourlyMatrix = hours.Select(h =>
        {
            var slotStart = d.Date.AddHours(h);
            var slotEnd = slotStart.AddHours(1);
            int totalCap = Math.Max(1, bays.Where(b => b.MaintenanceStatus == "Ready").Sum(b => b.CapacityPerSlot));
            int occupied = appts.Count(a => IntervalsOverlap(slotStart, slotEnd, a.PreferredAt, PlannedEnd(a)));
            return new
            {
                hour = $"{h:00}:00",
                capacity = totalCap,
                occupied,
                available = Math.Max(0, totalCap - occupied),
                utilizationPct = Math.Min(100, Math.Round(occupied * 100.0 / totalCap, 1))
            };
        }).ToList();

        return new
        {
            date = d.ToString("yyyy-MM-dd"),
            dealerCode = dealerCode ?? "ALL",
            bays = bayRows,
            engineers = techRows,
            unassigned,
            blocks,
            hourlyMatrix
        };
    }

    public async Task<object> SlotsAsync(string date, string? dealer, string? serviceCode = null)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var baysQuery = db.ServiceBays.AsNoTracking().Where(b => b.OrgId == Org && b.Active && b.MaintenanceStatus == "Ready");
        if (!string.IsNullOrWhiteSpace(dealer)) baysQuery = baysQuery.Where(b => b.DealerCode == dealer);

        ServiceCatalog? svc = null;
        if (!string.IsNullOrWhiteSpace(serviceCode))
        {
            svc = await db.ServiceCatalogs.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == Org && s.ServiceCode == serviceCode);
            if (svc != null) baysQuery = baysQuery.Where(b => b.BayType == svc.RequiredBayType);
        }

        var bays = await baysQuery.ToListAsync();
        var totalCap = Math.Max(1, bays.Sum(b => b.CapacityPerSlot));
        int durMin = svc?.StdDurationMinutes ?? 60;
        int bufMin = svc?.BufferMinutes ?? 15;

        var appts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date
                        && (string.IsNullOrWhiteSpace(dealer) || a.DealerCode == dealer)
                        && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow && a.Status != ApptStatus.Rescheduled)
            .ToListAsync();

        var bayCodeSet = bays.Select(b => b.Code).ToHashSet();
        var hours = Enumerable.Range(8, 10).Select(h =>
        {
            var slotStart = d.Date.AddHours(h);
            var slotEnd = slotStart.AddMinutes(durMin + bufMin);
            var booked = appts.Count(a =>
                (string.IsNullOrWhiteSpace(a.BayCode) || bayCodeSet.Contains(a.BayCode))
                && IntervalsOverlap(slotStart, slotEnd, a.PreferredAt, PlannedEnd(a)));
            return new { hour = $"{h:00}:00", capacity = totalCap, booked, available = Math.Max(0, totalCap - booked) };
        }).ToList();

        return new { date = d.ToString("yyyy-MM-dd"), serviceCode, requiredBayType = svc?.RequiredBayType, totalCapacityPerSlot = totalCap, hours };
    }

    // Opt-in public portal only. Legacy SlotsAsync/BookAsync and management callers stay intact.
    public async Task<PortalSlotAvailability> PortalSlotsAsync(string? date, string? dealer, string? serviceCode)
    {
        PortalSlotAvailability Unavailable() => new(date ?? "", dealer ?? "", serviceCode ?? "", null, null, 0,
            Array.Empty<PortalSlotHour>(), "unavailable");
        if (string.IsNullOrWhiteSpace(dealer) || dealer != dealer.Trim().ToUpperInvariant() ||
            string.IsNullOrWhiteSpace(serviceCode) || serviceCode != serviceCode.Trim() ||
            !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ||
            d.Date < DateTime.Today || d.Date >= DateTime.MaxValue.Date) return Unavailable();

        var workshop = await db.Dealers.AsNoTracking().SingleOrDefaultAsync(x => x.OrgId == Org && x.Active && x.Code == dealer);
        var service = await db.ServiceCatalogs.AsNoTracking().SingleOrDefaultAsync(x => x.OrgId == Org && x.Active && x.ServiceCode == serviceCode);
        if (workshop is null || service is null || string.IsNullOrWhiteSpace(service.Name) || service.Name != service.Name.Trim() ||
            string.IsNullOrWhiteSpace(service.RequiredBayType) || service.StdDurationMinutes <= 0 || service.BufferMinutes < 0 ||
            !TimeSpan.TryParseExact(workshop.OpenTime, @"hh\:mm", CultureInfo.InvariantCulture, out var opens) ||
            !TimeSpan.TryParseExact(workshop.CloseTime, @"hh\:mm", CultureInfo.InvariantCulture, out var closes) || opens >= closes)
            return Unavailable();
        var duration = (long)service.StdDurationMinutes + service.BufferMinutes;
        if (duration > 1440) return Unavailable(); // cannot fit a recorded daily opening window

        // Type is the existing native criterion; a configured CSV service restriction narrows it.
        var matching = await db.ServiceBays.AsNoTracking().Where(b => b.OrgId == Org && b.DealerCode == dealer &&
            b.Active && b.MaintenanceStatus == "Ready" && b.CapacityPerSlot > 0 && b.BayType == service.RequiredBayType)
            .Select(b => new { b.Code, b.CapacityPerSlot, b.SupportedServiceCodes }).ToListAsync();
        var bays = matching.Where(b => string.IsNullOrWhiteSpace(b.SupportedServiceCodes) ||
            b.SupportedServiceCodes.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Contains(serviceCode, StringComparer.Ordinal)).ToArray();
        var baseCapacity = bays.Sum(b => (long)b.CapacityPerSlot);
        if (baseCapacity > int.MaxValue) return Unavailable();
        var dayStart = d.Date;
        var dayEnd = dayStart.AddDays(1);
        var blocks = await db.CalendarBlocks.AsNoTracking().Where(b => b.OrgId == Org && b.Active && b.DealerCode == dealer &&
                b.StartDateTime < dayEnd && (b.StartDateTime >= dayStart || b.EndDateTime > dayStart))
            .Select(b => new { b.BlockScope, b.BayCode, b.StartDateTime, b.EndDateTime }).ToListAsync();
        if (blocks.Any(b => b.EndDateTime <= b.StartDateTime)) return Unavailable();

        // Include cross-date recorded overlaps; only scheduling fields, never customer/contact data.
        var records = await db.Appointments.AsNoTracking().Where(a => a.OrgId == Org && a.DealerCode == dealer &&
                a.PreferredAt < dayEnd && (a.PreferredAt >= dayStart || a.PlannedEndAt == null || a.PlannedEndAt > dayStart) &&
                a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow && a.Status != ApptStatus.Rescheduled)
            .Select(a => new { a.BayCode, a.PreferredAt, a.PlannedEndAt, a.EstimatedMinutes, a.BufferMinutes }).ToListAsync();
        var intervals = new List<(string? BayCode, DateTime Start, DateTime End)>();
        foreach (var a in records)
        {
            var minutes = (long)Math.Max(15, a.EstimatedMinutes) + Math.Max(0, a.BufferMinutes);
            if (a.PlannedEndAt is null && minutes > (DateTime.MaxValue - a.PreferredAt).TotalMinutes) return Unavailable();
            var end = a.PlannedEndAt ?? a.PreferredAt.AddMinutes(minutes);
            if (end <= a.PreferredAt) return Unavailable();
            if (end > dayStart) intervals.Add((a.BayCode, a.PreferredAt, end));
        }

        // Published hourly candidates only, not promise of technician availability or a reservation.
        var now = DateTime.Now; // same wall-clock convention as existing booking records
        var hours = Enumerable.Range(8, 10).Select(h =>
        {
            var start = dayStart.AddHours(h);
            var end = start.AddMinutes(duration);
            var within = start >= now && start.TimeOfDay >= opens && end.Date == dayStart && end.TimeOfDay <= closes;
            var availableBays = within ? bays.Where(bay => !blocks.Any(b =>
                IntervalsOverlap(start, end, b.StartDateTime, b.EndDateTime) &&
                (b.BlockScope == "Toàn xưởng" || string.IsNullOrWhiteSpace(b.BayCode) || b.BayCode == bay.Code))).ToArray()
                : bays.Take(0).ToArray();
            var capacity = availableBays.Sum(b => b.CapacityPerSlot);
            var overlapping = intervals.Where(a => IntervalsOverlap(start, end, a.Start, a.End)).ToList();
            var unassigned = overlapping.Count(a => string.IsNullOrWhiteSpace(a.BayCode));
            var booked = unassigned + overlapping.Count(a => !string.IsNullOrWhiteSpace(a.BayCode) &&
                availableBays.Any(b => b.Code == a.BayCode));
            var free = availableBays.Sum(b => Math.Max(0, b.CapacityPerSlot - overlapping.Count(a => a.BayCode == b.Code)));
            return new PortalSlotHour($"{h:00}:00", capacity, booked, Math.Max(0, free - unassigned));
        }).ToArray();
        return new PortalSlotAvailability(date!, dealer, serviceCode, service.Name, service.RequiredBayType, (int)baseCapacity, hours, "ready", workshop.Id, service.Id);
    }

    // Read-only preparation uses actual active native dealer/service PKs from the same availability calculation.
    public async Task<PortalBookingSelection?> PreparePortalAsync(BookDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone) ||
            !dto.ConsentAccepted || dto.PortalConsentConfirmed != true || dto.ChannelCode != "Portal" || dto.IsWalkIn || dto.CareReminderId is not null || dto.OdometerAtBooking is not null ||
            !string.IsNullOrEmpty(dto.BayCode) || !string.IsNullOrEmpty(dto.AdvisorName) ||
            dto.EstimatedMinutes is not null || dto.EstimatedCost is not null || dto.PreferredAt.Kind != DateTimeKind.Unspecified ||
            dto.PreferredAt.TimeOfDay.Ticks % TimeSpan.TicksPerHour != 0) return null;
        var slot = await PortalSlotsAsync(dto.PreferredAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dto.DealerCode, dto.ServiceCode);
        var hour = dto.PreferredAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (slot.State != "ready" || slot.DealerId is not > 0 || slot.ServiceId is not > 0 || slot.ServiceName != dto.ServiceType ||
            !slot.Hours.Any(s => s.Hour == hour && s.Available > 0)) return null;
        return new(slot.DealerId.Value, slot.ServiceId.Value, slot.Dealer, slot.ServiceCode, slot.ServiceName!, slot.Date, hour);
    }

    // Only the opted HTTP receipt service calls this with native expected PKs. Direct synthetic tests retain preflight.
    // No atomic reservation or server idempotency is asserted; BookAsync still returns Requested.
    public async Task<object> BookPortalAsync(BookDto dto, PortalBookingSelection? expected = null)
    {
        var selected = await PreparePortalAsync(dto);
        if (selected is null || (expected is not null && selected != expected))
            return new { accepted = false, reason = "availability-recheck", error = "Chưa thể gửi yêu cầu tại khung giờ đã chọn. Hãy kiểm tra lại lịch xưởng." };
        return await BookAsync(dto with { PortalScopeReceipt = null });
    }

    public async Task<object> StatsAsync()
    {
        var q = db.Appointments.AsNoTracking().Where(a => a.OrgId == Org);
        var byStatus = await q.GroupBy(a => a.Status).Select(g => new { s = g.Key, c = g.Count() }).ToListAsync();
        var byHour = (await q.Select(a => a.PreferredAt.Hour).ToListAsync())
            .GroupBy(h => h).OrderBy(g => g.Key)
            .Select(g => new { hour = $"{g.Key:00}:00", count = g.Count() }).ToList();
        int CountOf(ApptStatus st) => byStatus.FirstOrDefault(x => x.s == st)?.c ?? 0;

        var total = await q.CountAsync();
        var doneCnt = CountOf(ApptStatus.Done);
        var noShowCnt = CountOf(ApptStatus.NoShow);
        var arrivedCnt = doneCnt + CountOf(ApptStatus.CheckedIn) + CountOf(ApptStatus.AssignedBayAndTech) + CountOf(ApptStatus.InService) + CountOf(ApptStatus.QualityCheck) + CountOf(ApptStatus.ReadyForPickup);
        var showUpDenom = arrivedCnt + noShowCnt;
        var showUpRatePct = showUpDenom > 0 ? Math.Round(arrivedCnt * 100.0 / showUpDenom, 1) : (double?)null;
        var now = DateTime.Now;
        var latePending = await q.CountAsync(a => (a.Status == ApptStatus.Requested || a.Status == ApptStatus.Confirmed) && a.PreferredAt < now);

        return new
        {
            total,
            requested = CountOf(ApptStatus.Requested),
            confirmed = CountOf(ApptStatus.Confirmed),
            checkedIn = CountOf(ApptStatus.CheckedIn),
            assigned = CountOf(ApptStatus.AssignedBayAndTech),
            inService = CountOf(ApptStatus.InService),
            qualityCheck = CountOf(ApptStatus.QualityCheck),
            readyForPickup = CountOf(ApptStatus.ReadyForPickup),
            done = doneCnt,
            cancelled = CountOf(ApptStatus.Cancelled),
            noShow = noShowCnt,
            latePending,
            showUpRatePct,
            testDrivesOpen = await db.TestDriveBookings.AsNoTracking().CountAsync(t => t.OrgId == Org && (t.Status == "Scheduled" || t.Status == "Confirmed" || t.Status == "InProgress")),
            notificationsQueued = await db.NotificationQueueItems.AsNoTracking().CountAsync(n => n.OrgId == Org && (n.Status == "Queued" || n.Status == "Failed")),
            recallPending = await db.RecallBookingItems.AsNoTracking().CountAsync(r => r.OrgId == Org && r.Status != "Completed"),
            waitlisted = await db.WaitlistEntries.AsNoTracking().CountAsync(w => w.OrgId == Org && w.Status == "Waiting"),
            baysActive = await db.ServiceBays.AsNoTracking().CountAsync(b => b.OrgId == Org && b.Active),
            engineersActive = await db.Engineers.AsNoTracking().CountAsync(e => e.OrgId == Org && e.Active),
            careDue = await db.CareReminders.AsNoTracking().CountAsync(r => r.OrgId == Org && (r.Status == "Pending" || r.Status == "Due")),
            byHour
        };
    }

    // ===== Khoang dịch vụ (ServiceBay) =====
    public async Task<object> AddBayAsync(AddBayDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var b = await db.ServiceBays.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (b is null)
        {
            b = new ServiceBay
            {
                OrgId = Org, Code = code, Name = dto.Name.Trim(),
                BayType = string.IsNullOrWhiteSpace(dto.BayType) ? "Bảo dưỡng nhanh" : dto.BayType.Trim(),
                BayGroup = string.IsNullOrWhiteSpace(dto.BayGroup) ? "SCC" : dto.BayGroup.Trim(),
                DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
                SupportedServiceCodes = dto.SupportedServiceCodes,
                LiftCapacityTon = dto.LiftCapacityTon ?? 4.0m,
                EvHighVoltageReady = dto.EvHighVoltageReady,
                CapacityPerSlot = Math.Max(1, dto.CapacityPerSlot ?? 1),
                MaintenanceStatus = string.IsNullOrWhiteSpace(dto.MaintenanceStatus) ? "Ready" : dto.MaintenanceStatus.Trim(),
                SortOrder = dto.SortOrder ?? 1,
                Active = dto.Active
            };
            db.ServiceBays.Add(b);
        }
        else
        {
            b.Name = dto.Name.Trim();
            b.BayType = string.IsNullOrWhiteSpace(dto.BayType) ? b.BayType : dto.BayType.Trim();
            if (!string.IsNullOrWhiteSpace(dto.BayGroup)) b.BayGroup = dto.BayGroup.Trim();
            if (!string.IsNullOrWhiteSpace(dto.DealerCode)) b.DealerCode = dto.DealerCode.Trim();
            b.SupportedServiceCodes = dto.SupportedServiceCodes ?? b.SupportedServiceCodes;
            if (dto.LiftCapacityTon.HasValue) b.LiftCapacityTon = dto.LiftCapacityTon.Value;
            b.EvHighVoltageReady = dto.EvHighVoltageReady;
            b.CapacityPerSlot = Math.Max(1, dto.CapacityPerSlot ?? b.CapacityPerSlot);
            if (!string.IsNullOrWhiteSpace(dto.MaintenanceStatus)) b.MaintenanceStatus = dto.MaintenanceStatus.Trim();
            if (dto.SortOrder.HasValue) b.SortOrder = dto.SortOrder.Value;
            b.Active = dto.Active;
        }
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<bool> DeleteBayAsync(string code)
    {
        var key = code.Trim().ToUpperInvariant();
        var b = await db.ServiceBays.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (b is null) return false;
        var hasActiveAppt = await db.Appointments.AnyAsync(a => a.OrgId == Org && a.BayCode == key
            && (a.Status == ApptStatus.Requested
                || a.Status == ApptStatus.Confirmed
                || a.Status == ApptStatus.CheckedIn
                || a.Status == ApptStatus.AssignedBayAndTech
                || a.Status == ApptStatus.InService
                || a.Status == ApptStatus.QualityCheck
                || a.Status == ApptStatus.ReadyForPickup));
        if (hasActiveAppt)
            throw new InvalidOperationException($"Khoang {key} đang có lịch hẹn hoạt động, không thể xóa.");
        db.ServiceBays.Remove(b);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListBaysAsync(string? dealer, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var query = db.ServiceBays.AsNoTracking().Where(b => b.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(b => b.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(b => b.Code.ToLower().Contains(k) || b.Name.ToLower().Contains(k) || b.BayType.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderBy(b => b.SortOrder).ThenBy(b => b.Code)
            .AsNoTracking().Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    // ===== Kỹ thuật viên (Engineer) =====
    public async Task<object> AddEngineerAsync(AddEngineerDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var e = await db.Engineers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (e is null)
        {
            e = new Engineer
            {
                OrgId = Org, Code = code, Name = dto.Name.Trim(), Skill = dto.Skill,
                DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
                Phone = dto.Phone, Email = dto.Email,
                TeamCode = string.IsNullOrWhiteSpace(dto.TeamCode) ? "TEAM-A" : dto.TeamCode.Trim(),
                SkillLevel = string.IsNullOrWhiteSpace(dto.SkillLevel) ? "Senior" : dto.SkillLevel.Trim(),
                SkillTags = dto.SkillTags ?? dto.Skill,
                CertificationNo = dto.CertificationNo,
                EfficiencyRate = dto.EfficiencyRate ?? 1.05m,
                DailyStdMinutes = dto.DailyStdMinutes ?? 480,
                DefaultBayCode = dto.DefaultBayCode,
                Active = dto.Active
            };
            db.Engineers.Add(e);
        }
        else
        {
            e.Name = dto.Name.Trim();
            e.Skill = dto.Skill ?? e.Skill;
            if (!string.IsNullOrWhiteSpace(dto.DealerCode)) e.DealerCode = dto.DealerCode.Trim();
            e.Phone = dto.Phone ?? e.Phone;
            e.Email = dto.Email ?? e.Email;
            if (!string.IsNullOrWhiteSpace(dto.TeamCode)) e.TeamCode = dto.TeamCode.Trim();
            if (!string.IsNullOrWhiteSpace(dto.SkillLevel)) e.SkillLevel = dto.SkillLevel.Trim();
            e.SkillTags = dto.SkillTags ?? e.SkillTags;
            e.CertificationNo = dto.CertificationNo ?? e.CertificationNo;
            if (dto.EfficiencyRate.HasValue) e.EfficiencyRate = dto.EfficiencyRate.Value;
            if (dto.DailyStdMinutes.HasValue) e.DailyStdMinutes = dto.DailyStdMinutes.Value;
            e.DefaultBayCode = dto.DefaultBayCode ?? e.DefaultBayCode;
            e.Active = dto.Active;
        }
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteEngineerAsync(string code)
    {
        var key = code.Trim().ToUpperInvariant();
        var e = await db.Engineers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (e is null) return false;
        if (await db.Appointments.AnyAsync(a => a.OrgId == Org && (a.Engineer == e.Name || a.Engineer == e.Code)
            && a.Status != ApptStatus.Done && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow && a.Status != ApptStatus.Rescheduled))
            throw new InvalidOperationException($"Kỹ thuật viên {e.Name} đang có lịch hẹn, không thể xóa.");
        db.Engineers.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListEngineersAsync(string? dealer, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var query = db.Engineers.AsNoTracking().Where(e => e.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(e => e.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(e => e.Code.ToLower().Contains(k) || e.Name.ToLower().Contains(k) || (e.Skill != null && e.Skill.ToLower().Contains(k)) || (e.SkillTags != null && e.SkillTags.ToLower().Contains(k)));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderBy(e => e.Code).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> EngineerWorkloadAsync(string date, string? dealer)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var engs = db.Engineers.AsNoTracking().Where(x => x.OrgId == Org && x.Active);
        if (!string.IsNullOrWhiteSpace(dealer)) engs = engs.Where(x => x.DealerCode == dealer);
        var list = await engs.OrderBy(x => x.Code).ToListAsync();
        var appts = await db.Appointments.AsNoTracking().Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date
            && (a.Status == ApptStatus.Confirmed || a.Status == ApptStatus.CheckedIn
                || a.Status == ApptStatus.AssignedBayAndTech || a.Status == ApptStatus.InService || a.Status == ApptStatus.QualityCheck)).ToListAsync();
        var items = list.Select(e =>
        {
            var matched = appts.Where(a => a.Engineer == e.Name || a.Engineer == e.Code).ToList();
            return new
            {
                e.Code, e.Name, e.Skill, e.SkillLevel, e.SkillTags, e.DealerCode, e.DefaultBayCode, e.EfficiencyRate, e.DailyStdMinutes, e.Active,
                jobs = matched.Count,
                assignedMinutes = matched.Sum(a => a.EstimatedMinutes)
            };
        });
        return new { date = d.ToString("yyyy-MM-dd"), engineers = list.Count, items };
    }

    // ===== Chăm sóc KH dịch vụ (CareReminder) =====
    public async Task<object> CreateReminderAsync(CreateReminderDto dto)
    {
        var r = new CareReminder
        {
            OrgId = Org, CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone.Trim(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(), Plate = dto.Plate?.Trim().ToUpperInvariant(),
            CareType = string.IsNullOrWhiteSpace(dto.CareType) ? "Maintenance" : dto.CareType!.Trim(),
            DueDate = dto.DueDate, Note = dto.Note, Status = "Pending",
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            IntervalKm = dto.IntervalKm, RuleCode = dto.RuleCode
        };
        db.CareReminders.Add(r);
        await db.SaveChangesAsync();
        return new { r.Id, r.CustomerName, r.CareType, r.DueDate, r.Status, r.DealerCode };
    }

    public async Task<object> ListRemindersAsync(string? status, string? careType, string? dueBefore, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var query = db.CareReminders.AsNoTracking().Where(r => r.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status);
        if (!string.IsNullOrWhiteSpace(careType)) query = query.Where(r => r.CareType == careType);
        if (!string.IsNullOrWhiteSpace(dueBefore) && DateTime.TryParse(dueBefore, out var d)) query = query.Where(r => r.DueDate.Date <= d.Date);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(r => r.CustomerName.ToLower().Contains(k) || r.Phone.Contains(k) || (r.Plate != null && r.Plate.ToLower().Contains(k)));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderBy(r => r.DueDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new
            {
                r.Id, r.CustomerName, r.Phone, r.Vin, r.Plate, r.CareType, r.RuleCode, r.IntervalKm, r.OdometerAtService,
                r.DueDate, r.Status, r.Note, r.BookingCode, r.SourceBookingCode, r.AttemptCount, r.LastChannel,
                r.PromisedDate, r.CloseReasonCode, r.DealerCode, r.ContactedAt
            }).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object?> ContactReminderAsync(long id, string? note, string? channel = null, string? outcome = null, DateTime? promisedDate = null, string? contactedBy = null)
    {
        var r = await db.CareReminders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (r is null || r.Status is "Booked" or "Closed") return null;
        r.AttemptCount += 1;
        r.LastChannel = string.IsNullOrWhiteSpace(channel) ? "Call" : channel.Trim();
        r.ContactedAt = DateTime.Now;
        if (promisedDate.HasValue)
        {
            r.Status = "Promised";
            r.PromisedDate = promisedDate.Value;
        }
        else
        {
            r.Status = "Contacted";
        }
        if (!string.IsNullOrWhiteSpace(note)) r.Note = note.Trim();

        db.CareInteractionLogs.Add(new CareInteractionLog
        {
            OrgId = Org,
            CareReminderId = r.Id,
            Channel = r.LastChannel,
            Outcome = string.IsNullOrWhiteSpace(outcome) ? "Đã liên hệ" : outcome.Trim(),
            Note = note,
            ContactedBy = contactedBy ?? "CSKH",
            CreatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();
        return new { r.Id, r.Status, r.ContactedAt, r.AttemptCount, r.LastChannel, r.PromisedDate };
    }

    public async Task<object?> CloseReminderAsync(long id, CloseReminderDto dto)
    {
        var r = await db.CareReminders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (r is null || r.Status is "Booked" or "Closed") return null;
        r.Status = "Closed";
        r.CloseReasonCode = dto.ReasonCode;
        if (!string.IsNullOrWhiteSpace(dto.Note)) r.Note = dto.Note.Trim();
        db.CareInteractionLogs.Add(new CareInteractionLog
        {
            OrgId = Org, CareReminderId = r.Id, Channel = "System",
            Outcome = $"Đóng nhắc ({dto.ReasonCode})", Note = dto.Note, ContactedBy = "CSKH"
        });
        await db.SaveChangesAsync();
        return new { r.Id, r.Status, r.CloseReasonCode, r.Note };
    }

    private async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action)
    {
        if (!db.Database.IsRelational() || db.Database.CurrentTransaction is not null)
            return await action();

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var result = await action();
            await tx.CommitAsync();
            return result;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<object?> ConvertReminderAsync(long id, ConvertDto dto)
    {
        return await ExecuteInTransactionAsync<object?>(async () =>
        {
            var r = await db.CareReminders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
            if (r is null || r.Status == "Booked") return null;
            var svcType = !string.IsNullOrWhiteSpace(dto.ServiceType)
                ? dto.ServiceType
                : r.CareType switch
                {
                    "Maintenance" => "Bảo dưỡng định kỳ",
                    "Insurance" => "Đồng sơn bảo hiểm & Tái tục BH",
                    "WarrantyExpiry" => "Kiểm tra bảo hành điện tử",
                    _ => r.CareType
                };
            var book = await BookAsync(new BookDto(
                r.CustomerName, r.Phone, r.Vin, r.Plate, svcType,
                dto.PreferredAt, dto.DealerCode ?? r.DealerCode,
                $"Từ nhắc CSKH #{r.Id} ({r.CareType})",
                BayCode: dto.BayCode, ServiceCode: dto.ServiceCode, ChannelCode: "CareConvert", CareReminderId: r.Id));

            var json = JsonSerializer.SerializeToElement(book);
            string code = json.GetProperty("Code").GetString()!;

            if (!string.IsNullOrWhiteSpace(dto.BayCode) || !string.IsNullOrWhiteSpace(dto.Engineer))
                await ConfirmAsync(code, new ConfirmDto(dto.Engineer, dto.BayCode));

            r.Status = "Booked";
            r.BookingCode = code;
            await db.SaveChangesAsync();
            return new { r.Id, r.Status, bookingCode = code, dto.PreferredAt };
        });
    }

    public async Task<object> GetReminderLogsAsync(long id)
    {
        var logs = await db.CareInteractionLogs.AsNoTracking()
            .Where(l => l.OrgId == Org && l.CareReminderId == id)
            .OrderByDescending(l => l.CreatedAt).ToListAsync();
        return new { count = logs.Count, items = logs };
    }

    public async Task<object> CareStatsAsync()
    {
        var q = db.CareReminders.AsNoTracking().Where(r => r.OrgId == Org);
        var today = DateTime.Now.Date;
        return new
        {
            total = await q.CountAsync(),
            scheduled = await q.CountAsync(r => r.Status == "Scheduled"),
            pending = await q.CountAsync(r => r.Status == "Pending" || r.Status == "Due"),
            contacted = await q.CountAsync(r => r.Status == "Contacted"),
            promised = await q.CountAsync(r => r.Status == "Promised"),
            booked = await q.CountAsync(r => r.Status == "Booked"),
            closed = await q.CountAsync(r => r.Status == "Closed"),
            overdue = await q.CountAsync(r => (r.Status == "Pending" || r.Status == "Due") && r.DueDate.Date < today)
        };
    }

    // ===== Waitlist & Audit Logs =====
    public async Task<object> ListWaitlistAsync(string? dealer, string? status, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var q = db.WaitlistEntries.AsNoTracking().Where(w => w.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(w => w.DealerCode == dealer);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(w => w.Status == status);
        var total = await q.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await q.OrderBy(w => w.Priority).ThenBy(w => w.DesiredDate)
            .AsNoTracking().Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> CreateWaitlistAsync(CreateWaitlistDto dto)
    {
        var entry = new WaitlistEntry
        {
            OrgId = Org,
            Code = "WL" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(1000, 9999),
            CustomerName = dto.CustomerName.Trim(),
            Phone = dto.Phone.Trim(),
            Plate = dto.Plate?.Trim().ToUpperInvariant(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            ServiceCode = dto.ServiceCode,
            ServiceType = string.IsNullOrWhiteSpace(dto.ServiceType) ? "Bảo dưỡng 10.000 km" : dto.ServiceType.Trim(),
            DesiredDate = dto.DesiredDate,
            DesiredTimeRange = string.IsNullOrWhiteSpace(dto.DesiredTimeRange) ? "08:00-12:00" : dto.DesiredTimeRange.Trim(),
            Priority = Math.Clamp(dto.Priority, 1, 3),
            Status = "Waiting",
            Note = dto.Note
        };
        db.WaitlistEntries.Add(entry);
        await db.SaveChangesAsync();
        return entry;
    }

    public async Task<object?> PromoteWaitlistAsync(long id, PromoteWaitlistDto dto)
    {
        return await ExecuteInTransactionAsync<object?>(async () =>
        {
            var w = await db.WaitlistEntries.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
            if (w is null || w.Status is "Converted" or "Cancelled") return null;

            var booked = await BookAsync(new BookDto(
                w.CustomerName, w.Phone, w.Vin, w.Plate, w.ServiceType,
                dto.PreferredAt, w.DealerCode, $"Xếp lịch từ Waitlist {w.Code}. {w.Note}",
                BayCode: dto.BayCode, AdvisorName: dto.AdvisorName, ServiceCode: w.ServiceCode, ChannelCode: "Waitlist"));

            var json = JsonSerializer.SerializeToElement(booked);
            string code = json.GetProperty("Code").GetString()!;
            await ConfirmAsync(code, new ConfirmDto(dto.Engineer, dto.BayCode, dto.AdvisorName));

            w.Status = "Converted";
            w.ConvertedBookingCode = code;
            await db.SaveChangesAsync();
            return new { w.Id, w.Code, w.Status, bookingCode = code };
        });
    }

    public async Task<bool> CancelWaitlistAsync(long id)
    {
        var w = await db.WaitlistEntries.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (w is null || w.Status == "Converted") return false;
        w.Status = "Cancelled";
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListAuditLogsAsync(string? entityCode = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var q = db.BookingAuditLogs.AsNoTracking().Where(l => l.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(entityCode)) q = q.Where(l => l.EntityCode == entityCode.Trim().ToUpperInvariant());
        var total = await q.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await q.OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    // ===== WAVE 2-3: BAY BREAKDOWN, DEPOSIT, TEST-DRIVE FLEET, RECALL BOOKING, SMS/ZNS QUEUE =====

    public async Task<object> EmergencyBayBreakdownAsync(EmergencyBayBreakdownDto dto)
    {
        var bayCode = dto.BayCode.Trim().ToUpperInvariant();
        var bay = await db.ServiceBays.FirstOrDefaultAsync(b => b.OrgId == Org && b.Code == bayCode)
            ?? throw new InvalidOperationException($"Không tìm thấy khoang {bayCode}.");
        var d = DateTime.TryParse(dto.Date, out var parsed) ? parsed.Date : DateTime.Today;

        bay.MaintenanceStatus = dto.MaintenanceStatus is "Broken" or "Maintenance" ? dto.MaintenanceStatus : "Broken";
        var activeAppts = await db.Appointments
            .Where(a => a.OrgId == Org && a.BayCode == bayCode && a.PreferredAt.Date == d
                        && a.Status != ApptStatus.Done && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow && a.Status != ApptStatus.Rescheduled)
            .ToListAsync();

        var altBays = await db.ServiceBays.AsNoTracking()
            .Where(b => b.OrgId == Org && b.Active && b.MaintenanceStatus == "Ready" && b.Code != bayCode && b.DealerCode == bay.DealerCode)
            .OrderBy(b => b.BayType == bay.BayType ? 0 : 1).ThenBy(b => b.Code).ToListAsync();

        var altBayCodes = altBays.Select(b => b.Code).ToList();
        var dayBusyAppts = altBayCodes.Count == 0
            ? new List<Appointment>()
            : await db.Appointments.AsNoTracking()
                .Where(x => x.OrgId == Org && x.BayCode != null && altBayCodes.Contains(x.BayCode) && x.PreferredAt.Date == d
                            && x.Status != ApptStatus.Cancelled && x.Status != ApptStatus.NoShow && x.Status != ApptStatus.Rescheduled)
                .ToListAsync();
        var busyByBay = altBays.ToDictionary(
            b => b.Code,
            b => dayBusyAppts.Where(x => string.Equals(x.BayCode, b.Code, StringComparison.OrdinalIgnoreCase))
                .Select(x => (Start: x.PreferredAt, End: PlannedEnd(x)))
                .ToList(),
            StringComparer.OrdinalIgnoreCase);

        var reassigned = new List<object>();
        var unassignable = new List<object>();
        foreach (var appt in activeAppts)
        {
            var end = PlannedEnd(appt);
            string? targetBay = null;
            foreach (var cand in altBays)
            {
                var busy = busyByBay[cand.Code];
                if (busy.Count(x => IntervalsOverlap(appt.PreferredAt, end, x.Start, x.End)) < Math.Max(1, cand.CapacityPerSlot))
                {
                    targetBay = cand.Code;
                    break;
                }
            }
            if (targetBay != null)
            {
                var oldBay = appt.BayCode;
                appt.BayCode = targetBay;
                busyByBay[targetBay].Add((appt.PreferredAt, end));
                AddAudit(appt.Code, "BayBreakdownReassign", appt.Status.ToString(), appt.Status.ToString(), "Điều phối Khẩn cấp", dto.Reason ?? "Sự cố cầu nâng", $"{oldBay} -> {targetBay}");
                reassigned.Add(new { appt.Code, oldBay, newBay = targetBay });
            }
            else
            {
                unassignable.Add(new { appt.Code, appt.CustomerName, appt.PreferredAt });
            }
        }
        await db.SaveChangesAsync();
        return new { bayCode, bay.MaintenanceStatus, affected = activeAppts.Count, reassignedCount = reassigned.Count, unassignableCount = unassignable.Count, reassigned, unassignable };
    }

    public async Task<object?> UpdateDepositAsync(string code, DepositActionDto dto)
    {
        var a = await db.Appointments.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code.Trim().ToUpperInvariant());
        if (a is null) return null;
        var prev = a.DepositStatus;
        switch (dto.Action.Trim().ToLowerInvariant())
        {
            case "hold" when a.DepositStatus is "Applied" or "Forfeited":
            case "apply" or "refund" or "forfeit" when a.DepositStatus != "Held":
                throw new InvalidOperationException($"Tiền cọc của {a.Code} không ở trạng thái làm được thao tác này.");
            case "hold":
                if (dto.Amount <= 0 && a.DepositAmount <= 0) throw new InvalidOperationException("Nhập số tiền cọc đã thu.");
                if (dto.Amount > 0) a.DepositAmount = dto.Amount;
                a.DepositStatus = "Held";
                break;
            case "apply":
                a.DepositStatus = "Applied";
                break;
            case "refund":
                a.DepositStatus = "Refunded";
                break;
            case "forfeit":
                a.DepositStatus = "Forfeited";
                break;
            default:
                throw new InvalidOperationException("Action hợp lệ: Hold | Apply | Refund | Forfeit");
        }
        AddAudit(a.Code, $"Deposit:{a.DepositStatus}", prev, a.DepositStatus, "Thu ngân Xưởng", dto.Note, $"Số tiền: {a.DepositAmount:N0} đ");
        await db.SaveChangesAsync();
        return new { a.Code, a.DepositAmount, a.DepositStatus };
    }

    public async Task<object> ListTestDriveVehiclesAsync(string? dealer, string? q = null)
    {
        var query = db.TestDriveVehicles.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(x => x.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.Model.ToLower().Contains(k) || x.Plate.ToLower().Contains(k));
        }
        var items = await query.AsNoTracking().OrderBy(x => x.Code).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> UpsertTestDriveVehicleAsync(UpsertTestDriveVehicleDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var v = await db.TestDriveVehicles.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (v is null) { v = new TestDriveVehicle { OrgId = Org, Code = code }; db.TestDriveVehicles.Add(v); }
        v.DealerCode = dto.DealerCode.Trim();
        v.Model = dto.Model.Trim();
        v.SpecName = dto.SpecName.Trim();
        v.Plate = dto.Plate.Trim().ToUpperInvariant();
        v.FuelType = dto.FuelType;
        v.Color = dto.Color;
        v.OdoKm = Math.Max(0, dto.OdoKm);
        v.Status = dto.Status;
        v.Active = dto.Active;
        await db.SaveChangesAsync();
        return v;
    }

    public async Task<object> ListTestDriveBookingsAsync(string? status, string? dealer, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var query = db.TestDriveBookings.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim());
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(x => x.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.CustomerName.ToLower().Contains(k) || x.Phone.Contains(k) || x.Model.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderByDescending(x => x.StartAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> CreateTestDriveBookingAsync(CreateTestDriveBookingDto dto)
    {
        var vCode = dto.VehicleCode.Trim().ToUpperInvariant();
        var veh = await db.TestDriveVehicles.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == vCode && x.Active)
            ?? throw new InvalidOperationException($"Không tìm thấy xe lái thử {vCode} hoặc xe đang tạm khóa.");
        if (veh.Status == "Maintenance")
            throw new InvalidOperationException($"Xe lái thử {vCode} ({veh.Plate}) đang bảo trì.");

        var endAt = dto.StartAt.AddMinutes(Math.Clamp(dto.DurationMinutes, 20, 180));
        var sameDay = await db.TestDriveBookings.AsNoTracking()
            .Where(b => b.OrgId == Org && b.VehicleCode == vCode && b.StartAt.Date == dto.StartAt.Date
                        && (b.Status == "Scheduled" || b.Status == "Confirmed" || b.Status == "InProgress"))
            .ToListAsync();
        if (sameDay.Any(b => IntervalsOverlap(dto.StartAt, endAt, b.StartAt, b.EndAt)))
            throw new InvalidOperationException($"Xe lái thử {vCode} đã trùng lịch trong khung {dto.StartAt:HH:mm}–{endAt:HH:mm}.");

        var booking = new TestDriveBooking
        {
            OrgId = Org,
            Code = "TD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(1000, 9999),
            VehicleCode = vCode,
            Model = veh.Model,
            DealerCode = veh.DealerCode,
            CustomerName = dto.CustomerName.Trim(),
            Phone = dto.Phone.Trim(),
            DriverLicenseNo = dto.DriverLicenseNo?.Trim(),
            AdvisorName = string.IsNullOrWhiteSpace(dto.AdvisorName) ? "TVBH Showroom" : dto.AdvisorName.Trim(),
            StartAt = dto.StartAt,
            EndAt = endAt,
            StartOdoKm = veh.OdoKm,
            Status = "Confirmed",
            Note = dto.Note?.Trim()
        };
        db.TestDriveBookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    public async Task<object?> TransitionTestDriveAsync(string code, string action, TestDriveTransitionDto? dto = null)
    {
        var key = code.Trim().ToUpperInvariant();
        var b = await db.TestDriveBookings.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (b is null) return null;
        var veh = await db.TestDriveVehicles.FirstOrDefaultAsync(v => v.OrgId == Org && v.Code == b.VehicleCode);

        switch (action.ToLowerInvariant())
        {
            case "confirm" when b.Status == "Scheduled":
                b.Status = "Confirmed";
                break;
            case "start" when b.Status is "Scheduled" or "Confirmed":
                b.Status = "InProgress";
                b.StartOdoKm = dto?.OdoKm ?? veh?.OdoKm ?? b.StartOdoKm;
                if (veh != null) veh.Status = "OnDrive";
                break;
            case "complete" when b.Status is "Confirmed" or "InProgress":
                if (dto?.OdoKm.HasValue == true && b.StartOdoKm.HasValue && dto.OdoKm.Value < b.StartOdoKm.Value)
                    throw new InvalidOperationException("ODO trả xe lái thử không được nhỏ hơn ODO lúc xuất xe.");
                b.Status = "Completed";
                b.EndOdoKm = dto?.OdoKm;
                b.FeedbackRating = dto?.FeedbackRating;
                if (!string.IsNullOrWhiteSpace(dto?.Note)) b.Note = dto.Note.Trim();
                if (veh != null)
                {
                    veh.Status = "Ready";
                    if (b.EndOdoKm.HasValue && b.EndOdoKm.Value > veh.OdoKm) veh.OdoKm = b.EndOdoKm.Value;
                }
                break;
            case "cancel" or "noshow" when b.Status is "Scheduled" or "Confirmed":
                b.Status = action.Equals("noshow", StringComparison.OrdinalIgnoreCase) ? "NoShow" : "Cancelled";
                if (!string.IsNullOrWhiteSpace(dto?.Note)) b.Note = dto.Note.Trim();
                if (veh != null && veh.Status == "OnDrive") veh.Status = "Ready";
                break;
            default:
                return null;
        }
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<object> ListRecallCampaignsAsync()
    {
        var campaigns = await db.ServiceRecallCampaigns.AsNoTracking().Where(c => c.OrgId == Org).OrderByDescending(c => c.CreatedAt).ToListAsync();
        var items = await db.RecallBookingItems.AsNoTracking().Where(i => i.OrgId == Org).ToListAsync();
        return new
        {
            count = campaigns.Count,
            items = campaigns.Select(c => new
            {
                c.Id, c.CampaignCode, c.Title, c.ModelScope, c.Severity, c.EstimatedMinutes, c.PartsKitCode, c.Status, c.DueDate,
                affectedCount = Math.Max(c.AffectedCount, items.Count(x => x.CampaignCode == c.CampaignCode)),
                bookedCount = items.Count(x => x.CampaignCode == c.CampaignCode && x.Status == "Booked"),
                completedCount = items.Count(x => x.CampaignCode == c.CampaignCode && x.Status == "Completed")
            })
        };
    }

    public async Task<object> CreateRecallCampaignAsync(CreateRecallCampaignDto dto)
    {
        var code = dto.CampaignCode.Trim().ToUpperInvariant();
        if (await db.ServiceRecallCampaigns.AnyAsync(c => c.OrgId == Org && c.CampaignCode == code))
            throw new InvalidOperationException($"Chiến dịch triệu hồi {code} đã tồn tại.");
        var camp = new ServiceRecallCampaign
        {
            OrgId = Org,
            CampaignCode = code,
            Title = dto.Title.Trim(),
            ModelScope = dto.ModelScope.Trim(),
            Severity = dto.Severity,
            EstimatedMinutes = Math.Clamp(dto.EstimatedMinutes, 15, 480),
            PartsKitCode = dto.PartsKitCode?.Trim(),
            DueDate = dto.DueDate ?? DateTime.Today.AddDays(30)
        };
        db.ServiceRecallCampaigns.Add(camp);

        // Auto-match existing customer vehicles
        var matchingVehicles = await db.CustomerVehicles.Where(v => v.OrgId == Org && (dto.ModelScope == "ALL" || v.Model.Contains(dto.ModelScope))).ToListAsync();
        foreach (var v in matchingVehicles)
        {
            v.ActiveRecallCode = code;
            db.RecallBookingItems.Add(new RecallBookingItem
            {
                OrgId = Org,
                CampaignCode = code,
                Vin = v.Vin,
                CustomerName = v.FullName,
                Phone = v.Phone,
                Plate = v.Plate,
                Status = "PendingContact"
            });
        }
        camp.AffectedCount = matchingVehicles.Count;
        await db.SaveChangesAsync();
        return camp;
    }

    public async Task<object> ListRecallBookingsAsync(string? campaignCode, string? status, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var q = db.RecallBookingItems.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(campaignCode)) q = q.Where(x => x.CampaignCode == campaignCode.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim());
        var total = await q.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await q.OrderBy(x => x.Status).ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object?> BookRecallSlotAsync(long itemId, BookRecallSlotDto dto)
    {
        return await ExecuteInTransactionAsync<object?>(async () =>
        {
            var item = await db.RecallBookingItems.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == itemId);
            if (item is null || item.Status == "Completed") return null;
            var camp = await db.ServiceRecallCampaigns.FirstOrDefaultAsync(c => c.OrgId == Org && c.CampaignCode == item.CampaignCode);
            var bookRes = await BookAsync(new BookDto(
                item.CustomerName, item.Phone, item.Vin, item.Plate,
                $"Triệu hồi: {item.CampaignCode} ({camp?.Title ?? "Chiến dịch hãng"})",
                dto.PreferredAt, dto.DealerCode ?? item.DealerCode,
                $"Đặt lịch chiến dịch triệu hồi {item.CampaignCode}. {dto.Note}".Trim(),
                BayCode: dto.BayCode, EstimatedMinutes: camp?.EstimatedMinutes ?? 60, EstimatedCost: 0m,
                ServiceCode: "RECALL-SVC", ChannelCode: "CareConvert"));

            var json = JsonSerializer.SerializeToElement(bookRes);
            var apptCode = json.GetProperty("Code").GetString()!;
            await ConfirmAsync(apptCode, new ConfirmDto(dto.Engineer, dto.BayCode));

            item.AppointmentCode = apptCode;
            item.Status = "Booked";
            item.BookedAt = DateTime.Now;
            item.DealerCode = dto.DealerCode ?? item.DealerCode;
            if (camp != null) camp.BookedCount++;
            await db.SaveChangesAsync();
            return new { item.Id, item.CampaignCode, item.Vin, item.Status, appointmentCode = apptCode };
        });
    }

    public async Task<object?> CompleteRecallItemAsync(long itemId)
    {
        var item = await db.RecallBookingItems.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == itemId);
        if (item is null || item.Status == "Completed") return null;
        item.Status = "Completed";
        item.CompletedAt = DateTime.Now;
        var camp = await db.ServiceRecallCampaigns.FirstOrDefaultAsync(c => c.OrgId == Org && c.CampaignCode == item.CampaignCode);
        if (camp != null)
        {
            camp.CompletedCount++;
            var openRemaining = await db.RecallBookingItems.AsNoTracking().CountAsync(x => x.OrgId == Org && x.CampaignCode == item.CampaignCode && x.Status != "Completed" && x.Id != item.Id);
            if (openRemaining == 0) camp.Status = "Closed";
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> ListNotificationsAsync(string? status, string? type, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page);
        pageSize = pageSize is 15 or 25 or 50 ? pageSize : 25;
        var q = db.NotificationQueueItems.AsNoTracking().Where(n => n.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(n => n.Status == status.Trim());
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(n => n.NotificationType == type.Trim());
        var total = await q.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await q.OrderByDescending(n => n.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var summary = new
        {
            queued = await db.NotificationQueueItems.AsNoTracking().CountAsync(n => n.OrgId == Org && n.Status == "Queued"),
            sent = await db.NotificationQueueItems.AsNoTracking().CountAsync(n => n.OrgId == Org && n.Status == "Sent"),
            failed = await db.NotificationQueueItems.AsNoTracking().CountAsync(n => n.OrgId == Org && n.Status == "Failed")
        };
        return new { count = items.Count, total, page, pageSize, totalPages, summary, items };
    }

    public async Task<object> GenerateDueNotificationsAsync()
    {
        var now = DateTime.Now;
        var horizon = now.AddHours(28);
        var confirmed = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.Status == ApptStatus.Confirmed && a.PreferredAt >= now.AddMinutes(-30) && a.PreferredAt <= horizon)
            .ToListAsync();

        var existingRefs = (await db.NotificationQueueItems.AsNoTracking()
            .Where(n => n.OrgId == Org)
            .Select(n => new { n.RefEntityCode, n.NotificationType })
            .ToListAsync())
            .Select(x => $"{x.RefEntityCode}|{x.NotificationType}").ToHashSet();

        int added = 0;
        foreach (var a in confirmed)
        {
            var type = (a.PreferredAt - now).TotalHours <= 3 ? "T-2h" : "T-24h";
            if (!a.ConsentAccepted || existingRefs.Contains($"{a.Code}|{type}")) continue;
            db.NotificationQueueItems.Add(new NotificationQueueItem
            {
                OrgId = Org,
                Code = "NTF" + DateTime.Now.ToString("yyMMddHHmmss") + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                Channel = "ZNS",
                NotificationType = type,
                RecipientName = a.CustomerName,
                Phone = a.Phone,
                RefEntityCode = a.Code,
                DealerCode = a.DealerCode,
                TemplateCode = type == "T-2h" ? "ZNS-REMIND-2H" : "ZNS-REMIND-24H",
                PayloadText = $"Nhắc lịch hẹn {a.Code} ({a.Plate ?? "Ô tô"}) lúc {a.PreferredAt:HH:mm dd/MM} cho dịch vụ {a.ServiceType}.",
                ScheduledAt = now,
                Status = "Queued"
            });
            existingRefs.Add($"{a.Code}|{type}");
            added++;
        }

        var dueCare = await db.CareReminders.AsNoTracking()
            .Where(c => c.OrgId == Org && (c.Status == "Pending" || c.Status == "Due") && c.DueDate <= DateTime.Today.AddDays(7))
            .Take(20).ToListAsync();
        foreach (var c in dueCare)
        {
            var refKey = $"CARE-{c.Id}";
            if (existingRefs.Contains($"{refKey}|CareReminder")) continue;
            db.NotificationQueueItems.Add(new NotificationQueueItem
            {
                OrgId = Org,
                Code = "NTF" + DateTime.Now.ToString("yyMMddHHmmss") + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                Channel = "ZNS",
                NotificationType = "CareReminder",
                RecipientName = c.CustomerName,
                Phone = c.Phone,
                RefEntityCode = refKey,
                DealerCode = c.DealerCode,
                TemplateCode = "ZNS-CARE-DUE",
                PayloadText = $"Xe {c.Plate ?? ""} sắp đến hạn {c.CareType} ({c.DueDate:dd/MM/yyyy}). Đặt lịch ngay qua Zalo/Portal.",
                ScheduledAt = now,
                Status = "Queued"
            });
            existingRefs.Add($"{refKey}|CareReminder");
            added++;
        }

        await db.SaveChangesAsync();
        return new { generated = added };
    }

    public async Task<object?> ProcessNotificationAsync(long id, string action, QueueProcessDto? dto = null)
    {
        var item = await db.NotificationQueueItems.FirstOrDefaultAsync(n => n.OrgId == Org && n.Id == id);
        if (item is null) return null;
        var now = DateTime.Now;
        var act = action.Trim().ToLowerInvariant();
        if (item.Status is "Sent" or "Cancelled") return null; // không gửi hoặc hủy lần hai
        if (act == "cancel")
        {
            item.Status = "Cancelled";
            await db.SaveChangesAsync();
            return item;
        }
        if (act == "send" || act == "retry")
        {
            var inQuietHours = now.TimeOfDay < TimeSpan.FromMinutes(7 * 60 + 30) || now.TimeOfDay > TimeSpan.FromMinutes(20 * 60 + 30);
            if (inQuietHours && !(dto?.BypassQuietHours ?? false))
            {
                item.Status = "SkippedQuietHours";
                item.ErrorMessage = "Ngoài khung giờ gửi NĐ 91/2020 (07:30–20:30). Bật Override nếu tin khẩn cấp.";
                await db.SaveChangesAsync();
                return item;
            }
            item.Status = "Sent";
            item.SentAt = now;
            item.RetryCount += act == "retry" ? 1 : 0;
            item.ErrorMessage = null;
            await db.SaveChangesAsync();
            return item;
        }
        return null;
    }
}
