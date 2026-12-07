using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;

namespace MiniBooking.Services;

public record BookDto(string CustomerName, string Phone, string? Vin, string? Plate, string? ServiceType, DateTime PreferredAt, string? DealerCode, string? Note, string? BayCode = null, string? AdvisorName = null, int? EstimatedMinutes = null, decimal? EstimatedCost = null);
public record ConfirmDto(string? Engineer, string? BayCode = null, string? AdvisorName = null);
public record CheckInDto(string? RoNo, string? BayCode = null);
public record CreateReminderDto(string CustomerName, string Phone, string? Vin, string? Plate, string? CareType, DateTime DueDate, string? Note);
public record ContactDto(string? Note);
public record ConvertDto(DateTime PreferredAt, string? ServiceType, string? DealerCode);
public record AddEngineerDto(string Code, string Name, string? Skill, string? DealerCode);
public record AddBayDto(string Code, string Name, string? BayType, string? DealerCode, int? CapacityPerSlot = 1);

public interface IBookingService
{
    Task<object> BookAsync(BookDto dto);        // công khai (khách)
    Task<object?> StatusAsync(string code);     // công khai
    Task<object> ListAsync(string? status, string? dealer, string? date, string? q = null);
    Task<object?> DetailAsync(string code);
    Task<object?> ConfirmAsync(string code, ConfirmDto dto);
    Task<object?> CheckInAsync(string code, CheckInDto dto);
    Task<object?> DoneAsync(string code);
    Task<object?> CancelAsync(string code, bool noShow, string? reason = null);
    Task<object> CalendarAsync(string date, string? dealer);
    Task<object> SlotsAsync(string date, string? dealer);
    Task<object> StatsAsync();
    Task<object> CreateReminderAsync(CreateReminderDto dto);
    Task<object> ListRemindersAsync(string? status, string? careType, string? dueBefore);
    Task<object?> ContactReminderAsync(long id, string? note);
    Task<object?> ConvertReminderAsync(long id, ConvertDto dto);
    Task<object> CareStatsAsync();
    Task<object> AddEngineerAsync(AddEngineerDto dto);
    Task<object> ListEngineersAsync(string? dealer);
    Task<object> EngineerWorkloadAsync(string date, string? dealer);
    Task<object> AddBayAsync(AddBayDto dto);
    Task<object> ListBaysAsync(string? dealer);
}

public sealed class BookingService(AppDbContext db, ITenantContext tenant) : IBookingService
{
    private Guid Org => tenant.OrgId;
    private static readonly (ApptStatus, string)[] Steps = {
        (ApptStatus.Requested, "Chờ xác nhận"),
        (ApptStatus.Confirmed, "Đã xác nhận"),
        (ApptStatus.CheckedIn, "Đã tiếp nhận"),
        (ApptStatus.Done, "Hoàn tất"),
        (ApptStatus.Cancelled, "Đã hủy"),
        (ApptStatus.NoShow, "Không đến")
    };
    private static string Text(ApptStatus s) => Steps.First(x => x.Item1 == s).Item2;

    private async Task ValidateBayCapacityAsync(string? bayCode, DateTime preferredAt, string? excludeCode = null)
    {
        if (string.IsNullOrWhiteSpace(bayCode)) return;
        var code = bayCode.Trim().ToUpperInvariant();
        var bay = await db.ServiceBays.FirstOrDefaultAsync(b => b.OrgId == Org && b.Code == code && b.Active);
        if (bay is null) throw new InvalidOperationException($"Không tìm thấy khoang dịch vụ '{code}' hoặc khoang đang khóa.");
        var slotStart = new DateTime(preferredAt.Year, preferredAt.Month, preferredAt.Day, preferredAt.Hour, 0, 0);
        var slotEnd = slotStart.AddHours(1);
        var activeCount = await db.Appointments.CountAsync(a =>
            a.OrgId == Org && a.BayCode == code && a.Code != excludeCode
            && a.PreferredAt >= slotStart && a.PreferredAt < slotEnd
            && (a.Status == ApptStatus.Confirmed || a.Status == ApptStatus.CheckedIn));
        if (activeCount >= Math.Max(1, bay.CapacityPerSlot))
            throw new InvalidOperationException($"Khoang {code} đã kín lịch khung {slotStart:HH:mm} ({activeCount}/{bay.CapacityPerSlot} xe).");
    }

