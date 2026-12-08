using Microsoft.EntityFrameworkCore;
using MiniBooking.Models;

namespace MiniBooking.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<Dealer> Dealers => Set<Dealer>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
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

    protected override void OnModelCreating(ModelBuilder b)
    {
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
    }
}
