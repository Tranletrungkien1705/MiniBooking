using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

public class ExportServiceTests
{
    private static async Task<(AppDbContext db, ExportService exp, SqliteConnection conn)> NewExportAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        return (db, new ExportService(db, new TenantContext()), conn);
    }

    private static void AssertValidXlsx(byte[] bytes, params string[] expectedSheets)
    {
        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
        Assert.Equal((byte)0x03, bytes[2]);
        Assert.Equal((byte)0x04, bytes[3]);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        foreach (var sheet in expectedSheets)
        {
            Assert.True(wb.TryGetWorksheet(sheet, out var ws), $"Missing sheet {sheet}");
            Assert.Equal(1, ws.SheetView.SplitRow);
            Assert.True(ws.RowCount() >= 2);
            Assert.Equal(XLColor.FromHtml("#0F766E"), ws.Cell(1, 1).Style.Fill.BackgroundColor);
        }
    }

    private static void AssertValidPdf(byte[] bytes)
    {
        Assert.True(bytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ExportBookings_ExcelAndPdf_AreValid()
    {
        var (_, exp, conn) = await NewExportAsync();
        using (conn)
        {
            var xlsx = await exp.ExportBookingsExcelAsync();
            AssertValidXlsx(xlsx, "LichHen", "KhoangDichVu", "KyThuatVien");

            var pdf = await exp.ExportBookingsPdfAsync();
            AssertValidPdf(pdf);
        }
    }

    [Fact]
    public async Task ExportBookingSlip_ReturnsPdf_AndNullWhenMissing()
    {
        var (db, exp, conn) = await NewExportAsync();
        using (conn)
        {
            var first = await db.Appointments.FirstAsync();
            var byCode = await exp.ExportBookingSlipPdfAsync(first.Code);
            Assert.NotNull(byCode);
            AssertValidPdf(byCode!);

            var byId = await exp.ExportBookingSlipPdfAsync(first.Id.ToString());
            Assert.NotNull(byId);
            AssertValidPdf(byId!);

            var missing = await exp.ExportBookingSlipPdfAsync("AP-KHONG-TON-TAI");
            Assert.Null(missing);
        }
    }

    [Fact]
    public async Task ExportTable_ExcelAndPdf_AreValid()
    {
        var (_, exp, conn) = await NewExportAsync();
        using (conn)
        {
            var req = new ExportTableRequest(
                "Bảng tổng hợp",
                ["Mã", "Nội dung", "Số lượng"],
                [
                    [JsonSerializer.SerializeToElement("A1"), JsonSerializer.SerializeToElement("Bảo dưỡng"), JsonSerializer.SerializeToElement(5)]
                ]);

            var xlsx = exp.ExportTableExcel(req);
            AssertValidXlsx(xlsx, "Bảng tổng hợp");

            var pdf = exp.ExportTablePdf(req);
            AssertValidPdf(pdf);
        }
    }
}
