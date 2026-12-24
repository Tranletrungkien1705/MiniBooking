using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;

namespace MiniBooking.Services;

public record UpsertDealerDto(
    string Code, string Name, string WorkshopType = "3S", string Address = "", string Province = "Hà Nội",
    string Hotline = "", string Email = "", string OpenTime = "07:30", string CloseTime = "17:30",
    string LunchStart = "12:00", string LunchEnd = "13:00", int SlotGranularityMinutes = 30,
    int WalkInQuotaPct = 20, int GraceMinutes = 30, int MaxRescheduleCount = 2, int AllowSameDayCancelHours = 4, bool Active = true);

public record UpsertServiceCatalogDto(
    string ServiceCode, string Name, string Category = "Bảo dưỡng", string RequiredBayType = "Bảo dưỡng nhanh",
    string? RequiredSkillTag = null, int StdDurationMinutes = 60, int BufferMinutes = 15, decimal StandardLaborHours = 1.0m,
    decimal BaseLaborFee = 450_000m, decimal EstimatedTotalCost = 1_500_000m, string? PartsKitCode = null,
    bool RequiresPartsPreCheck = false, bool DepositRequired = false, decimal DepositAmount = 0m,
    bool IsWarrantyFree = false, bool Active = true);

public record UpsertCareTemplateDto(
    string RuleCode, string Name, string CareType = "Maintenance", string TriggerEvent = "OdometerDue",
    int IntervalKm = 5000, int OffsetDays = 180, string ChannelPriority = "Zalo>SMS>Call",
    string? ZnsTemplateId = null, string MessageTemplate = "", int MaxRetries = 3, string AssignToRole = "CSKH", bool Active = true);

public record UpsertAdvisorDto(
    string Code, string FullName, string DealerCode = "VN001", string? Phone = null, string? Email = null,
    string RoleType = "Advisor", int MaxConcurrentCheckIns = 3, int DailyCapacityCount = 16, string ShiftGroup = "Hành chính", bool Active = true);

public record UpsertCustomerVehicleDto(
    string CustomerCode, string FullName, string Phone, string? Email = null, string CustomerType = "Cá nhân",
    string Tier = "Standard", string Vin = "", string Plate = "", string Brand = "Hyundai", string Model = "",
    int ModelYear = 2023, string FuelType = "Xăng", int OdometerLast = 0, DateTime? WarrantyEndDate = null,
    string? InsuranceCompany = null, DateTime? InsuranceExpiryDate = null, string? ActiveRecallCode = null,
    string PreferredChannel = "Zalo", bool ZnsOptIn = true, bool Active = true);

public record UpsertShiftDto(
    DateTime WorkDate, string DealerCode, string EngineerCode, string EngineerName,
    string ShiftCode = "Hành chính", string StartTime = "07:30", string EndTime = "17:30",
    string BreakStart = "12:00", string BreakEnd = "13:00", string ShiftStatus = "Working",
    string? OverrideBayCode = null, string? Note = null);

public record UpsertBlockDto(
    string BlockCode, string DealerCode, string BlockScope = "Theo khoang", string? BayCode = null,
    string BlockType = "Bảo trì cầu nâng", DateTime StartDateTime = default, DateTime EndDateTime = default,
    string Reason = "", string? CreatedBy = null, bool Active = true);

public record UpsertReasonCodeDto(
    string Code, string Category, string Name, string FaultAttribution = "Khách hàng",
    bool PenaltyApplies = false, bool RequireManagerApproval = false, int SortOrder = 1, bool Active = true);

public record UpsertChannelDto(
    string Code, string Name, string ChannelType = "Online", bool AutoConfirmEnabled = true,
    int MinLeadTimeMinutes = 120, int MaxAdvanceDays = 30, bool RequirePhoneOtp = false, bool Active = true);

public interface IMasterAndBiService
{
    Task<object> ListDealersAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> UpsertDealerAsync(UpsertDealerDto dto);
    Task<bool> DeleteDealerAsync(string code);

    Task<object> ListServiceCatalogsAsync(string? category, string? q, int page = 1, int pageSize = 25);
    Task<object> UpsertServiceCatalogAsync(UpsertServiceCatalogDto dto);
    Task<bool> DeleteServiceCatalogAsync(string serviceCode);

    Task<object> ListCareTemplatesAsync(string? careType, string? q, int page = 1, int pageSize = 25);
    Task<object> UpsertCareTemplateAsync(UpsertCareTemplateDto dto);
    Task<bool> DeleteCareTemplateAsync(string ruleCode);

