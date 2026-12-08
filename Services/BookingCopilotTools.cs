using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;
using VinaCore.Core.Copilot;

namespace MiniBooking.Services;

internal static partial class BookingCopilotHelper
{
    public static IServiceScope CreateTenantScope(IServiceScopeFactory scopeFactory, CopilotActorContext actor)
    {
        var scope = scopeFactory.CreateScope();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        if (Guid.TryParse(actor.TenantId, out var tid) && tid != Guid.Empty)
        {
            tenant.OrgId = tid;
        }
        return scope;
    }

    public static string? ExtractStringArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    public static string ExtractDealerCode(IReadOnlyDictionary<string, object?> args, string fallback = "VN001")
    {
        var explicitCode = ExtractStringArg(args, "dealerCode", "dealer");
        if (!string.IsNullOrWhiteSpace(explicitCode)) return explicitCode.ToUpperInvariant();
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var m = DealerRegex().Match(query.ToUpperInvariant());
        return m.Success ? m.Value : fallback;
    }

    public static string? ExtractCustomerName(IReadOnlyDictionary<string, object?> args)
    {
        var explicitName = ExtractStringArg(args, "customerName", "customer");
        if (!string.IsNullOrWhiteSpace(explicitName)) return explicitName;
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var m = CustomerRegex().Match(query);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    public static string? ExtractPhone(IReadOnlyDictionary<string, object?> args)
    {
        var explicitPhone = ExtractStringArg(args, "phone", "customerPhone", "sdt");
        if (!string.IsNullOrWhiteSpace(explicitPhone)) return explicitPhone;
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var m = PhoneRegex().Match(query);
        return m.Success ? m.Value : null;
    }

    public static DateTime ExtractPreferredDateTime(IReadOnlyDictionary<string, object?> args)
    {
        var rawDate = ExtractStringArg(args, "preferredAt", "date", "schedule");
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var norm = VinaVietnameseIntentRouter.Normalize(query);

        DateTime baseDate = DateTime.Today.AddDays(1);
        if (!string.IsNullOrWhiteSpace(rawDate) && DateTime.TryParse(rawDate, out var parsed))
        {
            if (parsed.TimeOfDay != TimeSpan.Zero) return parsed;
            baseDate = parsed.Date;
        }
        else if (norm.Contains("hom nay"))
        {
            baseDate = DateTime.Today;
        }

        var timeMatch = TimeRegex().Match(query);
        if (timeMatch.Success && int.TryParse(timeMatch.Groups[1].Value, out var hh))
        {
            var mm = timeMatch.Groups[2].Success && int.TryParse(timeMatch.Groups[2].Value, out var mVal) ? mVal : 0;
            return baseDate.AddHours(Math.Clamp(hh, 7, 17)).AddMinutes(Math.Clamp(mm, 0, 59));
        }

        if (norm.Contains("chieu")) return baseDate.AddHours(14);
        return baseDate.AddHours(9);
    }

    public static string? ExtractPlate(IReadOnlyDictionary<string, object?> args)
    {
        var explicitPlate = ExtractStringArg(args, "plate", "licensePlate");
        if (!string.IsNullOrWhiteSpace(explicitPlate)) return explicitPlate.ToUpperInvariant();
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var m = PlateRegex().Match(query.ToUpperInvariant());
        return m.Success ? m.Value : null;
    }

    [GeneratedRegex(@"\bVN\d{3}\b")]
    private static partial Regex DealerRegex();

    [GeneratedRegex(@"(?:khách\s+hàng|khach\s+hang|khách|khach|anh|chị|chi|cô|co|chú|chu|ông|ong|bà|ba|kh)\s+([A-Za-zÀ-ỹĐđ\s]{2,40}?)(?=\s+0\d|\s+\d|$|,|\.)", RegexOptions.IgnoreCase)]
    private static partial Regex CustomerRegex();

    [GeneratedRegex(@"\b0[35789]\d{8}\b")]
    private static partial Regex PhoneRegex();

    public static bool HasExplicitTime(IReadOnlyDictionary<string, object?> args)
    {
        var rawDate = ExtractStringArg(args, "preferredAt", "date", "schedule");
        if (!string.IsNullOrWhiteSpace(rawDate) && DateTime.TryParse(rawDate, out var parsed) && parsed.TimeOfDay != TimeSpan.Zero)
            return true;
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        return TimeRegex().IsMatch(query);
    }

    [GeneratedRegex(@"\b(\d{1,2})[:hH](\d{2})?\b")]
    private static partial Regex TimeRegex();

    [GeneratedRegex(@"\b\d{2}[A-Z]{1,2}[- ]?\d{3}\.?\d{2}\b")]
    private static partial Regex PlateRegex();
}

public sealed class CheckAvailableBaysSlotsTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "check_available_bays_slots";
    public string DisplayName => "Kiểm tra Khoang & Khung giờ Trống";
    public string Description => "Tra cứu công suất khoang dịch vụ, kỹ thuật viên sẵn sàng và số slot còn trống theo ngày tại xưởng.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "TongDai", "CallCenter", "LeTan", "Reception", "ServiceAdvisor", "Dispatcher", "Sales", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("date", "string", "Ngày cần kiểm tra (YYYY-MM-DD, mặc định ngày mai)", false),
        new("dealerCode", "string", "Mã chi nhánh xưởng (VD: VN001)", false),
        new("serviceCode", "string", "Mã gói dịch vụ (VD: BD-10K)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["khoang trong", "khung gio", "slot", "con cho", "lich trong", "khoang dich vu", "kiem tra khoang", "gantt"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = BookingCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IBookingService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var dt = BookingCopilotHelper.ExtractPreferredDateTime(arguments);
        var dateStr = dt.ToString("yyyy-MM-dd");
        var dealer = BookingCopilotHelper.ExtractDealerCode(arguments, "VN001");
        var serviceCode = BookingCopilotHelper.ExtractStringArg(arguments, "serviceCode");

        var slotsEl = JsonSerializer.SerializeToElement(await svc.SlotsAsync(dateStr, dealer, serviceCode));
        var hours = slotsEl.GetProperty("hours").EnumerateArray().ToList();
        var readyBays = await db.ServiceBays.AsNoTracking()
            .Where(b => b.OrgId == org && b.DealerCode == dealer && b.Active && b.MaintenanceStatus == "Ready")
            .OrderBy(b => b.SortOrder)
            .ToListAsync(ct);

        var rows = hours.Select(h => (IReadOnlyList<string>)new[]
        {
            dateStr,
            h.GetProperty("hour").GetString() ?? "",
            h.GetProperty("capacity").GetInt32().ToString(),
            h.GetProperty("booked").GetInt32().ToString(),
            h.GetProperty("available").GetInt32().ToString(),
            h.GetProperty("available").GetInt32() > 0 ? "Còn chỗ" : "Kín lịch"
        }).ToList();

        var openHoursCount = hours.Count(h => h.GetProperty("available").GetInt32() > 0);
        return new CopilotToolResult(
            Summary: $"Xưởng **{dealer}** ngày **{dateStr}** có **{readyBays.Count} khoang sẵn sàng** ({string.Join(", ", readyBays.Take(4).Select(b => b.Code))}) và **{openHoursCount}/{hours.Count} khung giờ còn chỗ**.",
            Table: new CopilotTableData(
                Title: $"Khung giờ trống Xưởng {dealer} ({dateStr})",
                Columns: ["Ngày", "Khung giờ", "Sức chứa", "Đã đặt", "Còn trống", "Tình trạng"],
                Rows: rows),
            ExportLinks:
            [
                new("Xuất Excel Lịch hẹn (.xlsx)", "xlsx", "/api/v1/export/bookings.xlsx"),
                new("In PDF Lịch hẹn", "pdf", "/api/v1/export/bookings.pdf")
            ]);
    }
}

public sealed class CreateServiceBookingDraftTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "create_service_booking_draft";
    public string DisplayName => "Tạo Lịch hẹn Dịch vụ Xưởng";
    public string Description => "Đặt lịch hẹn bảo dưỡng hoặc sửa chữa tại khoang xưởng dịch vụ (luôn tạo Thẻ Xác Nhận trước khi ghi DB).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "TongDai", "CallCenter", "LeTan", "Reception", "ServiceAdvisor", "Dispatcher", "Manager"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Họ tên khách hàng", true),
        new("phone", "string", "Số điện thoại khách hàng", true),
        new("plate", "string", "Biển số xe (tùy chọn)", false),
        new("dealerCode", "string", "Mã xưởng (VD: VN001)", false),
        new("serviceCode", "string", "Mã dịch vụ (VD: BD-10K)", false),
        new("date", "string", "Ngày giờ hẹn", false),
        new("bayCode", "string", "Mã khoang dự kiến (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["dat lich bao duong", "dat lich sua chua", "dat lich dich vu", "lich hen xuong", "dat cho xuong", "bao duong"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = BookingCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IBookingService>();

        var customerName = BookingCopilotHelper.ExtractCustomerName(arguments) ?? "Khách đặt lịch";
        var phone = BookingCopilotHelper.ExtractPhone(arguments) ?? "0900000000";
        var dealer = BookingCopilotHelper.ExtractDealerCode(arguments, "VN001");
        var plate = BookingCopilotHelper.ExtractPlate(arguments);
        var serviceCode = BookingCopilotHelper.ExtractStringArg(arguments, "serviceCode") ?? "BD-10K";
        var bayCode = BookingCopilotHelper.ExtractStringArg(arguments, "bayCode");
        var preferredAt = BookingCopilotHelper.ExtractPreferredDateTime(arguments);

        try
        {
            var res = JsonSerializer.SerializeToElement(await svc.BookAsync(new BookDto(
                CustomerName: customerName,
                Phone: phone,
                Vin: null,
                Plate: plate,
                ServiceType: null,
                PreferredAt: preferredAt,
                DealerCode: dealer,
                Note: $"Đặt qua BookingCopilot bởi {actor.FullName ?? actor.UserId}",
                BayCode: bayCode,
                AdvisorName: actor.FullName,
                ServiceCode: serviceCode,
                ChannelCode: "Hotline")));

            var code = res.GetProperty("Code").GetString()!;
            var statusText = res.GetProperty("statusText").GetString() ?? "Đã đặt";

            return new CopilotToolResult(
                Summary: $"Đã tạo lịch hẹn dịch vụ **{code}** cho khách **{customerName}** ({phone}) tại xưởng **{dealer}** lúc **{preferredAt:HH:mm dd/MM/yyyy}**.",
                Table: new CopilotTableData(
                    Title: "Phiếu Hẹn Dịch vụ vừa tạo",
                    Columns: ["Mã hẹn", "Khách hàng", "SĐT", "Biển số", "Xưởng", "Thời gian hẹn", "Trạng thái"],
                    Rows:
                    [[
                        code,
                        customerName,
                        phone,
                        plate ?? "—",
                        dealer,
                        preferredAt.ToString("HH:mm dd/MM/yyyy"),
                        statusText
                    ]]),
                ExportLinks:
                [
                    new("In Phiếu Hẹn (PDF)", "pdf", $"/api/v1/export/bookings/{Uri.EscapeDataString(code)}/slip.pdf")
                ],
                EntityCode: code);
        }
        catch (InvalidOperationException ex)
        {
            return new CopilotToolResult($"Không thể đặt lịch xưởng: {ex.Message}");
        }
    }
}

public sealed class CreateTestDriveBookingDraftTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "create_test_drive_booking_draft";
    public string DisplayName => "Tạo Lịch hẹn Lái thử Demo";
    public string Description => "Đặt lịch lái thử xe demo cho khách hàng với xe sẵn sàng tại Showroom (luôn qua Thẻ Xác Nhận trước khi ghi DB).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "Sales", "TongDai", "CallCenter", "LeTan", "Reception", "Manager"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Họ tên khách hàng lái thử", true),
        new("phone", "string", "Số điện thoại khách hàng", true),
        new("vehicleCode", "string", "Mã xe lái thử (VD: TD-SF-01, TD-IQ5-02, TD-TUC-03)", false),
        new("date", "string", "Ngày giờ lái thử", false),
        new("advisorName", "string", "Tên TVBH phụ trách", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["lai thu", "test drive", "xe demo", "dat lich lai thu", "dang ky lai thu"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = BookingCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IBookingService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var customerName = BookingCopilotHelper.ExtractCustomerName(arguments) ?? "Khách lái thử";
        var phone = BookingCopilotHelper.ExtractPhone(arguments) ?? "0900000000";
        var startAt = BookingCopilotHelper.ExtractPreferredDateTime(arguments);
        var advisor = BookingCopilotHelper.ExtractStringArg(arguments, "advisorName") ?? actor.FullName ?? "TVBH Showroom";
        var query = BookingCopilotHelper.ExtractStringArg(arguments, "query") ?? string.Empty;
        var explicitVeh = BookingCopilotHelper.ExtractStringArg(arguments, "vehicleCode");

        var readyVehicles = await db.TestDriveVehicles.AsNoTracking()
            .Where(v => v.OrgId == org && v.Active && v.Status == "Ready")
            .OrderBy(v => v.Code)
            .ToListAsync(ct);

        TestDriveVehicle? target = null;
        if (!string.IsNullOrWhiteSpace(explicitVeh))
        {
            target = readyVehicles.FirstOrDefault(v => v.Code.Equals(explicitVeh, StringComparison.OrdinalIgnoreCase));
        }
        if (target is null && !string.IsNullOrWhiteSpace(query))
        {
            var normQ = VinaVietnameseIntentRouter.Normalize(query);
            target = readyVehicles.FirstOrDefault(v =>
                normQ.Contains(VinaVietnameseIntentRouter.Normalize(v.Code))
                || normQ.Contains(VinaVietnameseIntentRouter.Normalize(v.Model.Split(' ')[0])));
        }
        target ??= readyVehicles.FirstOrDefault();

        if (target is null)
        {
            return new CopilotToolResult("Hiện không còn xe lái thử nào ở trạng thái Ready tại Showroom.");
        }

        if (!BookingCopilotHelper.HasExplicitTime(arguments))
        {
            var sameDayExisting = await db.TestDriveBookings.AsNoTracking()
                .Where(b => b.OrgId == org && b.VehicleCode == target.Code && b.StartAt.Date == startAt.Date
                            && (b.Status == "Scheduled" || b.Status == "Confirmed" || b.Status == "InProgress"))
                .ToListAsync(ct);

            var norm = VinaVietnameseIntentRouter.Normalize(query);
            var candidates = norm.Contains("chieu")
                ? new[] { 14, 15, 16 }
                : new[] { 9, 10, 11, 14, 15, 16 };

            foreach (var hr in candidates)
            {
                var candStart = startAt.Date.AddHours(hr);
                var candEnd = candStart.AddMinutes(60);
                if (!sameDayExisting.Any(b => candStart < b.EndAt && candEnd > b.StartAt))
                {
                    startAt = candStart;
                    break;
                }
            }
        }

        try
        {
            var created = (TestDriveBooking)await svc.CreateTestDriveBookingAsync(new CreateTestDriveBookingDto(
                VehicleCode: target.Code,
                CustomerName: customerName,
                Phone: phone,
                DriverLicenseNo: null,
                AdvisorName: advisor,
                StartAt: startAt,
                DurationMinutes: 60,
                Note: $"Đặt qua BookingCopilot bởi {actor.FullName ?? actor.UserId}"));

            return new CopilotToolResult(
                Summary: $"Đã đặt lịch lái thử **{created.Code}** với xe **{created.Model}** ({created.VehicleCode}) cho khách **{created.CustomerName}** ({created.Phone}) lúc **{created.StartAt:HH:mm dd/MM/yyyy}**.",
                Table: new CopilotTableData(
                    Title: "Phiếu Đặt Lịch Lái thử vừa tạo",
                    Columns: ["Mã lái thử", "Mã xe", "Dòng xe", "Khách hàng", "SĐT", "Giờ bắt đầu", "Trạng thái"],
                    Rows:
                    [[
                        created.Code,
                        created.VehicleCode,
                        created.Model,
                        created.CustomerName,
                        created.Phone,
                        created.StartAt.ToString("HH:mm dd/MM/yyyy"),
                        created.Status
                    ]]),
                EntityCode: created.Code);
        }
        catch (InvalidOperationException ex)
        {
            return new CopilotToolResult($"Không thể tạo lịch lái thử: {ex.Message}");
        }
    }
}

public sealed class ListNoShowAndRecallQueueTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_noshow_and_recall_queue";
    public string DisplayName => "Hàng đợi No-Show & Triệu hồi (Recall)";
    public string Description => "Tổng hợp khách hàng No-Show cần gọi lại và danh sách VIN thuộc chiến dịch triệu hồi chưa đặt lịch vào xưởng.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "TongDai", "CallCenter", "LeTan", "Reception", "ServiceAdvisor", "Dispatcher", "Manager"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("dealerCode", "string", "Mã chi nhánh xưởng cần lọc (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["no show", "noshow", "khong den", "trieu hoi", "recall", "hang doi", "bo lo"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = BookingCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;
        var dealer = BookingCopilotHelper.ExtractStringArg(arguments, "dealerCode");

        var noShows = await db.Appointments.AsNoTracking()
            .Where(a => a.OrgId == org && (a.Status == ApptStatus.NoShow || a.Status == ApptStatus.Cancelled)
                        && (string.IsNullOrWhiteSpace(dealer) || a.DealerCode == dealer))
            .OrderByDescending(a => a.PreferredAt)
            .Take(10)
            .ToListAsync(ct);

        var recalls = await db.RecallBookingItems.AsNoTracking()
            .Where(r => r.OrgId == org && r.Status != "Completed"
                        && (string.IsNullOrWhiteSpace(dealer) || r.DealerCode == dealer))
            .OrderBy(r => r.Status)
            .Take(10)
            .ToListAsync(ct);

        var rows = new List<IReadOnlyList<string>>();
        foreach (var n in noShows)
        {
            rows.Add(["NoShow/Hủy", n.Code, n.CustomerName, n.Phone, n.Plate ?? n.Vin ?? "—", n.Status.ToString()]);
        }
        foreach (var r in recalls)
        {
            rows.Add(["Triệu hồi", r.CampaignCode, r.CustomerName, r.Phone, $"{r.Vin} ({r.Plate ?? "—"})", r.Status]);
        }

        return new CopilotToolResult(
            Summary: $"Hàng đợi hiện có **{noShows.Count} lịch No-Show/Hủy** và **{recalls.Count} xe thuộc chiến dịch Triệu hồi** cần điều phối/chăm sóc.",
            Table: new CopilotTableData(
                Title: "Hàng đợi No-Show & Triệu hồi (Recall)",
                Columns: ["Nhóm", "Mã / Chiến dịch", "Khách hàng", "SĐT", "Biển số / VIN", "Trạng thái"],
                Rows: rows),
            ExportLinks:
            [
                new("Xuất Excel Tổng hợp (.xlsx)", "xlsx", "/api/v1/export/bookings.xlsx"),
                new("In PDF Lịch hẹn", "pdf", "/api/v1/export/bookings.pdf")
            ]);
    }
}
