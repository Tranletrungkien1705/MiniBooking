using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using MiniBooking.Services;
using VinaCore.Core.Data;

namespace MiniBooking.Endpoints;

public sealed record SendRecoveryRequest(string? Channel, string? OfferNote, string? RescheduleWindow);
public sealed record BatchRecoverRequest(List<long> Ids, string? Channel, string? OfferNote);
public sealed record AutoFillBayRequest(long? CaseId, string? BayCode, string? SlotAt, string? Note);

public sealed record NoShowAuditEntry(
    string Id,
    string ActionLabel,
    string Actor,
    string ActorRole,
    string Timestamp,
    string Note,
    Dictionary<string, object?> Before,
    Dictionary<string, object?> After);

public sealed record NoShowCaseDto(
    long Id,
    string CaseCode,
    string BookingCode,
    string CustomerName,
    string Phone,
    string Plate,
    string VehicleModel,
    string DealerCode,
    string ServiceName,
    string ScheduledAt,
    string FreedBayCode,
    string CaseType,
    string Reason,
    decimal EstimatedRevenue,
    string RecoveryStatus,
    string? RecoveryChannel,
    string? RecoveryLink,
    string? OfferNote,
    string? RecoverySentAt,
    string BayStatus,
    string UpdatedAtUtc,
    List<NoShowAuditEntry> AuditTrail);

public sealed record WaitlistQueueDto(
    long Id,
    string QueueCode,
    string CustomerName,
    string Phone,
    string Plate,
    string VehicleModel,
    string DealerCode,
    string ServiceName,
    string PreferredSlot,
    int PriorityScore,
    string CustomerTier,
    decimal EstimatedRevenue,
    string Status,
    string? AssignedBayCode,
    string? AssignedSlotAt,
    string? AssignedFromCaseCode,
    string? AssignedBookingCode,
    string Note,
    string UpdatedAtUtc,
    List<NoShowAuditEntry> AuditTrail);