    Task<object> ListAdvisorsAsync(string? dealer, string? q, int page = 1, int pageSize = 25);
    Task<object> UpsertAdvisorAsync(UpsertAdvisorDto dto);
    Task<bool> DeleteAdvisorAsync(string code);

    Task<object> ListCustomerVehiclesAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> UpsertCustomerVehicleAsync(UpsertCustomerVehicleDto dto);
    Task<bool> DeleteCustomerVehicleAsync(string customerCode);

    Task<object> ListShiftsAsync(string? date, string? dealer, string? q = null, int page = 1, int pageSize = 25);
    Task<object> UpsertShiftAsync(UpsertShiftDto dto);
    Task<bool> DeleteShiftAsync(long id);

    Task<object> ListBlocksAsync(string? dealer, string? q = null, int page = 1, int pageSize = 25);
    Task<object> UpsertBlockAsync(UpsertBlockDto dto);
    Task<bool> DeleteBlockAsync(string blockCode);

    Task<object> ListReasonCodesAsync(string? category, string? q = null, int page = 1, int pageSize = 25);
    Task<object> UpsertReasonCodeAsync(UpsertReasonCodeDto dto);
    Task<bool> DeleteReasonCodeAsync(string code);

    Task<object> ListChannelsAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> UpsertChannelAsync(UpsertChannelDto dto);
    Task<bool> DeleteChannelAsync(string code);

    Task<object> GetBiReportAsync(string? fromDate, string? toDate, string? dealer);
}

public sealed class MasterAndBiService(AppDbContext db, ITenantContext tenant) : IMasterAndBiService
{
    private Guid Org => tenant.OrgId;
    private static int NormSize(int ps) => ps < 1 ? 25 : Math.Clamp(ps, 1, 100);

