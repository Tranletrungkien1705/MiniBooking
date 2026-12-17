using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;

namespace MiniBooking.Services;

public sealed record ExportTableRequest(string? Title, List<string>? Columns, List<List<JsonElement>>? Rows);

public interface IExportService
{
    Task<byte[]> ExportBookingsExcelAsync(string? status = null, string? dealer = null, string? date = null, string? q = null, CancellationToken ct = default);
    Task<byte[]> ExportBookingsPdfAsync(string? status = null, string? dealer = null, string? date = null, string? q = null, CancellationToken ct = default);
    Task<byte[]?> ExportBookingSlipPdfAsync(string idOrCode, CancellationToken ct = default);
    byte[] ExportTableExcel(ExportTableRequest req);
    byte[] ExportTablePdf(ExportTableRequest req);
}

public sealed class ExportService(AppDbContext db, ITenantContext tenant) : IExportService
{
    public async Task<byte[]> ExportBookingsExcelAsync(string? status = null, string? dealer = null, string? date = null, string? q = null, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var appts = await QueryAppointments(orgId, status, dealer, date, q).AsNoTracking().ToListAsync(ct);
        var bays = await db.ServiceBays.AsNoTracking().Where(b => b.OrgId == orgId).OrderBy(b => b.Code).ToListAsync(ct);
        var engineers = await db.Engineers.AsNoTracking().Where(e => e.OrgId == orgId).OrderBy(e => e.Code).ToListAsync(ct);
        var catalogs = await db.ServiceCatalogs.AsNoTracking().Where(c => c.OrgId == orgId).OrderBy(c => c.ServiceCode).ToListAsync(ct);
        var dealers = await db.Dealers.AsNoTracking().Where(d => d.OrgId == orgId).OrderBy(d => d.Code).ToListAsync(ct);
        var reminders = await db.CareReminders.AsNoTracking().Where(r => r.OrgId == orgId).OrderBy(r => r.DueDate).ToListAsync(ct);

        using var wb = new XLWorkbook();

        AddSheet(
            wb,
            "LichHen",
            [
                ("Mã hẹn", 15),
                ("Khách hàng", 24),
                ("Số điện thoại", 15),
                ("Biển số", 14),
                ("Số khung VIN", 22),
                ("Loại dịch vụ", 24),
                ("Thời gian hẹn", 19),
                ("Đại lý", 12),
                ("Khoang", 14),
                ("Kỹ thuật viên", 22),
                ("Cố vấn DV", 20),
                ("Thời lượng (phút)", 16),
                ("Dự kiến (VND)", 16),
                ("Thực thu (VND)", 16),
                ("Số RO", 15),
                ("Trạng thái", 20),
                ("Ghi chú", 34)
            ],
            appts.Select(a => new object?[]
            {
                a.Code, a.CustomerName, a.Phone, a.Plate ?? "", a.Vin ?? "",
                a.ServiceType, a.PreferredAt.ToString("dd/MM/yyyy HH:mm"), a.DealerCode,
                a.BayCode ?? "", a.Engineer ?? "", a.AdvisorName ?? "",
                a.EstimatedMinutes, a.EstimatedCost, a.ActualCost ?? 0m, a.RoNo ?? "", StatusLabel(a.Status), a.Note ?? ""
            }));

        AddSheet(
            wb,
            "KhoangDichVu",
            [
                ("Mã khoang", 16),
                ("Tên khoang", 32),
                ("Loại khoang", 22),
                ("Nhóm", 10),
                ("Đại lý", 12),
                ("Công suất/slot", 15),
                ("Tình trạng", 16),
                ("Hỗ trợ EV", 12),
                ("Trạng thái", 15)
            ],
            bays.Select(b => new object?[]
            {
                b.Code, b.Name, b.BayType, b.BayGroup, b.DealerCode, b.CapacityPerSlot,
                b.MaintenanceStatus, b.EvHighVoltageReady ? "Có" : "Không", b.Active ? "Hoạt động" : "Tạm khóa"
            }));

        AddSheet(
            wb,
            "KyThuatVien",
            [
                ("Mã KTV", 14),
                ("Họ tên", 26),
                ("Chuyên môn", 24),
                ("Cấp bậc", 14),
                ("Tổ đội", 14),
                ("Hiệu suất", 12),
                ("Đại lý", 12),
                ("Trạng thái", 15)
            ],
            engineers.Select(e => new object?[]
            {
                e.Code, e.Name, e.Skill ?? "", e.SkillLevel, e.TeamCode, (double)e.EfficiencyRate, e.DealerCode, e.Active ? "Đang trực" : "Nghỉ"
            }));

        AddSheet(
            wb,
            "GoiDichVu",
            [
                ("Mã gói", 14),
                ("Tên gói dịch vụ", 30),
                ("Nhóm", 16),
                ("Loại khoang YC", 20),
                ("Giờ công chuẩn", 14),
                ("Thời lượng (phút)", 16),
                ("Chi phí dự kiến", 18),
                ("Đặt cọc", 15)
            ],
            catalogs.Select(c => new object?[]
            {
                c.ServiceCode, c.Name, c.Category, c.RequiredBayType, (double)c.StandardLaborHours,
                c.StdDurationMinutes, c.EstimatedTotalCost, c.DepositRequired ? c.DepositAmount : 0m
            }));

        AddSheet(
            wb,
            "ChiNhanh",
            [
                ("Mã xưởng", 12),
                ("Tên xưởng dịch vụ", 34),
                ("Loại hình", 14),
                ("Tỉnh/TP", 14),
                ("Giờ mở cửa", 14),
                ("Hotline", 16),
                ("Quota Walk-in (%)", 18)
            ],
            dealers.Select(d => new object?[]
            {
                d.Code, d.Name, d.WorkshopType, d.Province, $"{d.OpenTime} - {d.CloseTime}", d.Hotline, d.WalkInQuotaPct
            }));

        AddSheet(
            wb,
            "NhacCSKH",
            [
                ("ID", 10),
                ("Khách hàng", 24),
                ("Số điện thoại", 15),
                ("Biển số", 14),
                ("Loại nhắc", 18),
                ("Ngày đến hạn", 15),
                ("Trạng thái", 16),
                ("Mã hẹn chuyển đổi", 18),
                ("Ghi chú", 32)
            ],
            reminders.Select(r => new object?[]
            {
                r.Id, r.CustomerName, r.Phone, r.Plate ?? "", r.CareType, r.DueDate.ToString("dd/MM/yyyy"), r.Status, r.BookingCode ?? "", r.Note ?? ""
            }));

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportBookingsPdfAsync(string? status = null, string? dealer = null, string? date = null, string? q = null, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Xưởng Dịch vụ Ô tô";
        var appts = await QueryAppointments(orgId, status, dealer, date, q).AsNoTracking().ToListAsync(ct);

        using var pdf = new LowMemPdfWriter(
            "MINIBOOKING · ĐIỀU PHỐI LỊCH HẸN & CÔNG SUẤT XƯỞNG",
            "BÁO CÁO TỔNG HỢP LỊCH HẸN XƯỞNG DỊCH VỤ",
            $"{orgName} · Tổng số: {appts.Count} lịch hẹn",
            $"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniBooking Enterprise · Báo cáo Điều phối Xưởng",
            landscape: true);

        int confirmed = appts.Count(a => a.Status is ApptStatus.Confirmed or ApptStatus.CheckedIn or ApptStatus.AssignedBayAndTech or ApptStatus.InService or ApptStatus.QualityCheck or ApptStatus.ReadyForPickup);
        int done = appts.Count(a => a.Status == ApptStatus.Done);
        int noShow = appts.Count(a => a.Status == ApptStatus.NoShow);
        decimal totalEst = appts.Where(a => a.Status != ApptStatus.Cancelled && a.Status != ApptStatus.NoShow).Sum(a => a.EstimatedCost);

        pdf.AddKpiRow(
        [
            ("Tổng lịch hẹn", appts.Count.ToString()),
            ("Đang xử lý / Đã xác nhận", confirmed.ToString()),
            ("Hoàn tất (Done)", done.ToString()),
            ("No-Show", noShow.ToString()),
            ("Dự toán doanh thu", $"{totalEst:N0} đ")
        ]);

        var rows = appts.Select((a, idx) => (IReadOnlyList<string>)new[]
        {
            (idx + 1).ToString(),
            a.Code,
            $"{a.CustomerName} · {a.Phone}",
            string.IsNullOrWhiteSpace(a.Plate) ? "—" : a.Plate,
            a.ServiceType,
            a.PreferredAt.ToString("dd/MM/yy HH:mm"),
            $"{a.BayCode ?? "—"} / {a.Engineer ?? "—"}",
            a.RoNo ?? "—",
            StatusLabel(a.Status)
        }).ToList();

        pdf.AddTable(
            ["STT", "Mã hẹn", "Khách hàng / SĐT", "Biển số", "Dịch vụ", "Thời gian", "Khoang / KTV", "Số RO", "Trạng thái"],
            [0.5, 1.1, 2.0, 1.0, 2.1, 1.2, 1.8, 1.0, 1.3],
            rows,
            "Không có lịch hẹn nào khớp bộ lọc.");

        return pdf.Finish();
    }

    public async Task<byte[]?> ExportBookingSlipPdfAsync(string idOrCode, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var key = idOrCode.Trim();
        Appointment? appt = null;
        if (long.TryParse(key, out var numId))
            appt = await db.Appointments.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Id == numId, ct);
        appt ??= await db.Appointments.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code.ToUpper() == key.ToUpperInvariant(), ct);
        if (appt is null) return null;

        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Xưởng Dịch vụ Ô tô";

