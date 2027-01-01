using Microsoft.EntityFrameworkCore;
using MiniBooking.Models;

namespace MiniBooking.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<Dealer> Dealers => Set<Dealer>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<PortalBookingSubmission> PortalBookingSubmissions => Set<PortalBookingSubmission>();
    public DbSet<CareReminder> CareReminders => Set<CareReminder>();
    public DbSet<CareInteractionLog> CareInteractionLogs => Set<CareInteractionLog>();
    public DbSet<CareTemplate> CareTemplates => Set<CareTemplate>();
    public DbSet<Engineer> Engineers => Set<Engineer>();
    public DbSet<ServiceBay> ServiceBays => Set<ServiceBay>();
    public DbSet<ServiceAdvisor> ServiceAdvisors => Set<ServiceAdvisor>();
    public DbSet<ServiceCatalog> ServiceCatalogs => Set<ServiceCatalog>();
    public DbSet<CustomerVehicle> CustomerVehicles => Set<CustomerVehicle>();
    public DbSet<TechnicianShift> TechnicianShifts => Set<TechnicianShift>();
    public DbSet<CalendarBlock> CalendarBlocks => Set<CalendarBlock>();
    public DbSet<ReasonCode> ReasonCodes => Set<ReasonCode>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<BookingAuditLog> BookingAuditLogs => Set<BookingAuditLog>();
    public DbSet<BookingChannel> BookingChannels => Set<BookingChannel>();
    public DbSet<TestDriveVehicle> TestDriveVehicles => Set<TestDriveVehicle>();
    public DbSet<TestDriveBooking> TestDriveBookings => Set<TestDriveBooking>();
    public DbSet<ServiceRecallCampaign> ServiceRecallCampaigns => Set<ServiceRecallCampaign>();
    public DbSet<RecallBookingItem> RecallBookingItems => Set<RecallBookingItem>();
    public DbSet<NotificationQueueItem> NotificationQueueItems => Set<NotificationQueueItem>();
    public DbSet<RoutingForm> RoutingForms => Set<RoutingForm>();
    public DbSet<AgentAssignmentPool> AgentAssignmentPools => Set<AgentAssignmentPool>();
    public DbSet<NoShowRecovery> NoShowRecoveries => Set<NoShowRecovery>();
    public DbSet<AutomationRule> AutomationRules => Set<AutomationRule>();
    public DbSet<SlaEscalationLog> SlaEscalationLogs => Set<SlaEscalationLog>();
    public DbSet<MergeAuditRecord> MergeAuditRecords => Set<MergeAuditRecord>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        var portal = b.Entity<PortalBookingSubmission>();
        portal.ToTable("PortalBookingSubmissions");
        portal.HasKey(x => new { x.OrgId, x.NonceSha256 });
        portal.HasAlternateKey(x => new { x.OrgId, x.ProofSha256 });
        portal.Property(x => x.NonceSha256).HasMaxLength(64);
        portal.Property(x => x.ProofSha256).HasMaxLength(64);
        portal.Property(x => x.AppointmentCode).HasMaxLength(32);
        portal.Property(x => x.KeyDigest).IsRequired();
        portal.Property(x => x.IntentDigest).IsRequired();
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<Dealer>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Appointment>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Appointment>().HasIndex(x => new { x.OrgId, x.DealerCode, x.PreferredAt });
        b.Entity<Appointment>().Property(x => x.Status).HasConversion<int>();
        b.Entity<ServiceBay>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Engineer>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<ServiceAdvisor>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<ServiceCatalog>().HasIndex(x => new { x.OrgId, x.ServiceCode }).IsUnique();
        b.Entity<CustomerVehicle>().HasIndex(x => new { x.OrgId, x.CustomerCode }).IsUnique();
        b.Entity<CareTemplate>().HasIndex(x => new { x.OrgId, x.RuleCode }).IsUnique();
        b.Entity<CalendarBlock>().HasIndex(x => new { x.OrgId, x.BlockCode }).IsUnique();
        b.Entity<ReasonCode>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<WaitlistEntry>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<BookingChannel>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<TestDriveVehicle>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<TestDriveBooking>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<ServiceRecallCampaign>().HasIndex(x => new { x.OrgId, x.CampaignCode }).IsUnique();
        b.Entity<NotificationQueueItem>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<RoutingForm>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<AgentAssignmentPool>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<NoShowRecovery>().HasIndex(x => new { x.OrgId, x.RecoveryCode }).IsUnique();
        b.Entity<NoShowRecovery>().HasIndex(x => x.RescheduleToken).IsUnique();
        b.Entity<AutomationRule>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<SlaEscalationLog>().HasIndex(x => new { x.OrgId, x.EntityCode, x.RuleCode });
        b.Entity<MergeAuditRecord>().HasIndex(x => new { x.OrgId, x.SurvivorId, x.MergedAtUtc });
    }
}