    // 1. Dealers
    public async Task<object> ListDealersAsync(string? q, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.Dealers.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.Name.ToLower().Contains(k) || x.Province.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderBy(x => x.Code).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertDealerAsync(UpsertDealerDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var d = await db.Dealers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (d is null)
        {
            d = new Dealer { OrgId = Org, Code = code };
            db.Dealers.Add(d);
        }
        d.Name = dto.Name.Trim();
        d.WorkshopType = dto.WorkshopType;
        d.Address = dto.Address;
        d.Province = dto.Province;
        d.Hotline = dto.Hotline;
        d.Email = dto.Email;
        d.OpenTime = dto.OpenTime;
        d.CloseTime = dto.CloseTime;
        d.LunchStart = dto.LunchStart;
        d.LunchEnd = dto.LunchEnd;
        d.SlotGranularityMinutes = dto.SlotGranularityMinutes;
        d.WalkInQuotaPct = dto.WalkInQuotaPct;
        d.GraceMinutes = dto.GraceMinutes;
        d.MaxRescheduleCount = dto.MaxRescheduleCount;
        d.AllowSameDayCancelHours = dto.AllowSameDayCancelHours;
        d.Active = dto.Active;
        await db.SaveChangesAsync();
        return d;
    }

    public async Task<bool> DeleteDealerAsync(string code)
    {
        var key = code.Trim().ToUpperInvariant();
        var d = await db.Dealers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (d is null) return false;
        if (await db.ServiceBays.AnyAsync(b => b.OrgId == Org && b.DealerCode == key))
            throw new InvalidOperationException($"Chi nhánh {key} đang có khoang dịch vụ, không thể xóa.");
        db.Dealers.Remove(d);
        await db.SaveChangesAsync();
        return true;
    }

    // 2. ServiceCatalogs
    public async Task<object> ListServiceCatalogsAsync(string? category, string? q, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.ServiceCatalogs.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.ServiceCode.ToLower().Contains(k) || x.Name.ToLower().Contains(k) || x.RequiredBayType.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderBy(x => x.Category).ThenBy(x => x.ServiceCode)
            .AsNoTracking().Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertServiceCatalogAsync(UpsertServiceCatalogDto dto)
    {
        var code = dto.ServiceCode.Trim().ToUpperInvariant();
        var s = await db.ServiceCatalogs.FirstOrDefaultAsync(x => x.OrgId == Org && x.ServiceCode == code);
        if (s is null)
        {
            s = new ServiceCatalog { OrgId = Org, ServiceCode = code };
            db.ServiceCatalogs.Add(s);
        }
        s.Name = dto.Name.Trim();
        s.Category = dto.Category;
        s.RequiredBayType = dto.RequiredBayType;
        s.RequiredSkillTag = dto.RequiredSkillTag;
        s.StdDurationMinutes = Math.Max(15, dto.StdDurationMinutes);
        s.BufferMinutes = Math.Max(0, dto.BufferMinutes);
        s.StandardLaborHours = dto.StandardLaborHours;
        s.BaseLaborFee = dto.BaseLaborFee;
        s.EstimatedTotalCost = dto.EstimatedTotalCost;
        s.PartsKitCode = dto.PartsKitCode;
        s.RequiresPartsPreCheck = dto.RequiresPartsPreCheck;
        s.DepositRequired = dto.DepositRequired;
        s.DepositAmount = dto.DepositAmount;
        s.IsWarrantyFree = dto.IsWarrantyFree;
        s.Active = dto.Active;
        await db.SaveChangesAsync();
        return s;
    }

    public async Task<bool> DeleteServiceCatalogAsync(string serviceCode)
    {
        var key = serviceCode.Trim().ToUpperInvariant();
        var s = await db.ServiceCatalogs.FirstOrDefaultAsync(x => x.OrgId == Org && x.ServiceCode == key);
        if (s is null) return false;
        db.ServiceCatalogs.Remove(s);
        await db.SaveChangesAsync();
        return true;
    }

    // 3. CareTemplates
    public async Task<object> ListCareTemplatesAsync(string? careType, string? q, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.CareTemplates.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(careType)) query = query.Where(x => x.CareType == careType);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.RuleCode.ToLower().Contains(k) || x.Name.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderBy(x => x.RuleCode).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertCareTemplateAsync(UpsertCareTemplateDto dto)
    {
        var code = dto.RuleCode.Trim().ToUpperInvariant();
        var t = await db.CareTemplates.FirstOrDefaultAsync(x => x.OrgId == Org && x.RuleCode == code);
        if (t is null)
        {
            t = new CareTemplate { OrgId = Org, RuleCode = code };
            db.CareTemplates.Add(t);
        }
        t.Name = dto.Name.Trim();
        t.CareType = dto.CareType;
        t.TriggerEvent = dto.TriggerEvent;
        t.IntervalKm = dto.IntervalKm;
        t.OffsetDays = dto.OffsetDays;
        t.ChannelPriority = dto.ChannelPriority;
        t.ZnsTemplateId = dto.ZnsTemplateId;
        t.MessageTemplate = dto.MessageTemplate;
        t.MaxRetries = dto.MaxRetries;
        t.AssignToRole = dto.AssignToRole;
        t.Active = dto.Active;
        await db.SaveChangesAsync();
        return t;
    }

    public async Task<bool> DeleteCareTemplateAsync(string ruleCode)
    {
        var key = ruleCode.Trim().ToUpperInvariant();
        var t = await db.CareTemplates.FirstOrDefaultAsync(x => x.OrgId == Org && x.RuleCode == key);
        if (t is null) return false;
        db.CareTemplates.Remove(t);
        await db.SaveChangesAsync();
        return true;
    }

    // 4. ServiceAdvisors
    public async Task<object> ListAdvisorsAsync(string? dealer, string? q, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.ServiceAdvisors.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(x => x.DealerCode == dealer);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.FullName.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderBy(x => x.Code).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertAdvisorAsync(UpsertAdvisorDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var a = await db.ServiceAdvisors.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (a is null) { a = new ServiceAdvisor { OrgId = Org, Code = code }; db.ServiceAdvisors.Add(a); }
        a.FullName = dto.FullName.Trim();
        a.DealerCode = dto.DealerCode;
        a.Phone = dto.Phone;
        a.Email = dto.Email;
        a.RoleType = dto.RoleType;
        a.MaxConcurrentCheckIns = dto.MaxConcurrentCheckIns;
        a.DailyCapacityCount = dto.DailyCapacityCount;
        a.ShiftGroup = dto.ShiftGroup;
        a.Active = dto.Active;
        await db.SaveChangesAsync();
        return a;
    }

    public async Task<bool> DeleteAdvisorAsync(string code)
    {
        var key = code.Trim().ToUpperInvariant();
        var a = await db.ServiceAdvisors.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (a is null) return false;
        db.ServiceAdvisors.Remove(a);
        await db.SaveChangesAsync();
        return true;
    }

    // 5. CustomerVehicles
    public async Task<object> ListCustomerVehiclesAsync(string? q, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.CustomerVehicles.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.CustomerCode.ToLower().Contains(k) || x.FullName.ToLower().Contains(k)
                                     || x.Phone.Contains(k) || x.Plate.ToLower().Contains(k) || x.Vin.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderBy(x => x.CustomerCode).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertCustomerVehicleAsync(UpsertCustomerVehicleDto dto)
    {
        var code = dto.CustomerCode.Trim().ToUpperInvariant();
        var c = await db.CustomerVehicles.FirstOrDefaultAsync(x => x.OrgId == Org && x.CustomerCode == code);
        if (c is null)
        {
            c = new CustomerVehicle { OrgId = Org, CustomerCode = code, ConsentAccepted = true, ConsentAcceptedAt = DateTime.Now };
            db.CustomerVehicles.Add(c);
        }
        c.FullName = dto.FullName.Trim();
        c.Phone = dto.Phone.Trim();
        c.Email = dto.Email;
        c.CustomerType = dto.CustomerType;
        c.Tier = dto.Tier;
        c.Vin = dto.Vin.Trim().ToUpperInvariant();
        c.Plate = dto.Plate.Trim().ToUpperInvariant();
        c.Brand = dto.Brand;
        c.Model = dto.Model;
        c.ModelYear = dto.ModelYear;
        c.FuelType = dto.FuelType;
        c.OdometerLast = dto.OdometerLast;
        c.WarrantyEndDate = dto.WarrantyEndDate;
        c.InsuranceCompany = dto.InsuranceCompany;
        c.InsuranceExpiryDate = dto.InsuranceExpiryDate;
        c.ActiveRecallCode = dto.ActiveRecallCode;
        c.PreferredChannel = dto.PreferredChannel;
        c.ZnsOptIn = dto.ZnsOptIn;
        c.Active = dto.Active;
        await db.SaveChangesAsync();
        return c;
    }

    public async Task<bool> DeleteCustomerVehicleAsync(string customerCode)
    {
        var key = customerCode.Trim().ToUpperInvariant();
        var c = await db.CustomerVehicles.FirstOrDefaultAsync(x => x.OrgId == Org && x.CustomerCode == key);
        if (c is null) return false;
        db.CustomerVehicles.Remove(c);
        await db.SaveChangesAsync();
        return true;
    }

    // 6. TechnicianShifts
    public async Task<object> ListShiftsAsync(string? date, string? dealer, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.TechnicianShifts.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var d))
            query = query.Where(x => x.WorkDate.Date == d.Date);
        if (!string.IsNullOrWhiteSpace(dealer))
            query = query.Where(x => x.DealerCode == dealer);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x =>
                x.EngineerCode.ToLower().Contains(k) ||
                x.EngineerName.ToLower().Contains(k) ||
                x.DealerCode.ToLower().Contains(k) ||
                x.ShiftCode.ToLower().Contains(k) ||
                x.ShiftStatus.ToLower().Contains(k) ||
                (x.OverrideBayCode != null && x.OverrideBayCode.ToLower().Contains(k)) ||
                (x.Note != null && x.Note.ToLower().Contains(k)));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderByDescending(x => x.WorkDate).ThenBy(x => x.EngineerCode)
            .AsNoTracking().Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertShiftAsync(UpsertShiftDto dto)
    {
        var s = await db.TechnicianShifts.FirstOrDefaultAsync(x =>
            x.OrgId == Org && x.WorkDate.Date == dto.WorkDate.Date && x.EngineerCode == dto.EngineerCode);
        if (s is null)
        {
            s = new TechnicianShift { OrgId = Org, WorkDate = dto.WorkDate.Date, EngineerCode = dto.EngineerCode.Trim().ToUpperInvariant() };
            db.TechnicianShifts.Add(s);
        }
        s.DealerCode = dto.DealerCode;
        s.EngineerName = dto.EngineerName;
        s.ShiftCode = dto.ShiftCode;
        s.StartTime = dto.StartTime;
        s.EndTime = dto.EndTime;
        s.BreakStart = dto.BreakStart;
        s.BreakEnd = dto.BreakEnd;
        s.ShiftStatus = dto.ShiftStatus;
        s.OverrideBayCode = dto.OverrideBayCode;
        s.Note = dto.Note;
        await db.SaveChangesAsync();
        return s;
    }

    public async Task<bool> DeleteShiftAsync(long id)
    {
        var s = await db.TechnicianShifts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (s is null) return false;
        db.TechnicianShifts.Remove(s);
        await db.SaveChangesAsync();
        return true;
    }

    // 7. CalendarBlocks
    public async Task<object> ListBlocksAsync(string? dealer, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.CalendarBlocks.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(x => x.DealerCode == dealer);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x =>
                x.BlockCode.ToLower().Contains(k) ||
                x.DealerCode.ToLower().Contains(k) ||
                x.BlockScope.ToLower().Contains(k) ||
                x.BlockType.ToLower().Contains(k) ||
                x.Reason.ToLower().Contains(k) ||
                (x.BayCode != null && x.BayCode.ToLower().Contains(k)));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderByDescending(x => x.StartDateTime).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertBlockAsync(UpsertBlockDto dto)
    {
        var code = dto.BlockCode.Trim().ToUpperInvariant();
        var b = await db.CalendarBlocks.FirstOrDefaultAsync(x => x.OrgId == Org && x.BlockCode == code);
        if (b is null) { b = new CalendarBlock { OrgId = Org, BlockCode = code }; db.CalendarBlocks.Add(b); }
        b.DealerCode = dto.DealerCode;
        b.BlockScope = dto.BlockScope;
        b.BayCode = dto.BayCode;
        b.BlockType = dto.BlockType;
        b.StartDateTime = dto.StartDateTime == default ? DateTime.Today.AddHours(8) : dto.StartDateTime;
        b.EndDateTime = dto.EndDateTime == default ? b.StartDateTime.AddHours(2) : dto.EndDateTime;
        b.Reason = dto.Reason;
        b.CreatedBy = dto.CreatedBy ?? "Quản đốc Xưởng";
        b.Active = dto.Active;
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<bool> DeleteBlockAsync(string blockCode)
    {
        var key = blockCode.Trim().ToUpperInvariant();
        var b = await db.CalendarBlocks.FirstOrDefaultAsync(x => x.OrgId == Org && x.BlockCode == key);
        if (b is null) return false;
        db.CalendarBlocks.Remove(b);
        await db.SaveChangesAsync();
        return true;
    }

    // 8. ReasonCodes
    public async Task<object> ListReasonCodesAsync(string? category, string? q = null, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.ReasonCodes.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x =>
                x.Code.ToLower().Contains(k) ||
                x.Name.ToLower().Contains(k) ||
                x.Category.ToLower().Contains(k) ||
                x.FaultAttribution.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.Code).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertReasonCodeAsync(UpsertReasonCodeDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var r = await db.ReasonCodes.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (r is null) { r = new ReasonCode { OrgId = Org, Code = code }; db.ReasonCodes.Add(r); }
        r.Category = dto.Category;
        r.Name = dto.Name.Trim();
        r.FaultAttribution = dto.FaultAttribution;
        r.PenaltyApplies = dto.PenaltyApplies;
        r.RequireManagerApproval = dto.RequireManagerApproval;
        r.SortOrder = dto.SortOrder;
        r.Active = dto.Active;
        await db.SaveChangesAsync();
        return r;
    }

    public async Task<bool> DeleteReasonCodeAsync(string code)
    {
        var key = code.Trim().ToUpperInvariant();
        var r = await db.ReasonCodes.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (r is null) return false;
        db.ReasonCodes.Remove(r);
        await db.SaveChangesAsync();
        return true;
    }

    // 8b. BookingChannels
    public async Task<object> ListChannelsAsync(string? q, int page = 1, int pageSize = 25)
    {
        page = Math.Max(1, page); pageSize = NormSize(pageSize);
        var query = db.BookingChannels.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.Name.ToLower().Contains(k) || x.ChannelType.ToLower().Contains(k));
        }
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var items = await query.AsNoTracking().OrderBy(x => x.Code).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { count = items.Count, total, page, pageSize, totalPages, items };
    }

    public async Task<object> UpsertChannelAsync(UpsertChannelDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var ch = await db.BookingChannels.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (ch is null) { ch = new BookingChannel { OrgId = Org, Code = code }; db.BookingChannels.Add(ch); }
        ch.Name = dto.Name.Trim();
        ch.ChannelType = dto.ChannelType;
        ch.AutoConfirmEnabled = dto.AutoConfirmEnabled;
        ch.MinLeadTimeMinutes = Math.Max(0, dto.MinLeadTimeMinutes);
        ch.MaxAdvanceDays = Math.Max(1, dto.MaxAdvanceDays);
        ch.RequirePhoneOtp = dto.RequirePhoneOtp;
        ch.Active = dto.Active;
        await db.SaveChangesAsync();
        return ch;
    }

    public async Task<bool> DeleteChannelAsync(string code)
    {
        var key = code.Trim().ToUpperInvariant();
        var ch = await db.BookingChannels.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == key);
        if (ch is null) return false;
        db.BookingChannels.Remove(ch);
        await db.SaveChangesAsync();
        return true;
    }