    public async Task<object> BookAsync(BookDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.BayCode))
            await ValidateBayCapacityAsync(dto.BayCode, dto.PreferredAt);
        var code = "AP" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
        var a = new Appointment
        {
            OrgId = Org, Code = code, CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone.Trim(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(), Plate = dto.Plate?.Trim().ToUpperInvariant(),
            ServiceType = string.IsNullOrWhiteSpace(dto.ServiceType) ? "Bảo dưỡng" : dto.ServiceType!.Trim(),
            PreferredAt = dto.PreferredAt, DealerCode = dto.DealerCode?.Trim() ?? "VN001",
            BayCode = dto.BayCode?.Trim().ToUpperInvariant(),
            AdvisorName = dto.AdvisorName?.Trim(),
            EstimatedMinutes = dto.EstimatedMinutes is > 0 ? dto.EstimatedMinutes.Value : 60,
            EstimatedCost = dto.EstimatedCost ?? 0,
            Note = dto.Note,
            Status = ApptStatus.Requested
        };
        db.Appointments.Add(a);
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), statusText = Text(a.Status), a.PreferredAt, a.BayCode };
    }

    public async Task<object?> StatusAsync(string code)
    {
        code = code.Trim().ToUpperInvariant();
        var a = await db.Appointments.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Code == code);
        if (a is null) return null;
        return new { a.Code, a.CustomerName, a.Plate, a.ServiceType, a.PreferredAt, status = a.Status.ToString(), statusText = Text(a.Status), a.Engineer, a.BayCode, a.AdvisorName, a.RoNo };
    }

    public async Task<object> ListAsync(string? status, string? dealer, string? date, string? q = null)
    {
        var query = db.Appointments.Where(a => a.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ApptStatus>(status, true, out var st)) query = query.Where(a => a.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(a => a.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var d)) query = query.Where(a => a.PreferredAt.Date == d.Date);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            var isPg = db.Database.IsNpgsql();
            query = isPg
                ? query.Where(a => EF.Functions.ILike(a.Code, kw) || EF.Functions.ILike(a.CustomerName, kw) || EF.Functions.ILike(a.Phone, kw) || (a.Plate != null && EF.Functions.ILike(a.Plate, kw)) || EF.Functions.ILike(a.ServiceType, kw))
                : query.Where(a => EF.Functions.Like(a.Code, kw) || EF.Functions.Like(a.CustomerName, kw) || EF.Functions.Like(a.Phone, kw) || (a.Plate != null && EF.Functions.Like(a.Plate, kw)) || EF.Functions.Like(a.ServiceType, kw));
        }
        var items = await query.OrderByDescending(a => a.PreferredAt).Take(500).Select(a => new
        {
            a.Code, a.CustomerName, a.Phone, a.Vin, a.Plate, a.ServiceType, a.PreferredAt,
            a.DealerCode, a.Engineer, a.BayCode, a.AdvisorName, a.EstimatedMinutes, a.EstimatedCost,
            status = a.Status.ToString(), statusText = Text(a.Status), a.RoNo, a.Note, a.CreatedAt, a.ConfirmedAt, a.CheckedInAt, a.DoneAt
        }).ToListAsync();
        return new { count = items.Count, items };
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
        return new
        {
            a.Code, a.CustomerName, a.Phone, a.Vin, a.Plate, a.ServiceType, a.PreferredAt,
            a.DealerCode, a.Engineer, a.BayCode, a.AdvisorName, a.EstimatedMinutes, a.EstimatedCost,
            status = a.Status.ToString(), statusText = Text(a.Status), a.RoNo, a.Note, a.CancelReason,
            a.CreatedAt, a.ConfirmedAt, a.CheckedInAt, a.DoneAt
        };
    }

    public async Task<object?> ConfirmAsync(string code, ConfirmDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status != ApptStatus.Requested) return null;
        var bay = string.IsNullOrWhiteSpace(dto.BayCode) ? a.BayCode : dto.BayCode.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(bay))
            await ValidateBayCapacityAsync(bay, a.PreferredAt, a.Code);
        a.Status = ApptStatus.Confirmed;
        a.Engineer = string.IsNullOrWhiteSpace(dto.Engineer) ? a.Engineer : dto.Engineer.Trim();
        a.BayCode = bay;
        if (!string.IsNullOrWhiteSpace(dto.AdvisorName)) a.AdvisorName = dto.AdvisorName.Trim();
        a.ConfirmedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), a.Engineer, a.BayCode, a.AdvisorName, a.ConfirmedAt };
    }

    public async Task<object?> CheckInAsync(string code, CheckInDto dto)
    {
        var a = await Get(code);
        if (a is null || a.Status is not (ApptStatus.Confirmed or ApptStatus.Requested)) return null;
        if (!string.IsNullOrWhiteSpace(dto.BayCode))
        {
            var bay = dto.BayCode.Trim().ToUpperInvariant();
            await ValidateBayCapacityAsync(bay, a.PreferredAt, a.Code);
            a.BayCode = bay;
        }
        a.Status = ApptStatus.CheckedIn; a.CheckedInAt = DateTime.Now;
        a.RoNo = string.IsNullOrWhiteSpace(dto.RoNo) ? "RO" + DateTime.Now.ToString("yyMMddHHmmss") : dto.RoNo!.Trim();
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), a.RoNo, a.BayCode, a.CheckedInAt };
    }

    public async Task<object?> DoneAsync(string code)
    {
        var a = await Get(code);
        if (a is null || a.Status != ApptStatus.CheckedIn) return null;
        a.Status = ApptStatus.Done; a.DoneAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), a.DoneAt };
    }

    public async Task<object?> CancelAsync(string code, bool noShow, string? reason = null)
    {
        var a = await Get(code);
        if (a is null || a.Status is ApptStatus.Done or ApptStatus.Cancelled or ApptStatus.NoShow) return null;
        a.Status = noShow ? ApptStatus.NoShow : ApptStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason)) a.CancelReason = reason.Trim();
        await db.SaveChangesAsync();
        return new { a.Code, status = a.Status.ToString(), a.CancelReason };
    }

    public async Task<object> CalendarAsync(string date, string? dealer)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var q = db.Appointments.Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(a => a.DealerCode == dealer);
        var slots = await q.OrderBy(a => a.PreferredAt).Select(a => new
        {
            time = a.PreferredAt, a.Code, a.CustomerName, a.Plate, a.ServiceType, a.Engineer, a.BayCode, a.AdvisorName, status = a.Status.ToString()
        }).ToListAsync();
        return new { date = d.ToString("yyyy-MM-dd"), count = slots.Count, slots };
    }

    public async Task<object> SlotsAsync(string date, string? dealer)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var bays = db.ServiceBays.Where(b => b.OrgId == Org && b.Active);
        if (!string.IsNullOrWhiteSpace(dealer)) bays = bays.Where(b => b.DealerCode == dealer);
        var totalCap = Math.Max(1, await bays.SumAsync(b => (int?)b.CapacityPerSlot) ?? 4);
        var appts = await db.Appointments.Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date
            && a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow).ToListAsync();
        var hours = Enumerable.Range(8, 10).Select(h =>
        {
            var booked = appts.Count(a => a.PreferredAt.Hour == h);
            return new { hour = $"{h:00}:00", capacity = totalCap, booked, available = Math.Max(0, totalCap - booked) };
        }).ToList();
        return new { date = d.ToString("yyyy-MM-dd"), totalCapacityPerSlot = totalCap, hours };
    }

    public async Task<object> StatsAsync()
    {
        var q = db.Appointments.Where(a => a.OrgId == Org);
        var byStatus = await q.GroupBy(a => a.Status).Select(g => new { s = g.Key, c = g.Count() }).ToListAsync();
        var byHour = (await q.Select(a => a.PreferredAt.Hour).ToListAsync())
            .GroupBy(h => h).OrderBy(g => g.Key)
            .Select(g => new { hour = $"{g.Key:00}:00", count = g.Count() }).ToList();
        return new
        {
            total = await q.CountAsync(),
            requested = byStatus.FirstOrDefault(x => x.s == ApptStatus.Requested)?.c ?? 0,
            confirmed = byStatus.FirstOrDefault(x => x.s == ApptStatus.Confirmed)?.c ?? 0,
            checkedIn = byStatus.FirstOrDefault(x => x.s == ApptStatus.CheckedIn)?.c ?? 0,
            done = byStatus.FirstOrDefault(x => x.s == ApptStatus.Done)?.c ?? 0,
            cancelled = byStatus.FirstOrDefault(x => x.s == ApptStatus.Cancelled)?.c ?? 0,
            noShow = byStatus.FirstOrDefault(x => x.s == ApptStatus.NoShow)?.c ?? 0,
            baysActive = await db.ServiceBays.CountAsync(b => b.OrgId == Org && b.Active),
            engineersActive = await db.Engineers.CountAsync(e => e.OrgId == Org && e.Active),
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
                DealerCode = dto.DealerCode?.Trim() ?? "VN001",
                CapacityPerSlot = Math.Max(1, dto.CapacityPerSlot ?? 1),
                Active = true
            };
            db.ServiceBays.Add(b);
        }
        else
        {
            b.Name = dto.Name.Trim();
            b.BayType = string.IsNullOrWhiteSpace(dto.BayType) ? b.BayType : dto.BayType.Trim();
            b.CapacityPerSlot = Math.Max(1, dto.CapacityPerSlot ?? b.CapacityPerSlot);
        }
        await db.SaveChangesAsync();
        return new { b.Code, b.Name, b.BayType, b.DealerCode, b.CapacityPerSlot, b.Active };
    }

    public async Task<object> ListBaysAsync(string? dealer)
    {
        var q = db.ServiceBays.Where(b => b.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(b => b.DealerCode == dealer.Trim());
        var items = await q.OrderBy(b => b.Code).Select(b => new { b.Code, b.Name, b.BayType, b.DealerCode, b.CapacityPerSlot, b.Active }).ToListAsync();
        return new { count = items.Count, items };
    }

    // ===== Kỹ thuật viên (Ser_Engineer) =====
    public async Task<object> AddEngineerAsync(AddEngineerDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var e = await db.Engineers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (e is null) { e = new Engineer { OrgId = Org, Code = code, Name = dto.Name.Trim(), Skill = dto.Skill, DealerCode = dto.DealerCode?.Trim() ?? "", Active = true }; db.Engineers.Add(e); }
        else { e.Name = dto.Name.Trim(); e.Skill = dto.Skill; e.DealerCode = dto.DealerCode?.Trim() ?? e.DealerCode; }
        await db.SaveChangesAsync();
        return new { e.Code, e.Name, e.Skill, e.DealerCode, e.Active };
    }

    public async Task<object> ListEngineersAsync(string? dealer)
    {
        var q = db.Engineers.Where(e => e.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(e => e.DealerCode == dealer.Trim());
        var items = await q.OrderBy(e => e.Code).Select(e => new { e.Code, e.Name, e.Skill, e.DealerCode, e.Active }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> EngineerWorkloadAsync(string date, string? dealer)
    {
        if (!DateTime.TryParse(date, out var d)) d = DateTime.Today;
        var engs = db.Engineers.Where(x => x.OrgId == Org && x.Active);
        if (!string.IsNullOrWhiteSpace(dealer)) engs = engs.Where(x => x.DealerCode == dealer);
        var list = await engs.OrderBy(x => x.Code).ToListAsync();
        var appts = await db.Appointments.Where(a => a.OrgId == Org && a.PreferredAt.Date == d.Date
            && (a.Status == ApptStatus.Confirmed || a.Status == ApptStatus.CheckedIn)).ToListAsync();
        var items = list.Select(e => new
        {
            e.Code, e.Name, e.Skill, e.DealerCode, e.Active,
            jobs = appts.Count(a => a.Engineer == e.Name || a.Engineer == e.Code)
        });
        return new { date = d.ToString("yyyy-MM-dd"), engineers = list.Count, items };
    }

    // ===== Chăm sóc KH dịch vụ (Ser_CustomerCare) =====
    public async Task<object> CreateReminderAsync(CreateReminderDto dto)
    {
        var r = new CareReminder
        {
            OrgId = Org, CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone.Trim(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(), Plate = dto.Plate?.Trim(),
            CareType = string.IsNullOrWhiteSpace(dto.CareType) ? "Maintenance" : dto.CareType!.Trim(),
            DueDate = dto.DueDate, Note = dto.Note, Status = "Pending"
        };
        db.CareReminders.Add(r);
        await db.SaveChangesAsync();
        return new { r.Id, r.CustomerName, r.CareType, r.DueDate, r.Status };
    }

    public async Task<object> ListRemindersAsync(string? status, string? careType, string? dueBefore)
    {
        var q = db.CareReminders.Where(r => r.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(r => r.Status == status);
        if (!string.IsNullOrWhiteSpace(careType)) q = q.Where(r => r.CareType == careType);
        if (!string.IsNullOrWhiteSpace(dueBefore) && DateTime.TryParse(dueBefore, out var d)) q = q.Where(r => r.DueDate.Date <= d.Date);
        var items = await q.OrderBy(r => r.DueDate).Take(500).Select(r => new
        {
            r.Id, r.CustomerName, r.Phone, r.Vin, r.Plate, r.CareType, r.DueDate, r.Status, r.Note, r.BookingCode, r.ContactedAt
        }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> ContactReminderAsync(long id, string? note)
    {
        var r = await db.CareReminders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (r is null || r.Status is "Booked" or "Closed") return null;
        r.Status = "Contacted"; r.ContactedAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(note)) r.Note = note;
        await db.SaveChangesAsync();
        return new { r.Id, r.Status, r.ContactedAt };
    }

    public async Task<object?> ConvertReminderAsync(long id, ConvertDto dto)
    {
        var r = await db.CareReminders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (r is null || r.Status == "Booked") return null;
        var book = await BookAsync(new BookDto(r.CustomerName, r.Phone, r.Vin, r.Plate,
            dto.ServiceType ?? (r.CareType == "Maintenance" ? "Bảo dưỡng định kỳ" : r.CareType),
            dto.PreferredAt, dto.DealerCode, $"Từ nhắc CSKH #{r.Id} ({r.CareType})"));
        var json = System.Text.Json.JsonSerializer.SerializeToElement(book);
        string code = json.GetProperty("Code").GetString()!;
        r.Status = "Booked"; r.BookingCode = code;
        await db.SaveChangesAsync();
        return new { r.Id, r.Status, bookingCode = code, dto.PreferredAt };
    }

    public async Task<object> CareStatsAsync()
    {
        var q = db.CareReminders.Where(r => r.OrgId == Org);
        var today = DateTime.Now.Date;
        return new
        {
            total = await q.CountAsync(),
            pending = await q.CountAsync(r => r.Status == "Pending"),
            contacted = await q.CountAsync(r => r.Status == "Contacted"),
            booked = await q.CountAsync(r => r.Status == "Booked"),
            overdue = await q.CountAsync(r => r.Status == "Pending" && r.DueDate.Date < today)
        };
    }
}
