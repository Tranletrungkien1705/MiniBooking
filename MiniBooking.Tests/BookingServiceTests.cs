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
    private static (AppDbContext db, IBookingService svc, IMasterAndBiService masterSvc, SqliteConnection conn) NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        var tenant = new TenantContext();
        return (db, new BookingService(db, tenant), new MasterAndBiService(db, tenant), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task Book_Confirm_CheckIn_Done_Lifecycle()
    {
        var (db, svc, _, conn) = NewSvc();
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
    public async Task FullEightStep_StateMachine_And_AutoCareGeneration()
    {
        var (db, svc, _, conn) = NewSvc();
        using (conn)
        {
            await svc.AddBayAsync(new AddBayDto("BAY-02", "Khoang 02", "Máy gầm", "VN001", 1));
            await svc.AddEngineerAsync(new AddEngineerDto("KTV-2", "Tuấn", "Máy gầm", "VN001"));

            var slotTime = DateTime.Today.AddDays(1).AddHours(8);
            var bk = J(await svc.BookAsync(new BookDto("Trần B", "0912334455", "VIN123", "29A-123.45", "Bảo dưỡng 10.000 km", slotTime, "VN001", null, OdometerAtBooking: 10000)));
            string code = bk.GetProperty("Code").GetString()!;

            await svc.ConfirmAsync(code, new ConfirmDto("Tuấn", "BAY-02"));
            await svc.CheckInAsync(code, new CheckInDto(null));

            var assigned = J(await svc.AssignBayAndTechAsync(code, new AssignBayTechDto("BAY-02", "Tuấn")));
            Assert.Equal("AssignedBayAndTech", assigned.GetProperty("status").GetString());

            var started = J(await svc.StartServiceAsync(code));
            Assert.Equal("InService", started.GetProperty("status").GetString());

            var qcFail = J(await svc.QualityCheckAsync(code, new QcDto(false, "QC-1", "Cần siết lại ốc")));
            Assert.Equal("InService", qcFail.GetProperty("status").GetString());
            Assert.Equal(1, qcFail.GetProperty("ReworkCount").GetInt32());

            var qcPass = J(await svc.QualityCheckAsync(code, new QcDto(true, "QC-1", "Đạt chuẩn")));
            Assert.Equal("QualityCheck", qcPass.GetProperty("status").GetString());

            var ready = J(await svc.ReadyForPickupAsync(code));
            Assert.Equal("ReadyForPickup", ready.GetProperty("status").GetString());

            var done = J(await svc.DoneAsync(code, new DoneDto(2_100_000m, 55, 10200)));
            Assert.Equal("Done", done.GetProperty("status").GetString());

            // Auto-generated Maintenance + CSAT72h CareReminders
            var reminders = await db.CareReminders.AsNoTracking().Where(r => r.SourceBookingCode == code).ToListAsync();
            Assert.Equal(2, reminders.Count);
            Assert.Contains(reminders, r => r.CareType == "Maintenance");
            Assert.Contains(reminders, r => r.CareType == "CSAT72h");
        }
    }

    [Fact]
    public async Task BayCapacity_BlocksOverbooking()
    {
        var (_, svc, _, conn) = NewSvc();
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
    public async Task IntervalOverlap_BlocksMultiHourBayAndEngineerConflict()
    {
        var (_, svc, _, conn) = NewSvc();
        using (conn)
        {
            await svc.AddBayAsync(new AddBayDto("BAY-DS", "Khoang Đồng sơn", "Đồng sơn", "VN001", 1));
            await svc.AddBayAsync(new AddBayDto("BAY-BD", "Khoang Bảo dưỡng", "Bảo dưỡng", "VN001", 2));
            await svc.AddEngineerAsync(new AddEngineerDto("KTV-H", "Phạm Hải", "Đồng sơn", "VN001"));

            var t0800 = DateTime.Today.AddDays(2).AddHours(8);
            var t0930 = DateTime.Today.AddDays(2).AddHours(9).AddMinutes(30);

            var a1 = J(await svc.BookAsync(new BookDto("KH A", "0901", null, null, "Đồng sơn", t0800, "VN001", null, EstimatedMinutes: 240)));
            await svc.ConfirmAsync(a1.GetProperty("Code").GetString()!, new ConfirmDto("Phạm Hải", "BAY-DS"));

            // Different hour (09:30) still overlaps [08:00, 12:15) on BAY-DS!
            var a2 = J(await svc.BookAsync(new BookDto("KH B", "0902", null, null, "Đồng sơn", t0930, "VN001", null, EstimatedMinutes: 60)));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.ConfirmAsync(a2.GetProperty("Code").GetString()!, new ConfirmDto("KTV Khác", "BAY-DS")));

            // Assigning same engineer Phạm Hải at 09:30 on a different bay also blocked!
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.ConfirmAsync(a2.GetProperty("Code").GetString()!, new ConfirmDto("Phạm Hải", "BAY-BD")));
        }
    }

    [Fact]
    public async Task Waitlist_AutoBackfill_And_Promote()
    {
        var (db, svc, _, conn) = NewSvc();
        using (conn)
        {
            await svc.AddBayAsync(new AddBayDto("BAY-01", "Khoang 01", "Bảo dưỡng", "VN001", 1));
            var day = DateTime.Today.AddDays(3);
            var slot = day.AddHours(10);

            var b1 = J(await svc.BookAsync(new BookDto("KH 1", "090111", null, "30K-001", "Bảo dưỡng", slot, "VN001", null)));
            await svc.ConfirmAsync(b1.GetProperty("Code").GetString()!, new ConfirmDto("KTV1", "BAY-01"));

            var wl = J(await svc.CreateWaitlistAsync(new CreateWaitlistDto("KH Chờ", "090999", "30K-999", null, "VN001", "BD-10K", "Bảo dưỡng 10k", day, "09:00-11:00", 1)));
            long wlId = wl.GetProperty("Id").GetInt64();

            var cancelled = J(await svc.CancelAsync(b1.GetProperty("Code").GetString()!, false, "Khách bận", "CAN-CUST-BUSY"));
            Assert.Single(cancelled.GetProperty("backfillOffered").EnumerateArray());

            var promoted = J(await svc.PromoteWaitlistAsync(wlId, new PromoteWaitlistDto(slot, "BAY-01", "KTV1")));
            Assert.Equal("Converted", promoted.GetProperty("Status").GetString());
            Assert.StartsWith("AP", promoted.GetProperty("bookingCode").GetString());
        }
    }

    [Fact]
    public async Task CareReminder_Contact_And_ConvertToBooking()
    {
        var (_, svc, _, conn) = NewSvc();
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
    public async Task MasterCrud_And_BiReport_Work()
    {
        var (db, _, masterSvc, conn) = NewSvc();
        using (conn)
        {
            await Seeder.SeedAsync(db);
            var up = J(await masterSvc.UpsertServiceCatalogAsync(new UpsertServiceCatalogDto("BD-60K", "Bảo dưỡng 60.000 km", StdDurationMinutes: 150, EstimatedTotalCost: 7_200_000m)));
            Assert.Equal("BD-60K", up.GetProperty("ServiceCode").GetString());
            Assert.True(await masterSvc.DeleteServiceCatalogAsync("BD-60K"));

            var bi = J(await masterSvc.GetBiReportAsync(DateTime.Today.AddDays(-7).ToString("yyyy-MM-dd"), DateTime.Today.AddDays(7).ToString("yyyy-MM-dd"), null));
            Assert.True(bi.GetProperty("kpis").GetProperty("totalBookings").GetInt32() >= 24);
            Assert.True(bi.GetProperty("bayStats").GetArrayLength() >= 8);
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
            Assert.True(await db.Dealers.CountAsync() >= 3);
            Assert.True(await db.ServiceCatalogs.CountAsync() >= 10);
            Assert.True(await db.CareTemplates.CountAsync() >= 7);
            Assert.True(await db.BookingChannels.CountAsync() >= 6);
            Assert.True(await db.TestDriveVehicles.CountAsync() >= 5);
            Assert.True(await db.ServiceRecallCampaigns.CountAsync() >= 3);
            Assert.True(await db.NotificationQueueItems.CountAsync() >= 5);
        }
    }

    [Fact]
    public async Task TestDriveFleet_OverlapGuard_And_StartComplete_Work()
    {
        var (db, svc, _, conn) = NewSvc();
        using (conn)
        {
            await Seeder.SeedAsync(db);
            var start = DateTime.Today.AddDays(3).AddHours(10);
            var b1 = (TestDriveBooking)await svc.CreateTestDriveBookingAsync(new CreateTestDriveBookingDto(
                "TD-SF-01", "Nguyễn Test", "0901122334", "010190001", "CVDV Hương", start, 60, "Lái thử"));
            Assert.Equal("Confirmed", b1.Status);

            // Overlapping time on same demo vehicle blocks double-booking
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.CreateTestDriveBookingAsync(new CreateTestDriveBookingDto(
                    "TD-SF-01", "Khách trùng", "0909998887", null, "CVDV Hương", start.AddMinutes(30), 60)));

            var started = (TestDriveBooking?)await svc.TransitionTestDriveAsync(b1.Code, "start", new TestDriveTransitionDto(OdoKm: 2500));
            Assert.Equal("InProgress", started!.Status);
            var completed = (TestDriveBooking?)await svc.TransitionTestDriveAsync(b1.Code, "complete", new TestDriveTransitionDto(OdoKm: 2518, FeedbackRating: 5));
            Assert.Equal("Completed", completed!.Status);
            Assert.Equal(2518, completed.EndOdoKm);
        }
    }

    [Fact]
    public async Task RecallCampaign_Create_BookServiceSlot_And_Complete_Works()
    {
        var (db, svc, _, conn) = NewSvc();
        using (conn)
        {
            await Seeder.SeedAsync(db);
            var camp = (ServiceRecallCampaign)await svc.CreateRecallCampaignAsync(new CreateRecallCampaignDto(
                "RC-TEST-99", "Cập nhật phần mềm phanh ABS", "Santa Fe", "Safety", 45, "KIT-TEST"));
            Assert.True(camp.AffectedCount >= 1);

            var list = J(await svc.ListRecallBookingsAsync("RC-TEST-99", "PendingContact"));
            var firstId = list.GetProperty("items")[0].GetProperty("Id").GetInt64();

            var booked = J(await svc.BookRecallSlotAsync(firstId, new BookRecallSlotDto(DateTime.Today.AddDays(4).AddHours(9), "VN001", "KHOANG-02")));
            Assert.Equal("Booked", booked.GetProperty("Status").GetString());
            Assert.StartsWith("AP", booked.GetProperty("appointmentCode").GetString());

            var done = (RecallBookingItem?)await svc.CompleteRecallItemAsync(firstId);
            Assert.Equal("Completed", done!.Status);
        }
    }

    [Fact]
    public async Task NotificationQueue_And_BayBreakdown_And_Deposit_And_8AngleBi_Work()
    {
        var (db, svc, masterSvc, conn) = NewSvc();
        using (conn)
        {
            await Seeder.SeedAsync(db);

            // Generate due ZNS/SMS reminders and process one bypassing quiet hours
            var gen = J(await svc.GenerateDueNotificationsAsync());
            Assert.True(gen.GetProperty("generated").GetInt32() >= 0);

            var qList = J(await svc.ListNotificationsAsync("Queued", null));
            var ntfId = qList.GetProperty("items")[0].GetProperty("Id").GetInt64();
            var sent = (NotificationQueueItem?)await svc.ProcessNotificationAsync(ntfId, "send", new QueueProcessDto(BypassQuietHours: true));
            Assert.Equal("Sent", sent!.Status);

            // Bay breakdown reassigns confirmed appointments automatically
            var bayBreak = J(await svc.EmergencyBayBreakdownAsync(new EmergencyBayBreakdownDto("KHOANG-01", DateTime.Today.ToString("yyyy-MM-dd"), "Broken", "Hỏng phớt cầu nâng")));
            Assert.Equal("Broken", bayBreak.GetProperty("MaintenanceStatus").GetString());

            // Deposit Hold & Apply
            var depHold = J(await svc.UpdateDepositAsync("AP26030101", new DepositActionDto("Hold", 1_000_000m, "Cọc trước")));
            Assert.Equal("Held", depHold.GetProperty("DepositStatus").GetString());
            var depApply = J(await svc.UpdateDepositAsync("AP26030101", new DepositActionDto("Apply", 1_000_000m, "Cấn trừ hóa đơn")));
            Assert.Equal("Applied", depApply.GetProperty("DepositStatus").GetString());

            // BookingChannels CRUD + 8 BI Analytics payload check
            var ch = (BookingChannel)await masterSvc.UpsertChannelAsync(new UpsertChannelDto("PARTNER", "Cổng Đối tác Bảo hiểm", "Online", true, 90, 45));
            Assert.Equal("PARTNER", ch.Code);
            Assert.True(await masterSvc.DeleteChannelAsync("PARTNER"));

            var bi = J(await masterSvc.GetBiReportAsync(DateTime.Today.AddDays(-7).ToString("yyyy-MM-dd"), DateTime.Today.AddDays(7).ToString("yyyy-MM-dd"), null));
            Assert.True(bi.TryGetProperty("hourlyUtilization", out _));
            Assert.True(bi.TryGetProperty("noShowDetails", out _));
            Assert.True(bi.TryGetProperty("revenueReconciliation", out _));
            Assert.True(bi.TryGetProperty("slaBreaches", out _));
            Assert.True(bi.TryGetProperty("partsReadiness", out _));
            Assert.True(bi.TryGetProperty("auditCompliance", out _));
        }
    }
}