    // 9. Workshop Booking BI Report
    public async Task<object> GetBiReportAsync(string? fromDate, string? toDate, string? dealer)
    {
        var from = DateTime.TryParse(fromDate, out var f) ? f.Date : DateTime.Today.AddDays(-7);
        var to = DateTime.TryParse(toDate, out var t) ? t.Date.AddDays(1) : DateTime.Today.AddDays(8);
        var dealerCode = string.IsNullOrWhiteSpace(dealer) ? null : dealer.Trim();

        var appts = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.PreferredAt >= from && a.PreferredAt < to
                        && (dealerCode == null || a.DealerCode == dealerCode))
            .ToListAsync();

        var bays = await db.ServiceBays.AsNoTracking()
            .Where(b => b.OrgId == Org && b.Active && (dealerCode == null || b.DealerCode == dealerCode))
            .OrderBy(b => b.Code).ToListAsync();

        var engineers = await db.Engineers.AsNoTracking()
            .Where(e => e.OrgId == Org && e.Active && (dealerCode == null || e.DealerCode == dealerCode))
            .OrderBy(e => e.Code).ToListAsync();

        var care = await db.CareReminders.AsNoTracking()
            .Where(c => c.OrgId == Org && (dealerCode == null || c.DealerCode == dealerCode))
            .ToListAsync();