public sealed class NoShowWaitlistStore
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly string _connStr;
    private readonly bool _isPostgres;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private volatile bool _initialized;

    public NoShowWaitlistStore(IConfiguration cfg)
    {
        _connStr = Environment.GetEnvironmentVariable("CONNECTION_STRING")
            ?? cfg.GetConnectionString("DefaultConnection")
            ?? "Data Source=minibooking.db";
        _isPostgres = VinaDbUtil.IsPostgreSql(_connStr);
    }

    private async Task EnsureInitializedAsync(CancellationToken ct)
    {
        if (_initialized) return;
        await _initGate.WaitAsync(ct);
        try
        {
            if (_initialized) return;
            await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);

            var idCol = _isPostgres ? "BIGSERIAL PRIMARY KEY" : "INTEGER PRIMARY KEY AUTOINCREMENT";
            var decCol = _isPostgres ? "NUMERIC(18,2)" : "REAL";

            await ExecNonQueryAsync(conn, $"""
                CREATE TABLE IF NOT EXISTS BkNoShowCases (
                    Id {idCol},
                    CaseCode TEXT NOT NULL UNIQUE,
                    BookingCode TEXT NOT NULL,
                    CustomerName TEXT NOT NULL,
                    Phone TEXT NOT NULL,
                    Plate TEXT NOT NULL,
                    VehicleModel TEXT NOT NULL,
                    DealerCode TEXT NOT NULL,
                    ServiceName TEXT NOT NULL,
                    ScheduledAt TEXT NOT NULL,
                    FreedBayCode TEXT NOT NULL,
                    CaseType TEXT NOT NULL,
                    Reason TEXT NOT NULL,
                    EstimatedRevenue {decCol} NOT NULL DEFAULT 0,
                    RecoveryStatus TEXT NOT NULL DEFAULT 'Pending',
                    RecoveryChannel TEXT,
                    RecoveryLink TEXT,
                    OfferNote TEXT,
                    RecoverySentAt TEXT,
                    BayStatus TEXT NOT NULL DEFAULT 'Freed',
                    UpdatedAtUtc TEXT NOT NULL,
                    AuditJson TEXT NOT NULL DEFAULT '[]'
                );
                """, ct);

            await ExecNonQueryAsync(conn, $"""
                CREATE TABLE IF NOT EXISTS BkWaitlistQueue (
                    Id {idCol},
                    QueueCode TEXT NOT NULL UNIQUE,
                    CustomerName TEXT NOT NULL,
                    Phone TEXT NOT NULL,
                    Plate TEXT NOT NULL,
                    VehicleModel TEXT NOT NULL,
                    DealerCode TEXT NOT NULL,
                    ServiceName TEXT NOT NULL,
                    PreferredSlot TEXT NOT NULL,
                    PriorityScore INTEGER NOT NULL DEFAULT 50,
                    CustomerTier TEXT NOT NULL DEFAULT 'Standard',
                    EstimatedRevenue {decCol} NOT NULL DEFAULT 0,
                    Status TEXT NOT NULL DEFAULT 'Waiting',
                    AssignedBayCode TEXT,
                    AssignedSlotAt TEXT,
                    AssignedFromCaseCode TEXT,
                    AssignedBookingCode TEXT,
                    Note TEXT NOT NULL DEFAULT '',
                    UpdatedAtUtc TEXT NOT NULL,
                    AuditJson TEXT NOT NULL DEFAULT '[]'
                );
                """, ct);

            var caseCount = await ExecScalarLongAsync(conn, "SELECT COUNT(*) FROM BkNoShowCases;", ct);
            if (caseCount == 0)
            {
                await SeedNoShowCasesAsync(conn, ct);
            }

            var wlCount = await ExecScalarLongAsync(conn, "SELECT COUNT(*) FROM BkWaitlistQueue;", ct);
            if (wlCount == 0)
            {
                await SeedWaitlistQueueAsync(conn, ct);
            }

            _initialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }

    private static async Task SeedNoShowCasesAsync(DbConnection conn, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var today = DateTime.Today;
        var seeds = new[]
        {
            new
            {
                CaseCode = "NS-2026-001", BookingCode = "AP-2612-101", CustomerName = "Nguyễn Hoàng Nam", Phone = "0903445112",
                Plate = "30K-882.19", VehicleModel = "Hyundai Santa Fe 2024", DealerCode = "VN001",
                ServiceName = "Bảo dưỡng định kỳ 20.000 km", ScheduledAt = today.AddHours(8).AddMinutes(30).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-01", CaseType = "NoShow", Reason = "Quá giờ hẹn 25 phút chưa tới xưởng",
                EstimatedRevenue = 4250000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-002", BookingCode = "AP-2612-104", CustomerName = "Trần Minh Khôi", Phone = "0912778901",
                Plate = "51L-456.78", VehicleModel = "Hyundai Tucson Hybrid", DealerCode = "VN002",
                ServiceName = "Thay dầu + Kiểm tra phanh 4 bánh", ScheduledAt = today.AddHours(9).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-02", CaseType = "LateCancel", Reason = "Khách báo bận họp đột xuất trước 30 phút",
                EstimatedRevenue = 2850000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-003", BookingCode = "AP-2612-107", CustomerName = "Lê Thị Bích Ngọc", Phone = "0988332145",
                Plate = "30H-719.04", VehicleModel = "Hyundai Creta 1.5", DealerCode = "VN001",
                ServiceName = "Bảo dưỡng 40.000 km cấp lớn", ScheduledAt = today.AddHours(9).AddMinutes(30).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-03", CaseType = "NoShow", Reason = "Không nghe máy sau 2 lần gọi xác nhận",
                EstimatedRevenue = 6900000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-004", BookingCode = "AP-2612-112", CustomerName = "Phạm Quốc Anh", Phone = "0977112890",
                Plate = "29A-605.33", VehicleModel = "Hyundai Palisade", DealerCode = "VN001",
                ServiceName = "Cân bằng động & Chỉnh độ chụm 3D", ScheduledAt = today.AddHours(10).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-04", CaseType = "Cancelled", Reason = "Đổi kế hoạch công tác sang cuối tuần",
                EstimatedRevenue = 3400000m, RecoveryStatus = "RecoverySent", RecoveryChannel = (string?)"ZNS",
                RecoveryLink = (string?)"https://booking.vinacore.vn/r/NS-2026-004-rc01", OfferNote = (string?)"Tặng gói vệ sinh khoang máy khi dời lịch trong 48h",
                RecoverySentAt = (string?)now.AddMinutes(-45).ToString("O"), BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-005", BookingCode = "AP-2612-118", CustomerName = "Đặng Thu Thảo", Phone = "0934889012",
                Plate = "51K-391.22", VehicleModel = "Hyundai Accent 2024", DealerCode = "VN002",
                ServiceName = "Bảo dưỡng 10.000 km + Lọc gió điều hòa", ScheduledAt = today.AddHours(10).AddMinutes(30).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-05", CaseType = "NoShow", Reason = "Kẹt xe tuyến cửa ngõ, không kịp khung sáng",
                EstimatedRevenue = 2150000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-006", BookingCode = "AP-2612-121", CustomerName = "Vũ Đức Thịnh", Phone = "0909654321",
                Plate = "43A-512.88", VehicleModel = "Hyundai Custin 2.0T", DealerCode = "VN003",
                ServiceName = "Kiểm tra điều hòa & Nạp gas lạnh", ScheduledAt = today.AddHours(11).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-02", CaseType = "LateCancel", Reason = "Khách hủy trên app sát giờ nhận xe",
                EstimatedRevenue = 3100000m, RecoveryStatus = "RecoverySent", RecoveryChannel = (string?)"ZNS+SMS",
                RecoveryLink = (string?)"https://booking.vinacore.vn/r/NS-2026-006-rc02", OfferNote = (string?)"Giảm 10% công KTV khi đặt lại trước T6",
                RecoverySentAt = (string?)now.AddMinutes(-70).ToString("O"), BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-007", BookingCode = "AP-2612-125", CustomerName = "Hoàng Gia Huy", Phone = "0962774510",
                Plate = "30L-114.66", VehicleModel = "Hyundai IONIQ 5", DealerCode = "VN001",
                ServiceName = "Cập nhật phần mềm BMS & Kiểm tra pin cao áp", ScheduledAt = today.AddHours(13).AddMinutes(30).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-EV01", CaseType = "NoShow", Reason = "Không đến khung 13:30, giải phóng cầu EV",
                EstimatedRevenue = 5200000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-008", BookingCode = "AP-2612-129", CustomerName = "Bùi Thanh Tùng", Phone = "0918440998",
                Plate = "51H-908.11", VehicleModel = "Hyundai Stargazer X", DealerCode = "VN002",
                ServiceName = "Đồng sơn dặm cản trước + Đánh bóng", ScheduledAt = today.AddHours(14).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-06", CaseType = "Cancelled", Reason = "Khách chờ bổ sung hồ sơ bảo hiểm thân vỏ",
                EstimatedRevenue = 7800000m, RecoveryStatus = "Rescheduled", RecoveryChannel = (string?)"ZNS",
                RecoveryLink = (string?)"https://booking.vinacore.vn/r/NS-2026-008-rc03", OfferNote = (string?)"Đã chốt lại lịch 09:00 thứ 5",
                RecoverySentAt = (string?)now.AddHours(-2).ToString("O"), BayStatus = "AutoFilled"
            },
            new
            {
                CaseCode = "NS-2026-009", BookingCode = "AP-2612-133", CustomerName = "Ngô Phương Linh", Phone = "0945112009",
                Plate = "30K-447.50", VehicleModel = "Hyundai Venue", DealerCode = "VN001",
                ServiceName = "Bảo dưỡng 5.000 km lần đầu", ScheduledAt = today.AddHours(14).AddMinutes(30).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-01", CaseType = "NoShow", Reason = "Quên lịch hẹn, chưa phản hồi SMS nhắc",
                EstimatedRevenue = 1650000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            },
            new
            {
                CaseCode = "NS-2026-010", BookingCode = "AP-2612-137", CustomerName = "Đỗ Thành Đạt", Phone = "0905887733",
                Plate = "43A-778.92", VehicleModel = "Hyundai Elantra N-Line", DealerCode = "VN003",
                ServiceName = "Thay má phanh trước & Dầu phanh DOT4", ScheduledAt = today.AddHours(15).ToString("yyyy-MM-ddTHH:mm:ss"),
                FreedBayCode = "KHOANG-03", CaseType = "LateCancel", Reason = "Báo hủy muộn do thời tiết mưa lớn",
                EstimatedRevenue = 4600000m, RecoveryStatus = "Pending", RecoveryChannel = (string?)null,
                RecoveryLink = (string?)null, OfferNote = (string?)null, RecoverySentAt = (string?)null, BayStatus = "Freed"
            }
        };

        foreach (var s in seeds)
        {
            var initialAudit = new List<NoShowAuditEntry>
            {
                new(
                    Id: $"aud-{s.CaseCode}-init",
                    ActionLabel: "Ghi nhận No-Show / Hủy hẹn",
                    Actor: "Hệ thống Điều phối Xưởng",
                    ActorRole: "System",
                    Timestamp: now.AddHours(-3).ToString("O"),
                    Note: s.Reason,
                    Before: new Dictionary<string, object?> { ["recoveryStatus"] = "Scheduled", ["bayStatus"] = "Occupied" },
                    After: new Dictionary<string, object?> { ["recoveryStatus"] = s.RecoveryStatus, ["bayStatus"] = s.BayStatus, ["freedBayCode"] = s.FreedBayCode })
            };

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO BkNoShowCases
                (CaseCode, BookingCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, ScheduledAt, FreedBayCode,
                 CaseType, Reason, EstimatedRevenue, RecoveryStatus, RecoveryChannel, RecoveryLink, OfferNote, RecoverySentAt, BayStatus, UpdatedAtUtc, AuditJson)
                VALUES
                (@CaseCode, @BookingCode, @CustomerName, @Phone, @Plate, @VehicleModel, @DealerCode, @ServiceName, @ScheduledAt, @FreedBayCode,
                 @CaseType, @Reason, @EstimatedRevenue, @RecoveryStatus, @RecoveryChannel, @RecoveryLink, @OfferNote, @RecoverySentAt, @BayStatus, @UpdatedAtUtc, @AuditJson);
                """;
            VinaDbUtil.AddParameter(cmd, "@CaseCode", s.CaseCode);
            VinaDbUtil.AddParameter(cmd, "@BookingCode", s.BookingCode);
            VinaDbUtil.AddParameter(cmd, "@CustomerName", s.CustomerName);
            VinaDbUtil.AddParameter(cmd, "@Phone", s.Phone);
            VinaDbUtil.AddParameter(cmd, "@Plate", s.Plate);
            VinaDbUtil.AddParameter(cmd, "@VehicleModel", s.VehicleModel);
            VinaDbUtil.AddParameter(cmd, "@DealerCode", s.DealerCode);
            VinaDbUtil.AddParameter(cmd, "@ServiceName", s.ServiceName);
            VinaDbUtil.AddParameter(cmd, "@ScheduledAt", s.ScheduledAt);
            VinaDbUtil.AddParameter(cmd, "@FreedBayCode", s.FreedBayCode);
            VinaDbUtil.AddParameter(cmd, "@CaseType", s.CaseType);
            VinaDbUtil.AddParameter(cmd, "@Reason", s.Reason);
            VinaDbUtil.AddParameter(cmd, "@EstimatedRevenue", s.EstimatedRevenue);
            VinaDbUtil.AddParameter(cmd, "@RecoveryStatus", s.RecoveryStatus);
            VinaDbUtil.AddParameter(cmd, "@RecoveryChannel", s.RecoveryChannel);
            VinaDbUtil.AddParameter(cmd, "@RecoveryLink", s.RecoveryLink);
            VinaDbUtil.AddParameter(cmd, "@OfferNote", s.OfferNote);
            VinaDbUtil.AddParameter(cmd, "@RecoverySentAt", s.RecoverySentAt);
            VinaDbUtil.AddParameter(cmd, "@BayStatus", s.BayStatus);
            VinaDbUtil.AddParameter(cmd, "@UpdatedAtUtc", now.ToString("O"));
            VinaDbUtil.AddParameter(cmd, "@AuditJson", JsonSerializer.Serialize(initialAudit, JsonOpts));
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedWaitlistQueueAsync(DbConnection conn, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var seeds = new[]
        {
            new
            {
                QueueCode = "WL-2026-001", CustomerName = "Trịnh Công Minh", Phone = "0903999118",
                Plate = "30K-991.05", VehicleModel = "Hyundai Palisade Calligraphy", DealerCode = "VN001",
                ServiceName = "Triệu hồi Recall ICCU + Bảo dưỡng 30.000 km", PreferredSlot = "09:00 - 11:00",
                PriorityScore = 98, CustomerTier = "Recall", EstimatedRevenue = 6400000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Xe thuộc diện triệu hồi ưu tiên cao, khách sẵn sàng vào xưởng trong 20 phút"
            },
            new
            {
                QueueCode = "WL-2026-002", CustomerName = "Nguyễn Thị Lan Hương", Phone = "0912883344",
                Plate = "30H-662.89", VehicleModel = "Hyundai Santa Fe Hybrid", DealerCode = "VN001",
                ServiceName = "Bảo dưỡng 40.000 km cấp lớn", PreferredSlot = "09:30 - 11:30",
                PriorityScore = 95, CustomerTier = "VIP", EstimatedRevenue = 7200000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Khách VIP Kim Cương, yêu cầu hoàn thành trước 12h đi công tác"
            },
            new
            {
                QueueCode = "WL-2026-003", CustomerName = "Lý Hoàng Phúc", Phone = "0938112299",
                Plate = "51L-809.44", VehicleModel = "Hyundai Tucson 1.6 Turbo", DealerCode = "VN002",
                ServiceName = "Kiểm tra tiếng ồn gầm & Thay dầu hộp số", PreferredSlot = "10:00 - 11:30",
                PriorityScore = 91, CustomerTier = "VIP", EstimatedRevenue = 5100000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Khách ở gần xưởng Quận 7 (cách 10 phút lái xe)"
            },
            new
            {
                QueueCode = "WL-2026-004", CustomerName = "Phan Văn Hùng", Phone = "0983556700",
                Plate = "30L-305.71", VehicleModel = "Hyundai IONIQ 5", DealerCode = "VN001",
                ServiceName = "Kiểm tra hệ thống sạc nhanh DC & Pin", PreferredSlot = "13:30 - 15:00",
                PriorityScore = 89, CustomerTier = "Recall", EstimatedRevenue = 4900000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Cần cầu nâng chuyên dụng xe điện EV"
            },
            new
            {
                QueueCode = "WL-2026-005", CustomerName = "Đoàn Ngọc Ánh", Phone = "0905776611",
                Plate = "43A-339.10", VehicleModel = "Hyundai Creta Cao cấp", DealerCode = "VN003",
                ServiceName = "Bảo dưỡng 20.000 km + Vệ sinh kim phun", PreferredSlot = "11:00 - 12:30",
                PriorityScore = 85, CustomerTier = "Gold", EstimatedRevenue = 3650000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Đã đặt cọc trước qua cổng MiniBooking"
            },
            new
            {
                QueueCode = "WL-2026-006", CustomerName = "Cao Minh Tiến", Phone = "0979221188",
                Plate = "51K-712.03", VehicleModel = "Hyundai Custin 1.5T", DealerCode = "VN002",
                ServiceName = "Bảo dưỡng 10.000 km + Đảo lốp", PreferredSlot = "10:30 - 12:00",
                PriorityScore = 82, CustomerTier = "Gold", EstimatedRevenue = 2950000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Chấp nhận nhận tin ZNS xác nhận ngay khi có khoang trống"
            },
            new
            {
                QueueCode = "WL-2026-007", CustomerName = "Võ Thanh Hải", Phone = "0915443322",
                Plate = "30K-128.60", VehicleModel = "Hyundai Accent AT", DealerCode = "VN001",
                ServiceName = "Thay ắc quy & Kiểm tra máy phát", PreferredSlot = "14:00 - 15:30",
                PriorityScore = 78, CustomerTier = "Gold", EstimatedRevenue = 2750000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Ắc quy yếu, cần xử lý trong ngày"
            },
            new
            {
                QueueCode = "WL-2026-008", CustomerName = "Tô Hải Yến", Phone = "0932668844",
                Plate = "43A-661.25", VehicleModel = "Hyundai Venue Turbo", DealerCode = "VN003",
                ServiceName = "Thay lọc dầu + Kiểm tra 20 hạng mục", PreferredSlot = "15:00 - 16:30",
                PriorityScore = 74, CustomerTier = "Standard", EstimatedRevenue = 1900000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Linh hoạt khung giờ chiều"
            },
            new
            {
                QueueCode = "WL-2026-009", CustomerName = "Mai Xuân Trường", Phone = "0981900234",
                Plate = "51H-550.97", VehicleModel = "Hyundai Stargazer", DealerCode = "VN002",
                ServiceName = "Đồng sơn nhanh cửa phụ + Đánh bóng", PreferredSlot = "14:00 - 16:30",
                PriorityScore = 88, CustomerTier = "VIP", EstimatedRevenue = 6200000m, Status = "Assigned",
                AssignedBayCode = (string?)"KHOANG-06", AssignedSlotAt = (string?)DateTime.Today.AddHours(14).ToString("yyyy-MM-ddTHH:mm:ss"),
                AssignedFromCaseCode = (string?)"NS-2026-008", AssignedBookingCode = (string?)"AP-WL-261209",
                Note = "Đã tự động lấp khoang từ ca hủy NS-2026-008"
            },
            new
            {
                QueueCode = "WL-2026-010", CustomerName = "Lương Gia Bảo", Phone = "0908114567",
                Plate = "30K-514.39", VehicleModel = "Hyundai Grand i10", DealerCode = "VN001",
                ServiceName = "Bảo dưỡng nhanh Express 60 phút", PreferredSlot = "14:30 - 15:30",
                PriorityScore = 70, CustomerTier = "Standard", EstimatedRevenue = 1550000m, Status = "Waiting",
                AssignedBayCode = (string?)null, AssignedSlotAt = (string?)null, AssignedFromCaseCode = (string?)null, AssignedBookingCode = (string?)null,
                Note = "Đăng ký hàng chờ online qua Zalo OA"
            }
        };

        foreach (var s in seeds)
        {
            var initialAudit = new List<NoShowAuditEntry>
            {
                new(
                    Id: $"aud-{s.QueueCode}-init",
                    ActionLabel: s.Status == "Assigned" ? "Tự động lấp khoang từ hàng chờ" : "Tiếp nhận vào Hàng chờ ưu tiên",
                    Actor: "Hệ thống Điều phối Waitlist",
                    ActorRole: "System",
                    Timestamp: now.AddHours(-2).ToString("O"),
                    Note: s.Note,
                    Before: new Dictionary<string, object?> { ["status"] = "New", ["assignedBayCode"] = null },
                    After: new Dictionary<string, object?> { ["status"] = s.Status, ["assignedBayCode"] = s.AssignedBayCode, ["priorityScore"] = s.PriorityScore })
            };

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO BkWaitlistQueue
                (QueueCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, PreferredSlot,
                 PriorityScore, CustomerTier, EstimatedRevenue, Status, AssignedBayCode, AssignedSlotAt,
                 AssignedFromCaseCode, AssignedBookingCode, Note, UpdatedAtUtc, AuditJson)
                VALUES
                (@QueueCode, @CustomerName, @Phone, @Plate, @VehicleModel, @DealerCode, @ServiceName, @PreferredSlot,
                 @PriorityScore, @CustomerTier, @EstimatedRevenue, @Status, @AssignedBayCode, @AssignedSlotAt,
                 @AssignedFromCaseCode, @AssignedBookingCode, @Note, @UpdatedAtUtc, @AuditJson);
                """;
            VinaDbUtil.AddParameter(cmd, "@QueueCode", s.QueueCode);
            VinaDbUtil.AddParameter(cmd, "@CustomerName", s.CustomerName);
            VinaDbUtil.AddParameter(cmd, "@Phone", s.Phone);
            VinaDbUtil.AddParameter(cmd, "@Plate", s.Plate);
            VinaDbUtil.AddParameter(cmd, "@VehicleModel", s.VehicleModel);
            VinaDbUtil.AddParameter(cmd, "@DealerCode", s.DealerCode);
            VinaDbUtil.AddParameter(cmd, "@ServiceName", s.ServiceName);
            VinaDbUtil.AddParameter(cmd, "@PreferredSlot", s.PreferredSlot);
            VinaDbUtil.AddParameter(cmd, "@PriorityScore", s.PriorityScore);
            VinaDbUtil.AddParameter(cmd, "@CustomerTier", s.CustomerTier);
            VinaDbUtil.AddParameter(cmd, "@EstimatedRevenue", s.EstimatedRevenue);
            VinaDbUtil.AddParameter(cmd, "@Status", s.Status);
            VinaDbUtil.AddParameter(cmd, "@AssignedBayCode", s.AssignedBayCode);
            VinaDbUtil.AddParameter(cmd, "@AssignedSlotAt", s.AssignedSlotAt);
            VinaDbUtil.AddParameter(cmd, "@AssignedFromCaseCode", s.AssignedFromCaseCode);
            VinaDbUtil.AddParameter(cmd, "@AssignedBookingCode", s.AssignedBookingCode);
            VinaDbUtil.AddParameter(cmd, "@Note", s.Note);
            VinaDbUtil.AddParameter(cmd, "@UpdatedAtUtc", now.ToString("O"));
            VinaDbUtil.AddParameter(cmd, "@AuditJson", JsonSerializer.Serialize(initialAudit, JsonOpts));
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    public async Task<object> GetSummaryAsync(CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);

        var cases = await ReadAllCasesAsync(conn, null, ct);
        var waitlist = await ReadAllWaitlistAsync(conn, null, ct);

        var pending = cases.Count(c => c.RecoveryStatus == "Pending");
        var sent = cases.Count(c => c.RecoveryStatus == "RecoverySent");
        var rescheduled = cases.Count(c => c.RecoveryStatus == "Rescheduled");
        var freedBays = cases.Count(c => c.BayStatus == "Freed");
        var autoFilledBays = cases.Count(c => c.BayStatus == "AutoFilled");

        var waiting = waitlist.Count(w => w.Status == "Waiting");
        var assigned = waitlist.Count(w => w.Status == "Assigned" || w.Status == "Confirmed");
        var vipWaiting = waitlist.Count(w => w.Status == "Waiting" && (w.CustomerTier == "VIP" || w.CustomerTier == "Recall"));

        var atRiskRevenue = cases.Where(c => c.RecoveryStatus == "Pending" && c.BayStatus == "Freed").Sum(c => c.EstimatedRevenue);
        var recoveredRevenue =
            cases.Where(c => c.RecoveryStatus == "Rescheduled").Sum(c => c.EstimatedRevenue) +
            waitlist.Where(w => w.Status == "Assigned" || w.Status == "Confirmed").Sum(w => w.EstimatedRevenue);

        var recoveryRatePct = cases.Count == 0
            ? 0
            : Math.Round((double)(sent + rescheduled + autoFilledBays) / cases.Count * 100.0, 1);

        return new
        {
            totalCases = cases.Count,
            pendingRecoveryCases = pending,
            recoverySentCases = sent,
            rescheduledCases = rescheduled,
            freedBaysAvailable = freedBays,
            autoFilledBays,
            totalWaitlist = waitlist.Count,
            waitingCount = waiting,
            assignedCount = assigned,
            vipWaitingCount = vipWaiting,
            atRiskRevenue,
            recoveredRevenue,
            bayRecoveryRatePct = Math.Min(100.0, recoveryRatePct)
        };
    }

    public async Task<object> ListCasesAsync(string? q, string? status, string? caseType, string? dealer, string? bayStatus, int page, int pageSize, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);

        var all = await ReadAllCasesAsync(conn, null, ct);
        IEnumerable<NoShowCaseDto> filtered = all;

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(c =>
                c.CaseCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.BookingCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.Phone.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.Plate.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.FreedBayCode.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(c => c.RecoveryStatus.Equals(status, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(caseType) && !caseType.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(c => c.CaseType.Equals(caseType, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(dealer) && !dealer.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(c => c.DealerCode.Equals(dealer, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(bayStatus) && !bayStatus.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(c => c.BayStatus.Equals(bayStatus, StringComparison.OrdinalIgnoreCase));

        var list = filtered.OrderBy(c => c.RecoveryStatus == "Pending" ? 0 : 1).ThenByDescending(c => c.Id).ToList();
        var safeSize = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 100);
        var safePage = Math.Max(1, page);
        var total = list.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safeSize));
        var items = list.Skip((safePage - 1) * safeSize).Take(safeSize).ToList();

        return new { items, total, page = safePage, pageSize = safeSize, totalPages };
    }

    public async Task<object> ListWaitlistAsync(string? q, string? status, string? tier, string? dealer, int page, int pageSize, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);

        var all = await ReadAllWaitlistAsync(conn, null, ct);
        IEnumerable<WaitlistQueueDto> filtered = all;

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(w =>
                w.QueueCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.Phone.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.Plate.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                w.ServiceName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(w => w.Status.Equals(status, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(tier) && !tier.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(w => w.CustomerTier.Equals(tier, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(dealer) && !dealer.Equals("all", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(w => w.DealerCode.Equals(dealer, StringComparison.OrdinalIgnoreCase));

        var list = filtered
            .OrderBy(w => w.Status == "Waiting" ? 0 : 1)
            .ThenByDescending(w => w.PriorityScore)
            .ThenBy(w => w.Id)
            .ToList();

        var safeSize = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 100);
        var safePage = Math.Max(1, page);
        var total = list.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)safeSize));
        var items = list.Skip((safePage - 1) * safeSize).Take(safeSize).ToList();

        return new { items, total, page = safePage, pageSize = safeSize, totalPages };
    }

    public async Task<(NoShowCaseDto? Item, NoShowAuditEntry? Audit)> SendRecoveryAsync(
        long id, SendRecoveryRequest? req, string actor, string actorRole, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var existing = await ReadCaseByIdAsync(conn, tx, id, ct);
        if (existing is null) return (null, null);

        var (updated, audit) = await ApplyRecoveryInTxAsync(conn, tx, existing, req?.Channel, req?.OfferNote, req?.RescheduleWindow, actor, actorRole, ct);
        await tx.CommitAsync(ct);
        return (updated, audit);
    }

    public async Task<(int RecoveredCount, int SkippedCount, List<NoShowCaseDto> Items, List<NoShowAuditEntry> Audits)> BatchRecoverAsync(
        BatchRecoverRequest req, string actor, string actorRole, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var items = new List<NoShowCaseDto>();
        var audits = new List<NoShowAuditEntry>();
        int skipped = 0;

        foreach (var id in req.Ids.Distinct())
        {
            var existing = await ReadCaseByIdAsync(conn, tx, id, ct);
            if (existing is null || existing.RecoveryStatus == "Rescheduled")
            {
                skipped++;
                continue;
            }
            var (updated, audit) = await ApplyRecoveryInTxAsync(conn, tx, existing, req.Channel, req.OfferNote, "48h", actor, actorRole, ct);
            items.Add(updated);
            audits.Add(audit);
        }

        await tx.CommitAsync(ct);
        return (items.Count, skipped, items, audits);
    }

    private static async Task<(NoShowCaseDto Updated, NoShowAuditEntry Audit)> ApplyRecoveryInTxAsync(
        DbConnection conn,
        DbTransaction tx,
        NoShowCaseDto existing,
        string? rawChannel,
        string? rawOffer,
        string? rescheduleWindow,
        string actor,
        string actorRole,
        CancellationToken ct)
    {
        var channel = string.IsNullOrWhiteSpace(rawChannel) ? "ZNS+SMS" : rawChannel.Trim();
        var offer = string.IsNullOrWhiteSpace(rawOffer)
            ? $"Miễn phí kiểm tra 20 hạng mục + ưu tiên cầu nâng khi đặt lại trong {(string.IsNullOrWhiteSpace(rescheduleWindow) ? "48h" : rescheduleWindow)}"
            : rawOffer.Trim();
        var nowIso = DateTime.UtcNow.ToString("O");
        var link = $"https://booking.vinacore.vn/r/{existing.CaseCode}-{Guid.NewGuid().ToString("N")[..6]}";
        var nextStatus = "RecoverySent";

        var audit = new NoShowAuditEntry(
            Id: $"aud-{existing.CaseCode}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
            ActionLabel: $"Lập link phục hồi {channel}",
            Actor: actor,
            ActorRole: actorRole,
            Timestamp: nowIso,
            Note: offer,
            Before: new Dictionary<string, object?>
            {
                ["recoveryStatus"] = existing.RecoveryStatus,
                ["recoveryChannel"] = existing.RecoveryChannel,
                ["recoveryLink"] = existing.RecoveryLink,
                ["offerNote"] = existing.OfferNote,
                ["recoverySentAt"] = existing.RecoverySentAt
            },
            After: new Dictionary<string, object?>
            {
                ["recoveryStatus"] = nextStatus,
                ["recoveryChannel"] = channel,
                ["recoveryLink"] = link,
                ["offerNote"] = offer,
                ["recoverySentAt"] = nowIso
            });

        var nextTrail = new List<NoShowAuditEntry> { audit };
        nextTrail.AddRange(existing.AuditTrail);

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE BkNoShowCases
            SET RecoveryStatus = @RecoveryStatus,
                RecoveryChannel = @RecoveryChannel,
                RecoveryLink = @RecoveryLink,
                OfferNote = @OfferNote,
                RecoverySentAt = @RecoverySentAt,
                UpdatedAtUtc = @UpdatedAtUtc,
                AuditJson = @AuditJson
            WHERE Id = @Id;
            """;
        VinaDbUtil.AddParameter(cmd, "@RecoveryStatus", nextStatus);
        VinaDbUtil.AddParameter(cmd, "@RecoveryChannel", channel);
        VinaDbUtil.AddParameter(cmd, "@RecoveryLink", link);
        VinaDbUtil.AddParameter(cmd, "@OfferNote", offer);
        VinaDbUtil.AddParameter(cmd, "@RecoverySentAt", nowIso);
        VinaDbUtil.AddParameter(cmd, "@UpdatedAtUtc", nowIso);
        VinaDbUtil.AddParameter(cmd, "@AuditJson", JsonSerializer.Serialize(nextTrail, JsonOpts));
        VinaDbUtil.AddParameter(cmd, "@Id", existing.Id);
        await cmd.ExecuteNonQueryAsync(ct);

        var updated = existing with
        {
            RecoveryStatus = nextStatus,
            RecoveryChannel = channel,
            RecoveryLink = link,
            OfferNote = offer,
            RecoverySentAt = nowIso,
            UpdatedAtUtc = nowIso,
            AuditTrail = nextTrail
        };
        return (updated, audit);
    }

    public async Task<(WaitlistQueueDto? WaitlistItem, NoShowCaseDto? FilledCase, NoShowAuditEntry? Audit, string? Error)> AutoFillBayAsync(
        long waitlistId, AutoFillBayRequest? req, string actor, string actorRole, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var wl = await ReadWaitlistByIdAsync(conn, tx, waitlistId, ct);
        if (wl is null) return (null, null, null, "NOT_FOUND");
        if (wl.Status.Equals("Assigned", StringComparison.OrdinalIgnoreCase))
            return (null, null, null, "Khách hàng chờ này đã được phân khoang rồi.");

        // Resolve freed No-Show bay atomically inside the same transaction
        NoShowCaseDto? targetCase = null;
        if (req?.CaseId is > 0)
        {
            targetCase = await ReadCaseByIdAsync(conn, tx, req.CaseId.Value, ct);
            if (targetCase is null)
                return (null, null, null, $"Không tìm thấy ca No-Show #{req.CaseId.Value}.");
            if (!targetCase.BayStatus.Equals("Freed", StringComparison.OrdinalIgnoreCase))
                return (null, null, null, $"Khoang {targetCase.FreedBayCode} của ca {targetCase.CaseCode} đã được lấp trước đó.");
        }
        else
        {
            var allCases = await ReadAllCasesAsync(conn, tx, ct);
            targetCase = allCases.FirstOrDefault(c => c.BayStatus == "Freed" && c.DealerCode == wl.DealerCode)
                ?? allCases.FirstOrDefault(c => c.BayStatus == "Freed");
        }

        var assignedBay = !string.IsNullOrWhiteSpace(req?.BayCode)
            ? req!.BayCode!.Trim()
            : targetCase?.FreedBayCode ?? "KHOANG-01";
        var assignedSlotAt = !string.IsNullOrWhiteSpace(req?.SlotAt)
            ? req!.SlotAt!.Trim()
            : targetCase?.ScheduledAt ?? DateTime.Today.AddHours(10).ToString("yyyy-MM-ddTHH:mm:ss");
        var assignedBookingCode = $"AP-WL-{DateTime.UtcNow:yyMMddHHmmss}{wl.Id:00}";
        var nowIso = DateTime.UtcNow.ToString("O");
        var noteText = string.IsNullOrWhiteSpace(req?.Note)
            ? $"Tự động lấp khoang {assignedBay}{(targetCase != null ? $" từ ca {targetCase.CaseCode}" : "")} (ưu tiên điểm {wl.PriorityScore})"
            : req!.Note!.Trim();

        var wlAudit = new NoShowAuditEntry(
            Id: $"aud-{wl.QueueCode}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
            ActionLabel: $"Auto-Fill khoang {assignedBay}",
            Actor: actor,
            ActorRole: actorRole,
            Timestamp: nowIso,
            Note: noteText,
            Before: new Dictionary<string, object?>
            {
                ["status"] = wl.Status,
                ["assignedBayCode"] = wl.AssignedBayCode,
                ["assignedSlotAt"] = wl.AssignedSlotAt,
                ["assignedFromCaseCode"] = wl.AssignedFromCaseCode,
                ["assignedBookingCode"] = wl.AssignedBookingCode
            },
            After: new Dictionary<string, object?>
            {
                ["status"] = "Assigned",
                ["assignedBayCode"] = assignedBay,
                ["assignedSlotAt"] = assignedSlotAt,
                ["assignedFromCaseCode"] = targetCase?.CaseCode,
                ["assignedBookingCode"] = assignedBookingCode
            });

        var wlTrail = new List<NoShowAuditEntry> { wlAudit };
        wlTrail.AddRange(wl.AuditTrail);

        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                UPDATE BkWaitlistQueue
                SET Status = @Status,
                    AssignedBayCode = @AssignedBayCode,
                    AssignedSlotAt = @AssignedSlotAt,
                    AssignedFromCaseCode = @AssignedFromCaseCode,
                    AssignedBookingCode = @AssignedBookingCode,
                    Note = @Note,
                    UpdatedAtUtc = @UpdatedAtUtc,
                    AuditJson = @AuditJson
                WHERE Id = @Id;
                """;
            VinaDbUtil.AddParameter(cmd, "@Status", "Assigned");
            VinaDbUtil.AddParameter(cmd, "@AssignedBayCode", assignedBay);
            VinaDbUtil.AddParameter(cmd, "@AssignedSlotAt", assignedSlotAt);
            VinaDbUtil.AddParameter(cmd, "@AssignedFromCaseCode", targetCase?.CaseCode);
            VinaDbUtil.AddParameter(cmd, "@AssignedBookingCode", assignedBookingCode);
            VinaDbUtil.AddParameter(cmd, "@Note", noteText);
            VinaDbUtil.AddParameter(cmd, "@UpdatedAtUtc", nowIso);
            VinaDbUtil.AddParameter(cmd, "@AuditJson", JsonSerializer.Serialize(wlTrail, JsonOpts));
            VinaDbUtil.AddParameter(cmd, "@Id", wl.Id);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        NoShowCaseDto? updatedCase = null;
        if (targetCase != null)
        {
            var caseAudit = new NoShowAuditEntry(
                Id: $"aud-{targetCase.CaseCode}-fill-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                ActionLabel: $"Lấp khoang bởi {wl.QueueCode}",
                Actor: actor,
                ActorRole: actorRole,
                Timestamp: nowIso,
                Note: $"Gán khoang {assignedBay} cho {wl.CustomerName} ({wl.Plate}) → {assignedBookingCode}",
                Before: new Dictionary<string, object?> { ["bayStatus"] = targetCase.BayStatus },
                After: new Dictionary<string, object?> { ["bayStatus"] = "AutoFilled", ["assignedWaitlistCode"] = wl.QueueCode, ["assignedBookingCode"] = assignedBookingCode });

            var caseTrail = new List<NoShowAuditEntry> { caseAudit };
            caseTrail.AddRange(targetCase.AuditTrail);

            await using var cCmd = conn.CreateCommand();
            cCmd.Transaction = tx;
            cCmd.CommandText = """
                UPDATE BkNoShowCases
                SET BayStatus = 'AutoFilled',
                    UpdatedAtUtc = @UpdatedAtUtc,
                    AuditJson = @AuditJson
                WHERE Id = @Id;
                """;
            VinaDbUtil.AddParameter(cCmd, "@UpdatedAtUtc", nowIso);
            VinaDbUtil.AddParameter(cCmd, "@AuditJson", JsonSerializer.Serialize(caseTrail, JsonOpts));
            VinaDbUtil.AddParameter(cCmd, "@Id", targetCase.Id);
            await cCmd.ExecuteNonQueryAsync(ct);

            updatedCase = targetCase with { BayStatus = "AutoFilled", UpdatedAtUtc = nowIso, AuditTrail = caseTrail };
        }

        await tx.CommitAsync(ct);

        var updatedWl = wl with
        {
            Status = "Assigned",
            AssignedBayCode = assignedBay,
            AssignedSlotAt = assignedSlotAt,
            AssignedFromCaseCode = targetCase?.CaseCode,
            AssignedBookingCode = assignedBookingCode,
            Note = noteText,
            UpdatedAtUtc = nowIso,
            AuditTrail = wlTrail
        };

        return (updatedWl, updatedCase, wlAudit, null);
    }

    public async Task RecordNoShowCaseFromBookingAsync(
        string bookingCode,
        string customerName,
        string phone,
        string? plate,
        string dealerCode,
        string serviceName,
        DateTime scheduledAt,
        string? freedBayCode,
        string reason,
        decimal estimatedRevenue,
        string channel,
        string recoveryLink,
        string offerNote,
        string actor,
        CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);

        await using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM BkNoShowCases WHERE BookingCode = @BookingCode;";
        VinaDbUtil.AddParameter(checkCmd, "@BookingCode", bookingCode);
        var existingCount = Convert.ToInt64(await checkCmd.ExecuteScalarAsync(ct));
        if (existingCount > 0) return;

        var nowIso = DateTime.UtcNow.ToString("O");
        var caseCode = $"NS-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        var audit = new List<NoShowAuditEntry>
        {
            new(
                Id: $"aud-{caseCode}-init",
                ActionLabel: "Đánh dấu No-Show & Phát hành Token phục hồi",
                Actor: actor,
                ActorRole: "Dispatcher",
                Timestamp: nowIso,
                Note: $"{reason} · Token link: {recoveryLink}",
                Before: new Dictionary<string, object?> { ["recoveryStatus"] = "Scheduled", ["bayStatus"] = "Occupied" },
                After: new Dictionary<string, object?> { ["recoveryStatus"] = "RecoverySent", ["bayStatus"] = "Freed", ["recoveryLink"] = recoveryLink })
        };

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO BkNoShowCases
            (CaseCode, BookingCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, ScheduledAt, FreedBayCode,
             CaseType, Reason, EstimatedRevenue, RecoveryStatus, RecoveryChannel, RecoveryLink, OfferNote, RecoverySentAt, BayStatus, UpdatedAtUtc, AuditJson)
            VALUES
            (@CaseCode, @BookingCode, @CustomerName, @Phone, @Plate, @VehicleModel, @DealerCode, @ServiceName, @ScheduledAt, @FreedBayCode,
             @CaseType, @Reason, @EstimatedRevenue, @RecoveryStatus, @RecoveryChannel, @RecoveryLink, @OfferNote, @RecoverySentAt, @BayStatus, @UpdatedAtUtc, @AuditJson);
            """;
        VinaDbUtil.AddParameter(cmd, "@CaseCode", caseCode);
        VinaDbUtil.AddParameter(cmd, "@BookingCode", bookingCode);
        VinaDbUtil.AddParameter(cmd, "@CustomerName", customerName);
        VinaDbUtil.AddParameter(cmd, "@Phone", phone);
        VinaDbUtil.AddParameter(cmd, "@Plate", string.IsNullOrWhiteSpace(plate) ? "Chưa cập nhật" : plate);
        VinaDbUtil.AddParameter(cmd, "@VehicleModel", "Hyundai Service");
        VinaDbUtil.AddParameter(cmd, "@DealerCode", dealerCode);
        VinaDbUtil.AddParameter(cmd, "@ServiceName", serviceName);
        VinaDbUtil.AddParameter(cmd, "@ScheduledAt", scheduledAt.ToString("yyyy-MM-ddTHH:mm:ss"));
        VinaDbUtil.AddParameter(cmd, "@FreedBayCode", string.IsNullOrWhiteSpace(freedBayCode) ? "KHOANG-01" : freedBayCode);
        VinaDbUtil.AddParameter(cmd, "@CaseType", "NoShow");
        VinaDbUtil.AddParameter(cmd, "@Reason", reason);
        VinaDbUtil.AddParameter(cmd, "@EstimatedRevenue", estimatedRevenue);
        VinaDbUtil.AddParameter(cmd, "@RecoveryStatus", "RecoverySent");
        VinaDbUtil.AddParameter(cmd, "@RecoveryChannel", channel);
        VinaDbUtil.AddParameter(cmd, "@RecoveryLink", recoveryLink);
        VinaDbUtil.AddParameter(cmd, "@OfferNote", offerNote);
        VinaDbUtil.AddParameter(cmd, "@RecoverySentAt", nowIso);
        VinaDbUtil.AddParameter(cmd, "@BayStatus", "Freed");
        VinaDbUtil.AddParameter(cmd, "@UpdatedAtUtc", nowIso);
        VinaDbUtil.AddParameter(cmd, "@AuditJson", JsonSerializer.Serialize(audit, JsonOpts));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task MarkCaseRescheduledByBookingAsync(string bookingCode, DateTime newPreferredAt, string actor, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct);
        await using var conn = await VinaDbUtil.OpenConnectionAsync(_connStr, ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE BkNoShowCases
            SET RecoveryStatus = 'Rescheduled',
                OfferNote = @OfferNote,
                UpdatedAtUtc = @UpdatedAtUtc
            WHERE BookingCode = @BookingCode;
            """;
        VinaDbUtil.AddParameter(cmd, "@OfferNote", $"Đã đặt lại lịch {newPreferredAt:dd/MM/yyyy HH:mm} bởi {actor}");
        VinaDbUtil.AddParameter(cmd, "@UpdatedAtUtc", DateTime.UtcNow.ToString("O"));
        VinaDbUtil.AddParameter(cmd, "@BookingCode", bookingCode);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<List<NoShowCaseDto>> ReadAllCasesAsync(DbConnection conn, DbTransaction? tx, CancellationToken ct)
    {
        var list = new List<NoShowCaseDto>();
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id, CaseCode, BookingCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, ScheduledAt, FreedBayCode, CaseType, Reason, EstimatedRevenue, RecoveryStatus, RecoveryChannel, RecoveryLink, OfferNote, RecoverySentAt, BayStatus, UpdatedAtUtc, AuditJson FROM BkNoShowCases ORDER BY Id DESC;";
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) list.Add(MapCase(r));
        return list;
    }

    private static async Task<NoShowCaseDto?> ReadCaseByIdAsync(DbConnection conn, DbTransaction? tx, long id, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id, CaseCode, BookingCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, ScheduledAt, FreedBayCode, CaseType, Reason, EstimatedRevenue, RecoveryStatus, RecoveryChannel, RecoveryLink, OfferNote, RecoverySentAt, BayStatus, UpdatedAtUtc, AuditJson FROM BkNoShowCases WHERE Id = @Id;";
        VinaDbUtil.AddParameter(cmd, "@Id", id);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? MapCase(r) : null;
    }

    private static async Task<List<WaitlistQueueDto>> ReadAllWaitlistAsync(DbConnection conn, DbTransaction? tx, CancellationToken ct)
    {
        var list = new List<WaitlistQueueDto>();
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id, QueueCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, PreferredSlot, PriorityScore, CustomerTier, EstimatedRevenue, Status, AssignedBayCode, AssignedSlotAt, AssignedFromCaseCode, AssignedBookingCode, Note, UpdatedAtUtc, AuditJson FROM BkWaitlistQueue ORDER BY PriorityScore DESC, Id ASC;";
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) list.Add(MapWaitlist(r));
        return list;
    }

    private static async Task<WaitlistQueueDto?> ReadWaitlistByIdAsync(DbConnection conn, DbTransaction? tx, long id, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id, QueueCode, CustomerName, Phone, Plate, VehicleModel, DealerCode, ServiceName, PreferredSlot, PriorityScore, CustomerTier, EstimatedRevenue, Status, AssignedBayCode, AssignedSlotAt, AssignedFromCaseCode, AssignedBookingCode, Note, UpdatedAtUtc, AuditJson FROM BkWaitlistQueue WHERE Id = @Id;";
        VinaDbUtil.AddParameter(cmd, "@Id", id);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? MapWaitlist(r) : null;
    }

    private static NoShowCaseDto MapCase(DbDataReader r)
    {
        var auditRaw = r.IsDBNull(21) ? "[]" : r.GetString(21);
        var trail = ParseAudit(auditRaw);
        return new NoShowCaseDto(
            Id: Convert.ToInt64(r.GetValue(0)),
            CaseCode: r.GetString(1),
            BookingCode: r.GetString(2),
            CustomerName: r.GetString(3),
            Phone: r.GetString(4),
            Plate: r.GetString(5),
            VehicleModel: r.GetString(6),
            DealerCode: r.GetString(7),
            ServiceName: r.GetString(8),
            ScheduledAt: r.GetString(9),
            FreedBayCode: r.GetString(10),
            CaseType: r.GetString(11),
            Reason: r.GetString(12),
            EstimatedRevenue: Convert.ToDecimal(r.GetValue(13)),
            RecoveryStatus: r.GetString(14),
            RecoveryChannel: r.IsDBNull(15) ? null : r.GetString(15),
            RecoveryLink: r.IsDBNull(16) ? null : r.GetString(16),
            OfferNote: r.IsDBNull(17) ? null : r.GetString(17),
            RecoverySentAt: r.IsDBNull(18) ? null : r.GetString(18),
            BayStatus: r.GetString(19),
            UpdatedAtUtc: r.GetString(20),
            AuditTrail: trail);
    }

    private static WaitlistQueueDto MapWaitlist(DbDataReader r)
    {
        var auditRaw = r.IsDBNull(19) ? "[]" : r.GetString(19);
        var trail = ParseAudit(auditRaw);
        return new WaitlistQueueDto(
            Id: Convert.ToInt64(r.GetValue(0)),
            QueueCode: r.GetString(1),
            CustomerName: r.GetString(2),
            Phone: r.GetString(3),
            Plate: r.GetString(4),
            VehicleModel: r.GetString(5),
            DealerCode: r.GetString(6),
            ServiceName: r.GetString(7),
            PreferredSlot: r.GetString(8),
            PriorityScore: Convert.ToInt32(r.GetValue(9)),
            CustomerTier: r.GetString(10),
            EstimatedRevenue: Convert.ToDecimal(r.GetValue(11)),
            Status: r.GetString(12),
            AssignedBayCode: r.IsDBNull(13) ? null : r.GetString(13),
            AssignedSlotAt: r.IsDBNull(14) ? null : r.GetString(14),
            AssignedFromCaseCode: r.IsDBNull(15) ? null : r.GetString(15),
            AssignedBookingCode: r.IsDBNull(16) ? null : r.GetString(16),
            Note: r.IsDBNull(17) ? "" : r.GetString(17),
            UpdatedAtUtc: r.GetString(18),
            AuditTrail: trail);
    }

    private static List<NoShowAuditEntry> ParseAudit(string raw)
    {
        try
        {
            return JsonSerializer.Deserialize<List<NoShowAuditEntry>>(raw, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static async Task ExecNonQueryAsync(DbConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<long> ExecScalarLongAsync(DbConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var val = await cmd.ExecuteScalarAsync(ct);
        return val is null || val is DBNull ? 0L : Convert.ToInt64(val);
    }
}

public static class NoShowWaitlistEndpoints
{
    public static IEndpointRouteBuilder MapNoShowWaitlistEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/noshow-waitlist").AddEndpointFilter(MiniBooking.Services.SessionTenant.HomeOnly)
            .WithTags("No-Show Recovery & Waitlist Auto-Fill")
            .RequireAuthorization();

        group.MapGet("/summary", async (NoShowWaitlistStore store, CancellationToken ct) =>
            Results.Ok(await store.GetSummaryAsync(ct)));

        group.MapGet("/cases", async (
            NoShowWaitlistStore store,
            string? q,
            string? status,
            string? caseType,
            string? dealer,
            string? bayStatus,
            int? page,
            int? pageSize,
            CancellationToken ct) =>
            Results.Ok(await store.ListCasesAsync(q, status, caseType, dealer, bayStatus, page ?? 1, pageSize ?? 25, ct)));

        group.MapPost("/cases/{id:long}/send-recovery", async (
            long id,
            SendRecoveryRequest? body,
            HttpContext http,
            NoShowWaitlistStore store,
            CancellationToken ct) =>
        {
            var (actor, role) = ResolveActor(http);
            var (item, audit) = await store.SendRecoveryAsync(id, body, actor, role, ct);
            if (item is null)
                return Results.NotFound(new { id, error = "Không tìm thấy hồ sơ No-Show / Hủy hẹn." });

            return Results.Ok(new
            {
                item,
                recoveryLink = item.RecoveryLink,
                channel = item.RecoveryChannel,
                offerNote = item.OfferNote,
                auditEntry = audit,
                message = $"Đã lập link phục hồi cho {item.CustomerName} ({item.Phone}), kênh {item.RecoveryChannel}. App chưa nối cổng gửi tin nên khách chưa nhận được, hãy liên hệ khách trực tiếp."
            });
        });

        group.MapPost("/cases/batch-recover", async (
            BatchRecoverRequest body,
            HttpContext http,
            NoShowWaitlistStore store,
            CancellationToken ct) =>
        {
            if (body?.Ids is null || body.Ids.Count == 0)
                return Results.BadRequest(new { error = "Cần chọn ít nhất 1 hồ sơ No-Show để gửi phục hồi hàng loạt." });

            var (actor, role) = ResolveActor(http);
            var (recoveredCount, skippedCount, items, audits) = await store.BatchRecoverAsync(body, actor, role, ct);
            return Results.Ok(new
            {
                recoveredCount,
                skippedCount,
                items,
                auditEntries = audits,
                message = $"Đã lập link phục hồi cho {recoveredCount} khách. App chưa nối cổng gửi tin nên khách chưa nhận được, hãy liên hệ khách trực tiếp."
            });
        });

        group.MapGet("/waitlist", async (
            NoShowWaitlistStore store,
            string? q,
            string? status,
            string? tier,
            string? dealer,
            int? page,
            int? pageSize,
            CancellationToken ct) =>
            Results.Ok(await store.ListWaitlistAsync(q, status, tier, dealer, page ?? 1, pageSize ?? 25, ct)));

        group.MapPost("/waitlist/{id:long}/auto-fill-bay", async (
            long id,
            AutoFillBayRequest? body,
            HttpContext http,
            NoShowWaitlistStore store,
            IBookingService bookings,
            CancellationToken ct) =>
        {
            var (actor, role) = ResolveActor(http);
            var (waitlistItem, filledCase, audit, error) = await store.AutoFillBayAsync(id, body, actor, role, ct);
            if (error == "NOT_FOUND")
                return Results.NotFound(new { id, error = "Không tìm thấy khách hàng trong danh sách chờ Waitlist." });
            if (!string.IsNullOrWhiteSpace(error))
                return Results.BadRequest(new { id, error });
            if (waitlistItem is null)
                return Results.NotFound(new { id, error = "Không tìm thấy khách hàng trong danh sách chờ Waitlist." });

            // Mã hẹn phải là lịch thật trong sổ hẹn, không chỉ là mã ghi trên hàng chờ.
            string? bayWarning = null;
            BookDto Booking(string? bay) => new(waitlistItem.CustomerName, waitlistItem.Phone, null, waitlistItem.Plate, waitlistItem.ServiceName,
                DateTime.TryParse(waitlistItem.AssignedSlotAt, out var slot) ? slot : DateTime.Today.AddDays(1).AddHours(9),
                waitlistItem.DealerCode, waitlistItem.Note, BayCode: bay, EstimatedCost: waitlistItem.EstimatedRevenue, ChannelCode: "Waitlist");
            var bookingCode = waitlistItem.AssignedBookingCode!;
            try { await bookings.BookAsync(Booking(waitlistItem.AssignedBayCode), bookingCode); }
            catch (InvalidOperationException ex) { bayWarning = ex.Message; await bookings.BookAsync(Booking(null), bookingCode); }

            return Results.Ok(new
            {
                bayWarning,
                waitlistItem,
                filledCase,
                assignedBayCode = waitlistItem.AssignedBayCode,
                assignedBookingCode = waitlistItem.AssignedBookingCode,
                auditEntry = audit,
                message = bayWarning is null
                    ? $"Đã tự động lấp khoang {waitlistItem.AssignedBayCode} cho {waitlistItem.CustomerName} ({bookingCode})."
                    : $"Đã tạo lịch {bookingCode} cho {waitlistItem.CustomerName}, chưa xếp được khoang: {bayWarning}"
            });
        });

        return app;
    }

    private static (string Actor, string Role) ResolveActor(HttpContext http)
    {
        var actor = http.User.Identity?.Name
            ?? http.User.FindFirstValue("name")
            ?? http.User.FindFirstValue("email")
            ?? http.User.FindFirstValue("sub")
            ?? "Điều phối viên Xưởng";
        var roles = http.User.FindAll("role").Select(c => c.Value)
            .Concat(http.User.FindAll(ClaimTypes.Role).Select(c => c.Value))
            .Distinct()
            .ToArray();
        return (actor, roles.Length > 0 ? string.Join(", ", roles) : "LeTan");
    }
}