        using var pdf = new LowMemPdfWriter(
            "MINIBOOKING · PHIẾU TIẾP NHẬN & ĐẶT LỊCH HẸN DỊCH VỤ",
            $"PHIẾU XÁC NHẬN LỊCH HẸN #{appt.Code}",
            $"{orgName} · Chi nhánh: {appt.DealerCode}",
            $"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}",
            $"MiniBooking · Mã hẹn {appt.Code} · Hotline 1900 6868",
            landscape: false);

        pdf.AddSectionHeading("1. THÔNG TIN KHÁCH HÀNG, PHƯƠNG TIỆN & DỊCH VỤ");
        pdf.AddKeyValueGrid(
        [
            ("Khách hàng", appt.CustomerName),
            ("Số điện thoại", appt.Phone),
            ("Biển số xe", appt.Plate ?? "—"),
            ("Số khung (VIN)", appt.Vin ?? "—"),
            ("Loại dịch vụ", appt.ServiceType),
            ("Thời gian hẹn", appt.PreferredAt.ToString("dd/MM/yyyy HH:mm")),
            ("Khoang dịch vụ", appt.BayCode ?? "Chưa phân bổ"),
            ("Kỹ thuật viên", appt.Engineer ?? "Chưa phân công"),
            ("Cố vấn dịch vụ", appt.AdvisorName ?? "—"),
            ("Trạng thái hiện tại", StatusLabel(appt.Status)),
            ("Số lệnh sửa chữa (RO)", appt.RoNo ?? "Chưa tiếp nhận"),
            ("Thời lượng / Dự toán", $"{appt.EstimatedMinutes} phút · {appt.EstimatedCost:N0} đ")
        ]);

