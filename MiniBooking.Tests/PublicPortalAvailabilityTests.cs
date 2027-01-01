using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

// Only synthetic in-memory rows. Read cases set SQLite query_only after setup; write cases are isolated.
public sealed class PublicPortalAvailabilityTests : IDisposable
{
    private static readonly Guid Org = Guid.Parse("44444444-4444-4444-8444-444444444444");
    private static readonly Guid OtherOrg = Guid.Parse("55555555-5555-4555-8555-555555555555");
    private const string DealerCode = "SYN-DEALER", ServiceCode = "SYN-SVC", ServiceName = "SYN SERVICE", BayType = "SYN-TYPE";
    private readonly DateTime day = DateTime.Today.AddDays(5);
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly AppDbContext db;
    private readonly BookingService svc;
    private readonly Dealer dealer;
    private readonly ServiceCatalog service;
    private string Date => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public PublicPortalAvailabilityTests()
    {
        connection.Open(); db = new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options); db.Database.EnsureCreated();
        svc = new(db, new TenantContext { OrgId = Org });
        dealer = new Dealer { OrgId=Org, Code=DealerCode, Name="SYN-DEALER-NAME", Active=true, OpenTime="07:30", CloseTime="17:30" };
        service = new ServiceCatalog { OrgId=Org, ServiceCode=ServiceCode, Name=ServiceName, Active=true, RequiredBayType=BayType, StdDurationMinutes=60, BufferMinutes=15, EstimatedTotalCost=137 };
        db.AddRange(dealer,service,new Org { Id=Org, Name="SYN-ORG-A", ApiKey="SYN-KEY-A" },new Org { Id=OtherOrg, Name="SYN-ORG-B", ApiKey="SYN-KEY-B" },new Org { Id=TenantContext.DefaultOrgId, Name="SYN-DEFAULT-ORG", ApiKey="SYN-DEFAULT-KEY" }); db.SaveChanges();
    }
    private void Bay(string code, int capacity=1, string? type=null, bool active=true, string status="Ready", string? support=null, string? dealerCode=null, Guid? org=null)
        => db.ServiceBays.Add(new ServiceBay { OrgId=org??Org, Code=code, Name=code, DealerCode=dealerCode??DealerCode, BayType=type??BayType, CapacityPerSlot=capacity, Active=active, MaintenanceStatus=status, SupportedServiceCodes=support });
    private void Appointment(string code, DateTime start, DateTime? end, string? bay=null, ApptStatus status=ApptStatus.Confirmed, Guid? org=null, string? dealerCode=null)
        => db.Appointments.Add(new Appointment { OrgId=org??Org, Code=code, DealerCode=dealerCode??DealerCode, BayCode=bay, PreferredAt=start, PlannedEndAt=end, Status=status, EstimatedMinutes=60, BufferMinutes=15, CustomerName="SYN-NO-DISCLOSURE", Phone="SYN-NO-DISCLOSURE" });
    private void Block(string code, DateTime start, DateTime end, string? bay=null, string scope="Toàn xưởng", bool active=true, Guid? org=null)
        => db.CalendarBlocks.Add(new CalendarBlock { OrgId=org??Org, BlockCode=code, DealerCode=DealerCode, BlockScope=scope, BayCode=bay, StartDateTime=start, EndDateTime=end, Active=active });
    private void SeedReadOnly() { db.SaveChanges(); db.ChangeTracker.Clear(); using var c=connection.CreateCommand(); c.CommandText="PRAGMA query_only=ON;"; c.ExecuteNonQuery(); }
    private async Task<PortalSlotAvailability> Read(string? date=null, string? dealerCode=DealerCode, string? serviceCode=ServiceCode)
    {
        var before=await db.Appointments.AsNoTracking().CountAsync(); var result=await svc.PortalSlotsAsync(date??Date,dealerCode,serviceCode);
        using var c=connection.CreateCommand(); c.CommandText="PRAGMA query_only;"; Assert.Equal(1L,Convert.ToInt64(c.ExecuteScalar()));
        Assert.Empty(db.ChangeTracker.Entries()); Assert.Equal(before,await db.Appointments.AsNoTracking().CountAsync());
        Assert.DoesNotContain("SYN-NO-DISCLOSURE",JsonSerializer.Serialize(result)); return result;
    }
    private static PortalSlotHour Hour(PortalSlotAvailability r,string hour)=>Assert.Single(r.Hours,h=>h.Hour==hour);
    private static void NoCapacity(PortalSlotAvailability r) { Assert.Equal("ready",r.State); Assert.Equal(0,r.TotalCapacityPerSlot); Assert.Equal(10,r.Hours.Count); Assert.All(r.Hours,h=>{Assert.Equal(0,h.Capacity);Assert.Equal(0,h.Available);}); }
    private static void Unavailable(PortalSlotAvailability r) { Assert.Equal("unavailable",r.State);Assert.Equal(0,r.TotalCapacityPerSlot);Assert.Empty(r.Hours); }

    [Theory]
    [InlineData("none")] [InlineData("zero")] [InlineData("negative")] [InlineData("inactive")] [InlineData("maintenance")] [InlineData("other-type")] [InlineData("other-dealer")] [InlineData("other-org")] [InlineData("wrong-supported-service")]
    public async Task IneligibleOrZeroCapacityNeverInventsSlot(string test)
    {
        if(test!="none") Bay("B",capacity:test=="zero"?0:test=="negative"?-2:1,active:test!="inactive",status:test=="maintenance"?"Maintenance":"Ready",type:test=="other-type"?"OTHER":null,dealerCode:test=="other-dealer"?"OTHER":null,org:test=="other-org"?OtherOrg:null,support:test=="wrong-supported-service"?"SYN-OTHER,SYN-SVC-X":null);
        SeedReadOnly(); NoCapacity(await Read());
    }
    [Theory]
    [InlineData("unknown-dealer")] [InlineData("unknown-service")] [InlineData("inactive-dealer")] [InlineData("inactive-service")] [InlineData("invalid-date")] [InlineData("bad-open")] [InlineData("bad-close")] [InlineData("bad-duration")] [InlineData("bad-buffer")] [InlineData("missing-type")] [InlineData("past")]
    public async Task UnknownOrMalformedNativeInputsHoldWithoutFallback(string test)
    {
        Bay("B"); if(test=="inactive-dealer")dealer.Active=false; if(test=="inactive-service")service.Active=false;
        if(test=="bad-open")dealer.OpenTime="bad";if(test=="bad-close")dealer.CloseTime="07:00";if(test=="bad-duration")service.StdDurationMinutes=0;if(test=="bad-buffer")service.BufferMinutes=-1;if(test=="missing-type")service.RequiredBayType="";
        SeedReadOnly(); Unavailable(await Read(test=="invalid-date"?"2031-02-30":test=="past"?day.AddDays(-20).ToString("yyyy-MM-dd"):Date,test=="unknown-dealer"?"OTHER":DealerCode,test=="unknown-service"?"OTHER":ServiceCode));
    }
    [Fact]
    public async Task ExactSupportedCsvAndPositiveMatchingCapacity()
    {
        Bay("A",2,support:"SYN-OTHER, SYN-SVC");Bay("B",1,support:"SYN-SVC-X");Bay("C",1,support:"syn-svc");Bay("D",1);
        SeedReadOnly();var r=await Read();Assert.Equal(Date,r.Date);Assert.Equal(DealerCode,r.Dealer);Assert.Equal(ServiceCode,r.ServiceCode);Assert.Equal(ServiceName,r.ServiceName);Assert.Equal(BayType,r.RequiredBayType);Assert.Equal(3,r.TotalCapacityPerSlot);Assert.Equal(3,Hour(r,"09:00").Available);
    }
    [Fact]
    public async Task ServiceDurationMustFitActualOpeningAndClosing()
    {
        dealer.OpenTime="08:30";dealer.CloseTime="10:30";Bay("A");SeedReadOnly();var r=await Read();Assert.Equal(0,Hour(r,"08:00").Available);Assert.Equal(1,Hour(r,"09:00").Available);Assert.Equal(0,Hour(r,"10:00").Available);Assert.Equal(0,Hour(r,"17:00").Available);
    }
    [Fact]
    public async Task ExactActiveCalendarBlocksAndOtherOrgAreRespected()
    {
        Bay("A",2);Bay("B",1);Block("ALL",day.AddHours(9),day.AddHours(10));Block("BAY",day.AddHours(11),day.AddHours(12),"A","Theo khoang");Block("INACTIVE",day.AddHours(14),day.AddHours(15),active:false);Block("OTHER",day.AddHours(14),day.AddHours(15),org:OtherOrg);
        SeedReadOnly();var r=await Read();Assert.Equal(0,Hour(r,"09:00").Available);Assert.Equal(1,Hour(r,"11:00").Available);Assert.Equal(3,Hour(r,"14:00").Available);
    }
    [Fact]
    public async Task CrossDayAndUnassignedDemandHoldWhileCancelledAndOtherOrgDoNot()
    {
        Bay("A",2);Bay("B",1);Appointment("CROSS",day.AddDays(-1).AddHours(23),day.AddHours(9.5),"A");Appointment("UNASSIGNED",day.AddHours(9),day.AddHours(10));Appointment("CANCEL",day.AddHours(9),day.AddHours(10),"B",ApptStatus.Cancelled);Appointment("OTHER",day.AddHours(9),day.AddHours(10),"B",org:OtherOrg);Appointment("OTHER-DEALER",day.AddHours(9),day.AddHours(10),"B",dealerCode:"OTHER");
        SeedReadOnly();var r=await Read();Assert.Equal(1,Hour(r,"09:00").Available);Assert.Equal(2,Hour(r,"09:00").Booked);Assert.Equal(3,Hour(r,"11:00").Available);
    }
    private BookDto Draft()=>new("SYN CUSTOMER","SYN-PHONE-0042",null,null,ServiceName,DateTime.SpecifyKind(day.AddHours(9),DateTimeKind.Unspecified),DealerCode,null,ServiceCode:ServiceCode,ChannelCode:"Portal",ConsentAccepted:true,PortalConsentConfirmed:true);
    private static JsonElement Json(object value)=>JsonSerializer.SerializeToElement(value,new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private static void Denied(JsonElement result) { Assert.False(result.GetProperty("accepted").GetBoolean());Assert.Equal("availability-recheck",result.GetProperty("reason").GetString());Assert.False(result.TryGetProperty("code",out _)); }
    [Fact]
    public async Task SyntheticConfirmedRequestPersistsRequestedOnceThenRecheckRejectsFull()
    {
        Bay("A");db.SaveChanges();db.ChangeTracker.Clear();var draft=Draft();
        var result=Json(await svc.BookPortalAsync(draft));Assert.Equal("Requested",result.GetProperty("status").GetString());Assert.Matches("^AP[0-9]{16}$",result.GetProperty("code").GetString()!);Assert.Equal(draft.PreferredAt,result.GetProperty("preferredAt").GetDateTime());
        var saved=Assert.Single(await db.Appointments.AsNoTracking().ToListAsync());Assert.Equal(Org,saved.OrgId);Assert.Equal(DealerCode,saved.DealerCode);Assert.Equal(ServiceCode,saved.ServiceCode);Assert.Equal(ServiceName,saved.ServiceType);Assert.Equal(ApptStatus.Requested,saved.Status);Assert.Null(saved.BayCode);Assert.Equal("Portal",saved.ChannelCode);Assert.True(saved.ConsentAccepted);Assert.Single(await db.BookingAuditLogs.AsNoTracking().ToListAsync());
        Denied(Json(await svc.BookPortalAsync(draft)));Assert.Equal(1,await db.Appointments.AsNoTracking().CountAsync());Assert.Equal(1,await db.BookingAuditLogs.AsNoTracking().CountAsync());
    }
    [Theory]
    [InlineData("consent")] [InlineData("omitted-explicit-consent")] [InlineData("false-explicit-consent")] [InlineData("hidden-odometer")] [InlineData("mixed-dealer")] [InlineData("wrong-name")] [InlineData("wrong-channel")] [InlineData("other-dealer")] [InlineData("other-service")] [InlineData("nonhour")] [InlineData("utc")] [InlineData("overpost-cost")] [InlineData("overpost-duration")] [InlineData("overpost-bay")] [InlineData("blank-phone")] [InlineData("blocked")]
    public async Task InvalidOrUnavailableCapturedRequestDoesNotWrite(string test)
    {
        Bay("A");if(test=="blocked")Block("BLOCK",day.AddHours(8),day.AddHours(11));db.SaveChanges();db.ChangeTracker.Clear();var draft=Draft();
        draft=test switch { "consent"=>draft with{ConsentAccepted=false},"omitted-explicit-consent"=>draft with{PortalConsentConfirmed=null},"false-explicit-consent"=>draft with{PortalConsentConfirmed=false},"hidden-odometer"=>draft with{OdometerAtBooking=123},"mixed-dealer"=>draft with{DealerCode="syn-dealer"},"wrong-name"=>draft with{ServiceType="OTHER"},"wrong-channel"=>draft with{ChannelCode="Hotline"},"other-dealer"=>draft with{DealerCode="OTHER"},"other-service"=>draft with{ServiceCode="OTHER"},"nonhour"=>draft with{PreferredAt=draft.PreferredAt.AddMinutes(30)},"utc"=>draft with{PreferredAt=DateTime.SpecifyKind(draft.PreferredAt,DateTimeKind.Utc)},"overpost-cost"=>draft with{EstimatedCost=1},"overpost-duration"=>draft with{EstimatedMinutes=1},"overpost-bay"=>draft with{BayCode="A"},"blank-phone"=>draft with{Phone=""},_=>draft };
        Denied(Json(await svc.BookPortalAsync(draft)));Assert.Equal(0,await db.Appointments.AsNoTracking().CountAsync());Assert.Equal(0,await db.BookingAuditLogs.AsNoTracking().CountAsync());
    }
    [Theory]
    [InlineData("block")] [InlineData("appointment")]
    public async Task MalformedSameDayIntervalCannotAdvertiseFreeCapacity(string kind)
    {
        Bay("A");
        if(kind=="block")Block("REVERSED",day.AddHours(9),day.AddDays(-1));
        else Appointment("REVERSED",day.AddHours(9),day.AddDays(-1),"A");
        SeedReadOnly();Unavailable(await Read());
    }
    [Fact]
    public async Task MixedCaseDealerCannotBeSilentlyRemappedByLegacyUppercase()
    {
        db.Dealers.Add(new Dealer { OrgId=Org,Code="Syn-Mixed",Name="SYN MIXED",Active=true,OpenTime="07:30",CloseTime="17:30" });
        Bay("MIXED",dealerCode:"Syn-Mixed");SeedReadOnly();Unavailable(await Read(dealerCode:"Syn-Mixed"));
    }
    [Theory]
    [InlineData("SYN-KEY-A",1,"A",true)] [InlineData("SYN-KEY-B",1,"B",true)] [InlineData("SYN-DEFAULT-KEY",1,"DEFAULT",true)]
    [InlineData("UNKNOWN",1,"DEFAULT",false)] [InlineData("SYN-KEY-A",1,"B",false)] [InlineData("SYN-KEY-A",1,"DEFAULT",false)]
    [InlineData("syn-key-a",1,"A",false)] [InlineData(" SYN-KEY-A ",1,"A",false)] [InlineData("SYN-KEY-A",2,"A",false)]
    [InlineData(null,0,"DEFAULT",false)] [InlineData("SYN-KEY-A",1,"EMPTY",false)]
    public async Task ExactExplicitKeyMustResolveSameEffectiveOrg(string? key,int count,string scope,bool expected)
    {
        SeedReadOnly();var tenant=new TenantContext{OrgId=scope=="A"?Org:scope=="B"?OtherOrg:scope=="DEFAULT"?TenantContext.DefaultOrgId:Guid.Empty};
        Assert.Equal(expected,await PortalReadScope.MatchesAsync(db,tenant,key,count));Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task LegacySlotCallerWithoutServiceRemainsUnchanged()
    {
        SeedReadOnly();var result=Json(await svc.SlotsAsync(Date,DealerCode));Assert.Equal(1,result.GetProperty("totalCapacityPerSlot").GetInt32()); // documented legacy, not Portal availability
        NoCapacity(await Read());
    }
    public void Dispose(){db.Dispose();connection.Dispose();}
}