        int daySpan = Math.Max(1, (int)(to - from).TotalDays);
        int workMinPerDay = 540;

        // 1. Bay Utilization
        var activeStatuses = new[]
        {
            ApptStatus.Confirmed, ApptStatus.CheckedIn, ApptStatus.AssignedBayAndTech,
            ApptStatus.InService, ApptStatus.QualityCheck, ApptStatus.ReadyForPickup, ApptStatus.Done
        };
        var activeAppts = appts.Where(a => activeStatuses.Contains(a.Status)).ToList();
        var bayStats = bays.Select(b =>
        {
            var matched = activeAppts.Where(a => a.BayCode == b.Code).ToList();
            int bookedMin = matched.Sum(a => a.EstimatedMinutes);
            int actualMin = matched.Where(a => a.ActualMinutes.HasValue).Sum(a => a.ActualMinutes!.Value);
            int availMin = Math.Max(1, b.CapacityPerSlot) * workMinPerDay * Math.Min(daySpan, 7);
            double utilPct = Math.Min(100, Math.Round(bookedMin * 100.0 / availMin, 1));
            return new
            {
                b.Code, b.Name, b.BayType, b.BayGroup, b.CapacityPerSlot,
                jobs = matched.Count, bookedMinutes = bookedMin, actualMinutes = actualMin,
                availableMinutes = availMin, utilizationPct = utilPct
            };
        }).ToList();

