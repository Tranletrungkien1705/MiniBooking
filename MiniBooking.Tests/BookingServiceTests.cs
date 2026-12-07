using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

public class BookingServiceTests
{
    private static (AppDbContext db, IBookingService svc, SqliteConnection conn) NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        return (db, new BookingService(db, new TenantContext()), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task Book_Confirm_CheckIn_Done_Lifecycle()
    {
        var (db, svc, conn) = NewSvc();
        using (conn)
        {
            await svc.AddBayAsync(new AddBayDto("BAY-01", "Khoang 01", "Bảo dưỡng", "VN001", 1));
            await svc.AddEngineerAsync(new AddEngineerDto("KTV-1", "Hùng", "Máy gầm", "VN001"));

            var slotTime = DateTime.Today.AddDays(1).AddHours(9);
            var bk = J(await svc.BookAsync(new BookDto("Nguyễn A", "0901112233", null, "30K-111.22", "Bảo dưỡng", slotTime, "VN001", "Ghi chú")));
            string code = bk.GetProperty("Code").GetString()!;

            var conf = J(await svc.ConfirmAsync(code, new ConfirmDto("Hùng", "BAY-01", "CVDV Lan")));
            Assert.Equal("Confirmed", conf.GetProperty("status").GetString());

            var ci = J(await svc.CheckInAsync(code, new CheckInDto(null)));
            Assert.Equal("CheckedIn", ci.GetProperty("status").GetString());
            Assert.StartsWith("RO", ci.GetProperty("RoNo").GetString());

            var done = J(await svc.DoneAsync(code));
            Assert.Equal("Done", done.GetProperty("status").GetString());
            Assert.Null(await svc.CancelAsync(code, false)); // Đã xong không hủy được
        }
    }

    [Fact]
    public async Task BayCapacity_BlocksOverbooking()
    {
        var (_, svc, conn) = NewSvc();
        using (conn)
        {
            await svc.AddBayAsync(new AddBayDto("BAY-01", "Khoang 01", "Bảo dưỡng", "VN001", 1));
            var slotTime = DateTime.Today.AddDays(1).AddHours(10);
            var b1 = J(await svc.BookAsync(new BookDto("KH 1", "0901", null, null, null, slotTime, "VN001", null)));
            var b2 = J(await svc.BookAsync(new BookDto("KH 2", "0902", null, null, null, slotTime, "VN001", null)));
            await svc.ConfirmAsync(b1.GetProperty("Code").GetString()!, new ConfirmDto("KTV1", "BAY-01"));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.ConfirmAsync(b2.GetProperty("Code").GetString()!, new ConfirmDto("KTV2", "BAY-01")));
        }
    }

    [Fact]
    public async Task CareReminder_Contact_And_ConvertToBooking()
    {
        var (_, svc, conn) = NewSvc();
        using (conn)
        {
            var rem = J(await svc.CreateReminderAsync(new CreateReminderDto("Lê B", "0909888777", null, "30H-123.45", "Maintenance", DateTime.Today, "Sắp đến hạn")));
            long id = rem.GetProperty("Id").GetInt64();
            Assert.NotNull(await svc.ContactReminderAsync(id, "Đã gọi hẹn sáng mai"));
            var conv = J(await svc.ConvertReminderAsync(id, new ConvertDto(DateTime.Today.AddDays(1).AddHours(11), "Bảo dưỡng", "VN001")));
            Assert.Equal("Booked", conv.GetProperty("Status").GetString());
            Assert.StartsWith("AP", conv.GetProperty("bookingCode").GetString());
        }
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndBackfillsRichData()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using (conn)
        {
            var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
            var db = new AppDbContext(opt);
            await Seeder.SeedAsync(db);
            await Seeder.SeedAsync(db);
            Assert.Equal(8, await db.ServiceBays.CountAsync());
            Assert.Equal(8, await db.Engineers.CountAsync());
            Assert.Equal(24, await db.Appointments.CountAsync());
            Assert.Equal(12, await db.CareReminders.CountAsync());
        }
    }
}
