namespace MiniBooking.Models;

public sealed class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// Vòng đời lịch hẹn dịch vụ mở rộng chuẩn Enterprise:
/// Booked(Requested=0) -> Confirmed(1) -> CheckedIn(2) -> AssignedBayAndTech(7) -> InService(8)
/// -> QualityCheck(9) -> ReadyForPickup(10) -> Completed(Done=3) / NoShow(5) / Cancelled(4)
/// + Waitlisted(6), Rescheduled(11).
/// </summary>
public enum ApptStatus
{
    Requested = 0,
    Confirmed = 1,
    CheckedIn = 2,
    Done = 3,
    Cancelled = 4,
    NoShow = 5,
    Waitlisted = 6,
    AssignedBayAndTech = 7,
    InService = 8,
    QualityCheck = 9,
    ReadyForPickup = 10,
    Rescheduled = 11
}

/// <summary>Chi nhánh & Cấu hình Xưởng dịch vụ (Dealers / Workshops).</summary>
public sealed class Dealer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string WorkshopType { get; set; } = "3S"; // 3S | 2S | QuickService
    public string Address { get; set; } = "";
    public string Province { get; set; } = "Hà Nội";
    public string Hotline { get; set; } = "";
    public string Email { get; set; } = "";
    public string OpenTime { get; set; } = "07:30";
    public string CloseTime { get; set; } = "17:30";
    public string LunchStart { get; set; } = "12:00";
    public string LunchEnd { get; set; } = "13:00";
    public int SlotGranularityMinutes { get; set; } = 30;
    public int WalkInQuotaPct { get; set; } = 20;
    public int GraceMinutes { get; set; } = 30;
    public int MaxRescheduleCount { get; set; } = 2;
    public int AllowSameDayCancelHours { get; set; } = 4;
    public bool Active { get; set; } = true;
}

/// <summary>Khoang dịch vụ / Cầu nâng xưởng.</summary>
public sealed class ServiceBay
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string BayType { get; set; } = "Bảo dưỡng nhanh"; // Bảo dưỡng nhanh | Máy gầm | Điện & Chẩn đoán | Đồng sơn | Lốp & Cân chỉnh | Bảo hành điện tử | Tiếp nhận nhanh
    public string BayGroup { get; set; } = "SCC"; // EM | SCC | BP | EV
    public string DealerCode { get; set; } = "";
    public string? SupportedServiceCodes { get; set; }
    public decimal LiftCapacityTon { get; set; } = 4.0m;
    public bool EvHighVoltageReady { get; set; }
    public int CapacityPerSlot { get; set; } = 1;
    public string MaintenanceStatus { get; set; } = "Ready"; // Ready | Maintenance | Broken
    public DateTime? LastCalibrationDate { get; set; }
    public DateTime? NextCalibrationDate { get; set; }
    public int SortOrder { get; set; } = 1;
    public bool Active { get; set; } = true;
}