        double overallBayUtil = bayStats.Count > 0 ? Math.Round(bayStats.Average(x => x.utilizationPct), 1) : 0;

        // 2. Show-up, No-Show, Cancel & On-Time SLA
        int totalBooked = appts.Count;
        int noShowCount = appts.Count(a => a.Status == ApptStatus.NoShow);
        int cancelCount = appts.Count(a => a.Status == ApptStatus.Cancelled);
        int doneCount = appts.Count(a => a.Status == ApptStatus.Done);
        int checkedInOrFurther = appts.Count(a => a.Status is ApptStatus.CheckedIn or ApptStatus.AssignedBayAndTech or ApptStatus.InService or ApptStatus.QualityCheck or ApptStatus.ReadyForPickup or ApptStatus.Done);
        int confirmedPool = Math.Max(1, checkedInOrFurther + noShowCount + appts.Count(a => a.Status == ApptStatus.Confirmed));

        double noShowRate = Math.Round(noShowCount * 100.0 / confirmedPool, 1);
        double cancelRate = totalBooked > 0 ? Math.Round(cancelCount * 100.0 / totalBooked, 1) : 0;
        double showUpRate = Math.Round(checkedInOrFurther * 100.0 / confirmedPool, 1);

        // On-Time Delivery SLA: done within EstimatedMinutes + BufferMinutes
        var doneList = appts.Where(a => a.Status == ApptStatus.Done).ToList();
        int onTimeDone = doneList.Count(a => (a.ActualMinutes ?? a.EstimatedMinutes) <= a.EstimatedMinutes + a.BufferMinutes);
        double? onTimeDeliverySlaPct = doneList.Count > 0 ? Math.Round(onTimeDone * 100.0 / doneList.Count, 1) : (double?)null;

