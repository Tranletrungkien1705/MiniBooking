using Microsoft.EntityFrameworkCore;
using MiniBooking.Models;
using Serilog;

namespace MiniBooking.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await MigrateSqliteAutoAsync(db);
        await MigrateAsync(db);

        var orgId = TenantContext.DefaultOrgId;
        if (!await db.Orgs.AnyAsync(o => o.Id == orgId))
        {
            db.Orgs.Add(new Org { Id = orgId, Name = "Xưởng Dịch vụ Cầu Giấy", ApiKey = "demo-booking" });
            await db.SaveChangesAsync();
        }

        if (!await db.ServiceBays.AnyAsync(b => b.OrgId == orgId))
        {
            db.ServiceBays.AddRange(
                new ServiceBay { OrgId = orgId, Code = "KHOANG-01", Name = "Khoang Bảo dưỡng nhanh 01", BayType = "Bảo dưỡng nhanh", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
                new ServiceBay { OrgId = orgId, Code = "KHOANG-02", Name = "Khoang Bảo dưỡng nhanh 02", BayType = "Bảo dưỡng nhanh", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
                new ServiceBay { OrgId = orgId, Code = "KHOANG-03", Name = "Khoang Máy gầm & Chẩn đoán", BayType = "Máy gầm", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
                new ServiceBay { OrgId = orgId, Code = "KHOANG-04", Name = "Khoang Đồng sơn & Gò hàn", BayType = "Đồng sơn", DealerCode = "VN001", CapacityPerSlot = 1, Active = true }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Engineers.AnyAsync(e => e.OrgId == orgId))
        {
            db.Engineers.AddRange(
                new Engineer { OrgId = orgId, Code = "KTV-01", Name = "Nguyễn Văn Hùng", Skill = "Bảo dưỡng nhanh", DealerCode = "VN001", Active = true },
                new Engineer { OrgId = orgId, Code = "KTV-02", Name = "Trần Minh Tuấn", Skill = "Máy gầm", DealerCode = "VN001", Active = true },
                new Engineer { OrgId = orgId, Code = "KTV-03", Name = "Lê Đức Anh", Skill = "Điện & Chẩn đoán", DealerCode = "VN001", Active = true },
                new Engineer { OrgId = orgId, Code = "KTV-04", Name = "Phạm Quang Hải", Skill = "Đồng sơn", DealerCode = "VN001", Active = true }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Appointments.AnyAsync(a => a.OrgId == orgId))
        {
            var today = DateTime.Today;
            db.Appointments.AddRange(
                new Appointment
                {
                    OrgId = orgId, Code = "AP26030101", CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233",
                    Vin = "KMHCT41DBRU000005", Plate = "30K-688.88", ServiceType = "Bảo dưỡng 10.000 km",
                    PreferredAt = today.AddHours(9), DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-01",
                    AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 60, EstimatedCost = 1_850_000m,
                    Status = ApptStatus.Confirmed, Note = "Khách yêu cầu kiểm tra phanh và thay dầu", ConfirmedAt = DateTime.Now.AddHours(-18)
                },
                new Appointment
                {
                    OrgId = orgId, Code = "AP26030102", CustomerName = "Trần Thị Minh Châu", Phone = "0914556677",
                    Vin = "KMHCT41DBRU000006", Plate = "29A-999.66", ServiceType = "Sửa chữa máy gầm",
                    PreferredAt = today.AddHours(10), DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                    AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 120, EstimatedCost = 4_200_000m,
                    Status = ApptStatus.CheckedIn, RoNo = "RO26030101", CheckedInAt = today.AddHours(9).AddMinutes(50), ConfirmedAt = DateTime.Now.AddDays(-1)
                },
                new Appointment
                {
                    OrgId = orgId, Code = "AP26030103", CustomerName = "Lê Quốc Bảo", Phone = "0987654321",
                    Plate = "30H-452.19", ServiceType = "Bảo dưỡng 20.000 km",
                    PreferredAt = today.AddHours(14), DealerCode = "VN001", AdvisorName = "CVDV Phạm Thanh",
                    EstimatedMinutes = 90, EstimatedCost = 2_900_000m, Status = ApptStatus.Requested,
                    Note = "Đặt lịch qua cổng trực tuyến"
                },
                new Appointment
                {
                    OrgId = orgId, Code = "AP26030104", CustomerName = "Phạm Anh Dũng", Phone = "0978223344",
                    Plate = "29D-118.40", ServiceType = "Đồng sơn cản sau",
                    PreferredAt = today.AddDays(-1).AddHours(10), DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                    AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 180, EstimatedCost = 3_500_000m,
                    Status = ApptStatus.Done, RoNo = "RO26022809", CheckedInAt = today.AddDays(-1).AddHours(10), DoneAt = today.AddDays(-1).AddHours(14)
                },
                new Appointment
                {
                    OrgId = orgId, Code = "AP26030105", CustomerName = "Đỗ Thu Hà", Phone = "0912889900",
                    Plate = "30G-301.25", ServiceType = "Kiểm tra điều hòa",
                    PreferredAt = today.AddDays(1).AddHours(9), DealerCode = "VN001", EstimatedMinutes = 60, EstimatedCost = 950_000m,
                    Status = ApptStatus.Requested, Note = "Điều hòa mát chậm khi đi phố"
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.CareReminders.AnyAsync(c => c.OrgId == orgId))
        {
            var today = DateTime.Today;
            db.CareReminders.AddRange(
                new CareReminder { OrgId = orgId, CustomerName = "Vũ Đình Khang", Phone = "0905112244", Plate = "30F-772.18", Vin = "KMHE281BBSA129841", CareType = "Maintenance", DueDate = today.AddDays(-3), Status = "Pending", Note = "Đến kỳ bảo dưỡng 15.000 km (quá hạn 3 ngày)" },
                new CareReminder { OrgId = orgId, CustomerName = "Nguyễn Thị Lan", Phone = "0918334455", Plate = "29H-662.01", CareType = "Insurance", DueDate = today.AddDays(7), Status = "Contacted", Note = "Đã gọi nhắc tái tục BH vật chất", ContactedAt = DateTime.Now.AddDays(-1) },
                new CareReminder { OrgId = orgId, CustomerName = "Hoàng Văn Phúc", Phone = "0936998877", Plate = "30K-128.99", CareType = "Maintenance", DueDate = today.AddDays(5), Status = "Pending", Note = "Bảo dưỡng định kỳ 6 tháng" },
                new CareReminder { OrgId = orgId, CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233", Plate = "30K-688.88", CareType = "Maintenance", DueDate = today, Status = "Booked", BookingCode = "AP26030101", Note = "Đã chuyển thành lịch hẹn", ContactedAt = DateTime.Now.AddDays(-2) }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var stmts = new[]
        {
            "CREATE TABLE IF NOT EXISTS ServiceBays (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, Name TEXT NOT NULL, BayType TEXT NOT NULL DEFAULT 'Bảo dưỡng nhanh', DealerCode TEXT NOT NULL DEFAULT '', CapacityPerSlot INTEGER NOT NULL DEFAULT 1, Active INTEGER NOT NULL DEFAULT 1)",
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_ServiceBays_OrgId_Code ON ServiceBays(OrgId, Code)",
            "ALTER TABLE Appointments ADD COLUMN BayCode TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN AdvisorName TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN EstimatedMinutes INTEGER NOT NULL DEFAULT 60",
            "ALTER TABLE Appointments ADD COLUMN EstimatedCost REAL NOT NULL DEFAULT 0",
            "ALTER TABLE Appointments ADD COLUMN CancelReason TEXT NULL",
            "ALTER TABLE Appointments ADD COLUMN ConfirmedAt TEXT NULL"
        };
        foreach (var sql in stmts)
        {
            try { await db.Database.ExecuteSqlRawAsync(sql); }
            catch (Exception ex) { Log.Debug("SQLite schema check ({Sql}): {Msg}", sql, ex.Message); }
        }
    }

    private static async Task MigrateAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var stmts = new[]
        {
            "CREATE TABLE IF NOT EXISTS public.\"CareReminders\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Vin\" text NULL, \"Plate\" text NULL, \"CareType\" text NOT NULL DEFAULT 'Maintenance', \"DueDate\" timestamp NOT NULL, \"Status\" text NOT NULL DEFAULT 'Pending', \"Note\" text NULL, \"BookingCode\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ContactedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"Engineers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"Skill\" text NULL, \"DealerCode\" text NOT NULL DEFAULT '', \"Active\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"ServiceBays\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"Name\" text NOT NULL DEFAULT '', \"BayType\" text NOT NULL DEFAULT 'Bảo dưỡng nhanh', \"DealerCode\" text NOT NULL DEFAULT '', \"CapacityPerSlot\" integer NOT NULL DEFAULT 1, \"Active\" boolean NOT NULL DEFAULT true)",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"BayCode\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"AdvisorName\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"EstimatedMinutes\" integer NOT NULL DEFAULT 60",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"EstimatedCost\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"CancelReason\" text NULL",
            "ALTER TABLE public.\"Appointments\" ADD COLUMN IF NOT EXISTS \"ConfirmedAt\" timestamp NULL"
        };
        foreach (var sql in stmts)
        {
            try { await db.Database.ExecuteSqlRawAsync(sql); }
            catch (Exception ex) { Log.Warning("Postgres schema migration ({Sql}): {Msg}", sql, ex.Message); }
        }
    }
}