/// <summary>Kỹ thuật viên & Chứng chỉ / Ma trận kỹ năng.</summary>
public sealed class Engineer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Skill { get; set; }
    public string DealerCode { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string TeamCode { get; set; } = "TEAM-A";
    public string SkillLevel { get; set; } = "Senior"; // Junior | Senior | Master | EV-Spec
    public string? SkillTags { get; set; } // comma-separated: Bảo dưỡng nhanh,Máy gầm,EV,ADAS
    public string? CertificationNo { get; set; }
    public DateTime? CertExpiryDate { get; set; }
    public decimal EfficiencyRate { get; set; } = 1.05m;
    public int DailyStdMinutes { get; set; } = 480;
    public string? DefaultBayCode { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>Cố vấn dịch vụ & Điều phối viên.</summary>
public sealed class ServiceAdvisor
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string FullName { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string RoleType { get; set; } = "Advisor"; // Advisor | Dispatcher | Foreman
    public int MaxConcurrentCheckIns { get; set; } = 3;
    public int DailyCapacityCount { get; set; } = 16;
    public string ShiftGroup { get; set; } = "Hành chính";
    public bool Active { get; set; } = true;
}

/// <summary>Gói dịch vụ & Định mức giờ công tiêu chuẩn.</summary>
public sealed class ServiceCatalog
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ServiceCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Bảo dưỡng"; // Bảo dưỡng | Sửa chữa | Bảo hành | Đồng sơn | EV | Đổi trả NSX
    public string RequiredBayType { get; set; } = "Bảo dưỡng nhanh";
    public string? RequiredSkillTag { get; set; }
    public int StdDurationMinutes { get; set; } = 60;
    public int BufferMinutes { get; set; } = 15;
    public decimal StandardLaborHours { get; set; } = 1.0m;
    public decimal BaseLaborFee { get; set; } = 450_000m;
    public decimal EstimatedTotalCost { get; set; } = 1_500_000m;
    public string? PartsKitCode { get; set; }
    public bool RequiresPartsPreCheck { get; set; }
    public bool DepositRequired { get; set; }
    public decimal DepositAmount { get; set; }
    public bool IsWarrantyFree { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>Hồ sơ Khách hàng & Xe (VIN / Biển số / Consent 2026).</summary>
public sealed class CustomerVehicle
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CustomerCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string CustomerType { get; set; } = "Cá nhân"; // Cá nhân | Doanh nghiệp | Bảo hiểm
    public string Tier { get; set; } = "Standard"; // Standard | Silver | Gold | VIP
    public string Vin { get; set; } = "";
    public string Plate { get; set; } = "";
    public string Brand { get; set; } = "Hyundai";
    public string Model { get; set; } = "";
    public int ModelYear { get; set; } = 2023;
    public string FuelType { get; set; } = "Xăng"; // Xăng | Dầu | Hybrid | EV
    public int OdometerLast { get; set; }
    public DateTime? WarrantyEndDate { get; set; }
    public string? InsuranceCompany { get; set; }
    public DateTime? InsuranceExpiryDate { get; set; }
    public string? ActiveRecallCode { get; set; }
    public string PreferredChannel { get; set; } = "Zalo";
    public bool ZnsOptIn { get; set; } = true;
    public bool ConsentAccepted { get; set; } = true;
    public DateTime? ConsentAcceptedAt { get; set; }
    public int NoShowCount { get; set; }
    public int CancelCount { get; set; }
    public bool Active { get; set; } = true;
    public long? MergedIntoId { get; set; }
    public string? EnrichedMetadataJson { get; set; }
    public DateTime? EnrichedAtUtc { get; set; }
}

/// <summary>Ca trực Kỹ thuật viên.</summary>
public sealed class TechnicianShift
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public DateTime WorkDate { get; set; } = DateTime.Today;
    public string DealerCode { get; set; } = "VN001";
    public string EngineerCode { get; set; } = "";
    public string EngineerName { get; set; } = "";
    public string ShiftCode { get; set; } = "Hành chính"; // Hành chính | Sáng | Chiều | Tăng ca
    public string StartTime { get; set; } = "07:30";
    public string EndTime { get; set; } = "17:30";
    public string BreakStart { get; set; } = "12:00";
    public string BreakEnd { get; set; } = "13:00";
    public string ShiftStatus { get; set; } = "Working"; // Working | AnnualLeave | Sick | Training
    public string? OverrideBayCode { get; set; }
    public string? Note { get; set; }
}

/// <summary>Ngày nghỉ lễ & Chặn lịch khoang / bảo trì cầu nâng.</summary>
public sealed class CalendarBlock
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string BlockCode { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string BlockScope { get; set; } = "Theo khoang"; // Toàn xưởng | Theo khoang
    public string? BayCode { get; set; }
    public string BlockType { get; set; } = "Bảo trì cầu nâng"; // Lễ Tết | Bảo trì cầu nâng | Đào tạo | Sự kiện
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public string Reason { get; set; } = "";
    public string? CreatedBy { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>Mã lý do Hủy / Dời lịch / No-Show / Đóng CSKH.</summary>
public sealed class ReasonCode
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Category { get; set; } = "Cancel"; // Cancel | NoShow | Reschedule | CareClose
    public string Name { get; set; } = "";
    public string FaultAttribution { get; set; } = "Khách hàng"; // Khách hàng | Xưởng | Thiếu phụ tùng | Bất khả kháng
    public bool PenaltyApplies { get; set; }
    public bool RequireManagerApproval { get; set; }
    public int SortOrder { get; set; } = 1;
    public bool Active { get; set; } = true;
}

/// <summary>Mẫu chăm sóc & Quy tắc nhắc bảo dưỡng định kỳ (5k/10k/20k/40k km, CSAT 72h, BH).</summary>
public sealed class CareTemplate
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RuleCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string CareType { get; set; } = "Maintenance"; // Maintenance | CSAT72h | Insurance | WarrantyExpiry | NoShowFollowUp
    public string TriggerEvent { get; set; } = "OdometerDue"; // AfterDoneDays | OdometerDue | WarrantyExpiry | InsuranceExpiry | NoShowFollowUp | CSAT72h
    public int IntervalKm { get; set; } = 5000;
    public int OffsetDays { get; set; } = 180;
    public string ChannelPriority { get; set; } = "Zalo>SMS>Call";
    public string? ZnsTemplateId { get; set; }
    public string MessageTemplate { get; set; } = "";
    public int MaxRetries { get; set; } = 3;
    public string AssignToRole { get; set; } = "CSKH";
    public bool Active { get; set; } = true;
}

/// <summary>Nhắc chăm sóc KH dịch vụ.</summary>
public sealed class CareReminder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Vin { get; set; }
    public string? Plate { get; set; }
    public string CareType { get; set; } = "Maintenance"; // Maintenance | Birthday | Insurance | WarrantyExpiry | CSAT72h
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "Pending"; // Scheduled | Pending | Due | NotifiedAuto | Contacted | Promised | Booked | Closed
    public string? Note { get; set; }
    public string? BookingCode { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ContactedAt { get; set; }

    public string DealerCode { get; set; } = "VN001";
    public string? RuleCode { get; set; }
    public string? SourceBookingCode { get; set; }
    public int? IntervalKm { get; set; }
    public int? OdometerAtService { get; set; }
    public int AttemptCount { get; set; }
    public string? LastChannel { get; set; }
    public DateTime? PromisedDate { get; set; }
    public string? CloseReasonCode { get; set; }
    public string? AssignedTo { get; set; }
}

/// <summary>Nhật ký cuộc gọi / ZNS chăm sóc khách hàng.</summary>
public sealed class CareInteractionLog
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long CareReminderId { get; set; }
    public string Channel { get; set; } = "Call"; // Call | Zalo | SMS
    public string Outcome { get; set; } = "Nghe máy - Hẹn ngày";
    public string? Note { get; set; }
    public string? ContactedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Danh sách chờ (Waitlist) khi khung giờ kín chỗ.</summary>
public sealed class WaitlistEntry
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Plate { get; set; }
    public string? Vin { get; set; }
    public string DealerCode { get; set; } = "VN001";
    public string? ServiceCode { get; set; }
    public string ServiceType { get; set; } = "Bảo dưỡng 10.000 km";
    public DateTime DesiredDate { get; set; } = DateTime.Today;
    public string DesiredTimeRange { get; set; } = "08:00-11:30";
    public int Priority { get; set; } = 2; // 1=VIP/Khẩn, 2=Thường, 3=Linh hoạt
    public string Status { get; set; } = "Waiting"; // Waiting | Offered | Converted | Cancelled
    public DateTime? OfferedAt { get; set; }
    public string? ConvertedBookingCode { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Nhật ký kiểm toán chuyển trạng thái & ngoại lệ lịch hẹn.</summary>
public sealed class BookingAuditLog
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string EntityType { get; set; } = "Appointment";
    public string EntityCode { get; set; } = "";
    public string Action { get; set; } = "";
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public string? Actor { get; set; }
    public string? Reason { get; set; }
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Lịch hẹn dịch vụ.</summary>
public sealed class Appointment
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Vin { get; set; }
    public string? Plate { get; set; }
    public string ServiceType { get; set; } = "Bảo dưỡng";
    public DateTime PreferredAt { get; set; }
    public string DealerCode { get; set; } = "VN001";
    public string? Engineer { get; set; }
    public string? BayCode { get; set; }
    public string? AdvisorName { get; set; }
    public int EstimatedMinutes { get; set; } = 60;
    public decimal EstimatedCost { get; set; }
    public ApptStatus Status { get; set; } = ApptStatus.Requested;
    public string? Note { get; set; }
    public string? RoNo { get; set; }
    public string? CancelReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public DateTime? DoneAt { get; set; }

    public string? ServiceCode { get; set; }
    public string ChannelCode { get; set; } = "Portal"; // Portal | ZaloMiniApp | Hotline | WalkIn | CareConvert
    public int BufferMinutes { get; set; } = 15;
    public DateTime? PlannedEndAt { get; set; }
    public DateTime? ArrivedAt { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? WorkStartedAt { get; set; }
    public DateTime? QcPassedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public decimal? ActualCost { get; set; }
    public int? ActualMinutes { get; set; }
    public int? OdometerAtBooking { get; set; }
    public decimal DepositAmount { get; set; }
    public string DepositStatus { get; set; } = "None"; // None | Held | Applied | Refunded | Forfeited
    public string PartsPreCheckStatus { get; set; } = "Ready"; // NotRequired | Ready | ShortageRisk
    public int RescheduleCount { get; set; }
    public string? RescheduledFromCode { get; set; }
    public string? RescheduledToCode { get; set; }
    public string? ReasonCode { get; set; }
    public string? FaultAttribution { get; set; }
    public long? CareReminderId { get; set; }
    public bool ConsentAccepted { get; set; } = true;
    public DateTime? ConsentAcceptedAt { get; set; }
    public bool IsWalkIn { get; set; }
    public string? QcPassedBy { get; set; }
    public int ReworkCount { get; set; }
}

// ===== WAVE 2-3 ENTITIES: CHANNELS, TEST-DRIVE FLEET, RECALL BOOKING, SMS/ZNS REMINDER QUEUE =====

/// <summary>Kênh tiếp nhận đặt lịch dịch vụ (Portal, Zalo Mini App, Hotline, Walk-in...).</summary>
public sealed class BookingChannel
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string ChannelType { get; set; } = "Online"; // Online | Messaging | Voice | WalkIn
    public bool AutoConfirmEnabled { get; set; } = true;
    public int MinLeadTimeMinutes { get; set; } = 120;
    public int MaxAdvanceDays { get; set; } = 30;
    public bool RequirePhoneOtp { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>Xe lái thử (Demo / Test-Drive Fleet) theo chi nhánh.</summary>
public sealed class TestDriveVehicle
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string Model { get; set; } = "";
    public string SpecName { get; set; } = "";
    public string Plate { get; set; } = "";
    public string FuelType { get; set; } = "Xăng";
    public string Color { get; set; } = "Trắng";
    public int OdoKm { get; set; }
    public string Status { get; set; } = "Ready"; // Ready | OnDrive | Maintenance
    public bool Active { get; set; } = true;
}

/// <summary>Lịch đặt lái thử xe (Test-Drive Booking) gắn Tư vấn bán hàng & xe Demo.</summary>
public sealed class TestDriveBooking
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string VehicleCode { get; set; } = "";
    public string Model { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? DriverLicenseNo { get; set; }
    public string AdvisorName { get; set; } = "";
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int? StartOdoKm { get; set; }
    public int? EndOdoKm { get; set; }
    public int? FeedbackRating { get; set; }
    public string Status { get; set; } = "Scheduled"; // Scheduled | Confirmed | InProgress | Completed | Cancelled | NoShow
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Chiến dịch Triệu hồi tại Xưởng dịch vụ (Recall Campaign).</summary>
public sealed class ServiceRecallCampaign
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CampaignCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string ModelScope { get; set; } = "";
    public string Severity { get; set; } = "Safety"; // Safety | ServiceAction
    public int EstimatedMinutes { get; set; } = 60;
    public string? PartsKitCode { get; set; }
    public int AffectedCount { get; set; }
    public int BookedCount { get; set; }
    public int CompletedCount { get; set; }
    public string Status { get; set; } = "Open"; // Open | Closed
    public DateTime? DueDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Danh sách xe/VIN cần triệu hồi đặt lịch xưởng.</summary>
public sealed class RecallBookingItem
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CampaignCode { get; set; } = "";
    public string Vin { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Plate { get; set; }
    public string DealerCode { get; set; } = "VN001";
    public string? AppointmentCode { get; set; }
    public string Status { get; set; } = "PendingContact"; // PendingContact | Booked | Completed
    public DateTime? BookedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>Hàng đợi tin nhắn SMS / Zalo ZNS nhắc lịch & CSKH (tuân thủ NĐ 91/2020 & NĐ 13/2023).</summary>
public sealed class NotificationQueueItem
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Channel { get; set; } = "ZNS"; // ZNS | SMS | Call
    public string NotificationType { get; set; } = "T-24h"; // T-24h | T-2h | CareReminder | WaitlistOffer | RecallAlert | ReadyPickup
    public string RecipientName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string RefEntityCode { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string? TemplateCode { get; set; }
    public string PayloadText { get; set; } = "";
    public DateTime ScheduledAt { get; set; } = DateTime.Now;
    public DateTime? SentAt { get; set; }
    public int RetryCount { get; set; }
    public string Status { get; set; } = "Queued"; // Queued | Sent | Failed | SkippedQuietHours | Cancelled
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// ===== WAVE 4 BIZ-DEPTH ENTITIES: ROUTING FORMS, WEIGHTED ROUND-ROBIN POOLS, NO-SHOW RECOVERY, SLA & AUTOMATION RULES =====

/// <summary>Biểu mẫu sàng lọc & phân luồng đặt lịch trước (Pre-Qualification Routing Form).</summary>
public sealed class RoutingForm
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string ChannelCode { get; set; } = "Portal";
    public string QuestionsJson { get; set; } = "[]";
    public string RulesJson { get; set; } = "[]";
    public string DefaultDealerCode { get; set; } = "VN001";
    public string? DefaultPolicyCode { get; set; }
    public int SubmissionCount { get; set; }
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>Cấu hình phân bổ tải Weighted Round-Robin cho Cố vấn / Khoang / KTV.</summary>
public sealed class AgentAssignmentPool
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string TargetType { get; set; } = "AdvisorAndBay"; // Advisor | Bay | Engineer | AdvisorAndBay
    public string Strategy { get; set; } = "WeightedRoundRobin"; // WeightedRoundRobin | LeastLoad | SkillMatch
    public bool RespectBufferMinutes { get; set; } = true;
    public int DefaultBufferMinutes { get; set; } = 15;
    public int MaxConcurrentLoad { get; set; } = 4;
    public string WeightsJson { get; set; } = "[]";
    public int CursorIndex { get; set; }
    public string? LastAssignedCode { get; set; }
    public int TotalAssignedCount { get; set; }
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>Hồ sơ phục hồi No-Show kèm Token đặt lại lịch & chào mời Waitlist tự động.</summary>
public sealed class NoShowRecovery
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RecoveryCode { get; set; } = "";
    public long AppointmentId { get; set; }
    public string AppointmentCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Plate { get; set; }
    public string DealerCode { get; set; } = "VN001";
    public string? FreedBayCode { get; set; }
    public DateTime ScheduledAt { get; set; }
    public string RescheduleToken { get; set; } = "";
    public string RescheduleLink { get; set; } = "";
    public string Channel { get; set; } = "ZNS+SMS";
    public string OfferNote { get; set; } = "";
    public int WaitlistOfferedCount { get; set; }
    public string? OfferedWaitlistCodes { get; set; }
    public string Status { get; set; } = "TokenIssued"; // TokenIssued | RecoverySent | Rescheduled | Expired
    public DateTime ExpiresAt { get; set; } = DateTime.Now.AddHours(48);
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? RecoveredAt { get; set; }
}

/// <summary>Chính sách SLA & Quy tắc Tự động hóa điều phối lịch hẹn.</summary>
public sealed class AutomationRule
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string RuleType { get; set; } = "SlaEscalation"; // SlaEscalation | AutoConfirm | NoShowAutoRecover | WaitlistAutoFill
    public string TriggerEvent { get; set; } = "SlaBreach"; // SlaBreach | BookingCreated | MarkedNoShow | BayFreed
    public string TargetStatus { get; set; } = "Requested"; // Requested | Confirmed | Waitlisted | NoShow
    public int SlaThresholdMinutes { get; set; } = 30;
    public string ConditionJson { get; set; } = "{}";
    public string ActionType { get; set; } = "EscalateAndNotify"; // EscalateAndNotify | AutoAssignRoundRobin | SendZnsOffer | PromoteWaitlist
    public string EscalateToRole { get; set; } = "Quản đốc Xưởng";
    public string NotifyChannel { get; set; } = "ZNS+SMS";
    public string ActionConfigJson { get; set; } = "{}";
    public int Priority { get; set; } = 1;
    public DateTime? LastRunAt { get; set; }
    public int ExecutionCount { get; set; }
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>Nhật ký cảnh báo & leo thang vi phạm SLA lịch hẹn.</summary>
public sealed class SlaEscalationLog
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RuleCode { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string EntityType { get; set; } = "Appointment";
    public string EntityCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string CurrentStatus { get; set; } = "";
    public int OverdueMinutes { get; set; }
    public int SlaThresholdMinutes { get; set; }
    public string EscalateToRole { get; set; } = "";
    public string ActionTaken { get; set; } = "";
    public string Status { get; set; } = "Escalated"; // Escalated | Acknowledged | Resolved
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ResolvedAt { get; set; }
}

/// <summary>Nhật ký kiểm toán gộp hồ sơ khách hàng trùng lặp (CRM Deduplication Audit).</summary>
public sealed class MergeAuditRecord
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long SurvivorId { get; set; }
    public string MergedIdsJson { get; set; } = "[]";
    public string FieldOverridesJson { get; set; } = "{}";
    public string RelinkedCountsJson { get; set; } = "{}";
    public string MergedBy { get; set; } = "";
    public DateTime MergedAtUtc { get; set; } = DateTime.UtcNow;
}
