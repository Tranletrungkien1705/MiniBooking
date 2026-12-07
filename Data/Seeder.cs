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

        await SeedRichEnterpriseDataAsync(db);
    }

    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var today = DateTime.Today;
        var now = DateTime.Now;

        // 1. Backfill 8 khoang dịch vụ (idempotent theo Code)
        var seedBays = new[]
        {
            new ServiceBay { OrgId = orgId, Code = "KHOANG-01", Name = "Khoang Bảo dưỡng nhanh 01", BayType = "Bảo dưỡng nhanh", DealerCode = "VN001", CapacityPerSlot = 2, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-02", Name = "Khoang Bảo dưỡng nhanh 02", BayType = "Bảo dưỡng nhanh", DealerCode = "VN001", CapacityPerSlot = 2, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-03", Name = "Khoang Máy gầm & Chẩn đoán", BayType = "Máy gầm", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-04", Name = "Khoang Đồng sơn & Gò hàn", BayType = "Đồng sơn", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-05", Name = "Khoang Điện lạnh & EV IONIQ", BayType = "Điện & Chẩn đoán", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-06", Name = "Khoang Cân chỉnh thước lái & Lốp", BayType = "Lốp & Cân chỉnh", DealerCode = "VN001", CapacityPerSlot = 1, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-07", Name = "Khoang Bảo hành điện tử & Đổi trả NSX", BayType = "Bảo hành điện tử", DealerCode = "VN001", CapacityPerSlot = 2, Active = true },
            new ServiceBay { OrgId = orgId, Code = "KHOANG-08", Name = "Khoang Tiếp nhận nhanh & Kiểm tra 18 hạng mục", BayType = "Tiếp nhận nhanh", DealerCode = "VN001", CapacityPerSlot = 2, Active = true }
        };
        foreach (var b in seedBays)
        {
            if (!await db.ServiceBays.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.Code == b.Code))
                db.ServiceBays.Add(b);
        }
        await db.SaveChangesAsync();

        // 2. Backfill 8 kỹ thuật viên / cố vấn xưởng (idempotent theo Code)
        var seedEngineers = new[]
        {
            new Engineer { OrgId = orgId, Code = "KTV-01", Name = "Nguyễn Văn Hùng", Skill = "Bảo dưỡng nhanh", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-02", Name = "Trần Minh Tuấn", Skill = "Máy gầm", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-03", Name = "Lê Đức Anh", Skill = "Điện & Chẩn đoán", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-04", Name = "Phạm Quang Hải", Skill = "Đồng sơn", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-05", Name = "Đặng Tiến Đạt", Skill = "Lốp & Cân chỉnh", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-06", Name = "Bùi Hoàng Long", Skill = "Xe điện IONIQ 5", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-07", Name = "Vũ Hoàng Nam", Skill = "Bảo hành điện tử", DealerCode = "VN001", Active = true },
            new Engineer { OrgId = orgId, Code = "KTV-08", Name = "Ngô Minh Quân", Skill = "Kiểm định đổi trả NSX", DealerCode = "VN001", Active = true }
        };
        foreach (var e in seedEngineers)
        {
            if (!await db.Engineers.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.Code == e.Code))
                db.Engineers.Add(e);
        }
        await db.SaveChangesAsync();

        // 3. Backfill 24 lịch hẹn thực tế (Bảo dưỡng định kỳ 5k/10k/40k, Sửa chữa chung, Đồng sơn BH, Kiểm tra BH điện tử & Đổi trả lỗi NSX)
        var seedAppts = new[]
        {
            new Appointment
            {
                OrgId = orgId, Code = "AP26030101", CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233",
                Vin = "KMHCT41DBRU000005", Plate = "30K-688.88", ServiceType = "Bảo dưỡng 10.000 km",
                PreferredAt = today.AddHours(8), DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-01",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 60, EstimatedCost = 1_850_000m,
                Status = ApptStatus.Confirmed, Note = "Bảo dưỡng định kỳ 10.000 km, kiểm tra phanh và thay dầu 5W-30", ConfirmedAt = now.AddHours(-18)
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030102", CustomerName = "Trần Thị Minh Châu", Phone = "0914556677",
                Vin = "KMHCT41DBRU000006", Plate = "29A-999.66", ServiceType = "Sửa chữa chung - Máy gầm",
                PreferredAt = today.AddHours(9), DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 120, EstimatedCost = 4_200_000m,
                Status = ApptStatus.CheckedIn, RoNo = "RO26030101", CheckedInAt = today.AddHours(8).AddMinutes(50), ConfirmedAt = now.AddDays(-1),
                Note = "Có tiếng kêu nhẹ ở gầm trước khi qua gờ giảm tốc"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030103", CustomerName = "Lê Quốc Bảo", Phone = "0987654321",
                Vin = "KMHJ3815BPU012944", Plate = "30H-452.19", ServiceType = "Bảo dưỡng 20.000 km",
                PreferredAt = today.AddHours(10), DealerCode = "VN001", AdvisorName = "CVDV Phạm Thanh",
                EstimatedMinutes = 90, EstimatedCost = 2_900_000m, Status = ApptStatus.Requested,
                Note = "Đặt lịch trực tuyến - Tucson 2.0"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030104", CustomerName = "Phạm Anh Dũng", Phone = "0978223344",
                Vin = "KMHS281ABRU229103", Plate = "29D-118.40", ServiceType = "Đồng sơn bảo hiểm cản sau",
                PreferredAt = today.AddDays(-1).AddHours(10), DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 180, EstimatedCost = 3_500_000m,
                Status = ApptStatus.Done, RoNo = "RO26022809", CheckedInAt = today.AddDays(-1).AddHours(10), DoneAt = today.AddDays(-1).AddHours(14),
                Note = "Bảo hiểm Bảo Việt bảo lãnh thanh toán"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030105", CustomerName = "Đỗ Thu Hà", Phone = "0912889900",
                Vin = "KMHC851DFPU004120", Plate = "30G-301.25", ServiceType = "Sửa chữa chung - Điều hòa",
                PreferredAt = today.AddHours(11), DealerCode = "VN001", AdvisorName = "CVDV Trần Đức Minh",
                EstimatedMinutes = 60, EstimatedCost = 950_000m, Status = ApptStatus.Requested,
                Note = "Điều hòa mát chậm khi đi phố buổi trưa"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030106", CustomerName = "Vũ Mạnh Cường", Phone = "0904882211",
                Vin = "KMHS3811DRU550112", Plate = "30K-519.72", ServiceType = "Bảo dưỡng 40.000 km",
                PreferredAt = today.AddHours(13), DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-02",
                AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 120, EstimatedCost = 5_600_000m,
                Status = ApptStatus.CheckedIn, RoNo = "RO26030102", CheckedInAt = today.AddHours(12).AddMinutes(45), ConfirmedAt = now.AddDays(-1),
                Note = "Bảo dưỡng cấp lớn 40.000 km: thay dầu hộp số ATF và lọc gió động cơ"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030107", CustomerName = "Hoàng Thị Thanh Mai", Phone = "0936221199",
                Vin = "KMHKN81AFPU089211", Plate = "30L-112.68", ServiceType = "Kiểm tra bảo hành điện tử EV",
                PreferredAt = today.AddHours(14), DealerCode = "VN001", Engineer = "Bùi Hoàng Long", BayCode = "KHOANG-05",
                AdvisorName = "CVDV Vũ Hoàng Nam", EstimatedMinutes = 60, EstimatedCost = 0m,
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-10),
                Note = "Xe IONIQ 5 kiểm tra bảo hành điện tử & cập nhật phần mềm BMS miễn phí"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030108", CustomerName = "Ngô Quang Vinh", Phone = "0919773344",
                Vin = "KMHF141DBRA001922", Plate = "29A-774.20", ServiceType = "Sửa chữa chung - Thước lái & Lốp",
                PreferredAt = today.AddHours(15), DealerCode = "VN001", Engineer = "Đặng Tiến Đạt", BayCode = "KHOANG-06",
                AdvisorName = "CVDV Đỗ Lan Anh", EstimatedMinutes = 60, EstimatedCost = 850_000m,
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-6),
                Note = "Khách phản ánh vô lăng hơi lệch phải ở tốc độ cao"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030109", CustomerName = "Đinh Văn Quyết", Phone = "0982114455",
                Vin = "KMHC741ABRU019283", Plate = "30H-880.15", ServiceType = "Bảo dưỡng 5.000 km",
                PreferredAt = today.AddHours(16), DealerCode = "VN001", AdvisorName = "CVDV Lê Thị Hương",
                EstimatedMinutes = 45, EstimatedCost = 1_150_000m, Status = ApptStatus.Requested,
                Note = "Bảo dưỡng lần đầu 5.000 km Accent 1.5 AT"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030110", CustomerName = "Bùi Thị Lan Phương", Phone = "0908445566",
                Vin = "KMHJ2813BPU330192", Plate = "30K-245.90", ServiceType = "Sửa chữa chung - Điện & Ắc quy",
                PreferredAt = today.AddHours(9), DealerCode = "VN001", Engineer = "Lê Đức Anh", BayCode = "KHOANG-05",
                AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 60, EstimatedCost = 2_450_000m,
                Status = ApptStatus.CheckedIn, RoNo = "RO26030103", CheckedInAt = today.AddHours(9).AddMinutes(5), ConfirmedAt = now.AddDays(-1),
                Note = "Đề máy buổi sáng hơi yếu, kiểm tra máy phát và thay ắc quy"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030111", CustomerName = "Trương Minh Hiếu", Phone = "0977339911",
                Vin = "KMHS281ABRU774810", Plate = "29H-391.04", ServiceType = "Bảo dưỡng 30.000 km",
                PreferredAt = today.AddDays(-1).AddHours(14), DealerCode = "VN001", Engineer = "Nguyễn Văn Hùng", BayCode = "KHOANG-01",
                AdvisorName = "CVDV Trần Đức Minh", EstimatedMinutes = 90, EstimatedCost = 3_150_000m,
                Status = ApptStatus.Done, RoNo = "RO26022814", CheckedInAt = today.AddDays(-1).AddHours(14), DoneAt = today.AddDays(-1).AddHours(16),
                Note = "Đã bàn giao xe và phiếu kiểm tra 18 hạng mục"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030112", CustomerName = "Nguyễn Thành Đô", Phone = "0913667788",
                Vin = "KMHCT41DBRU882104", Plate = "30F-605.33", ServiceType = "Sửa chữa chung - Phanh",
                PreferredAt = today.AddDays(-2).AddHours(9), DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 120, EstimatedCost = 2_780_000m,
                Status = ApptStatus.Done, RoNo = "RO26022705", CheckedInAt = today.AddDays(-2).AddHours(9), DoneAt = today.AddDays(-2).AddHours(11).AddMinutes(30),
                Note = "Thay má phanh trước & láng đĩa, hoàn tất nghiệm thu"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030113", CustomerName = "Phạm Thùy Linh", Phone = "0945118822",
                Vin = "KMHJU81DBPU441209", Plate = "30K-731.55", ServiceType = "Bảo dưỡng 10.000 km",
                PreferredAt = today.AddDays(-1).AddHours(15), DealerCode = "VN001", AdvisorName = "CVDV Vũ Hoàng Nam",
                EstimatedMinutes = 60, EstimatedCost = 1_950_000m, Status = ApptStatus.Cancelled,
                CancelReason = "Khách bận công tác đột xuất, hẹn dời sang tuần sau"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030114", CustomerName = "Đoàn Văn Kiên", Phone = "0966990011",
                Vin = "KMHS3811DRU119022", Plate = "29D-504.12", ServiceType = "Kiểm tra bảo hành điện tử TPMS",
                PreferredAt = today.AddHours(10), DealerCode = "VN001", Engineer = "Vũ Hoàng Nam", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Đỗ Lan Anh", EstimatedMinutes = 60, EstimatedCost = 0m,
                Status = ApptStatus.CheckedIn, RoNo = "RO26030104", CheckedInAt = today.AddHours(10).AddMinutes(5), ConfirmedAt = now.AddHours(-12),
                Note = "Tra cứu tem bảo hành điện tử & kiểm tra cảm biến áp suất lốp TPMS"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030115", CustomerName = "Lý Hải Đăng", Phone = "0902554433",
                Vin = "KMHC851DFPU118340", Plate = "30G-920.11", ServiceType = "Đồng sơn bảo hiểm cánh cửa phụ",
                PreferredAt = today.AddDays(1).AddHours(8), DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 240, EstimatedCost = 4_400_000m,
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-4),
                Note = "Bảo hiểm PVI duyệt bồi thường, sơn gốc nước chính hãng"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030116", CustomerName = "Tạ Quang Huy", Phone = "0918776655",
                Vin = "KMHJ3815BPU771230", Plate = "30K-408.77", ServiceType = "Bảo dưỡng 5.000 km",
                PreferredAt = today.AddDays(1).AddHours(14), DealerCode = "VN001", AdvisorName = "CVDV Phạm Thanh",
                EstimatedMinutes = 60, EstimatedCost = 1_250_000m, Status = ApptStatus.Requested,
                Note = "Khách đặt qua ứng dụng chăm sóc xe"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030117", CustomerName = "Nguyễn Hữu Thắng", Phone = "0989332211",
                Vin = "KMHS281ABRU993012", Plate = "29A-612.89", ServiceType = "Sửa chữa chung - Hệ thống treo",
                PreferredAt = today.AddDays(-3).AddHours(11), DealerCode = "VN001", Engineer = "Trần Minh Tuấn", BayCode = "KHOANG-03",
                AdvisorName = "CVDV Trần Đức Minh", EstimatedMinutes = 90, EstimatedCost = 6_400_000m,
                Status = ApptStatus.Done, RoNo = "RO26022618", CheckedInAt = today.AddDays(-3).AddHours(11), DoneAt = today.AddDays(-3).AddHours(13),
                Note = "Đã thay cặp giảm xóc trước chính hãng"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030118", CustomerName = "Lê Thị Kim Oanh", Phone = "0934556688",
                Vin = "KMHC741ABRU550918", Plate = "30H-198.44", ServiceType = "Bảo dưỡng 40.000 km",
                PreferredAt = today.AddDays(-2).AddHours(15), DealerCode = "VN001", AdvisorName = "CVDV Nguyễn Thu Trang",
                EstimatedMinutes = 90, EstimatedCost = 4_950_000m, Status = ApptStatus.NoShow,
                CancelReason = "Khách chưa qua xưởng đúng giờ hẹn"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030119", CustomerName = "Trịnh Văn Khải", Phone = "0911223388",
                Vin = "KMHC741ABRU048102", Plate = "30K-552.10", ServiceType = "Đổi trả lỗi NSX - Cụm mô-tơ gập gương",
                PreferredAt = today.AddDays(2).AddHours(9), DealerCode = "VN001", Engineer = "Ngô Minh Quân", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Vũ Hoàng Nam", EstimatedMinutes = 90, EstimatedCost = 0m,
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-5),
                Note = "Đổi trả linh kiện lỗi nhà sản xuất (bảo hành miễn phí 100%)"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030120", CustomerName = "Nguyễn Ngọc Ánh", Phone = "0905667799",
                Vin = "KMHKN81AFPU091204", Plate = "51K-912.04", ServiceType = "Đổi trả lỗi NSX - Bo mạch sạc USB-C & AVN",
                PreferredAt = today.AddDays(3).AddHours(10), DealerCode = "VN002", Engineer = "Ngô Minh Quân", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Lê Thị Hương", EstimatedMinutes = 120, EstimatedCost = 0m,
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-3),
                Note = "Kiểm định tem bảo hành điện tử và đổi mới bo mạch theo chính sách NSX"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030121", CustomerName = "Phan Văn Mạnh", Phone = "0973114422",
                Vin = "KMHS3811DRU771002", Plate = "30K-771.02", ServiceType = "Đồng sơn bảo hiểm thân vỏ toàn xe",
                PreferredAt = today.AddDays(4).AddHours(8), DealerCode = "VN001", Engineer = "Phạm Quang Hải", BayCode = "KHOANG-04",
                AdvisorName = "CVDV Phạm Thanh", EstimatedMinutes = 300, EstimatedCost = 8_900_000m,
                Status = ApptStatus.Confirmed, ConfirmedAt = now.AddHours(-2),
                Note = "Hồ sơ bồi thường PTI đã duyệt tại xưởng"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030122", CustomerName = "Lương Thị Thanh Bình", Phone = "0909223311",
                Vin = "KMHC851DFPU332018", Plate = "30H-332.18", ServiceType = "Kiểm tra bảo hành điện tử & Pin phụ",
                PreferredAt = today.AddDays(5).AddHours(14), DealerCode = "VN001", Engineer = "Vũ Hoàng Nam", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Đỗ Lan Anh", EstimatedMinutes = 60, EstimatedCost = 0m,
                Status = ApptStatus.Requested,
                Note = "Kích hoạt kiểm tra bảo hành điện tử định kỳ năm thứ 2"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030123", CustomerName = "Đỗ Hải Long", Phone = "0916448899",
                Vin = "KMHJ2813BPU882100", Plate = "30K-882.10", ServiceType = "Bảo dưỡng 40.000 km",
                PreferredAt = today.AddDays(6).AddHours(9), DealerCode = "VN001", AdvisorName = "CVDV Trần Đức Minh",
                EstimatedMinutes = 120, EstimatedCost = 5_850_000m, Status = ApptStatus.Requested,
                Note = "Đặt trước lịch bảo dưỡng lớn cuối tuần"
            },
            new Appointment
            {
                OrgId = orgId, Code = "AP26030124", CustomerName = "Hoàng Anh Khoa", Phone = "0986552200",
                Vin = "KMHCT41DBRU000013", Plate = "30L-115.42", ServiceType = "Đổi trả lỗi NSX - Cảm biến ABS trước",
                PreferredAt = today.AddDays(-4).AddHours(10), DealerCode = "VN002", Engineer = "Ngô Minh Quân", BayCode = "KHOANG-07",
                AdvisorName = "CVDV Nguyễn Thu Trang", EstimatedMinutes = 90, EstimatedCost = 0m,
                Status = ApptStatus.Done, RoNo = "RO26022510", CheckedInAt = today.AddDays(-4).AddHours(10), DoneAt = today.AddDays(-4).AddHours(12),
                Note = "Đã hoàn tất đổi trả cảm biến lỗi NSX và xóa lỗi trên hệ thống"
            }
        };
        foreach (var a in seedAppts)
        {
            if (!await db.Appointments.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.Code == a.Code))
                db.Appointments.Add(a);
        }
        await db.SaveChangesAsync();

        // 4. Backfill 12 nhắc CSKH dịch vụ (idempotent theo Phone + CareType)
        var seedCare = new[]
        {
            new CareReminder { OrgId = orgId, CustomerName = "Vũ Đình Khang", Phone = "0905112244", Plate = "30F-772.18", Vin = "KMHE281BBSA129841", CareType = "Maintenance", DueDate = today.AddDays(-3), Status = "Pending", Note = "Đến kỳ bảo dưỡng 15.000 km (quá hạn 3 ngày)" },
            new CareReminder { OrgId = orgId, CustomerName = "Nguyễn Thị Lan", Phone = "0918334455", Plate = "29H-662.01", CareType = "Insurance", DueDate = today.AddDays(7), Status = "Contacted", Note = "Đã gọi nhắc tái tục BH vật chất", ContactedAt = now.AddDays(-1) },
            new CareReminder { OrgId = orgId, CustomerName = "Hoàng Văn Phúc", Phone = "0936998877", Plate = "30K-128.99", CareType = "Maintenance", DueDate = today.AddDays(5), Status = "Pending", Note = "Bảo dưỡng định kỳ 6 tháng" },
            new CareReminder { OrgId = orgId, CustomerName = "Nguyễn Hoàng Nam", Phone = "0903112233", Plate = "30K-688.88", CareType = "Maintenance", DueDate = today, Status = "Booked", BookingCode = "AP26030101", Note = "Đã chuyển thành lịch hẹn", ContactedAt = now.AddDays(-2) },
            new CareReminder { OrgId = orgId, CustomerName = "Phạm Minh Đức", Phone = "0907445588", Plate = "30L-309.12", CareType = "WarrantyExpiry", DueDate = today.AddDays(14), Status = "Pending", Note = "Xe sắp hết hạn bảo hành 3 năm - mời kiểm tra tổng quát" },
            new CareReminder { OrgId = orgId, CustomerName = "Trần Thị Thu Thủy", Phone = "0916223344", Plate = "29A-551.79", CareType = "Insurance", DueDate = today.AddDays(-1), Status = "Pending", Note = "Bảo hiểm TNDS + vật chất sắp đáo hạn" },
            new CareReminder { OrgId = orgId, CustomerName = "Đặng Quốc Toàn", Phone = "0988776611", Plate = "30H-640.28", CareType = "Maintenance", DueDate = today.AddDays(3), Status = "Contacted", Note = "Khách dự kiến qua xưởng sáng thứ 7", ContactedAt = now.AddHours(-8) },
            new CareReminder { OrgId = orgId, CustomerName = "Lê Quốc Bảo", Phone = "0987654321", Plate = "30H-452.19", CareType = "Maintenance", DueDate = today, Status = "Booked", BookingCode = "AP26030103", Note = "Khách đã đặt lịch 20.000 km", ContactedAt = now.AddDays(-1) },
            new CareReminder { OrgId = orgId, CustomerName = "Trịnh Văn Khải", Phone = "0911223388", Plate = "30K-552.10", CareType = "WarrantyExpiry", DueDate = today.AddDays(2), Status = "Booked", BookingCode = "AP26030119", Note = "Đã đặt lịch đổi trả mô-tơ gập gương lỗi NSX", ContactedAt = now.AddDays(-1) },
            new CareReminder { OrgId = orgId, CustomerName = "Lương Thị Thanh Bình", Phone = "0909223311", Plate = "30H-332.18", CareType = "WarrantyExpiry", DueDate = today.AddDays(5), Status = "Contacted", Note = "Mời kiểm tra bảo hành điện tử định kỳ", ContactedAt = now.AddHours(-4) },
            new CareReminder { OrgId = orgId, CustomerName = "Đỗ Hải Long", Phone = "0916448899", Plate = "30K-882.10", CareType = "Maintenance", DueDate = today.AddDays(6), Status = "Booked", BookingCode = "AP26030123", Note = "Nhắc bảo dưỡng 40.000 km", ContactedAt = now.AddHours(-6) },
            new CareReminder { OrgId = orgId, CustomerName = "Phan Văn Mạnh", Phone = "0973114422", Plate = "30K-771.02", CareType = "Insurance", DueDate = today.AddDays(4), Status = "Booked", BookingCode = "AP26030121", Note = "Hẹn đưa xe vào xưởng làm đồng sơn bảo hiểm", ContactedAt = now.AddHours(-12) }
        };
        foreach (var c in seedCare)
        {
            if (!await db.CareReminders.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.Phone == c.Phone && x.CareType == c.CareType))
                db.CareReminders.Add(c);
        }
        await db.SaveChangesAsync();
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
