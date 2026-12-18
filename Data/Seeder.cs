using Microsoft.EntityFrameworkCore;
using MiniBooking.Models;
using Serilog;

namespace MiniBooking.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        await MigrateSqliteAutoAsync(db);
        await MigratePostgresAutoAsync(db);

        var orgId = TenantContext.DefaultOrgId;
        if (!await db.Orgs.AnyAsync(o => o.Id == orgId))
        {
            db.Orgs.Add(new Org { Id = orgId, Name = "Xưởng Dịch vụ Ô tô Trung tâm", ApiKey = "demo-booking" });
            await db.SaveChangesAsync();
        }

        await SeedRichEnterpriseDataAsync(db);
    }

    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var today = DateTime.Today;
        var now = DateTime.Now;

        // 0. Chi nhánh & Xưởng dịch vụ (Dealers)
        var seedDealers = new[]
        {
            new Dealer
            {
                OrgId = orgId, Code = "VN001", Name = "Xưởng 3S Cầu Giấy - Hà Nội", WorkshopType = "3S",
                Address = "Số 68 Phạm Hùng, Cầu Giấy, Hà Nội", Province = "Hà Nội", Hotline = "1900 6868",
                Email = "cskh.caugiay@autoservice.vn", OpenTime = "07:30", CloseTime = "17:30",
                LunchStart = "12:00", LunchEnd = "13:00", SlotGranularityMinutes = 30, WalkInQuotaPct = 20,
                GraceMinutes = 30, MaxRescheduleCount = 2, AllowSameDayCancelHours = 4, Active = true
            },
            new Dealer
            {
                OrgId = orgId, Code = "VN002", Name = "Xưởng 3S Long Biên - Hà Nội", WorkshopType = "3S",
                Address = "Số 18 Nguyễn Văn Linh, Long Biên, Hà Nội", Province = "Hà Nội", Hotline = "1900 6869",
                Email = "cskh.longbien@autoservice.vn", OpenTime = "07:30", CloseTime = "17:30",
                LunchStart = "12:00", LunchEnd = "13:00", SlotGranularityMinutes = 30, WalkInQuotaPct = 20,
                GraceMinutes = 30, MaxRescheduleCount = 2, AllowSameDayCancelHours = 4, Active = true
            },
            new Dealer
            {
                OrgId = orgId, Code = "VN003", Name = "Trung tâm Bảo dưỡng Nhanh Quận 7 - TP.HCM", WorkshopType = "QuickService",
                Address = "Số 102 Nguyễn Thị Thập, Quận 7, TP.HCM", Province = "TP.HCM", Hotline = "1900 6870",
                Email = "cskh.q7@autoservice.vn", OpenTime = "07:30", CloseTime = "18:00",
                LunchStart = "12:00", LunchEnd = "13:00", SlotGranularityMinutes = 30, WalkInQuotaPct = 25,
                GraceMinutes = 30, MaxRescheduleCount = 2, AllowSameDayCancelHours = 4, Active = true
            }
        };
        foreach (var d in seedDealers)
        {
            if (!await db.Dealers.AnyAsync(x => x.OrgId == orgId && x.Code == d.Code))
                db.Dealers.Add(d);
        }
        await db.SaveChangesAsync();

        // 1. Backfill 8 khoang dịch vụ (idempotent theo Code)
        var seedBays = new[]
        {
            new ServiceBay { OrgId = orgId, Code = "KHOANG-01", Name = "Khoang Bảo dưỡng nhanh 01", BayType = "Bảo dưỡng nhanh", BayGroup = "EM", DealerCode = "VN001", SupportedServiceCodes = "BD-5K,BD-10K,BD-20K,BD-30K", LiftCapacityTon = 4.0m, EvHighVoltageReady = false, CapacityPerSlot = 2, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-2), NextCalibrationDate = today.AddMonths(10), SortOrder = 1, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-02", Name = "Khoang Bảo dưỡng nhanh 02", BayType = "Bảo dưỡng nhanh", BayGroup = "EM", DealerCode = "VN001", SupportedServiceCodes = "BD-5K,BD-10K,BD-20K,BD-40K", LiftCapacityTon = 4.5m, EvHighVoltageReady = false, CapacityPerSlot = 2, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-3), NextCalibrationDate = today.AddMonths(9), SortOrder = 2, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-03", Name = "Khoang Máy gầm & Chẩn đoán", BayType = "Máy gầm", BayGroup = "SCC", DealerCode = "VN001", SupportedServiceCodes = "SC-GAM,SC-PHANH,SC-TREO", LiftCapacityTon = 5.0m, EvHighVoltageReady = false, CapacityPerSlot = 1, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-1), NextCalibrationDate = today.AddMonths(11), SortOrder = 3, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-04", Name = "Khoang Đồng sơn & Gò hàn", BayType = "Đồng sơn", BayGroup = "BP", DealerCode = "VN001", SupportedServiceCodes = "DS-CAN,DS-CUA,DS-TOANXE", LiftCapacityTon = 4.0m, EvHighVoltageReady = false, CapacityPerSlot = 1, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-4), NextCalibrationDate = today.AddMonths(8), SortOrder = 4, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-05", Name = "Khoang Điện lạnh & EV IONIQ", BayType = "Điện & Chẩn đoán", BayGroup = "EV", DealerCode = "VN001", SupportedServiceCodes = "SC-DIEN,SC-DIEUHOA,EV-CHECK", LiftCapacityTon = 4.5m, EvHighVoltageReady = true, CapacityPerSlot = 1, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-1), NextCalibrationDate = today.AddMonths(11), SortOrder = 5, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-06", Name = "Khoang Cân chỉnh thước lái & Lốp", BayType = "Lốp & Cân chỉnh", BayGroup = "SCC", DealerCode = "VN001", SupportedServiceCodes = "SC-LOP,BD-20K", LiftCapacityTon = 4.5m, EvHighVoltageReady = false, CapacityPerSlot = 1, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-2), NextCalibrationDate = today.AddMonths(10), SortOrder = 6, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-07", Name = "Khoang Bảo hành điện tử & Đổi trả NSX", BayType = "Bảo hành điện tử", BayGroup = "EV", DealerCode = "VN001", SupportedServiceCodes = "BH-TPMS,BH-PIN,DT-NSX", LiftCapacityTon = 4.0m, EvHighVoltageReady = true, CapacityPerSlot = 2, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-1), NextCalibrationDate = today.AddMonths(11), SortOrder = 7, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-08", Name = "Khoang Tiếp nhận nhanh & Kiểm tra 18 hạng mục", BayType = "Tiếp nhận nhanh", BayGroup = "EM", DealerCode = "VN001", SupportedServiceCodes = "BD-5K,EV-CHECK", LiftCapacityTon = 3.5m, EvHighVoltageReady = true, CapacityPerSlot = 2, MaintenanceStatus = "Ready", LastCalibrationDate = today.AddMonths(-2), NextCalibrationDate = today.AddMonths(10), SortOrder = 8, Active = true }
        };
        foreach (var b in seedBays)
        {
            if (!await db.ServiceBays.AnyAsync(x => x.OrgId == orgId && x.Code == b.Code))
                db.ServiceBays.Add(b);
        }
        await db.SaveChangesAsync();

        // 2. Backfill 8 kỹ thuật viên (idempotent theo Code)
        var seedEngineers = new[]
        {
            new Engineer { OrgId = orgId, Code = "KTV-01", Name = "Nguyễn Văn Hùng", Skill = "Bảo dưỡng nhanh", DealerCode = "VN001", Phone = "0904111001", Email = "hung.nv@autoservice.vn", TeamCode = "TEAM-EM", SkillLevel = "Master", SkillTags = "Bảo dưỡng nhanh,Kiểm tra 18 hạng mục,Phanh", CertificationNo = "CERT-EM-2025-01", CertExpiryDate = today.AddYears(2), EfficiencyRate = 1.15m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-01", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-02", Name = "Trần Minh Tuấn", Skill = "Máy gầm", DealerCode = "VN001", Phone = "0904111002", Email = "tuan.tm@autoservice.vn", TeamCode = "TEAM-SCC", SkillLevel = "Master", SkillTags = "Máy gầm,Hệ thống treo,Phanh,Động cơ", CertificationNo = "CERT-SCC-2025-02", CertExpiryDate = today.AddYears(2), EfficiencyRate = 1.10m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-03", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-03", Name = "Lê Đức Anh", Skill = "Điện & Chẩn đoán", DealerCode = "VN001", Phone = "0904111003", Email = "anh.ld@autoservice.vn", TeamCode = "TEAM-EV", SkillLevel = "Senior", SkillTags = "Điện & Chẩn đoán,Điều hòa,Ắc quy,ADAS", CertificationNo = "CERT-EL-2025-03", CertExpiryDate = today.AddYears(1), EfficiencyRate = 1.05m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-05", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-04", Name = "Phạm Quang Hải", Skill = "Đồng sơn", DealerCode = "VN001", Phone = "0904111004", Email = "hai.pq@autoservice.vn", TeamCode = "TEAM-BP", SkillLevel = "Master", SkillTags = "Đồng sơn,Gò hàn,Sơn gốc nước", CertificationNo = "CERT-BP-2025-04", CertExpiryDate = today.AddYears(2), EfficiencyRate = 1.00m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-04", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-05", Name = "Đặng Tiến Đạt", Skill = "Lốp & Cân chỉnh", DealerCode = "VN001", Phone = "0904111005", Email = "dat.dt@autoservice.vn", TeamCode = "TEAM-SCC", SkillLevel = "Senior", SkillTags = "Lốp & Cân chỉnh,Thước lái,Cân bằng động", CertificationNo = "CERT-TR-2025-05", CertExpiryDate = today.AddYears(1), EfficiencyRate = 1.08m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-06", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-06", Name = "Bùi Hoàng Long", Skill = "Xe điện IONIQ 5", DealerCode = "VN001", Phone = "0904111006", Email = "long.bh@autoservice.vn", TeamCode = "TEAM-EV", SkillLevel = "EV-Spec", SkillTags = "EV,Pin cao áp,BMS,Điện & Chẩn đoán", CertificationNo = "CERT-EV-2026-06", CertExpiryDate = today.AddYears(3), EfficiencyRate = 1.12m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-05", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-07", Name = "Vũ Hoàng Nam", Skill = "Bảo hành điện tử", DealerCode = "VN001", Phone = "0904111007", Email = "nam.vh@autoservice.vn", TeamCode = "TEAM-WAR", SkillLevel = "Senior", SkillTags = "Bảo hành điện tử,TPMS,Chẩn đoán GDS", CertificationNo = "CERT-WR-2025-07", CertExpiryDate = today.AddYears(2), EfficiencyRate = 1.05m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-07", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-08", Name = "Ngô Minh Quân", Skill = "Kiểm định đổi trả NSX", DealerCode = "VN001", Phone = "0904111008", Email = "quan.nm@autoservice.vn", TeamCode = "TEAM-WAR", SkillLevel = "Master", SkillTags = "Đổi trả NSX,Bảo hành điện tử,ABS,AVN", CertificationNo = "CERT-QC-2025-08", CertExpiryDate = today.AddYears(2), EfficiencyRate = 1.10m, DailyStdMinutes = 480, DefaultBayCode = "KHOANG-07", Active = true }
        };
        foreach (var e in seedEngineers)
        {
            if (!await db.Engineers.AnyAsync(x => x.OrgId == orgId && x.Code == e.Code))
                db.Engineers.Add(e);
        }
        await db.SaveChangesAsync();

        // 2b. Service Advisors
        var seedAdvisors = new[]
        {
            new ServiceAdvisor { OrgId = orgId, Code = "CVDV-01", FullName = "CVDV Lê Thị Hương", DealerCode = "VN001", Phone = "0912000101", Email = "huong.lt@autoservice.vn", RoleType = "Advisor", MaxConcurrentCheckIns = 3, DailyCapacityCount = 16, ShiftGroup = "Ca A", Active = true },
            new ServiceAdvisor { OrgId = orgId, Code = "CVDV-02", FullName = "CVDV Phạm Thanh", DealerCode = "VN001", Phone = "0912000102", Email = "thanh.p@autoservice.vn", RoleType = "Advisor", MaxConcurrentCheckIns = 3, DailyCapacityCount = 16, ShiftGroup = "Ca A", Active = true },
            new ServiceAdvisor { OrgId = orgId, Code = "CVDV-03", FullName = "CVDV Trần Đức Minh", DealerCode = "VN001", Phone = "0912000103", Email = "minh.td@autoservice.vn", RoleType = "Dispatcher", MaxConcurrentCheckIns = 4, DailyCapacityCount = 20, ShiftGroup = "Hành chính", Active = true },
            new ServiceAdvisor { OrgId = orgId, Code = "CVDV-04", FullName = "CVDV Nguyễn Thu Trang", DealerCode = "VN001", Phone = "0912000104", Email = "trang.nt@autoservice.vn", RoleType = "Advisor", MaxConcurrentCheckIns = 3, DailyCapacityCount = 15, ShiftGroup = "Ca B", Active = true },
            new ServiceAdvisor { OrgId = orgId, Code = "CVDV-05", FullName = "CVDV Vũ Hoàng Nam", DealerCode = "VN001", Phone = "0912000105", Email = "nam.cv@autoservice.vn", RoleType = "Foreman", MaxConcurrentCheckIns = 4, DailyCapacityCount = 18, ShiftGroup = "Hành chính", Active = true },
            new ServiceAdvisor { OrgId = orgId, Code = "CVDV-06", FullName = "CVDV Đỗ Lan Anh", DealerCode = "VN002", Phone = "0912000106", Email = "anh.dl@autoservice.vn", RoleType = "Advisor", MaxConcurrentCheckIns = 3, DailyCapacityCount = 16, ShiftGroup = "Ca A", Active = true }
        };
        foreach (var adv in seedAdvisors)
        {
            if (!await db.ServiceAdvisors.AnyAsync(x => x.OrgId == orgId && x.Code == adv.Code))
                db.ServiceAdvisors.Add(adv);
        }
        await db.SaveChangesAsync();

        // 2c. Service Catalogs (Gói dịch vụ & Định mức giờ công)
        var seedCatalogs = new[]
        {
            new ServiceCatalog { OrgId = orgId, ServiceCode = "BD-5K", Name = "Bảo dưỡng 5.000 km", Category = "Bảo dưỡng", RequiredBayType = "Bảo dưỡng nhanh", RequiredSkillTag = "Bảo dưỡng nhanh", StdDurationMinutes = 45, BufferMinutes = 15, StandardLaborHours = 0.75m, BaseLaborFee = 350_000m, EstimatedTotalCost = 1_150_000m, PartsKitCode = "KIT-BD5K", RequiresPartsPreCheck = false, DepositRequired = false, DepositAmount = 0m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "BD-10K", Name = "Bảo dưỡng 10.000 km", Category = "Bảo dưỡng", RequiredBayType = "Bảo dưỡng nhanh", RequiredSkillTag = "Bảo dưỡng nhanh", StdDurationMinutes = 60, BufferMinutes = 15, StandardLaborHours = 1.00m, BaseLaborFee = 550_000m, EstimatedTotalCost = 1_850_000m, PartsKitCode = "KIT-BD10K", RequiresPartsPreCheck = true, DepositRequired = false, DepositAmount = 0m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "BD-20K", Name = "Bảo dưỡng 20.000 km", Category = "Bảo dưỡng", RequiredBayType = "Bảo dưỡng nhanh", RequiredSkillTag = "Bảo dưỡng nhanh", StdDurationMinutes = 90, BufferMinutes = 15, StandardLaborHours = 1.50m, BaseLaborFee = 850_000m, EstimatedTotalCost = 2_900_000m, PartsKitCode = "KIT-BD20K", RequiresPartsPreCheck = true, DepositRequired = false, DepositAmount = 0m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "BD-40K", Name = "Bảo dưỡng 40.000 km (Cấp lớn)", Category = "Bảo dưỡng", RequiredBayType = "Bảo dưỡng nhanh", RequiredSkillTag = "Bảo dưỡng nhanh", StdDurationMinutes = 120, BufferMinutes = 15, StandardLaborHours = 2.00m, BaseLaborFee = 1_450_000m, EstimatedTotalCost = 5_600_000m, PartsKitCode = "KIT-BD40K", RequiresPartsPreCheck = true, DepositRequired = true, DepositAmount = 500_000m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "SC-GAM", Name = "Sửa chữa chung - Máy gầm & Phanh", Category = "Sửa chữa", RequiredBayType = "Máy gầm", RequiredSkillTag = "Máy gầm", StdDurationMinutes = 120, BufferMinutes = 15, StandardLaborHours = 2.00m, BaseLaborFee = 1_200_000m, EstimatedTotalCost = 4_200_000m, PartsKitCode = "KIT-GAM", RequiresPartsPreCheck = true, DepositRequired = false, DepositAmount = 0m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "SC-DIEN", Name = "Sửa chữa chung - Điện & Điều hòa", Category = "Sửa chữa", RequiredBayType = "Điện & Chẩn đoán", RequiredSkillTag = "Điện & Chẩn đoán", StdDurationMinutes = 60, BufferMinutes = 15, StandardLaborHours = 1.00m, BaseLaborFee = 650_000m, EstimatedTotalCost = 1_800_000m, PartsKitCode = "KIT-EL", RequiresPartsPreCheck = false, DepositRequired = false, DepositAmount = 0m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "SC-LOP", Name = "Cân chỉnh thước lái & Cân bằng động", Category = "Sửa chữa", RequiredBayType = "Lốp & Cân chỉnh", RequiredSkillTag = "Lốp & Cân chỉnh", StdDurationMinutes = 60, BufferMinutes = 15, StandardLaborHours = 1.00m, BaseLaborFee = 550_000m, EstimatedTotalCost = 850_000m, PartsKitCode = null, RequiresPartsPreCheck = false, DepositRequired = false, DepositAmount = 0m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "DS-BH", Name = "Đồng sơn bảo hiểm & Thân vỏ", Category = "Đồng sơn", RequiredBayType = "Đồng sơn", RequiredSkillTag = "Đồng sơn", StdDurationMinutes = 240, BufferMinutes = 30, StandardLaborHours = 4.00m, BaseLaborFee = 2_200_000m, EstimatedTotalCost = 4_500_000m, PartsKitCode = "KIT-PAINT", RequiresPartsPreCheck = true, DepositRequired = true, DepositAmount = 1_000_000m, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "EV-CHECK", Name = "Kiểm tra bảo hành điện tử EV & BMS", Category = "EV", RequiredBayType = "Điện & Chẩn đoán", RequiredSkillTag = "EV", StdDurationMinutes = 60, BufferMinutes = 15, StandardLaborHours = 1.00m, BaseLaborFee = 0m, EstimatedTotalCost = 0m, PartsKitCode = null, RequiresPartsPreCheck = false, DepositRequired = false, DepositAmount = 0m, IsWarrantyFree = true, Active = true },
            new ServiceCatalog { OrgId = orgId, ServiceCode = "DT-NSX", Name = "Đổi trả linh kiện lỗi NSX & Bảo hành", Category = "Đổi trả NSX", RequiredBayType = "Bảo hành điện tử", RequiredSkillTag = "Đổi trả NSX", StdDurationMinutes = 90, BufferMinutes = 15, StandardLaborHours = 1.50m, BaseLaborFee = 0m, EstimatedTotalCost = 0m, PartsKitCode = "KIT-WARRANTY", RequiresPartsPreCheck = true, DepositRequired = false, DepositAmount = 0m, IsWarrantyFree = true, Active = true }
        };
        foreach (var sc in seedCatalogs)
        {
            if (!await db.ServiceCatalogs.AnyAsync(x => x.OrgId == orgId && x.ServiceCode == sc.ServiceCode))
                db.ServiceCatalogs.Add(sc);
        }
        await db.SaveChangesAsync();

        // 2d. Care Templates (Mẫu chăm sóc & Quy tắc 5k/10k/20k/40k km)
        var seedTemplates = new[]
        {
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-5K", Name = "Nhắc bảo dưỡng định kỳ 5.000 km", CareType = "Maintenance", TriggerEvent = "OdometerDue", IntervalKm = 5000, OffsetDays = 180, ChannelPriority = "Zalo>SMS>Call", ZnsTemplateId = "ZNS-BD-5K", MessageTemplate = "Kính mời Quý khách {CustomerName} đưa xe {Plate} đến kiểm tra bảo dưỡng mốc 5.000 km.", MaxRetries = 3, AssignToRole = "CSKH", Active = true },
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-10K", Name = "Nhắc bảo dưỡng định kỳ 10.000 km", CareType = "Maintenance", TriggerEvent = "OdometerDue", IntervalKm = 10000, OffsetDays = 180, ChannelPriority = "Zalo>SMS>Call", ZnsTemplateId = "ZNS-BD-10K", MessageTemplate = "Xe {Plate} sắp đến mốc bảo dưỡng 10.000 km (thay dầu, lọc dầu, đảo lốp). Đặt lịch ưu tiên ngay!", MaxRetries = 3, AssignToRole = "CSKH", Active = true },
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-20K", Name = "Nhắc bảo dưỡng cấp trung 20.000 km", CareType = "Maintenance", TriggerEvent = "OdometerDue", IntervalKm = 20000, OffsetDays = 365, ChannelPriority = "Zalo>Call>SMS", ZnsTemplateId = "ZNS-BD-20K", MessageTemplate = "Kính mời {CustomerName} đặt lịch bảo dưỡng 20.000 km cho xe {Plate} để được giữ khoang nhanh.", MaxRetries = 3, AssignToRole = "CSKH", Active = true },
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-40K", Name = "Nhắc bảo dưỡng cấp lớn 40.000 km", CareType = "Maintenance", TriggerEvent = "OdometerDue", IntervalKm = 40000, OffsetDays = 730, ChannelPriority = "Call>Zalo>SMS", ZnsTemplateId = "ZNS-BD-40K", MessageTemplate = "Xe {Plate} đã tới chu kỳ bảo dưỡng lớn 40.000 km (thay dầu số, nước làm mát, bu-gi). Xưởng tặng gói kiểm tra 18 hạng mục.", MaxRetries = 3, AssignToRole = "CSKH", Active = true },
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-CSAT72", Name = "Khảo sát hài lòng sau dịch vụ 72 giờ", CareType = "CSAT72h", TriggerEvent = "CSAT72h", IntervalKm = 0, OffsetDays = 3, ChannelPriority = "Zalo>Call", ZnsTemplateId = "ZNS-CSAT-72H", MessageTemplate = "Cảm ơn {CustomerName} đã sử dụng dịch vụ cho xe {Plate}. Xin đánh giá chất lượng phục vụ của xưởng.", MaxRetries = 2, AssignToRole = "CSKH", Active = true },
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-INS", Name = "Nhắc tái tục Bảo hiểm TNDS & Vật chất", CareType = "Insurance", TriggerEvent = "InsuranceExpiry", IntervalKm = 0, OffsetDays = -15, ChannelPriority = "Call>Zalo", ZnsTemplateId = "ZNS-INS-RENEW", MessageTemplate = "Bảo hiểm xe {Plate} sắp đáo hạn. Xưởng hỗ trợ tái tục nhanh kèm ưu đãi sửa chữa đồng sơn.", MaxRetries = 3, AssignToRole = "CSKH", Active = true },
            new CareTemplate { OrgId = orgId, RuleCode = "CARE-WAR", Name = "Nhắc kiểm tra trước hết hạn Bảo hành", CareType = "WarrantyExpiry", TriggerEvent = "WarrantyExpiry", IntervalKm = 0, OffsetDays = -30, ChannelPriority = "Zalo>Call", ZnsTemplateId = "ZNS-WAR-CHECK", MessageTemplate = "Xe {Plate} sắp hết thời hạn bảo hành chính hãng. Kính mời Quý khách đặt lịch kiểm tra tổng quát miễn phí.", MaxRetries = 3, AssignToRole = "CSKH", Active = true }
        };
        foreach (var t in seedTemplates)
        {
            if (!await db.CareTemplates.AnyAsync(x => x.OrgId == orgId && x.RuleCode == t.RuleCode))
                db.CareTemplates.Add(t);
        }
        await db.SaveChangesAsync();

        // 2e. ReasonCodes
        var seedReasons = new[]
        {
            new ReasonCode { OrgId = orgId, Code = "CAN-CUST-BUSY", Category = "Cancel", Name = "Khách bận công tác / đổi kế hoạch", FaultAttribution = "Khách hàng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 1, Active = true },
            new ReasonCode { OrgId = orgId, Code = "CAN-PARTS-DELAY", Category = "Cancel", Name = "Phụ tùng đặt riêng chưa về kịp", FaultAttribution = "Thiếu phụ tùng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 2, Active = true },
            new ReasonCode { OrgId = orgId, Code = "CAN-WORKSHOP-CAP", Category = "Cancel", Name = "Sự cố cầu nâng / quá tải xưởng", FaultAttribution = "Xưởng", PenaltyApplies = false, RequireManagerApproval = true, SortOrder = 3, Active = true },
            new ReasonCode { OrgId = orgId, Code = "NOSHOW-TIMEOUT", Category = "NoShow", Name = "Quá giờ hẹn > 30 phút không liên lạc được", FaultAttribution = "Khách hàng", PenaltyApplies = true, RequireManagerApproval = false, SortOrder = 4, Active = true },
            new ReasonCode { OrgId = orgId, Code = "RESCH-CUST-REQ", Category = "Reschedule", Name = "Khách chủ động xin dời sang khung giờ khác", FaultAttribution = "Khách hàng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 5, Active = true },
            new ReasonCode { OrgId = orgId, Code = "RESCH-PARTS", Category = "Reschedule", Name = "Dời lịch chờ phụ tùng T-24h", FaultAttribution = "Thiếu phụ tùng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 6, Active = true },
            new ReasonCode { OrgId = orgId, Code = "CARE-SOLD", Category = "CareClose", Name = "Khách đã bán xe", FaultAttribution = "Khách hàng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 7, Active = true },
            new ReasonCode { OrgId = orgId, Code = "CARE-OTHER-GARAGE", Category = "CareClose", Name = "Khách đã làm dịch vụ nơi khác", FaultAttribution = "Khách hàng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 8, Active = true },
            new ReasonCode { OrgId = orgId, Code = "CARE-UNREACHABLE", Category = "CareClose", Name = "Thuê bao / Sai số sau 3 lần liên hệ", FaultAttribution = "Khách hàng", PenaltyApplies = false, RequireManagerApproval = false, SortOrder = 9, Active = true }
        };
        foreach (var rc in seedReasons)
        {
            if (!await db.ReasonCodes.AnyAsync(x => x.OrgId == orgId && x.Code == rc.Code))
                db.ReasonCodes.Add(rc);
        }
        await db.SaveChangesAsync();

        // 2f. TechnicianShifts (today & tomorrow for all 8 KTV)
        foreach (var eng in seedEngineers)
        {
            foreach (var d in new[] { today, today.AddDays(1) })
            {
                if (!await db.TechnicianShifts.AnyAsync(x => x.OrgId == orgId && x.WorkDate == d && x.EngineerCode == eng.Code))
                {
                    db.TechnicianShifts.Add(new TechnicianShift
                    {
                        OrgId = orgId, WorkDate = d, DealerCode = eng.DealerCode,
                        EngineerCode = eng.Code, EngineerName = eng.Name,
                        ShiftCode = "Hành chính", StartTime = "07:30", EndTime = "17:30",
                        BreakStart = "12:00", BreakEnd = "13:00", ShiftStatus = "Working",
                        OverrideBayCode = eng.DefaultBayCode, Note = "Ca tiêu chuẩn 8 giờ"
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        // 2g. CalendarBlocks
        var seedBlocks = new[]
        {
            new CalendarBlock
            {
                OrgId = orgId, BlockCode = "BLK-CAL-01", DealerCode = "VN001", BlockScope = "Theo khoang",
                BayCode = "KHOANG-06", BlockType = "Bảo trì cầu nâng",
                StartDateTime = today.AddDays(2).AddHours(13), EndDateTime = today.AddDays(2).AddHours(15),
                Reason = "Hiệu chuẩn cảm biến thước lái 3D định kỳ", CreatedBy = "Quản đốc Xưởng", Active = true
            }
        };
        foreach (var blk in seedBlocks)
        {
            if (!await db.CalendarBlocks.AnyAsync(x => x.OrgId == orgId && x.BlockCode == blk.BlockCode))
                db.CalendarBlocks.Add(blk);
        }
        await db.SaveChangesAsync();

        // 2h. CustomerVehicles
        var seedCusts = new[]
        {
            new CustomerVehicle { OrgId = orgId, CustomerCode = "KH-0001", FullName = "Nguyễn Hoàng Nam", Phone = "0903112233", Email = "nam.nh@gmail.com", CustomerType = "Cá nhân", Tier = "VIP", Vin = "KMHCT41DBRU000005", Plate = "30K-688.88", Brand = "Hyundai", Model = "Santa Fe 2.2D", ModelYear = 2024, FuelType = "Dầu", OdometerLast = 10200, WarrantyEndDate = today.AddYears(3), InsuranceCompany = "Bảo Việt", InsuranceExpiryDate = today.AddMonths(5), PreferredChannel = "Zalo", ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-30) },
            new CustomerVehicle { OrgId = orgId, CustomerCode = "KH-0002", FullName = "Trần Thị Minh Châu", Phone = "0914556677", Email = "chau.tm@gmail.com", CustomerType = "Cá nhân", Tier = "Gold", Vin = "KMHCT41DBRU000006", Plate = "29A-999.66", Brand = "Hyundai", Model = "Tucson 1.6T", ModelYear = 2023, FuelType = "Xăng", OdometerLast = 24500, WarrantyEndDate = today.AddYears(2), InsuranceCompany = "PVI", InsuranceExpiryDate = today.AddMonths(3), PreferredChannel = "Zalo", ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-20) },
            new CustomerVehicle { OrgId = orgId, CustomerCode = "KH-0003", FullName = "Hoàng Thị Thanh Mai", Phone = "0936221199", Email = "mai.ht@gmail.com", CustomerType = "Cá nhân", Tier = "VIP", Vin = "KMHKN81AFPU089211", Plate = "30L-112.68", Brand = "Hyundai", Model = "IONIQ 5 Prestige", ModelYear = 2024, FuelType = "EV", OdometerLast = 15800, WarrantyEndDate = today.AddYears(4), ActiveRecallCode = "CAMP-BMS-2026", PreferredChannel = "Zalo", ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-10) },
            new CustomerVehicle { OrgId = orgId, CustomerCode = "KH-0004", FullName = "Vũ Mạnh Cường", Phone = "0904882211", Email = "cuong.vm@corp.vn", CustomerType = "Doanh nghiệp", Tier = "Gold", Vin = "KMHS3811DRU550112", Plate = "30K-519.72", Brand = "Hyundai", Model = "Palisade", ModelYear = 2023, FuelType = "Dầu", OdometerLast = 40150, WarrantyEndDate = today.AddYears(2), InsuranceCompany = "PTI", InsuranceExpiryDate = today.AddMonths(6), PreferredChannel = "Call", ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-15) },
            new CustomerVehicle { OrgId = orgId, CustomerCode = "KH-0005", FullName = "Lê Thị Kim Oanh", Phone = "0934556688", Email = "oanh.ltk@gmail.com", CustomerType = "Cá nhân", Tier = "Standard", Vin = "KMHC741ABRU550918", Plate = "30H-198.44", Brand = "Hyundai", Model = "Creta 1.5", ModelYear = 2022, FuelType = "Xăng", OdometerLast = 39800, WarrantyEndDate = today.AddYears(1), PreferredChannel = "SMS", ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-40), NoShowCount = 2 }
        };
        foreach (var cv in seedCusts)
        {
            if (!await db.CustomerVehicles.AnyAsync(x => x.OrgId == orgId && x.CustomerCode == cv.CustomerCode))
                db.CustomerVehicles.Add(cv);
        }
        await db.SaveChangesAsync();

        // 3. Backfill 24 lịch hẹn thực tế (idempotent theo Code)
        var seedAppts = new[]
        {
            new Appointment
            {
                OrgId = orgId, Code = "AP26030101", CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233",
                Vin = "KMHCT41DBRU000005", Plate = "30K-688.88", ServiceCode = "BD-10K", ServiceType = "Bảo dưỡng 10.000 km",
                PreferredAt = today.AddHours(8), PlannedEndAt = today.AddHours(9).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-01",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 60, EstimatedCost = 1_850_000m,
                OdometerAtBooking = 10200, ChannelCode = "Portal", PartsPreCheckStatus = "Ready",
                Status = ApptStatus.Confirmed, Note = "Bảo dưỡng định kỳ 10.000 km, kiểm tra phanh và thay dầu 5W-30", ConfirmedAt = now.AddHours(-18)
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030102", CustomerName = "Trần Thị Minh Châu", Phone = "0914556677",
                Vin = "KMHCT41DBRU000006", Plate = "29A-999.66", ServiceCode = "SC-GAM", ServiceType = "Sửa chữa chung - Máy gầm",
                PreferredAt = today.AddHours(9), PlannedEndAt = today.AddHours(11).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 120, EstimatedCost = 4_200_000m,
                OdometerAtBooking = 24500, ChannelCode = "Hotline", PartsPreCheckStatus = "Ready",
                Status = ApptStatus.InService, RoNo = "RO26030101", ConfirmedAt = now.AddDays(-1), ArrivedAt = today.AddHours(8).AddMinutes(45),
                CheckedInAt = today.AddHours(8).AddMinutes(50), AssignedAt = today.AddHours(8).AddMinutes(55), WorkStartedAt = today.AddHours(9),
                Note = "Có tiếng kêu nhẹ ở gầm trước khi qua gờ giảm tốc"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030103", CustomerName = "Lê Quốc Bảo", Phone = "0987654321",
                Vin = "KMHJ3815BPU012944", Plate = "30H-452.19", ServiceCode = "BD-20K", ServiceType = "Bảo dưỡng 20.000 km",
                PreferredAt = today.AddHours(10), PlannedEndAt = today.AddHours(11).AddMinutes(45), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Phạm Thanh",
                EstimatedMinutes = 90, EstimatedCost = 2_900_000m, OdometerAtBooking = 20100, ChannelCode = "Portal",
                Status = ApptStatus.Requested, Note = "Đặt lịch trực tuyến - Tucson 2.0"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030104", CustomerName = "Phạm Anh Dũng", Phone = "0978223344",
                Vin = "KMHS281ABRU229103", Plate = "29D-118.40", ServiceCode = "DS-BH", ServiceType = "Đồng sơn bảo hiểm cản sau",
                PreferredAt = today.AddDays(-1).AddHours(10), PlannedEndAt = today.AddDays(-1).AddHours(13).AddMinutes(30), BufferMinutes = 30,
                DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 180, EstimatedCost = 3_500_000m, ActualCost = 3_650_000m, ActualMinutes = 175,
                DepositAmount = 1_000_000m, DepositStatus = "Applied", ChannelCode = "Hotline",
                Status = ApptStatus.Done, RoNo = "RO26022809", ConfirmedAt = today.AddDays(-2), ArrivedAt = today.AddDays(-1).AddHours(9).AddMinutes(55),
                CheckedInAt = today.AddDays(-1).AddHours(10), AssignedAt = today.AddDays(-1).AddHours(10).AddMinutes(5),
                WorkStartedAt = today.AddDays(-1).AddHours(10).AddMinutes(15), QcPassedAt = today.AddDays(-1).AddHours(13).AddMinutes(30),
                ReadyAt = today.AddDays(-1).AddHours(13).AddMinutes(45), DoneAt = today.AddDays(-1).AddHours(14),
                Note = "Bảo hiểm Bảo Việt bảo lãnh thanh toán"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030105", CustomerName = "Đỗ Thu Hà", Phone = "0912889900",
                Vin = "KMHC851DFPU004120", Plate = "30G-301.25", ServiceCode = "SC-DIEN", ServiceType = "Sửa chữa chung - Điều hòa",
                PreferredAt = today.AddHours(11), PlannedEndAt = today.AddHours(12).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Trần Đức Minh",
                EstimatedMinutes = 60, EstimatedCost = 950_000m, ChannelCode = "ZaloMiniApp",
                Status = ApptStatus.Requested, Note = "Điều hòa mát chậm khi đi phố buổi trưa"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030106", CustomerName = "Vũ Mạnh Cường", Phone = "0904882211",
                Vin = "KMHS3811DRU550112", Plate = "30K-519.72", ServiceCode = "BD-40K", ServiceType = "Bảo dưỡng 40.000 km",
                PreferredAt = today.AddHours(13), PlannedEndAt = today.AddHours(15).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-02",
                AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 120, EstimatedCost = 5_600_000m,
                OdometerAtBooking = 40150, DepositAmount = 500_000m, DepositStatus = "Held", ChannelCode = "Portal",
                Status = ApptStatus.QualityCheck, RoNo = "RO26030102", ConfirmedAt = now.AddDays(-1),
                CheckedInAt = today.AddHours(12).AddMinutes(45), AssignedAt = today.AddHours(12).AddMinutes(50), WorkStartedAt = today.AddHours(13),
                Note = "Bảo dưỡng cấp lớn 40.000 km: thay dầu hộp số ATF và lọc gió động cơ"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030107", CustomerName = "Hoàng Thị Thanh Mai", Phone = "0936221199",
                Vin = "KMHKN81AFPU089211", Plate = "30L-112.68", ServiceCode = "EV-CHECK", ServiceType = "Kiểm tra bảo hành điện tử EV",
                PreferredAt = today.AddHours(14), PlannedEndAt = today.AddHours(15).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Bùi Hoàng Long", BayCode = "KHOANG-05",
                AdvisorName = "CVDV Vũ Hoàng Nam", EstimatedMinutes = 60, EstimatedCost = 0m,
                OdometerAtBooking = 15800, ChannelCode = "ZaloMiniApp",
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-10),
                Note = "Xe IONIQ 5 kiểm tra bảo hành điện tử & cập nhật phần mềm BMS miễn phí"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030108", CustomerName = "Ngô Quang Vinh", Phone = "0919773344",
                Vin = "KMHF141DBRA001922", Plate = "29A-774.20", ServiceCode = "SC-LOP", ServiceType = "Sửa chữa chung - Thước lái & Lốp",
                PreferredAt = today.AddHours(15), PlannedEndAt = today.AddHours(16).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Đặng Tiến Đạt", BayCode = "KHOANG-06",
                AdvisorName = "CVDV Đỗ Lan Anh", EstimatedMinutes = 60, EstimatedCost = 850_000m,
                ChannelCode = "Portal", Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-6),
                Note = "Khách phản ánh vô lăng hơi lệch phải ở tốc độ cao"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030109", CustomerName = "Đinh Văn Quyết", Phone = "0982114455",
                Vin = "KMHC741ABRU019283", Plate = "30H-880.15", ServiceCode = "BD-5K", ServiceType = "Bảo dưỡng 5.000 km",
                PreferredAt = today.AddHours(16), PlannedEndAt = today.AddHours(17), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Lê Thị Hương",
                EstimatedMinutes = 45, EstimatedCost = 1_150_000m, OdometerAtBooking = 5100, ChannelCode = "WalkIn", IsWalkIn = true,
                Status = ApptStatus.Requested, Note = "Bảo dưỡng lần đầu 5.000 km Accent 1.5 AT"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030110", CustomerName = "Bùi Thị Lan Phương", Phone = "0908445566",
                Vin = "KMHJ2813BPU330192", Plate = "30K-245.90", ServiceCode = "SC-DIEN", ServiceType = "Sửa chữa chung - Điện & Ắc quy",
                PreferredAt = today.AddHours(9), PlannedEndAt = today.AddHours(10).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Lê Đức Anh", BayCode = "KHOANG-05",
                AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 60, EstimatedCost = 2_450_000m,
                ChannelCode = "Hotline", Status = ApptStatus.AssignedBayAndTech, RoNo = "RO26030103",
                ConfirmedAt = now.AddDays(-1), CheckedInAt = today.AddHours(9).AddMinutes(5), AssignedAt = today.AddHours(9).AddMinutes(8),
                Note = "Đề máy buổi sáng hơi yếu, kiểm tra máy phát và thay ắc quy"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030111", CustomerName = "Trương Minh Hiếu", Phone = "0977339911",
                Vin = "KMHS281ABRU774810", Plate = "29H-391.04", ServiceCode = "BD-20K", ServiceType = "Bảo dưỡng 30.000 km",
                PreferredAt = today.AddDays(-1).AddHours(14), PlannedEndAt = today.AddDays(-1).AddHours(15).AddMinutes(45), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-01",
                AdvisorName = "CVDV Trần Đức Minh", EstimatedMinutes = 90, EstimatedCost = 3_150_000m, ActualCost = 3_150_000m, ActualMinutes = 85,
                Status = ApptStatus.Done, RoNo = "RO26022814", ConfirmedAt = today.AddDays(-2), CheckedInAt = today.AddDays(-1).AddHours(14),
                WorkStartedAt = today.AddDays(-1).AddHours(14).AddMinutes(5), QcPassedAt = today.AddDays(-1).AddHours(15).AddMinutes(30),
                DoneAt = today.AddDays(-1).AddHours(16), Note = "Đã bàn giao xe và phiếu kiểm tra 18 hạng mục"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030112", CustomerName = "Nguyễn Thành Đô", Phone = "0913667788",
                Vin = "KMHCT41DBRU882104", Plate = "30F-605.33", ServiceCode = "SC-GAM", ServiceType = "Sửa chữa chung - Phanh",
                PreferredAt = today.AddDays(-2).AddHours(9), PlannedEndAt = today.AddDays(-2).AddHours(11).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 120, EstimatedCost = 2_780_000m, ActualCost = 2_920_000m, ActualMinutes = 115,
                Status = ApptStatus.Done, RoNo = "RO26022705", ConfirmedAt = today.AddDays(-3), CheckedInAt = today.AddDays(-2).AddHours(9),
                WorkStartedAt = today.AddDays(-2).AddHours(9).AddMinutes(10), QcPassedAt = today.AddDays(-2).AddHours(11).AddMinutes(10),
                DoneAt = today.AddDays(-2).AddHours(11).AddMinutes(30), Note = "Thay má phanh trước & láng đĩa, hoàn tất nghiệm thu"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030113", CustomerName = "Phạm Thùy Linh", Phone = "0945118822",
                Vin = "KMHJU81DBPU441209", Plate = "30K-731.55", ServiceCode = "BD-10K", ServiceType = "Bảo dưỡng 10.000 km",
                PreferredAt = today.AddDays(-1).AddHours(15), PlannedEndAt = today.AddDays(-1).AddHours(16).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Vũ Hoàng Nam",
                EstimatedMinutes = 60, EstimatedCost = 1_950_000m, Status = ApptStatus.Cancelled,
                ReasonCode = "CAN-CUST-BUSY", FaultAttribution = "Khách hàng",
                CancelReason = "Khách bận công tác đột xuất, hẹn dời sang tuần sau"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030114", CustomerName = "Đoàn Văn Kiên", Phone = "0966990011",
                Vin = "KMHS3811DRU119022", Plate = "29D-504.12", ServiceCode = "DT-NSX", ServiceType = "Kiểm tra bảo hành điện tử TPMS",
                PreferredAt = today.AddHours(10), PlannedEndAt = today.AddHours(11).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Vũ Hoàng Nam", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Đỗ Lan Anh", EstimatedMinutes = 60, EstimatedCost = 0m,
                Status = ApptStatus.ReadyForPickup, RoNo = "RO26030104", CheckedInAt = today.AddHours(10).AddMinutes(5),
                WorkStartedAt = today.AddHours(10).AddMinutes(10), QcPassedAt = today.AddHours(11), ReadyAt = today.AddHours(11).AddMinutes(5),
                ConfirmedAt = now.AddHours(-12), Note = "Tra cứu tem bảo hành điện tử & kiểm tra cảm biến áp suất lốp TPMS"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030115", CustomerName = "Lý Hải Đăng", Phone = "0902554433",
                Vin = "KMHC851DFPU118340", Plate = "30G-920.11", ServiceCode = "DS-BH", ServiceType = "Đồng sơn bảo hiểm cánh cửa phụ",
                PreferredAt = today.AddDays(1).AddHours(8), PlannedEndAt = today.AddDays(1).AddHours(12).AddMinutes(30), BufferMinutes = 30,
                DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 240, EstimatedCost = 4_400_000m,
                DepositAmount = 1_000_000m, DepositStatus = "Held", PartsPreCheckStatus = "Ready",
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-4),
                Note = "Bảo hiểm PVI duyệt bồi thường, sơn gốc nước chính hãng"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030116", CustomerName = "Tạ Quang Huy", Phone = "0918776655",
                Vin = "KMHJ3815BPU771230", Plate = "30K-408.77", ServiceCode = "BD-5K", ServiceType = "Bảo dưỡng 5.000 km",
                PreferredAt = today.AddDays(1).AddHours(14), PlannedEndAt = today.AddDays(1).AddHours(15), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Phạm Thanh",
                EstimatedMinutes = 60, EstimatedCost = 1_250_000m, ChannelCode = "ZaloMiniApp",
                Status = ApptStatus.Requested, Note = "Khách đặt qua ứng dụng chăm sóc xe"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030117", CustomerName = "Nguyễn Hữu Thắng", Phone = "0989332211",
                Vin = "KMHS281ABRU993012", Plate = "29A-612.89", ServiceCode = "SC-GAM", ServiceType = "Sửa chữa chung - Hệ thống treo",
                PreferredAt = today.AddDays(-3).AddHours(11), PlannedEndAt = today.AddDays(-3).AddHours(12).AddMinutes(45), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                AdvisorName = "CVDV Trần Đức Minh", EstimatedMinutes = 90, EstimatedCost = 6_400_000m, ActualCost = 6_400_000m, ActualMinutes = 95,
                Status = ApptStatus.Done, RoNo = "RO26022618", CheckedInAt = today.AddDays(-3).AddHours(11),
                WorkStartedAt = today.AddDays(-3).AddHours(11).AddMinutes(10), QcPassedAt = today.AddDays(-3).AddHours(12).AddMinutes(45),
                DoneAt = today.AddDays(-3).AddHours(13), Note = "Đã thay cặp giảm xóc trước chính hãng"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030118", CustomerName = "Lê Thị Kim Oanh", Phone = "0934556688",
                Vin = "KMHC741ABRU550918", Plate = "30H-198.44", ServiceCode = "BD-40K", ServiceType = "Bảo dưỡng 40.000 km",
                PreferredAt = today.AddDays(-2).AddHours(15), PlannedEndAt = today.AddDays(-2).AddHours(16).AddMinutes(45), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Nguyễn Thu Trang",
                EstimatedMinutes = 90, EstimatedCost = 4_950_000m, Status = ApptStatus.NoShow,
                ReasonCode = "NOSHOW-TIMEOUT", FaultAttribution = "Khách hàng",
                CancelReason = "Khách chưa qua xưởng đúng giờ hẹn"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030119", CustomerName = "Trịnh Văn Khải", Phone = "0911223388",
                Vin = "KMHC741ABRU048102", Plate = "30K-552.10", ServiceCode = "DT-NSX", ServiceType = "Đổi trả lỗi NSX - Cụm mô-tơ gập gương",
                PreferredAt = today.AddDays(2).AddHours(9), PlannedEndAt = today.AddDays(2).AddHours(10).AddMinutes(45), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Ngô Minh Quân", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Vũ Hoàng Nam", EstimatedMinutes = 90, EstimatedCost = 0m,
                PartsPreCheckStatus = "Ready", Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-5),
                Note = "Đổi trả linh kiện lỗi nhà sản xuất (bảo hành miễn phí 100%)"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030120", CustomerName = "Nguyễn Ngọc Ánh", Phone = "0905667799",
                Vin = "KMHKN81AFPU091204", Plate = "51K-912.04", ServiceCode = "DT-NSX", ServiceType = "Đổi trả lỗi NSX - Bo mạch sạc USB-C & AVN",
                PreferredAt = today.AddDays(3).AddHours(10), PlannedEndAt = today.AddDays(3).AddHours(12).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN002", Engineer = "Ngô Minh Quân", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 120, EstimatedCost = 0m,
                PartsPreCheckStatus = "ShortageRisk", Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-3),
                Note = "Kiểm định tem bảo hành điện tử và đổi mới bo mạch theo chính sách NSX"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030121", CustomerName = "Phan Văn Mạnh", Phone = "0973114422",
                Vin = "KMHS3811DRU771002", Plate = "30K-771.02", ServiceCode = "DS-BH", ServiceType = "Đồng sơn bảo hiểm thân vỏ toàn xe",
                PreferredAt = today.AddDays(4).AddHours(8), PlannedEndAt = today.AddDays(4).AddHours(13).AddMinutes(30), BufferMinutes = 30,
                DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 300, EstimatedCost = 8_900_000m,
                DepositAmount = 2_000_000m, DepositStatus = "Held",
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-2),
                Note = "Hồ sơ bồi thường PTI đã duyệt tại xưởng"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030122", CustomerName = "Lương Thị Thanh Bình", Phone = "0909223311",
                Vin = "KMHC851DFPU332018", Plate = "30H-332.18", ServiceCode = "EV-CHECK", ServiceType = "Kiểm tra bảo hành điện tử & Pin phụ",
                PreferredAt = today.AddDays(5).AddHours(14), PlannedEndAt = today.AddDays(5).AddHours(15).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", Engineer = "Vũ Hoàng Nam", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Đỗ Lan Anh", EstimatedMinutes = 60, EstimatedCost = 0m,
                Status = ApptStatus.Requested, Note = "Kích hoạt kiểm tra bảo hành điện tử định kỳ năm thứ 2"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030123", CustomerName = "Đỗ Hải Long", Phone = "0916448899",
                Vin = "KMHJ2813BPU882100", Plate = "30K-882.10", ServiceCode = "BD-40K", ServiceType = "Bảo dưỡng 40.000 km",
                PreferredAt = today.AddDays(6).AddHours(9), PlannedEndAt = today.AddDays(6).AddHours(11).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Trần Đức Minh",
                EstimatedMinutes = 120, EstimatedCost = 5_850_000m, PartsPreCheckStatus = "ShortageRisk",
                Status = ApptStatus.Requested, Note = "Đặt trước lịch bảo dưỡng lớn cuối tuần"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030124", CustomerName = "Hoàng Anh Khoa", Phone = "0986552200",
                Vin = "KMHCT41DBRU000013", Plate = "30L-115.42", ServiceCode = "DT-NSX", ServiceType = "Đổi trả lỗi NSX - Cảm biến ABS trước",
                PreferredAt = today.AddDays(-4).AddHours(10), PlannedEndAt = today.AddDays(-4).AddHours(11).AddMinutes(45), BufferMinutes = 15,
                DealerCode = "VN002", Engineer = "Ngô Minh Quân", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 90, EstimatedCost = 0m, ActualCost = 0m, ActualMinutes = 80,
                Status = ApptStatus.Done, RoNo = "RO26022510", CheckedInAt = today.AddDays(-4).AddHours(10),
                WorkStartedAt = today.AddDays(-4).AddHours(10).AddMinutes(10), QcPassedAt = today.AddDays(-4).AddHours(11).AddMinutes(30),
                DoneAt = today.AddDays(-4).AddHours(12), Note = "Đã hoàn tất đổi trả cảm biến lỗi NSX và xóa lỗi trên hệ thống"
            }
        };
        foreach (var a in seedAppts)
        {
            if (!await db.Appointments.AnyAsync(x => x.OrgId == orgId && x.Code == a.Code))
                db.Appointments.Add(a);
        }
        await db.SaveChangesAsync();

        // 4. Backfill 12 nhắc CSKH dịch vụ (idempotent theo Phone + CareType)
        var seedCare = new[]
        {
            new CareReminder { OrgId = orgId, CustomerName = "Vũ Đình Khang", Phone = "0905112244", Plate = "30F-772.18", Vin = "KMHE281BBSA129841", CareType = "Maintenance", RuleCode = "CARE-10K", IntervalKm = 10000, OdometerAtService = 15000, DueDate = today.AddDays(-3), Status = "Pending", Note = "Đến kỳ bảo dưỡng 15.000 km (quá hạn 3 ngày)", DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Nguyễn Thị Lan", Phone = "0918334455", Plate = "29H-662.01", CareType = "Insurance", RuleCode = "CARE-INS", DueDate = today.AddDays(7), Status = "Contacted", AttemptCount = 1, LastChannel = "Call", Note = "Đã gọi nhắc tái tục BH vật chất", ContactedAt = now.AddDays(-1), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Hoàng Văn Phúc", Phone = "0936998877", Plate = "30K-128.99", CareType = "Maintenance", RuleCode = "CARE-5K", IntervalKm = 5000, OdometerAtService = 5000, DueDate = today.AddDays(5), Status = "Pending", Note = "Bảo dưỡng định kỳ 6 tháng / 5.000 km", DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233", Plate = "30K-688.88", CareType = "Maintenance", RuleCode = "CARE-10K", IntervalKm = 10000, OdometerAtService = 10200, DueDate = today, Status = "Booked", BookingCode = "AP26030101", AttemptCount = 1, LastChannel = "Zalo", Note = "Đã chuyển thành lịch hẹn", ContactedAt = now.AddDays(-2), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Phạm Minh Đức", Phone = "0907445588", Plate = "30L-309.12", CareType = "WarrantyExpiry", RuleCode = "CARE-WAR", DueDate = today.AddDays(14), Status = "Pending", Note = "Xe sắp hết hạn bảo hành 3 năm - mời kiểm tra tổng quát", DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Trần Thị Thu Thủy", Phone = "0916223344", Plate = "29A-551.79", CareType = "Insurance", RuleCode = "CARE-INS", DueDate = today.AddDays(-1), Status = "Pending", Note = "Bảo hiểm TNDS + vật chất sắp đáo hạn", DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Đặng Quốc Toàn", Phone = "0988776611", Plate = "30H-640.28", CareType = "Maintenance", RuleCode = "CARE-20K", IntervalKm = 20000, OdometerAtService = 19800, DueDate = today.AddDays(3), Status = "Promised", PromisedDate = today.AddDays(4), AttemptCount = 1, LastChannel = "Call", Note = "Khách hẹn qua xưởng sáng thứ 7 tuần này", ContactedAt = now.AddHours(-8), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Lê Quốc Bảo", Phone = "0987654321", Plate = "30H-452.19", CareType = "Maintenance", RuleCode = "CARE-20K", IntervalKm = 20000, OdometerAtService = 20100, DueDate = today, Status = "Booked", BookingCode = "AP26030103", AttemptCount = 1, LastChannel = "Zalo", Note = "Khách đã đặt lịch 20.000 km", ContactedAt = now.AddDays(-1), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Trịnh Văn Khải", Phone = "0911223388", Plate = "30K-552.10", CareType = "WarrantyExpiry", RuleCode = "CARE-WAR", DueDate = today.AddDays(2), Status = "Booked", BookingCode = "AP26030119", AttemptCount = 1, LastChannel = "Call", Note = "Đã đặt lịch đổi trả mô-tơ gập gương lỗi NSX", ContactedAt = now.AddDays(-1), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Lương Thị Thanh Bình", Phone = "0909223311", Plate = "30H-332.18", CareType = "WarrantyExpiry", RuleCode = "CARE-WAR", DueDate = today.AddDays(5), Status = "Contacted", AttemptCount = 1, LastChannel = "Zalo", Note = "Mời kiểm tra bảo hành điện tử định kỳ", ContactedAt = now.AddHours(-4), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Đỗ Hải Long", Phone = "0916448899", Plate = "30K-882.10", CareType = "Maintenance", RuleCode = "CARE-40K", IntervalKm = 40000, OdometerAtService = 40000, DueDate = today.AddDays(6), Status = "Booked", BookingCode = "AP26030123", AttemptCount = 1, LastChannel = "Call", Note = "Nhắc bảo dưỡng 40.000 km", ContactedAt = now.AddHours(-6), DealerCode = "VN001" },
            new CareReminder { OrgId = orgId, CustomerName = "Phan Văn Mạnh", Phone = "0973114422", Plate = "30K-771.02", CareType = "Insurance", RuleCode = "CARE-INS", DueDate = today.AddDays(4), Status = "Booked", BookingCode = "AP26030121", AttemptCount = 1, LastChannel = "Call", Note = "Hẹn đưa xe vào xưởng làm đồng sơn bảo hiểm", ContactedAt = now.AddHours(-12), DealerCode = "VN001" }
        };
        foreach (var c in seedCare)
        {
            if (!await db.CareReminders.AnyAsync(x => x.OrgId == orgId && x.Phone == c.Phone && x.CareType == c.CareType))
                db.CareReminders.Add(c);
        }
        await db.SaveChangesAsync();

        // 5. Waitlist entries
        var seedWaitlist = new[]
        {
            new WaitlistEntry { OrgId = orgId, Code = "WL260301", CustomerName = "Nguyễn Đức Thắng", Phone = "0907556644", Plate = "30K-338.90", DealerCode = "VN001", ServiceCode = "BD-10K", ServiceType = "Bảo dưỡng 10.000 km", DesiredDate = today, DesiredTimeRange = "09:00-11:30", Priority = 1, Status = "Waiting", Note = "Khách VIP cần gấp trước trưa nếu có slot hủy" },
            new WaitlistEntry { OrgId = orgId, Code = "WL260302", CustomerName = "Trần Mỹ Linh", Phone = "0915887766", Plate = "29A-810.22", DealerCode = "VN001", ServiceCode = "SC-GAM", ServiceType = "Sửa chữa chung - Máy gầm", DesiredDate = today.AddDays(1), DesiredTimeRange = "08:00-10:30", Priority = 2, Status = "Waiting", Note = "Chờ mở khe trống khoang máy gầm" }
        };
        foreach (var w in seedWaitlist)
        {
            if (!await db.WaitlistEntries.AnyAsync(x => x.OrgId == orgId && x.Code == w.Code))
                db.WaitlistEntries.Add(w);
        }
        await db.SaveChangesAsync();

        // 6. Sample Audit Log
        if (!await db.BookingAuditLogs.AnyAsync(x => x.OrgId == orgId))
        {
            db.BookingAuditLogs.AddRange(
                new BookingAuditLog { OrgId = orgId, EntityType = "Appointment", EntityCode = "AP26030101", Action = "Confirm", FromStatus = "Requested", ToStatus = "Confirmed", Actor = "CVDV Lê Thị Hương", Detail = "Xác nhận giữ KHOANG-01 + KTV Nguyễn Văn Hùng" },
                new BookingAuditLog { OrgId = orgId, EntityType = "Appointment", EntityCode = "AP26030102", Action = "StartWork", FromStatus = "AssignedBayAndTech", ToStatus = "InService", Actor = "KTV Trần Minh Tuấn", Detail = "Xe vào KHOANG-03, RO26030101" },
                new BookingAuditLog { OrgId = orgId, EntityType = "Appointment", EntityCode = "AP26030118", Action = "NoShow", FromStatus = "Confirmed", ToStatus = "NoShow", Actor = "Hệ thống SLA", Reason = "NOSHOW-TIMEOUT", Detail = "Quá grace 30 phút không check-in" }
            );
            await db.SaveChangesAsync();
        }

        // 7. Wave 2-3: BookingChannels, TestDriveFleet, RecallCampaigns, SMS/ZNS Queue
        var channelSeeds = new[]
        {
            new BookingChannel { OrgId = orgId, Code = "PORTAL", Name = "Cổng Web Đặt lịch Khách hàng", ChannelType = "Online", AutoConfirmEnabled = true, MinLeadTimeMinutes = 120, MaxAdvanceDays = 30, RequirePhoneOtp = false },
            new BookingChannel { OrgId = orgId, Code = "ZALO", Name = "Zalo Mini App Official", ChannelType = "Messaging", AutoConfirmEnabled = true, MinLeadTimeMinutes = 60, MaxAdvanceDays = 45, RequirePhoneOtp = false },
            new BookingChannel { OrgId = orgId, Code = "HOTLINE", Name = "Tổng đài CSKH 1900 6868", ChannelType = "Voice", AutoConfirmEnabled = false, MinLeadTimeMinutes = 30, MaxAdvanceDays = 60, RequirePhoneOtp = false },
            new BookingChannel { OrgId = orgId, Code = "WALKIN", Name = "Khách vãng lai (Walk-In)", ChannelType = "WalkIn", AutoConfirmEnabled = false, MinLeadTimeMinutes = 0, MaxAdvanceDays = 1, RequirePhoneOtp = false },
            new BookingChannel { OrgId = orgId, Code = "CARE", Name = "Chuyển đổi từ Nhắc CSKH", ChannelType = "Voice", AutoConfirmEnabled = true, MinLeadTimeMinutes = 60, MaxAdvanceDays = 60, RequirePhoneOtp = false },
            new BookingChannel { OrgId = orgId, Code = "OEMAPP", Name = "Ứng dụng Di động Chủ xe", ChannelType = "Online", AutoConfirmEnabled = true, MinLeadTimeMinutes = 120, MaxAdvanceDays = 30, RequirePhoneOtp = true }
        };
        foreach (var ch in channelSeeds)
            if (!await db.BookingChannels.AnyAsync(x => x.OrgId == orgId && x.Code == ch.Code))
                db.BookingChannels.Add(ch);

        var tdVehicles = new[]
        {
            new TestDriveVehicle { OrgId = orgId, Code = "TD-SF-01", DealerCode = "VN001", Model = "Santa Fe Calligraphy 2.5T", SpecName = "Calligraphy HTRAC", Plate = "30K-990.01", FuelType = "Xăng", Color = "Xanh Rừng", OdoKm = 2450, Status = "Ready" },
            new TestDriveVehicle { OrgId = orgId, Code = "TD-IQ5-02", DealerCode = "VN001", Model = "IONIQ 5 Prestige EV", SpecName = "72.6 kWh RWD", Plate = "30L-510.02", FuelType = "EV", Color = "Xám Titan", OdoKm = 1820, Status = "Ready" },
            new TestDriveVehicle { OrgId = orgId, Code = "TD-TUC-03", DealerCode = "VN001", Model = "Tucson 1.6 Turbo HTRAC", SpecName = "Turbo HTRAC", Plate = "30K-771.03", FuelType = "Xăng", Color = "Trắng Ngọc", OdoKm = 3190, Status = "Ready" },
            new TestDriveVehicle { OrgId = orgId, Code = "TD-ACC-04", DealerCode = "VN002", Model = "Accent 1.5 AT Cao cấp", SpecName = "Cao cấp", Plate = "30K-412.04", FuelType = "Xăng", Color = "Đỏ Đô", OdoKm = 4210, Status = "Ready" },
            new TestDriveVehicle { OrgId = orgId, Code = "TD-CRE-05", DealerCode = "VN003", Model = "Creta 1.5 Đặc Biệt", SpecName = "Đặc Biệt", Plate = "51K-882.05", FuelType = "Xăng", Color = "Đen", OdoKm = 2900, Status = "Ready" }
        };
        foreach (var tv in tdVehicles)
            if (!await db.TestDriveVehicles.AnyAsync(x => x.OrgId == orgId && x.Code == tv.Code))
                db.TestDriveVehicles.Add(tv);

        var tdBookings = new[]
        {
            new TestDriveBooking { OrgId = orgId, Code = "TDB260301", VehicleCode = "TD-SF-01", Model = "Santa Fe Calligraphy 2.5T", DealerCode = "VN001", CustomerName = "Nguyễn Hữu Khang", Phone = "0904112233", DriverLicenseNo = "010189001122", AdvisorName = "CVDV Lê Thị Hương", StartAt = today.AddHours(10), EndAt = today.AddHours(11), StartOdoKm = 2450, Status = "Confirmed", Note = "Lái thử cung đường Phạm Hùng - Đại lộ Thăng Long" },
            new TestDriveBooking { OrgId = orgId, Code = "TDB260302", VehicleCode = "TD-IQ5-02", Model = "IONIQ 5 Prestige EV", DealerCode = "VN001", CustomerName = "Trần Minh Ngọc", Phone = "0913445566", DriverLicenseNo = "010192004455", AdvisorName = "CVDV Nguyễn Đức Mạnh", StartAt = today.AddDays(1).AddHours(9), EndAt = today.AddDays(1).AddHours(10), Status = "Scheduled", Note = "Trải nghiệm tăng tốc xe điện EV & tính năng V2L" },
            new TestDriveBooking { OrgId = orgId, Code = "TDB260303", VehicleCode = "TD-TUC-03", Model = "Tucson 1.6 Turbo HTRAC", DealerCode = "VN001", CustomerName = "Lê Hoàng Anh", Phone = "0988667788", DriverLicenseNo = "010187009988", AdvisorName = "CVDV Lê Thị Hương", StartAt = today.AddDays(-1).AddHours(14), EndAt = today.AddDays(-1).AddHours(15), StartOdoKm = 3172, EndOdoKm = 3190, FeedbackRating = 5, Status = "Completed", Note = "Khách hài lòng, đã chốt cọc Tucson Turbo" },
            new TestDriveBooking { OrgId = orgId, Code = "TDB260304", VehicleCode = "TD-ACC-04", Model = "Accent 1.5 AT Cao cấp", DealerCode = "VN002", CustomerName = "Phạm Văn Quân", Phone = "0977554433", AdvisorName = "CVDV Đỗ Thị Lan", StartAt = today.AddHours(14), EndAt = today.AddHours(15), Status = "Confirmed", Note = "So sánh cảm giác lái trong đô thị" }
        };
        foreach (var tb in tdBookings)
            if (!await db.TestDriveBookings.AnyAsync(x => x.OrgId == orgId && x.Code == tb.Code))
                db.TestDriveBookings.Add(tb);

        var recCamps = new[]
        {
            new ServiceRecallCampaign { OrgId = orgId, CampaignCode = "RC-2026-ABS02", Title = "Kiểm tra cảm biến tốc độ bánh xe ABS & chụp chống ẩm", ModelScope = "Tucson / Creta", Severity = "Safety", EstimatedMinutes = 60, PartsKitCode = "KIT-ABS-26", AffectedCount = 2, BookedCount = 1, CompletedCount = 0, Status = "Open", DueDate = today.AddDays(30) },
            new ServiceRecallCampaign { OrgId = orgId, CampaignCode = "RC-2026-ACU03", Title = "Cập nhật phần mềm hộp điều khiển túi khí ACU (GDS)", ModelScope = "Santa Fe / Custin", Severity = "Safety", EstimatedMinutes = 45, PartsKitCode = "SW-ACU-26", AffectedCount = 2, BookedCount = 0, CompletedCount = 1, Status = "Open", DueDate = today.AddDays(25) },
            new ServiceRecallCampaign { OrgId = orgId, CampaignCode = "RC-2026-BMS05", Title = "Cân bằng cell pin cao áp & cập nhật BMS IONIQ 5", ModelScope = "IONIQ 5 EV", Severity = "ServiceAction", EstimatedMinutes = 75, PartsKitCode = "SW-BMS-EV", AffectedCount = 1, BookedCount = 0, CompletedCount = 0, Status = "Open", DueDate = today.AddDays(40) }
        };
        foreach (var rc in recCamps)
            if (!await db.ServiceRecallCampaigns.AnyAsync(x => x.OrgId == orgId && x.CampaignCode == rc.CampaignCode))
                db.ServiceRecallCampaigns.Add(rc);

        if (!await db.RecallBookingItems.AnyAsync(x => x.OrgId == orgId))
        {
            db.RecallBookingItems.AddRange(
                new RecallBookingItem { OrgId = orgId, CampaignCode = "RC-2026-ABS02", Vin = "KMHCT41DBRU000001", CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233", Plate = "30K-688.88", DealerCode = "VN001", AppointmentCode = "AP26030101", Status = "Booked", BookedAt = now.AddDays(-1) },
                new RecallBookingItem { OrgId = orgId, CampaignCode = "RC-2026-ABS02", Vin = "KMHCT41DBRU000008", CustomerName = "Lương Thị Thanh Bình", Phone = "0909223311", Plate = "30H-332.18", DealerCode = "VN001", Status = "PendingContact" },
                new RecallBookingItem { OrgId = orgId, CampaignCode = "RC-2026-ACU03", Vin = "KMHCT41DBRU000003", CustomerName = "Lê Quốc Bảo", Phone = "0987654321", Plate = "30H-452.19", DealerCode = "VN001", AppointmentCode = "AP26030103", Status = "Completed", BookedAt = now.AddDays(-3), CompletedAt = now.AddDays(-1) },
                new RecallBookingItem { OrgId = orgId, CampaignCode = "RC-2026-ACU03", Vin = "KMHCT41DBRU000012", CustomerName = "Đặng Quốc Toàn", Phone = "0988776611", Plate = "30H-640.28", DealerCode = "VN001", Status = "PendingContact" },
                new RecallBookingItem { OrgId = orgId, CampaignCode = "RC-2026-BMS05", Vin = "KMHCT41DBRU000021", CustomerName = "Công ty Công nghệ Xanh", Phone = "0913889977", Plate = "30L-518.90", DealerCode = "VN001", Status = "PendingContact" }
            );
        }

        if (!await db.NotificationQueueItems.AnyAsync(x => x.OrgId == orgId))
        {
            db.NotificationQueueItems.AddRange(
                new NotificationQueueItem { OrgId = orgId, Code = "NTF260301", Channel = "ZNS", NotificationType = "T-24h", RecipientName = "Nguyễn Hoàng Nam", Phone = "0903112233", RefEntityCode = "AP26030101", DealerCode = "VN001", TemplateCode = "ZNS-REMIND-24H", PayloadText = "Nhắc lịch hẹn AP26030101 (30K-688.88) lúc 09:00 tại Xưởng 3S Cầu Giấy.", ScheduledAt = now.AddHours(-12), SentAt = now.AddHours(-11), Status = "Sent" },
                new NotificationQueueItem { OrgId = orgId, Code = "NTF260302", Channel = "ZNS", NotificationType = "T-2h", RecipientName = "Lê Quốc Bảo", Phone = "0987654321", RefEntityCode = "AP26030103", DealerCode = "VN001", TemplateCode = "ZNS-REMIND-2H", PayloadText = "Còn 2 giờ nữa tới lịch hẹn AP26030103 (30H-452.19). KHOANG-02 đã sẵn sàng đón xe.", ScheduledAt = now.AddHours(1), Status = "Queued" },
                new NotificationQueueItem { OrgId = orgId, Code = "NTF260303", Channel = "SMS", NotificationType = "WaitlistOffer", RecipientName = "Nguyễn Đức Thắng", Phone = "0907556644", RefEntityCode = "WL260301", DealerCode = "VN001", TemplateCode = "SMS-WAITLIST", PayloadText = "Xưởng Cầu Giấy vừa có slot trống lúc 10:00 hôm nay cho 30K-338.90. Phản hồi Y để giữ chỗ.", ScheduledAt = now.AddMinutes(-20), Status = "Queued" },
                new NotificationQueueItem { OrgId = orgId, Code = "NTF260304", Channel = "ZNS", NotificationType = "RecallAlert", RecipientName = "Lương Thị Thanh Bình", Phone = "0909223311", RefEntityCode = "RC-2026-ABS02", DealerCode = "VN001", TemplateCode = "ZNS-RECALL", PayloadText = "Xe 30H-332.18 thuộc chiến dịch kiểm tra ABS miễn phí RC-2026-ABS02. Đặt lịch ưu tiên tại xưởng.", ScheduledAt = now.AddHours(-2), Status = "Failed", RetryCount = 1, ErrorMessage = "Zalo ZNS timeout - cần gửi SMS dự phòng" },
                new NotificationQueueItem { OrgId = orgId, Code = "NTF260305", Channel = "ZNS", NotificationType = "CareReminder", RecipientName = "Hoàng Văn Phúc", Phone = "0936998877", RefEntityCode = "CARE-5K", DealerCode = "VN001", TemplateCode = "ZNS-MAINT-5K", PayloadText = "Xe 30K-128.99 sắp đến mốc bảo dưỡng 5.000 km. Mời Quý khách đặt lịch nhận ưu đãi.", ScheduledAt = now, Status = "Queued" }
            );
        }

        await SeedWave4BizDepthAsync(db, orgId, now);

        await db.SaveChangesAsync();
    }

    private static async Task SeedWave4BizDepthAsync(AppDbContext db, Guid orgId, DateTime now)
    {
        var seedPools = new[]
        {
            new AgentAssignmentPool
            {
                OrgId = orgId,
                Code = "POOL-VN001-ALL",
                Name = "Pool Weighted Round-Robin Xưởng Cầu Giấy (VN001)",
                DealerCode = "VN001",
                TargetType = "AdvisorAndBay",
                Strategy = "WeightedRoundRobin",
                RespectBufferMinutes = true,
                DefaultBufferMinutes = 15,
                MaxConcurrentLoad = 4,
                WeightsJson = """
                    [
                      {"memberCode":"CVDV-01","memberName":"CVDV Lê Thị Hương","memberType":"Advisor","weight":3,"bayCode":"KHOANG-01","engineerCode":"KTV-01","engineerName":"Nguyễn Văn Hùng","bayGroup":"EM","skillTag":"Bảo dưỡng nhanh","maxLoad":4,"active":true},
                      {"memberCode":"CVDV-02","memberName":"CVDV Phạm Thanh","memberType":"Advisor","weight":2,"bayCode":"KHOANG-02","engineerCode":"KTV-02","engineerName":"Trần Minh Tuấn","bayGroup":"SCC","skillTag":"Máy gầm","maxLoad":4,"active":true},
                      {"memberCode":"CVDV-03","memberName":"CVDV Trần Đức Minh","memberType":"Advisor","weight":2,"bayCode":"KHOANG-03","engineerCode":"KTV-03","engineerName":"Lê Đức Anh","bayGroup":"SCC","skillTag":"Điện & Chẩn đoán","maxLoad":4,"active":true},
                      {"memberCode":"CVDV-04","memberName":"CVDV Nguyễn Thu Trang","memberType":"Advisor","weight":1,"bayCode":"KHOANG-08","engineerCode":"KTV-01","engineerName":"Nguyễn Văn Hùng","bayGroup":"EM","skillTag":"Tiếp nhận nhanh","maxLoad":3,"active":true}
                    ]
                    """,
                CursorIndex = 0,
                LastAssignedCode = "CVDV-01",
                TotalAssignedCount = 12,
                Active = true,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now
            },
            new AgentAssignmentPool
            {
                OrgId = orgId,
                Code = "POOL-VN001-EV",
                Name = "Pool Chuyên gia Xe điện EV & IONIQ 5 (VN001)",
                DealerCode = "VN001",
                TargetType = "AdvisorAndBay",
                Strategy = "WeightedRoundRobin",
                RespectBufferMinutes = true,
                DefaultBufferMinutes = 20,
                MaxConcurrentLoad = 3,
                WeightsJson = """
                    [
                      {"memberCode":"CVDV-05","memberName":"CVDV Vũ Hoàng Nam","memberType":"Advisor","weight":3,"bayCode":"KHOANG-05","engineerCode":"KTV-06","engineerName":"Bùi Hoàng Long","bayGroup":"EV","skillTag":"EV","maxLoad":3,"active":true},
                      {"memberCode":"CVDV-01","memberName":"CVDV Lê Thị Hương","memberType":"Advisor","weight":1,"bayCode":"KHOANG-07","engineerCode":"KTV-03","engineerName":"Lê Đức Anh","bayGroup":"EV","skillTag":"Điện & Chẩn đoán","maxLoad":3,"active":true}
                    ]
                    """,
                CursorIndex = 0,
                LastAssignedCode = "CVDV-05",
                TotalAssignedCount = 5,
                Active = true,
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now
            },
            new AgentAssignmentPool
            {
                OrgId = orgId,
                Code = "POOL-VN002-EXPRESS",
                Name = "Pool Bảo dưỡng Nhanh Long Biên (VN002)",
                DealerCode = "VN002",
                TargetType = "AdvisorAndBay",
                Strategy = "LeastLoad",
                RespectBufferMinutes = true,
                DefaultBufferMinutes = 15,
                MaxConcurrentLoad = 4,
                WeightsJson = """
                    [
                      {"memberCode":"CVDV-06","memberName":"CVDV Đỗ Lan Anh","memberType":"Advisor","weight":2,"bayCode":"KHOANG-01","engineerCode":"KTV-01","engineerName":"Nguyễn Văn Hùng","bayGroup":"EM","skillTag":"Bảo dưỡng nhanh","maxLoad":4,"active":true}
                    ]
                    """,
                CursorIndex = 0,
                LastAssignedCode = "CVDV-06",
                TotalAssignedCount = 3,
                Active = true,
                CreatedAt = now.AddDays(-4),
                UpdatedAt = now
            }
        };
        foreach (var pool in seedPools)
        {
            if (!await db.AgentAssignmentPools.AnyAsync(x => x.OrgId == orgId && x.Code == pool.Code))
                db.AgentAssignmentPools.Add(pool);
        }

        var seedForms = new[]
        {
            new RoutingForm
            {
                OrgId = orgId,
                Code = "RF-SERVICE-PREQUAL",
                Name = "Biểu mẫu Sàng lọc & Phân luồng Đặt lịch Xưởng",
                Description = "Thu thập loại nhiên liệu, số ODO và triệu chứng xe trước khi định tuyến khoang & Cố vấn Weighted Round-Robin.",
                ChannelCode = "Portal",
                DefaultDealerCode = "VN001",
                DefaultPolicyCode = "POOL-VN001-ALL",
                QuestionsJson = """
                    [
                      {"key":"fuelType","label":"Loại nhiên liệu / Dòng xe","type":"select","options":["Xăng","Dầu","Hybrid","EV"],"required":true},
                      {"key":"odometerKm","label":"Số ODO hiện tại (km)","type":"number","options":[],"required":true},
                      {"key":"symptom","label":"Triệu chứng / Nhu cầu chính","type":"select","options":["Bảo dưỡng định kỳ","Tiếng ồn gầm / Phanh","Điện / Điều hòa","Kiểm tra Pin EV / BMS","Đồng sơn bảo hiểm"],"required":true},
                      {"key":"urgent","label":"Mức độ khẩn cấp","type":"select","options":["Bình thường","Ưu tiên trong ngày","Xe nằm đường"],"required":false}
                    ]
                    """,
                RulesJson = """
                    [
                      {"id":"r-ev","name":"Xe điện EV / Kiểm tra BMS -> Pool Chuyên gia EV","priority":1,"conditions":[{"field":"fuelType","op":"eq","value":"EV"}],"targetDealerCode":"VN001","targetBayGroup":"EV","targetBayType":"Điện & Chẩn đoán","targetServiceCode":"EV-CHECK","assignmentPolicyCode":"POOL-VN001-EV","estimatedMinutes":60,"autoConfirm":true},
                      {"id":"r-40k","name":"Bảo dưỡng cấp lớn ODO >= 40.000 km","priority":2,"conditions":[{"field":"odometerKm","op":"gte","value":"40000"}],"targetDealerCode":"VN001","targetBayGroup":"EM","targetBayType":"Bảo dưỡng nhanh","targetServiceCode":"BD-40K","assignmentPolicyCode":"POOL-VN001-ALL","estimatedMinutes":120,"autoConfirm":false},
                      {"id":"r-gam","name":"Tiếng ồn gầm / Phanh -> Khoang Máy gầm","priority":3,"conditions":[{"field":"symptom","op":"contains","value":"gầm"}],"targetDealerCode":"VN001","targetBayGroup":"SCC","targetBayType":"Máy gầm","targetServiceCode":"SC-GAM","assignmentPolicyCode":"POOL-VN001-ALL","estimatedMinutes":120,"autoConfirm":false},
                      {"id":"r-paint","name":"Đồng sơn bảo hiểm -> Khoang Đồng sơn","priority":4,"conditions":[{"field":"symptom","op":"contains","value":"Đồng sơn"}],"targetDealerCode":"VN001","targetBayGroup":"BP","targetBayType":"Đồng sơn","targetServiceCode":"DS-BH","assignmentPolicyCode":"POOL-VN001-ALL","estimatedMinutes":240,"autoConfirm":false}
                    ]
                    """,
                SubmissionCount = 28,
                Active = true,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now
            },
            new RoutingForm
            {
                OrgId = orgId,
                Code = "RF-RECALL-WARRANTY",
                Name = "Biểu mẫu Tiếp nhận Triệu hồi & Bảo hành Điện tử",
                Description = "Ưu tiên luồng chiến dịch triệu hồi hãng & bảo hành miễn phí không chờ.",
                ChannelCode = "ZaloMiniApp",
                DefaultDealerCode = "VN001",
                DefaultPolicyCode = "POOL-VN001-EV",
                QuestionsJson = """
                    [
                      {"key":"hasRecallNotice","label":"Xe có thông báo triệu hồi / VIN?","type":"select","options":["Có mã Recall","Kiểm tra bảo hành","Đổi trả linh kiện NSX"],"required":true},
                      {"key":"fuelType","label":"Loại xe","type":"select","options":["Xăng","Hybrid","EV"],"required":true}
                    ]
                    """,
                RulesJson = """
                    [
                      {"id":"r-war","name":"Đổi trả linh kiện NSX -> Khoang Bảo hành","priority":1,"conditions":[{"field":"hasRecallNotice","op":"contains","value":"linh kiện"}],"targetDealerCode":"VN001","targetBayGroup":"EV","targetBayType":"Bảo hành điện tử","targetServiceCode":"DT-NSX","assignmentPolicyCode":"POOL-VN001-EV","estimatedMinutes":90,"autoConfirm":true}
                    ]
                    """,
                SubmissionCount = 9,
                Active = true,
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now
            }
        };
        foreach (var form in seedForms)
        {
            if (!await db.RoutingForms.AnyAsync(x => x.OrgId == orgId && x.Code == form.Code))
                db.RoutingForms.Add(form);
        }

        var seedRules = new[]
        {
            new AutomationRule
            {
                OrgId = orgId,
                Code = "AUTO-SLA-UNCONFIRMED",
                Name = "Cảnh báo SLA Lịch mới quá 30 phút chưa xác nhận",
                Description = "Quét các lịch hẹn ở trạng thái Requested quá 30 phút kể từ lúc đặt chưa chuyển Confirmed để leo thang Trưởng Lễ tân.",
                RuleType = "SlaEscalation",
                TriggerEvent = "SlaBreach",
                TargetStatus = "Requested",
                SlaThresholdMinutes = 30,
                ConditionJson = """{"includePastPreferredAt":true}""",
                ActionType = "EscalateAndNotify",
                EscalateToRole = "Trưởng bộ phận Lễ tân",
                NotifyChannel = "Zalo+SMS",
                ActionConfigJson = """{"autoQueueNotification":true}""",
                Priority = 1,
                ExecutionCount = 4,
                LastRunAt = now.AddMinutes(-20),
                Active = true,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now
            },
            new AutomationRule
            {
                OrgId = orgId,
                Code = "AUTO-SLA-CONFIRMED-LATE",
                Name = "Cảnh báo SLA Quá giờ hẹn 15 phút chưa Check-in",
                Description = "Khi lịch Confirmed đã quá PreferredAt > 15 phút chưa Check-in, cảnh báo Quản đốc Xưởng và đề xuất kích hoạt No-Show Recovery.",
                RuleType = "SlaEscalation",
                TriggerEvent = "SlaBreach",
                TargetStatus = "Confirmed",
                SlaThresholdMinutes = 15,
                ConditionJson = """{"checkPreferredAtOverdue":true}""",
                ActionType = "EscalateAndNotify",
                EscalateToRole = "Quản đốc Xưởng",
                NotifyChannel = "Zalo+Call",
                ActionConfigJson = """{"suggestNoShowRecovery":true}""",
                Priority = 2,
                ExecutionCount = 3,
                LastRunAt = now.AddMinutes(-20),
                Active = true,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now
            },
            new AutomationRule
            {
                OrgId = orgId,
                Code = "AUTO-SLA-WAITLIST-LONG",
                Name = "Leo thang Hàng chờ Waitlist quá 60 phút chưa gán slot",
                Description = "Quét khách hàng trong Waitlist chờ quá 60 phút để ưu tiên đề xuất lấp khoang trống.",
                RuleType = "SlaEscalation",
                TriggerEvent = "SlaBreach",
                TargetStatus = "Waitlisted",
                SlaThresholdMinutes = 60,
                ConditionJson = """{"minPriority":1}""",
                ActionType = "PromoteWaitlist",
                EscalateToRole = "Điều phối viên Xưởng",
                NotifyChannel = "ZNS",
                ActionConfigJson = """{"offerFreedBay":true}""",
                Priority = 3,
                ExecutionCount = 2,
                LastRunAt = now.AddMinutes(-20),
                Active = true,
                CreatedAt = now.AddDays(-6),
                UpdatedAt = now
            },
            new AutomationRule
            {
                OrgId = orgId,
                Code = "AUTO-NOSHOW-RECOVER",
                Name = "Tự động phát hành Token & Mời Waitlist khi No-Show",
                Description = "Khi lịch chuyển sang NoShow, tự động cấp link dời lịch 48h qua ZNS+SMS và mời Top 3 khách Waitlist.",
                RuleType = "NoShowAutoRecover",
                TriggerEvent = "MarkedNoShow",
                TargetStatus = "NoShow",
                SlaThresholdMinutes = 5,
                ConditionJson = """{"validityHours":48}""",
                ActionType = "SendZnsOffer",
                EscalateToRole = "CSKH",
                NotifyChannel = "ZNS+SMS",
                ActionConfigJson = """{"offerNote":"Miễn phí kiểm tra 20 hạng mục khi đặt lại trong 48h"}""",
                Priority = 4,
                ExecutionCount = 6,
                LastRunAt = now.AddHours(-1),
                Active = true,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now
            }
        };
        foreach (var rule in seedRules)
        {
            if (!await db.AutomationRules.AnyAsync(x => x.OrgId == orgId && x.Code == rule.Code))
                db.AutomationRules.Add(rule);
        }

        var today = DateTime.Today;
        var dupCustomers = new[]
        {
            new CustomerVehicle
            {
                OrgId = orgId, CustomerCode = "KH-DUP-01", FullName = "Nguyễn Hoàng Nam (Zalo)", Phone = "+84 903 112 233",
                Email = "nam.nguyen@gmail.com", CustomerType = "Cá nhân", Tier = "Gold",
                Vin = "KMHCT41DBRU000005", Plate = "30K68888", Brand = "Hyundai", Model = "Santa Fe 2.2D",
                ModelYear = 2024, FuelType = "Dầu", OdometerLast = 10450, PreferredChannel = "Zalo",
                ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-5)
            },
            new CustomerVehicle
            {
                OrgId = orgId, CustomerCode = "KH-DUP-02", FullName = "Trần Minh Châu", Phone = "0914.556.677",
                Email = "chau.tm@gmail.com", CustomerType = "Cá nhân", Tier = "Silver",
                Vin = "", Plate = "29A99966", Brand = "Hyundai", Model = "Tucson 1.6T",
                ModelYear = 2023, FuelType = "Xăng", OdometerLast = 24800, PreferredChannel = "Hotline",
                ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-4)
            },
            new CustomerVehicle
            {
                OrgId = orgId, CustomerCode = "KH-DUP-03", FullName = "Vũ Mạnh Cường - Công ty", Phone = "0904 882 211",
                Email = "cuong.vm@corp.vn", CustomerType = "Doanh nghiệp", Tier = "Gold",
                Vin = "", Plate = "30K-51972", Brand = "Hyundai", Model = "Palisade",
                ModelYear = 2023, FuelType = "Dầu", OdometerLast = 40300, PreferredChannel = "Call",
                ConsentAccepted = true, ConsentAcceptedAt = now.AddDays(-3)
            }
        };
        foreach (var dc in dupCustomers)
        {
            if (!await db.CustomerVehicles.AnyAsync(x => x.OrgId == orgId && x.CustomerCode == dc.CustomerCode))
                db.CustomerVehicles.Add(dc);
        }

        var dupAppts = new[]
        {
            new Appointment
            {
                OrgId = orgId, Code = "AP26030125", CustomerName = "Nguyễn Hoàng Nam (Zalo)", Phone = "+84 903 112 233",
                Vin = "KMHCT41DBRU000005", Plate = "30K68888", ServiceCode = "BD-5K", ServiceType = "Bảo dưỡng nhanh 5.000 km",
                PreferredAt = today.AddDays(2).AddHours(10), PlannedEndAt = today.AddDays(2).AddHours(11), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 45, EstimatedCost = 1_150_000m,
                ChannelCode = "ZaloMiniApp", Status = ApptStatus.Requested, Note = "Khách đặt thêm qua Zalo (hồ sơ trùng SĐT/Biển số)"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030126", CustomerName = "Trần Minh Châu", Phone = "0914.556.677",
                Plate = "29A99966", ServiceCode = "BD-10K", ServiceType = "Bảo dưỡng 10.000 km",
                PreferredAt = today.AddDays(3).AddHours(14), PlannedEndAt = today.AddDays(3).AddHours(15).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 60, EstimatedCost = 1_850_000m,
                ChannelCode = "Hotline", Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-2), Note = "Lịch trùng email & biển số 29A-999.66"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030127", CustomerName = "Vũ Mạnh Cường - Công ty", Phone = "0904 882 211",
                Plate = "30K-51972", ServiceCode = "SC-LOP", ServiceType = "Cân chỉnh thước lái & Lốp",
                PreferredAt = today.AddDays(4).AddHours(9), PlannedEndAt = today.AddDays(4).AddHours(10).AddMinutes(15), BufferMinutes = 15,
                DealerCode = "VN001", AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 60, EstimatedCost = 850_000m,
                ChannelCode = "Portal", Status = ApptStatus.Requested, Note = "Đặt lịch doanh nghiệp (trùng SĐT 0904882211)"
            }
        };
        foreach (var da in dupAppts)
        {
            if (!await db.Appointments.AnyAsync(x => x.OrgId == orgId && x.Code == da.Code))
                db.Appointments.Add(da);
        }
    }

    private static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var stmts = new[]
        {
            "ALTER TABLE ServiceBays ADD COLUMN BayGroup TEXT NOT NULL DEFAULT 'SCC'",
            "ALTER TABLE ServiceBays ADD COLUMN SupportedServiceCodes TEXT NULL",
            "ALTER TABLE ServiceBays ADD COLUMN LiftCapacityTon REAL NOT NULL DEFAULT 4.0",
            "ALTER TABLE ServiceBays ADD COLUMN EvHighVoltageReady INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE ServiceBays ADD COLUMN MaintenanceStatus TEXT NOT NULL DEFAULT 'Ready'",
            "ALTER TABLE ServiceBays ADD COLUMN LastCalibrationDate TEXT NULL",
            "ALTER TABLE ServiceBays ADD COLUMN NextCalibrationDate TEXT NULL",
            "ALTER TABLE ServiceBays ADD COLUMN SortOrder INTEGER NOT NULL DEFAULT 1",

            "ALTER TABLE Engineers ADD COLUMN Phone TEXT NULL",
            "ALTER TABLE Engineers ADD COLUMN Email TEXT NULL",
            "ALTER TABLE Engineers ADD COLUMN TeamCode TEXT NOT NULL DEFAULT 'TEAM-A'",
            "ALTER TABLE Engineers ADD COLUMN SkillLevel TEXT NOT NULL DEFAULT 'Senior'",
            "ALTER TABLE Engineers ADD COLUMN SkillTags TEXT NULL",
            "ALTER TABLE Engineers ADD COLUMN CertificationNo TEXT NULL",
            "ALTER TABLE Engineers ADD COLUMN CertExpiryDate TEXT NULL",
            "ALTER TABLE Engineers ADD COLUMN EfficiencyRate REAL NOT NULL DEFAULT 1.05",
            "ALTER TABLE Engineers ADD COLUMN DailyStdMinutes INTEGER NOT NULL DEFAULT 480",
            "ALTER TABLE Engineers ADD COLUMN DefaultBayCode TEXT NULL",

            "ALTER TABLE CareReminders ADD COLUMN DealerCode TEXT NOT NULL DEFAULT 'VN001'",
            "ALTER TABLE CareReminders ADD COLUMN RuleCode TEXT NULL",
            "ALTER TABLE CareReminders ADD COLUMN SourceBookingCode TEXT NULL",
            "ALTER TABLE CareReminders ADD COLUMN IntervalKm INTEGER NULL",
            "ALTER TABLE CareReminders ADD COLUMN OdometerAtService INTEGER NULL",
            "ALTER TABLE CareReminders ADD COLUMN AttemptCount INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE CareReminders ADD COLUMN LastChannel TEXT NULL",
            "ALTER TABLE CareReminders ADD COLUMN PromisedDate TEXT NULL",
            "ALTER TABLE CareReminders ADD COLUMN CloseReasonCode TEXT NULL",
            "ALTER TABLE CareReminders ADD COLUMN AssignedTo TEXT NULL",

            "ALTER TABLE Appointments ADD COLUMN ServiceCode TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ChannelCode TEXT NOT NULL DEFAULT 'Portal'",
            "ALTER TABLE Appointments ADD COLUMN BufferMinutes INTEGER NOT NULL DEFAULT 15",
            "ALTER TABLE Appointments ADD COLUMN PlannedEndAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ArrivedAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN AssignedAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN WorkStartedAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN QcPassedAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ReadyAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ActualCost REAL NULL",
            "ALTER TABLE Appointments ADD COLUMN ActualMinutes INTEGER NULL",
            "ALTER TABLE Appointments ADD COLUMN OdometerAtBooking INTEGER NULL",
            "ALTER TABLE Appointments ADD COLUMN DepositAmount REAL NOT NULL DEFAULT 0",
            "ALTER TABLE Appointments ADD COLUMN DepositStatus TEXT NOT NULL DEFAULT 'None'",
            "ALTER TABLE Appointments ADD COLUMN PartsPreCheckStatus TEXT NOT NULL DEFAULT 'Ready'",
            "ALTER TABLE Appointments ADD COLUMN RescheduleCount INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Appointments ADD COLUMN RescheduledFromCode TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN RescheduledToCode TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ReasonCode TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN FaultAttribution TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN CareReminderId INTEGER NULL",
            "ALTER TABLE Appointments ADD COLUMN ConsentAccepted INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE Appointments ADD COLUMN ConsentAcceptedAt TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN IsWalkIn INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Appointments ADD COLUMN QcPassedBy TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ReworkCount INTEGER NOT NULL DEFAULT 0",
            "CREATE TABLE IF NOT EXISTS BookingChannels (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', Name TEXT NOT NULL DEFAULT '', ChannelType TEXT NOT NULL DEFAULT 'Online', AutoConfirmEnabled INTEGER NOT NULL DEFAULT 1, MinLeadTimeMinutes INTEGER NOT NULL DEFAULT 120, MaxAdvanceDays INTEGER NOT NULL DEFAULT 30, RequirePhoneOtp INTEGER NOT NULL DEFAULT 0, Active INTEGER NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS TestDriveVehicles (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', DealerCode TEXT NOT NULL DEFAULT 'VN001', Model TEXT NOT NULL DEFAULT '', SpecName TEXT NOT NULL DEFAULT '', Plate TEXT NOT NULL DEFAULT '', FuelType TEXT NOT NULL DEFAULT 'Xăng', Color TEXT NOT NULL DEFAULT 'Trắng', OdoKm INTEGER NOT NULL DEFAULT 0, Status TEXT NOT NULL DEFAULT 'Ready', Active INTEGER NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS TestDriveBookings (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', VehicleCode TEXT NOT NULL DEFAULT '', Model TEXT NOT NULL DEFAULT '', DealerCode TEXT NOT NULL DEFAULT 'VN001', CustomerName TEXT NOT NULL DEFAULT '', Phone TEXT NOT NULL DEFAULT '', DriverLicenseNo TEXT NULL, AdvisorName TEXT NOT NULL DEFAULT '', StartAt TEXT NOT NULL DEFAULT '', EndAt TEXT NOT NULL DEFAULT '', StartOdoKm INTEGER NULL, EndOdoKm INTEGER NULL, FeedbackRating INTEGER NULL, Status TEXT NOT NULL DEFAULT 'Scheduled', Note TEXT NULL, CreatedAt TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS ServiceRecallCampaigns (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, CampaignCode TEXT NOT NULL DEFAULT '', Title TEXT NOT NULL DEFAULT '', ModelScope TEXT NOT NULL DEFAULT '', Severity TEXT NOT NULL DEFAULT 'Safety', EstimatedMinutes INTEGER NOT NULL DEFAULT 60, PartsKitCode TEXT NULL, AffectedCount INTEGER NOT NULL DEFAULT 0, BookedCount INTEGER NOT NULL DEFAULT 0, CompletedCount INTEGER NOT NULL DEFAULT 0, Status TEXT NOT NULL DEFAULT 'Open', DueDate TEXT NULL, CreatedAt TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS RecallBookingItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, CampaignCode TEXT NOT NULL DEFAULT '', Vin TEXT NOT NULL DEFAULT '', CustomerName TEXT NOT NULL DEFAULT '', Phone TEXT NOT NULL DEFAULT '', Plate TEXT NULL, DealerCode TEXT NOT NULL DEFAULT 'VN001', AppointmentCode TEXT NULL, Status TEXT NOT NULL DEFAULT 'PendingContact', BookedAt TEXT NULL, CompletedAt TEXT NULL)",
            "CREATE TABLE IF NOT EXISTS NotificationQueueItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', Channel TEXT NOT NULL DEFAULT 'ZNS', NotificationType TEXT NOT NULL DEFAULT 'T-24h', RecipientName TEXT NOT NULL DEFAULT '', Phone TEXT NOT NULL DEFAULT '', RefEntityCode TEXT NOT NULL DEFAULT '', DealerCode TEXT NOT NULL DEFAULT 'VN001', TemplateCode TEXT NULL, PayloadText TEXT NOT NULL DEFAULT '', ScheduledAt TEXT NOT NULL DEFAULT '', SentAt TEXT NULL, RetryCount INTEGER NOT NULL DEFAULT 0, Status TEXT NOT NULL DEFAULT 'Queued', ErrorMessage TEXT NULL, CreatedAt TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS RoutingForms (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', Name TEXT NOT NULL DEFAULT '', Description TEXT NULL, ChannelCode TEXT NOT NULL DEFAULT 'Portal', QuestionsJson TEXT NOT NULL DEFAULT '[]', RulesJson TEXT NOT NULL DEFAULT '[]', DefaultDealerCode TEXT NOT NULL DEFAULT 'VN001', DefaultPolicyCode TEXT NULL, SubmissionCount INTEGER NOT NULL DEFAULT 0, Active INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL DEFAULT '', UpdatedAt TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS AgentAssignmentPools (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', Name TEXT NOT NULL DEFAULT '', DealerCode TEXT NOT NULL DEFAULT 'VN001', TargetType TEXT NOT NULL DEFAULT 'AdvisorAndBay', Strategy TEXT NOT NULL DEFAULT 'WeightedRoundRobin', RespectBufferMinutes INTEGER NOT NULL DEFAULT 1, DefaultBufferMinutes INTEGER NOT NULL DEFAULT 15, MaxConcurrentLoad INTEGER NOT NULL DEFAULT 4, WeightsJson TEXT NOT NULL DEFAULT '[]', CursorIndex INTEGER NOT NULL DEFAULT 0, LastAssignedCode TEXT NULL, TotalAssignedCount INTEGER NOT NULL DEFAULT 0, Active INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL DEFAULT '', UpdatedAt TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS NoShowRecoveries (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, RecoveryCode TEXT NOT NULL DEFAULT '', AppointmentId INTEGER NOT NULL DEFAULT 0, AppointmentCode TEXT NOT NULL DEFAULT '', CustomerName TEXT NOT NULL DEFAULT '', Phone TEXT NOT NULL DEFAULT '', Plate TEXT NULL, DealerCode TEXT NOT NULL DEFAULT 'VN001', FreedBayCode TEXT NULL, ScheduledAt TEXT NOT NULL DEFAULT '', RescheduleToken TEXT NOT NULL DEFAULT '', RescheduleLink TEXT NOT NULL DEFAULT '', Channel TEXT NOT NULL DEFAULT 'ZNS+SMS', OfferNote TEXT NOT NULL DEFAULT '', WaitlistOfferedCount INTEGER NOT NULL DEFAULT 0, OfferedWaitlistCodes TEXT NULL, Status TEXT NOT NULL DEFAULT 'TokenIssued', ExpiresAt TEXT NOT NULL DEFAULT '', CreatedAt TEXT NOT NULL DEFAULT '', RecoveredAt TEXT NULL)",
            "CREATE TABLE IF NOT EXISTS AutomationRules (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL DEFAULT '', Name TEXT NOT NULL DEFAULT '', Description TEXT NULL, RuleType TEXT NOT NULL DEFAULT 'SlaEscalation', TriggerEvent TEXT NOT NULL DEFAULT 'SlaBreach', TargetStatus TEXT NOT NULL DEFAULT 'Requested', SlaThresholdMinutes INTEGER NOT NULL DEFAULT 30, ConditionJson TEXT NOT NULL DEFAULT '{}', ActionType TEXT NOT NULL DEFAULT 'EscalateAndNotify', EscalateToRole TEXT NOT NULL DEFAULT 'Quản đốc Xưởng', NotifyChannel TEXT NOT NULL DEFAULT 'ZNS+SMS', ActionConfigJson TEXT NOT NULL DEFAULT '{}', Priority INTEGER NOT NULL DEFAULT 1, LastRunAt TEXT NULL, ExecutionCount INTEGER NOT NULL DEFAULT 0, Active INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL DEFAULT '', UpdatedAt TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS SlaEscalationLogs (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, RuleCode TEXT NOT NULL DEFAULT '', RuleName TEXT NOT NULL DEFAULT '', EntityType TEXT NOT NULL DEFAULT 'Appointment', EntityCode TEXT NOT NULL DEFAULT '', CustomerName TEXT NOT NULL DEFAULT '', Phone TEXT NOT NULL DEFAULT '', DealerCode TEXT NOT NULL DEFAULT 'VN001', CurrentStatus TEXT NOT NULL DEFAULT '', OverdueMinutes INTEGER NOT NULL DEFAULT 0, SlaThresholdMinutes INTEGER NOT NULL DEFAULT 30, EscalateToRole TEXT NOT NULL DEFAULT '', ActionTaken TEXT NOT NULL DEFAULT '', Status TEXT NOT NULL DEFAULT 'Escalated', CreatedAt TEXT NOT NULL DEFAULT '', ResolvedAt TEXT NULL)",
            "ALTER TABLE CustomerVehicles ADD COLUMN MergedIntoId INTEGER NULL",
            "ALTER TABLE CustomerVehicles ADD COLUMN EnrichedMetadataJson TEXT NULL",
            "ALTER TABLE CustomerVehicles ADD COLUMN EnrichedAtUtc TEXT NULL",
            "CREATE TABLE IF NOT EXISTS MergeAuditRecords (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, SurvivorId INTEGER NOT NULL DEFAULT 0, MergedIdsJson TEXT NOT NULL DEFAULT '[]', FieldOverridesJson TEXT NOT NULL DEFAULT '{}', RelinkedCountsJson TEXT NOT NULL DEFAULT '{}', MergedBy TEXT NOT NULL DEFAULT '', MergedAtUtc TEXT NOT NULL DEFAULT '')"
        };
        foreach (var sql in stmts)
        {
            try { await db.Database.ExecuteSqlRawAsync(sql); }
            catch (Exception ex) { Log.Debug("SQLite schema check ({Sql}): {Msg}", sql, ex.Message); }
        }
    }

    private static async Task MigratePostgresAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var stmts = new[]
        {
            "CREATE TABLE IF NOT EXISTS public.\"Dealers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL DEFAULT '', \"WorkshopType\" text NOT NULL DEFAULT '3S', \"Address\" text NOT NULL DEFAULT '', \"Province\" text NOT NULL DEFAULT 'Hà Nội', \"Hotline\" text NOT NULL DEFAULT '', \"Email\" text NOT NULL DEFAULT '', \"OpenTime\" text NOT NULL DEFAULT '07:30', \"CloseTime\" text NOT NULL DEFAULT '17:30', \"LunchStart\" text NOT NULL DEFAULT '12:00', \"LunchEnd\" text NOT NULL DEFAULT '13:00', \"SlotGranularityMinutes\" integer NOT NULL DEFAULT 30, \"WalkInQuotaPct\" integer NOT NULL DEFAULT 20, \"GraceMinutes\" integer NOT NULL DEFAULT 30, \"MaxRescheduleCount\" integer NOT NULL DEFAULT 2, \"AllowSameDayCancelHours\" integer NOT NULL DEFAULT 4, \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"ServiceAdvisors\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"FullName\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"Phone\" text NULL, \"Email\" text NULL, \"RoleType\" text NOT NULL DEFAULT 'Advisor', \"MaxConcurrentCheckIns\" integer NOT NULL DEFAULT 3, \"DailyCapacityCount\" integer NOT NULL DEFAULT 16, \"ShiftGroup\" text NOT NULL DEFAULT 'Hành chính', \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"ServiceCatalogs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ServiceCode\" text NOT NULL, \"Name\" text NOT NULL DEFAULT '', \"Category\" text NOT NULL DEFAULT 'Bảo dưỡng', \"RequiredBayType\" text NOT NULL DEFAULT 'Bảo dưỡng nhanh', \"RequiredSkillTag\" text NULL, \"StdDurationMinutes\" integer NOT NULL DEFAULT 60, \"BufferMinutes\" integer NOT NULL DEFAULT 15, \"StandardLaborHours\" numeric NOT NULL DEFAULT 1.0, \"BaseLaborFee\" numeric NOT NULL DEFAULT 450000, \"EstimatedTotalCost\" numeric NOT NULL DEFAULT 1500000, \"PartsKitCode\" text NULL, \"RequiresPartsPreCheck\" boolean NOT NULL DEFAULT false, \"DepositRequired\" boolean NOT NULL DEFAULT false, \"DepositAmount\" numeric NOT NULL DEFAULT 0, \"IsWarrantyFree\" boolean NOT NULL DEFAULT false, \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"CustomerVehicles\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CustomerCode\" text NOT NULL, \"FullName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Email\" text NULL, \"CustomerType\" text NOT NULL DEFAULT 'Cá nhân', \"Tier\" text NOT NULL DEFAULT 'Standard', \"Vin\" text NOT NULL DEFAULT '', \"Plate\" text NOT NULL DEFAULT '', \"Brand\" text NOT NULL DEFAULT 'Hyundai', \"Model\" text NOT NULL DEFAULT '', \"ModelYear\" integer NOT NULL DEFAULT 2023, \"FuelType\" text NOT NULL DEFAULT 'Xăng', \"OdometerLast\" integer NOT NULL DEFAULT 0, \"WarrantyEndDate\" timestamp NULL, \"InsuranceCompany\" text NULL, \"InsuranceExpiryDate\" timestamp NULL, \"ActiveRecallCode\" text NULL, \"PreferredChannel\" text NOT NULL DEFAULT 'Zalo', \"ZnsOptIn\" boolean NOT NULL DEFAULT true, \"ConsentAccepted\" boolean NOT NULL DEFAULT true, \"ConsentAcceptedAt\" timestamp NULL, \"NoShowCount\" integer NOT NULL DEFAULT 0, \"CancelCount\" integer NOT NULL DEFAULT 0, \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"TechnicianShifts\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"WorkDate\" timestamp NOT NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"EngineerCode\" text NOT NULL DEFAULT '', \"EngineerName\" text NOT NULL DEFAULT '', \"ShiftCode\" text NOT NULL DEFAULT 'Hành chính', \"StartTime\" text NOT NULL DEFAULT '07:30', \"EndTime\" text NOT NULL DEFAULT '17:30', \"BreakStart\" text NOT NULL DEFAULT '12:00', \"BreakEnd\" text NOT NULL DEFAULT '13:00', \"ShiftStatus\" text NOT NULL DEFAULT 'Working', \"OverrideBayCode\" text NULL, \"Note\" text NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"CalendarBlocks\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"BlockCode\" text NOT NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"BlockScope\" text NOT NULL DEFAULT 'Theo khoang', \"BayCode\" text NULL, \"BlockType\" text NOT NULL DEFAULT 'Bảo trì cầu nâng', \"StartDateTime\" timestamp NOT NULL, \"EndDateTime\" timestamp NOT NULL, \"Reason\" text NOT NULL DEFAULT '', \"CreatedBy\" text NULL, \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"ReasonCodes\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Category\" text NOT NULL DEFAULT 'Cancel', \"Name\" text NOT NULL DEFAULT '', \"FaultAttribution\" text NOT NULL DEFAULT 'Khách hàng', \"PenaltyApplies\" boolean NOT NULL DEFAULT false, \"RequireManagerApproval\" boolean NOT NULL DEFAULT false, \"SortOrder\" integer NOT NULL DEFAULT 1, \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"CareTemplates\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RuleCode\" text NOT NULL, \"Name\" text NOT NULL DEFAULT '', \"CareType\" text NOT NULL DEFAULT 'Maintenance', \"TriggerEvent\" text NOT NULL DEFAULT 'OdometerDue', \"IntervalKm\" integer NOT NULL DEFAULT 5000, \"OffsetDays\" integer NOT NULL DEFAULT 180, \"ChannelPriority\" text NOT NULL DEFAULT 'Zalo>SMS>Call', \"ZnsTemplateId\" text NULL, \"MessageTemplate\" text NOT NULL DEFAULT '', \"MaxRetries\" integer NOT NULL DEFAULT 3, \"AssignToRole\" text NOT NULL DEFAULT 'CSKH', \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"CareInteractionLogs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CareReminderId\" bigint NOT NULL, \"Channel\" text NOT NULL DEFAULT 'Call', \"Outcome\" text NOT NULL DEFAULT '', \"Note\" text NULL, \"ContactedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"WaitlistEntries\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Plate\" text NULL, \"Vin\" text NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"ServiceCode\" text NULL, \"ServiceType\" text NOT NULL DEFAULT '', \"DesiredDate\" timestamp NOT NULL, \"DesiredTimeRange\" text NOT NULL DEFAULT '08:00-11:30', \"Priority\" integer NOT NULL DEFAULT 2, \"Status\" text NOT NULL DEFAULT 'Waiting', \"OfferedAt\" timestamp NULL, \"ConvertedBookingCode\" text NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"BookingAuditLogs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"EntityType\" text NOT NULL DEFAULT 'Appointment', \"EntityCode\" text NOT NULL DEFAULT '', \"Action\" text NOT NULL DEFAULT '', \"FromStatus\" text NULL, \"ToStatus\" text NULL, \"Actor\" text NULL, \"Reason\" text NULL, \"Detail\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",

            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"BayGroup\" text NOT NULL DEFAULT 'SCC'",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"SupportedServiceCodes\" text NULL",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"LiftCapacityTon\" numeric NOT NULL DEFAULT 4.0",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"EvHighVoltageReady\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"MaintenanceStatus\" text NOT NULL DEFAULT 'Ready'",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"LastCalibrationDate\" timestamp NULL",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"NextCalibrationDate\" timestamp NULL",
            "ALTER TABLE public.\"ServiceBays\" ADD COLUMN IF NOT EXISTS \"SortOrder\" integer NOT NULL DEFAULT 1",

            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"Phone\" text NULL",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"Email\" text NULL",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"TeamCode\" text NOT NULL DEFAULT 'TEAM-A'",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"SkillLevel\" text NOT NULL DEFAULT 'Senior'",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"SkillTags\" text NULL",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"CertificationNo\" text NULL",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"CertExpiryDate\" timestamp NULL",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"EfficiencyRate\" numeric NOT NULL DEFAULT 1.05",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"DailyStdMinutes\" integer NOT NULL DEFAULT 480",
            "ALTER TABLE public.\"Engineers\" ADD COLUMN IF NOT EXISTS \"DefaultBayCode\" text NULL",

            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"DealerCode\" text NOT NULL DEFAULT 'VN001'",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"RuleCode\" text NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"SourceBookingCode\" text NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"IntervalKm\" integer NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"OdometerAtService\" integer NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"AttemptCount\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"LastChannel\" text NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"PromisedDate\" timestamp NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"CloseReasonCode\" text NULL",
            "ALTER TABLE public.\"CareReminders\" ADD COLUMN IF NOT EXISTS \"AssignedTo\" text NULL",

            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ServiceCode\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ChannelCode\" text NOT NULL DEFAULT 'Portal'",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"BufferMinutes\" integer NOT NULL DEFAULT 15",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"PlannedEndAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ArrivedAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"AssignedAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"WorkStartedAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"QcPassedAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ReadyAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ActualCost\" numeric NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ActualMinutes\" integer NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"OdometerAtBooking\" integer NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"DepositAmount\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"DepositStatus\" text NOT NULL DEFAULT 'None'",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"PartsPreCheckStatus\" text NOT NULL DEFAULT 'Ready'",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"RescheduleCount\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"RescheduledFromCode\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"RescheduledToCode\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ReasonCode\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"FaultAttribution\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"CareReminderId\" bigint NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ConsentAccepted\" boolean NOT NULL DEFAULT true",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ConsentAcceptedAt\" timestamp NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"IsWalkIn\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"QcPassedBy\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ReworkCount\" integer NOT NULL DEFAULT 0",

            "CREATE TABLE IF NOT EXISTS public.\"BookingChannels\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"ChannelType\" text NOT NULL DEFAULT 'Online', \"AutoConfirmEnabled\" boolean NOT NULL DEFAULT true, \"MinLeadTimeMinutes\" integer NOT NULL DEFAULT 120, \"MaxAdvanceDays\" integer NOT NULL DEFAULT 30, \"RequirePhoneOtp\" boolean NOT NULL DEFAULT false, \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"TestDriveVehicles\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"Model\" text NOT NULL DEFAULT '', \"SpecName\" text NOT NULL DEFAULT '', \"Plate\" text NOT NULL DEFAULT '', \"FuelType\" text NOT NULL DEFAULT 'Xăng', \"Color\" text NOT NULL DEFAULT 'Trắng', \"OdoKm\" integer NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Ready', \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"TestDriveBookings\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"VehicleCode\" text NOT NULL DEFAULT '', \"Model\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"DriverLicenseNo\" text NULL, \"AdvisorName\" text NOT NULL DEFAULT '', \"StartAt\" timestamp NOT NULL DEFAULT now(), \"EndAt\" timestamp NOT NULL DEFAULT now(), \"StartOdoKm\" integer NULL, \"EndOdoKm\" integer NULL, \"FeedbackRating\" integer NULL, \"Status\" text NOT NULL DEFAULT 'Scheduled', \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"ServiceRecallCampaigns\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CampaignCode\" text NOT NULL DEFAULT '', \"Title\" text NOT NULL DEFAULT '', \"ModelScope\" text NOT NULL DEFAULT '', \"Severity\" text NOT NULL DEFAULT 'Safety', \"EstimatedMinutes\" integer NOT NULL DEFAULT 60, \"PartsKitCode\" text NULL, \"AffectedCount\" integer NOT NULL DEFAULT 0, \"BookedCount\" integer NOT NULL DEFAULT 0, \"CompletedCount\" integer NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Open', \"DueDate\" timestamp NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"RecallBookingItems\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CampaignCode\" text NOT NULL DEFAULT '', \"Vin\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Plate\" text NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"AppointmentCode\" text NULL, \"Status\" text NOT NULL DEFAULT 'PendingContact', \"BookedAt\" timestamp NULL, \"CompletedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"NotificationQueueItems\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Channel\" text NOT NULL DEFAULT 'ZNS', \"NotificationType\" text NOT NULL DEFAULT 'T-24h', \"RecipientName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"RefEntityCode\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"TemplateCode\" text NULL, \"PayloadText\" text NOT NULL DEFAULT '', \"ScheduledAt\" timestamp NOT NULL DEFAULT now(), \"SentAt\" timestamp NULL, \"RetryCount\" integer NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Queued', \"ErrorMessage\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"RoutingForms\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"Description\" text NULL, \"ChannelCode\" text NOT NULL DEFAULT 'Portal', \"QuestionsJson\" text NOT NULL DEFAULT '[]', \"RulesJson\" text NOT NULL DEFAULT '[]', \"DefaultDealerCode\" text NOT NULL DEFAULT 'VN001', \"DefaultPolicyCode\" text NULL, \"SubmissionCount\" integer NOT NULL DEFAULT 0, \"Active\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"UpdatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"AgentAssignmentPools\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"TargetType\" text NOT NULL DEFAULT 'AdvisorAndBay', \"Strategy\" text NOT NULL DEFAULT 'WeightedRoundRobin', \"RespectBufferMinutes\" boolean NOT NULL DEFAULT true, \"DefaultBufferMinutes\" integer NOT NULL DEFAULT 15, \"MaxConcurrentLoad\" integer NOT NULL DEFAULT 4, \"WeightsJson\" text NOT NULL DEFAULT '[]', \"CursorIndex\" integer NOT NULL DEFAULT 0, \"LastAssignedCode\" text NULL, \"TotalAssignedCount\" integer NOT NULL DEFAULT 0, \"Active\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"UpdatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"NoShowRecoveries\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RecoveryCode\" text NOT NULL DEFAULT '', \"AppointmentId\" bigint NOT NULL DEFAULT 0, \"AppointmentCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Plate\" text NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"FreedBayCode\" text NULL, \"ScheduledAt\" timestamp NOT NULL DEFAULT now(), \"RescheduleToken\" text NOT NULL DEFAULT '', \"RescheduleLink\" text NOT NULL DEFAULT '', \"Channel\" text NOT NULL DEFAULT 'ZNS+SMS', \"OfferNote\" text NOT NULL DEFAULT '', \"WaitlistOfferedCount\" integer NOT NULL DEFAULT 0, \"OfferedWaitlistCodes\" text NULL, \"Status\" text NOT NULL DEFAULT 'TokenIssued', \"ExpiresAt\" timestamp NOT NULL DEFAULT now(), \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"RecoveredAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"AutomationRules\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"Description\" text NULL, \"RuleType\" text NOT NULL DEFAULT 'SlaEscalation', \"TriggerEvent\" text NOT NULL DEFAULT 'SlaBreach', \"TargetStatus\" text NOT NULL DEFAULT 'Requested', \"SlaThresholdMinutes\" integer NOT NULL DEFAULT 30, \"ConditionJson\" text NOT NULL DEFAULT '{}', \"ActionType\" text NOT NULL DEFAULT 'EscalateAndNotify', \"EscalateToRole\" text NOT NULL DEFAULT 'Quản đốc Xưởng', \"NotifyChannel\" text NOT NULL DEFAULT 'ZNS+SMS', \"ActionConfigJson\" text NOT NULL DEFAULT '{}', \"Priority\" integer NOT NULL DEFAULT 1, \"LastRunAt\" timestamp NULL, \"ExecutionCount\" integer NOT NULL DEFAULT 0, \"Active\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"UpdatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"SlaEscalationLogs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RuleCode\" text NOT NULL DEFAULT '', \"RuleName\" text NOT NULL DEFAULT '', \"EntityType\" text NOT NULL DEFAULT 'Appointment', \"EntityCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"CurrentStatus\" text NOT NULL DEFAULT '', \"OverdueMinutes\" integer NOT NULL DEFAULT 0, \"SlaThresholdMinutes\" integer NOT NULL DEFAULT 30, \"EscalateToRole\" text NOT NULL DEFAULT '', \"ActionTaken\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Escalated', \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ResolvedAt\" timestamp NULL)",
            "ALTER TABLE public.\"CustomerVehicles\" ADD COLUMN IF NOT EXISTS \"MergedIntoId\" bigint NULL",
            "ALTER TABLE public.\"CustomerVehicles\" ADD COLUMN IF NOT EXISTS \"EnrichedMetadataJson\" text NULL",
            "ALTER TABLE public.\"CustomerVehicles\" ADD COLUMN IF NOT EXISTS \"EnrichedAtUtc\" timestamp NULL",
            "CREATE TABLE IF NOT EXISTS public.\"MergeAuditRecords\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"SurvivorId\" bigint NOT NULL DEFAULT 0, \"MergedIdsJson\" text NOT NULL DEFAULT '[]', \"FieldOverridesJson\" text NOT NULL DEFAULT '{}', \"RelinkedCountsJson\" text NOT NULL DEFAULT '{}', \"MergedBy\" text NOT NULL DEFAULT '', \"MergedAtUtc\" timestamp NOT NULL DEFAULT now())"
        };
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync();
        foreach (var sql in stmts)
        {
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex) { Log.Warning("Postgres schema migration ({Sql}): {Msg}", sql, ex.Message); }
        }
    }
}
