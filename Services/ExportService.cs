using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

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
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";

    static ExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> ExportBookingsExcelAsync(string? status = null, string? dealer = null, string? date = null, string? q = null, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var appts = await QueryAppointments(orgId, status, dealer, date, q).ToListAsync(ct);
        var bays = await db.ServiceBays.AsNoTracking().Where(b => b.OrgId == orgId).OrderBy(b => b.Code).ToListAsync(ct);
        var engineers = await db.Engineers.AsNoTracking().Where(e => e.OrgId == orgId).OrderBy(e => e.Code).ToListAsync(ct);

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
                ("Số RO", 15),
                ("Trạng thái", 18),
                ("Ghi chú", 34)
            ],
            appts.Select(a => new object?[]
            {
                a.Code, a.CustomerName, a.Phone, a.Plate ?? "", a.Vin ?? "",
                a.ServiceType, a.PreferredAt.ToString("dd/MM/yyyy HH:mm"), a.DealerCode,
                a.BayCode ?? "", a.Engineer ?? "", a.AdvisorName ?? "",
                a.EstimatedMinutes, a.EstimatedCost, a.RoNo ?? "", StatusLabel(a.Status), a.Note ?? ""
            }));

        AddSheet(
            wb,
            "KhoangDichVu",
            [
                ("Mã khoang", 16),
                ("Tên khoang", 32),
                ("Loại khoang", 22),
                ("Đại lý", 12),
                ("Công suất/giờ", 15),
                ("Trạng thái", 15)
            ],
            bays.Select(b => new object?[]
            {
                b.Code, b.Name, b.BayType, b.DealerCode, b.CapacityPerSlot, b.Active ? "Hoạt động" : "Tạm khóa"
            }));

        AddSheet(
            wb,
            "KyThuatVien",
            [
                ("Mã KTV", 14),
                ("Họ tên", 26),
                ("Chuyên môn", 26),
                ("Đại lý", 12),
                ("Trạng thái", 15)
            ],
            engineers.Select(e => new object?[]
            {
                e.Code, e.Name, e.Skill ?? "", e.DealerCode, e.Active ? "Đang trực" : "Nghỉ"
            }));

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportBookingsPdfAsync(string? status = null, string? dealer = null, string? date = null, string? q = null, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Xưởng Dịch vụ Ô tô";
        var appts = await QueryAppointments(orgId, status, dealer, date, q).ToListAsync(ct);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(12, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("LỊCH HẸN XƯỞNG DỊCH VỤ TỔNG HỢP").FontSize(14).Bold().FontColor("#0F766E");
                            c.Item().Text($"{orgName} · Tổng số: {appts.Count} lịch hẹn").FontSize(9).FontColor("#475569");
                        });
                        row.ConstantItem(170).AlignRight().Text($"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor("#64748B");
                    });
                    col.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor("#0F766E");
                });

                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(26);
                        cols.ConstantColumn(68);
                        cols.RelativeColumn(1.4f);
                        cols.ConstantColumn(68);
                        cols.RelativeColumn(1.3f);
                        cols.ConstantColumn(74);
                        cols.RelativeColumn(1.2f);
                        cols.ConstantColumn(62);
                        cols.ConstantColumn(72);
                    });

                    string[] headers = ["STT", "Mã hẹn", "Khách hàng / SĐT", "Biển số", "Dịch vụ", "Thời gian", "KTV / Khoang", "Số RO", "Trạng thái"];
                    table.Header(h =>
                    {
                        foreach (var title in headers)
                        {
                            h.Cell().Background("#0F766E").PaddingVertical(5).PaddingHorizontal(4)
                                .Text(title).FontColor("#FFFFFF").Bold().FontSize(8);
                        }
                    });

                    for (var i = 0; i < appts.Count; i++)
                    {
                        var a = appts[i];
                        var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                        void CellText(string text, bool bold = false)
                        {
                            var cell = table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(4).PaddingHorizontal(4);
                            if (bold) cell.Text(text).Bold();
                            else cell.Text(text);
                        }

                        CellText((i + 1).ToString());
                        CellText(a.Code, true);
                        CellText($"{a.CustomerName}\n{a.Phone}");
                        CellText(string.IsNullOrWhiteSpace(a.Plate) ? "—" : a.Plate);
                        CellText(a.ServiceType);
                        CellText(a.PreferredAt.ToString("dd/MM/yy HH:mm"));
                        CellText($"{a.Engineer ?? "—"}\n{a.BayCode ?? "—"}");
                        CellText(a.RoNo ?? "—");
                        CellText(StatusLabel(a.Status));
                    }

                    if (appts.Count == 0)
                    {
                        table.Cell().ColumnSpan(9).Padding(12).AlignCenter().Text("Không có lịch hẹn nào.").FontColor("#64748B");
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("MiniBooking · Trang ").FontSize(8).FontColor("#64748B");
                    t.CurrentPageNumber().FontSize(8).FontColor("#64748B");
                    t.Span(" / ").FontSize(8).FontColor("#64748B");
                    t.TotalPages().FontSize(8).FontColor("#64748B");
                });
            });
        }).GeneratePdf();
    }

    public async Task<byte[]?> ExportBookingSlipPdfAsync(string idOrCode, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var key = idOrCode.Trim();
        Appointment? appt = null;
        if (long.TryParse(key, out var numId))
            appt = await db.Appointments.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Id == numId, ct);
        appt ??= await db.Appointments.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code == key, ct);
        if (appt is null) return null;

        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Xưởng Dịch vụ Ô tô";

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(14, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Background("#0F766E").Padding(10).Row(r =>
                    {
                        r.RelativeItem().Column(c =>
                        {
                            c.Item().Text("PHIẾU XÁC NHẬN ĐẶT LỊCH HẸN DỊCH VỤ").FontSize(13).Bold().FontColor("#FFFFFF");
                            c.Item().Text(orgName).FontSize(9).FontColor("#CCFBF1");
                        });
                        r.ConstantItem(130).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Mã hẹn: {appt.Code}").FontSize(10).Bold().FontColor("#FFFFFF");
                            c.Item().Text($"Xưởng: {appt.DealerCode}").FontSize(8.5f).FontColor("#CCFBF1");
                        });
                    });
                });

                page.Content().PaddingTop(14).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Border(0.75f).BorderColor("#CBD5E1").Padding(10).Table(t =>
                    {
                        t.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); });
                        void Pair(string k1, string v1, string k2, string v2)
                        {
                            t.Cell().PaddingBottom(6).Column(c =>
                            {
                                c.Item().Text(k1).FontSize(8).FontColor("#64748B");
                                c.Item().Text(v1).Bold();
                            });
                            t.Cell().PaddingBottom(6).Column(c =>
                            {
                                c.Item().Text(k2).FontSize(8).FontColor("#64748B");
                                c.Item().Text(v2).Bold();
                            });
                        }

                        Pair("Khách hàng", appt.CustomerName, "Số điện thoại", appt.Phone);
                        Pair("Biển số xe", appt.Plate ?? "—", "Số khung (VIN)", appt.Vin ?? "—");
                        Pair("Loại dịch vụ", appt.ServiceType, "Thời gian hẹn", appt.PreferredAt.ToString("dd/MM/yyyy HH:mm"));
                        Pair("Khoang dịch vụ", appt.BayCode ?? "Chưa phân bổ", "Kỹ thuật viên", appt.Engineer ?? "Chưa phân công");
                        Pair("Cố vấn dịch vụ", appt.AdvisorName ?? "—", "Trạng thái", StatusLabel(appt.Status));
                        Pair("Số lệnh sửa chữa (RO)", appt.RoNo ?? "Chưa tiếp nhận", "Thời lượng / Dự toán", $"{appt.EstimatedMinutes} phút · {appt.EstimatedCost:N0} đ");
                    });

                    col.Item().Background("#F8FAFC").Border(0.5f).BorderColor("#E2E8F0").Padding(10).Column(c =>
                    {
                        c.Item().Text("Yêu cầu & Ghi chú tiếp nhận").FontSize(8.5f).Bold().FontColor("#0F766E");
                        c.Item().PaddingTop(3).Text(string.IsNullOrWhiteSpace(appt.Note) ? "Không có ghi chú bổ sung." : appt.Note);
                    });

                    col.Item().PaddingTop(18).Row(r =>
                    {
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("KHÁCH HÀNG").Bold();
                            c.Item().Text("(Ký và ghi rõ họ tên)").FontSize(8).FontColor("#64748B");
                            c.Item().PaddingTop(36).Text(appt.CustomerName);
                        });
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("CỐ VẤN DỊCH VỤ").Bold();
                            c.Item().Text("(Xác nhận tiếp nhận)").FontSize(8).FontColor("#64748B");
                            c.Item().PaddingTop(36).Text(appt.AdvisorName ?? "Đại diện Xưởng");
                        });
                    });
                });

                page.Footer().AlignCenter().Text($"In lúc {DateTime.Now:dd/MM/yyyy HH:mm} · MiniBooking").FontSize(8).FontColor("#64748B");
            });
        }).GeneratePdf();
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

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(cols.Count > 5 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(12, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Text(title).FontSize(13).Bold().FontColor("#0F766E");
                    col.Item().Text($"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm} · {rows.Count} dòng").FontSize(8).FontColor("#64748B");
                    col.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor("#0F766E");
                });

                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cd =>
                    {
                        for (var i = 0; i < cols.Count; i++) cd.RelativeColumn();
                    });

                    table.Header(h =>
                    {
                        foreach (var c in cols)
                        {
                            h.Cell().Background("#0F766E").PaddingVertical(5).PaddingHorizontal(4)
                                .Text(c).FontColor("#FFFFFF").Bold().FontSize(8);
                        }
                    });

                    for (var rIdx = 0; rIdx < rows.Count; rIdx++)
                    {
                        var row = rows[rIdx];
                        var bg = rIdx % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                        for (var cIdx = 0; cIdx < cols.Count; cIdx++)
                        {
                            var val = cIdx < row.Count ? JsonCellToString(row[cIdx]) : "";
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(4).PaddingHorizontal(4).Text(val);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Trang ").FontSize(8).FontColor("#64748B");
                    t.CurrentPageNumber().FontSize(8).FontColor("#64748B");
                    t.Span(" / ").FontSize(8).FontColor("#64748B");
                    t.TotalPages().FontSize(8).FontColor("#64748B");
                });
            });
        }).GeneratePdf();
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

    private static string StatusLabel(ApptStatus s) => s switch
    {
        ApptStatus.Requested => "Chờ xác nhận",
        ApptStatus.Confirmed => "Đã xác nhận",
        ApptStatus.CheckedIn => "Đã tiếp nhận (RO)",
        ApptStatus.Done => "Hoàn tất",
        ApptStatus.Cancelled => "Đã hủy",
        ApptStatus.NoShow => "Không đến",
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