        var confirmDelays = appts.Where(a => a.ConfirmedAt.HasValue)
            .Select(a => Math.Max(1, Math.Min(120, (a.ConfirmedAt!.Value - a.CreatedAt).TotalMinutes))).ToList();
        double? avgConfirmSlaMin = confirmDelays.Count > 0 ? Math.Round(confirmDelays.Average(), 1) : (double?)null;

        var checkinWaits = appts.Where(a => a.CheckedInAt.HasValue && a.ArrivedAt.HasValue)
            .Select(a => Math.Max(1, (a.CheckedInAt!.Value - a.ArrivedAt!.Value).TotalMinutes)).ToList();
        double? avgCheckInWaitMin = checkinWaits.Count > 0 ? Math.Round(checkinWaits.Average(), 1) : (double?)null;

        // 3. Technician Productivity
        var techStats = engineers.Select(e =>
        {
            var matched = activeAppts.Where(a => a.Engineer == e.Name || a.Engineer == e.Code).ToList();
            int assignedMin = matched.Sum(a => a.EstimatedMinutes);
            int actualMin = matched.Sum(a => a.ActualMinutes ?? a.EstimatedMinutes);
            int shiftMin = Math.Max(60, e.DailyStdMinutes) * Math.Min(daySpan, 7);
            double allocPct = Math.Min(120, Math.Round(assignedMin * 100.0 / shiftMin, 1));
            double effPct = actualMin > 0 ? Math.Round(assignedMin * 100.0 / actualMin, 1) : (double)e.EfficiencyRate * 100;
            int reworks = matched.Sum(a => a.ReworkCount);
            decimal estRev = matched.Sum(a => a.ActualCost ?? a.EstimatedCost);
            return new
            {
                e.Code, e.Name, e.SkillLevel, e.TeamCode,
                jobs = matched.Count,
                assignedMinutes = assignedMin,
                actualMinutes = actualMin,
                allocationRatePct = allocPct,
                productivityPct = Math.Round(effPct, 1),
                reworkCount = reworks,
                revenue = estRev
            };
        }).ToList();

        // 4. Revenue Forecast vs Realized
        decimal estRevenue = activeAppts.Sum(a => a.EstimatedCost);
        decimal realizedRevenue = doneList.Sum(a => a.ActualCost ?? a.EstimatedCost);
        decimal aro = doneList.Count > 0 ? Math.Round(realizedRevenue / doneList.Count, 0) : 0m;

        // 5. Daily Trend
        var dailyTrend = appts.GroupBy(a => a.PreferredAt.Date).OrderBy(g => g.Key).Select(g => new
        {
            date = g.Key.ToString("dd/MM"),
            total = g.Count(),
            done = g.Count(x => x.Status == ApptStatus.Done),
            noShow = g.Count(x => x.Status == ApptStatus.NoShow),
            cancelled = g.Count(x => x.Status == ApptStatus.Cancelled),
            revenue = g.Where(x => x.Status != ApptStatus.Cancelled && x.Status != ApptStatus.NoShow).Sum(x => x.ActualCost ?? x.EstimatedCost)
        }).ToList();

        // 6. Care Retention Funnel
        int careDue = care.Count;
        int careContacted = care.Count(c => c.Status is "Contacted" or "Promised" or "Booked");
        int careBooked = care.Count(c => c.Status == "Booked");

        // 7. Fault attribution breakdown
        var reasonBreakdown = appts.Where(a => a.Status is ApptStatus.Cancelled or ApptStatus.NoShow)
            .GroupBy(a => a.FaultAttribution ?? "Khách hàng")
            .Select(g => new { fault = g.Key, count = g.Count() }).ToList();

        // 8. Wave 3 Depth: Hourly Utilization Heatmap (R01), No-Show Watchlist (R03), Deposit Recon (R04), SLA Breaches (R06), Parts Readiness (R07), Audit & ND13 Consent (R08)
        int totalBayCap = Math.Max(1, bays.Sum(b => b.CapacityPerSlot));
        var hourlyUtilization = Enumerable.Range(8, 10).Select(h =>
        {
            int count = activeAppts.Count(a => a.PreferredAt.Hour == h);
            double util = Math.Min(100, Math.Round(count * 100.0 / (totalBayCap * Math.Max(1, Math.Min(daySpan, 7))), 1));
            int idleMinutes = Math.Max(0, (totalBayCap * Math.Min(daySpan, 7) - count) * 60);
            return new { hour = $"{h:00}:00", bookings = count, utilizationPct = util, idleLossMinutes = idleMinutes };
        }).ToList();