        pdf.AddSectionHeading("2. YÊU CẦU & GHI CHÚ TIẾP NHẬN");
        pdf.AddNoteBox("Nội dung yêu cầu của khách hàng / Cố vấn dịch vụ", appt.Note ?? "");

        if (!string.IsNullOrWhiteSpace(appt.CancelReason))
            pdf.AddNoteBox("Lý do hủy / điều chỉnh", appt.CancelReason);

        pdf.AddSignatureRow("KHÁCH HÀNG", appt.CustomerName, "CỐ VẤN DỊCH VỤ", appt.AdvisorName ?? "Đại diện Xưởng");
        return pdf.Finish();
    }

    public byte[] ExportTableExcel(ExportTableRequest req)
    {
        var cols = req.Columns is { Count: > 0 } ? req.Columns : ["Dữ liệu"];
        var rows = req.Rows ?? [];

        using var wb = new XLWorkbook();
        var colDefs = cols.Select(c => (c, Math.Clamp(c.Length + 8, 14.0, 36.0))).ToArray();
        AddSheet(
            wb,
            SanitizeSheetName(req.Title ?? "DuLieu"),
            colDefs,
            rows.Select(r => Enumerable.Range(0, cols.Count).Select(i => (object?)(i < r.Count ? JsonCellToString(r[i]) : "")).ToArray()));

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportTablePdf(ExportTableRequest req)
    {
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO DỮ LIỆU" : req.Title.Trim();
        var cols = req.Columns is { Count: > 0 } ? req.Columns : ["Nội dung"];
        var rows = req.Rows ?? [];

        using var pdf = new LowMemPdfWriter(
            "MINIBOOKING · BÁO CÁO DỮ LIỆU XƯỞNG DỊCH VỤ",
            title.ToUpperInvariant(),
            $"Tổng số: {rows.Count} bản ghi",
            $"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniBooking Enterprise · Báo cáo tổng hợp",
            landscape: cols.Count > 5);

        var stringRows = rows
            .Select(r => (IReadOnlyList<string>)Enumerable.Range(0, cols.Count).Select(i => i < r.Count ? JsonCellToString(r[i]) : "").ToArray())
            .ToList();
        var weights = Enumerable.Repeat(1.0, cols.Count).ToArray();
        pdf.AddTable(cols, weights, stringRows);

        return pdf.Finish();
    }

    private IQueryable<Appointment> QueryAppointments(Guid orgId, string? status, string? dealer, string? date, string? q)
    {
        var query = db.Appointments.AsNoTracking().Where(a => a.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ApptStatus>(status, true, out var st))
            query = query.Where(a => a.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer))
            query = query.Where(a => a.DealerCode == dealer);
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var d))
        {
            var next = d.Date.AddDays(1);
            query = query.Where(a => a.PreferredAt >= d.Date && a.PreferredAt < next);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim();
            query = query.Where(a => a.Code.Contains(k) || a.CustomerName.Contains(k) || a.Phone.Contains(k) || (a.Plate != null && a.Plate.Contains(k)));
        }
        return query.OrderByDescending(a => a.PreferredAt);
    }

    private static void AddSheet(XLWorkbook wb, string sheetName, (string Header, double Width)[] columns, IEnumerable<object?[]> rows)
    {
        var ws = wb.Worksheets.Add(sheetName);
        ws.SheetView.FreezeRows(1);
        ws.Row(1).Height = 24;

        for (var c = 0; c < columns.Length; c++)
        {
            ws.Column(c + 1).Width = columns[c].Width;
            var cell = ws.Cell(1, c + 1);
            cell.Value = columns[c].Header;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F766E");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#0D5E57");
        }

        var rowIndex = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Length; c++)
            {
                var cell = ws.Cell(rowIndex, c + 1);
                var val = c < row.Length ? row[c] : null;
                switch (val)
                {
                    case null:
                        cell.Value = "";
                        break;
                    case int iv:
                        cell.Value = iv;
                        break;
                    case long lv:
                        cell.Value = lv;
                        break;
                    case decimal dv:
                        cell.Value = dv;
                        cell.Style.NumberFormat.Format = "#,##0";
                        break;
                    case double dbv:
                        cell.Value = dbv;
                        break;
                    default:
                        cell.Value = val.ToString() ?? "";
                        break;
                }
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E2E8F0");
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            }
            rowIndex++;
        }
    }

    public static string StatusLabel(ApptStatus s) => s switch
    {
        ApptStatus.Requested => "Đã đặt (Booked)",
        ApptStatus.Confirmed => "Đã xác nhận (SMS/ZNS)",
        ApptStatus.CheckedIn => "Đã Check-in (RO)",
        ApptStatus.AssignedBayAndTech => "Đã gán Khoang & KTV",
        ApptStatus.InService => "Đang sửa chữa",
        ApptStatus.QualityCheck => "Kiểm tra QC",
        ApptStatus.ReadyForPickup => "Sẵn sàng giao xe",
        ApptStatus.Done => "Hoàn tất",
        ApptStatus.Cancelled => "Đã hủy",
        ApptStatus.NoShow => "Không đến (No-Show)",
        ApptStatus.Waitlisted => "Hàng chờ (Waitlist)",
        ApptStatus.Rescheduled => "Đã dời lịch",
        _ => s.ToString()
    };

    private static string JsonCellToString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? "",
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        _ => el.ToString()
    };

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var cleaned = new string(name.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned)) cleaned = "DuLieu";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }
}