        var noShowDetails = appts
            .Where(a => a.Status is ApptStatus.NoShow or ApptStatus.Cancelled)
            .OrderByDescending(a => a.PreferredAt)
            .Select(a => new
            {
                a.Code, a.CustomerName, a.Phone, a.Plate, a.ServiceType, a.PreferredAt,
                status = a.Status.ToString(), a.ReasonCode, fault = a.FaultAttribution ?? "Khách hàng", a.CancelReason, a.DepositStatus
            }).ToList();

        var deposits = new
        {
            heldCount = appts.Count(a => a.DepositStatus == "Held"),
            heldAmount = appts.Where(a => a.DepositStatus == "Held").Sum(a => a.DepositAmount),
            appliedAmount = appts.Where(a => a.DepositStatus == "Applied").Sum(a => a.DepositAmount),
            refundedAmount = appts.Where(a => a.DepositStatus == "Refunded").Sum(a => a.DepositAmount),
            forfeitedAmount = appts.Where(a => a.DepositStatus == "Forfeited").Sum(a => a.DepositAmount)
        };

        var slaBreaches = new
        {
            confirmOver15m = appts.Count(a => a.ConfirmedAt.HasValue && (a.ConfirmedAt.Value - a.CreatedAt).TotalMinutes > 15),
            checkInOver10m = appts.Count(a => a.CheckedInAt.HasValue && a.ArrivedAt.HasValue && (a.CheckedInAt.Value - a.ArrivedAt.Value).TotalMinutes > 10),
            deliveryOverdue = doneList.Count(a => (a.ActualMinutes ?? a.EstimatedMinutes) > a.EstimatedMinutes + a.BufferMinutes)
        };

        var tomorrowEnd = DateTime.Today.AddDays(3);
        var partsReadiness = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == Org && a.PreferredAt >= DateTime.Today && a.PreferredAt <= tomorrowEnd
                        && (dealerCode == null || a.DealerCode == dealerCode)
                        && (a.Status == ApptStatus.Requested || a.Status == ApptStatus.Confirmed))
            .OrderBy(a => a.PreferredAt)
            .Select(a => new
            {
                a.Code, a.CustomerName, a.Plate, a.ServiceCode, a.ServiceType, a.PreferredAt, a.PartsPreCheckStatus
            }).ToListAsync();

        var audits = await db.BookingAuditLogs.AsNoTracking().Where(l => l.OrgId == Org).OrderByDescending(l => l.CreatedAt).Take(200).ToListAsync();
        var customers = await db.CustomerVehicles.AsNoTracking().Where(c => c.OrgId == Org).ToListAsync();
        var auditCompliance = new
        {
            totalAudits = audits.Count,
            reopenOverrides = audits.Count(l => l.Action is "ManagerReopen" or "BayBreakdownReassign"),
            totalReschedules = appts.Sum(a => a.RescheduleCount),
            nd13ConsentPct = customers.Count > 0 ? Math.Round(customers.Count(c => c.ConsentAccepted) * 100.0 / customers.Count, 1) : (double?)null,
            znsOptInPct = customers.Count > 0 ? Math.Round(customers.Count(c => c.ZnsOptIn) * 100.0 / customers.Count, 1) : (double?)null
        };

        return new
        {
            period = new { from = from.ToString("yyyy-MM-dd"), to = to.AddDays(-1).ToString("yyyy-MM-dd"), dealer = dealerCode ?? "ALL" },
            kpis = new
            {
                totalBookings = totalBooked,
                doneCount,
                bayUtilizationPct = overallBayUtil,
                noShowRatePct = noShowRate,
                cancelRatePct = cancelRate,
                showUpRatePct = showUpRate,
                onTimeDeliverySlaPct,
                avgConfirmSlaMin,
                avgCheckInWaitMin,
                estimatedRevenue = estRevenue,
                realizedRevenue,
                aro,
                careContactRatePct = careDue > 0 ? Math.Round(careContacted * 100.0 / careDue, 1) : 0,
                careConversionRatePct = careContacted > 0 ? Math.Round(careBooked * 100.0 / careContacted, 1) : 0,
                partsShortageRiskCount = partsReadiness.Count(p => p.PartsPreCheckStatus == "ShortageRisk")
            },
            bayStats,
            techStats,
            dailyTrend,
            reasonBreakdown,
            careFunnel = new[]
            {
                new { stage = "Đến hạn nhắc", count = careDue },
                new { stage = "Đã liên hệ", count = careContacted },
                new { stage = "Đã đặt lịch", count = careBooked }
            },
            hourlyUtilization,
            noShowDetails,
            revenueReconciliation = deposits,
            slaBreaches,
            partsReadiness,
            auditCompliance
        };
    }
}
