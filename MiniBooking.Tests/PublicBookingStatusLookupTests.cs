using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniBooking.Data;
using MiniBooking.Models;
using MiniBooking.Services;
using Xunit;

namespace MiniBooking.Tests;

/// <summary>Real BookingService with SQLite in-memory and query_only enabled after synthetic seeding.</summary>
public sealed class PublicBookingStatusLookupTests : IDisposable
{
    private static readonly Guid OrgA = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid OrgB = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private const string Generic = "Không thể xác minh mã lịch hẹn và 4 số cuối điện thoại.";
    private readonly SqliteConnection conn = new("DataSource=:memory:");
    private readonly AppDbContext db;
    private readonly BookingService svc;
    private readonly int seeded;
    private readonly DateTime preferred = new(2031, 2, 3, 9, 0, 0);

    public PublicBookingStatusLookupTests()
    {
        conn.Open();
        db = new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();
        db.Appointments.AddRange(
            Record(OrgB, "SYN-UNIQUE", "SYN-PHONE-4321", "UNIQUE"),
            Record(OrgA, "SYN-DUP", "SYN-PHONE-4321", "FIRST"),
            Record(OrgB, "SYN-DUP", "SYN-PHONE-9876", "SECOND"),
            Record(OrgA, "SYN-SAME", "SYN-PHONE-4321", "SAME-A"),
            Record(OrgB, "SYN-SAME", "SYN-PHONE-4321", "SAME-B"),
            Record(OrgA, "SYN-CASE", "SYN-PHONE-4321", "CASE-A"),
            Record(OrgB, " syn-case ", "SYN-PHONE-9876", "CASE-B"),
            Record(OrgA, "SYN-ALIAS", "SYN-PHONE-4321", "ALIAS-A"),
            Record(OrgB, "syn-alias", "SYN-PHONE-9876", "ALIAS-B"),
            Record(OrgA, "SYN-SPACE", "SYN-PHONE-4321", "SPACE-A"),
            Record(OrgB, " SYN-SPACE ", "SYN-PHONE-9876", "SPACE-B"),
            Record(OrgA, "syn-lower-only", "SYN-PHONE-4321", "LOWER-ONLY"),
            Record(OrgA, " SYN-SPACE-ONLY ", "SYN-PHONE-4321", "SPACE-ONLY"),
            Record(OrgA, "SYN-\u00dc", "SYN-PHONE-4321", "UNICODE-ONLY"),
            Record(OrgA, "SYN-\u017f", "SYN-PHONE-4321", "UNICODE-FOLD"),
            Record(OrgA, "SYN-WITH SPACE", "SYN-PHONE-4321", "INNER-SPACE"),
            Record(OrgA, "AP2702030900001234", "SYN-PHONE-4321", "GENERATED"),
            Record(OrgA, "AP-WL-27020309000001", "SYN-PHONE-4321", "RECOVERY"),
            Record(OrgA, "SYN.IMPORT+123", "SYN-PHONE-4321", "ASCII-IMPORT"),
            Record(OrgA, "SYN-ZERO", "0000", "ZERO"),
            Record(OrgA, "SYN-SHORT", "123", "SHORT"));
        db.SaveChanges();
        seeded = db.Appointments.AsNoTracking().Count();
        db.ChangeTracker.Clear();
        // Existing public lookup accepts a verified booking even when its org is not
        // the browser's resolved org; only a globally unique code and correct suffix.
        svc = new(db, new TenantContext { OrgId = OrgA });
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA query_only=ON;";
        cmd.ExecuteNonQuery();
    }

    private Appointment Record(Guid org, string code, string phone, string tag) => new()
    {
        OrgId = org, Code = code, CustomerName = "SYN-NAME-" + tag, Phone = phone,
        Plate = "SYN-PLATE-" + tag, Vin = "SYN-NOT-RETURNED-" + tag,
        ServiceType = "SYN-SERVICE", PreferredAt = preferred, PlannedEndAt = preferred.AddHours(1),
        DealerCode = "SYN-DEALER", Engineer = "SYN-ENGINEER", BayCode = "SYN-BAY",
        AdvisorName = "SYN-ADVISOR", RoNo = "SYN-RO", EstimatedMinutes = 60,
        EstimatedCost = 137, Status = ApptStatus.Confirmed
    };

    private async Task<JsonElement> Status(string code, string? suffix)
    {
        var dto = await svc.StatusAsync(code, suffix);
        Assert.NotNull(dto);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA query_only;";
        Assert.Equal(1L, Convert.ToInt64(cmd.ExecuteScalar()));
        Assert.Empty(db.ChangeTracker.Entries<Appointment>());
        Assert.Equal(seeded, await db.Appointments.AsNoTracking().CountAsync());
        return JsonSerializer.SerializeToElement(dto, Web);
    }

    private static void AssertDenied(JsonElement result)
    {
        Assert.Equal(new[] { "error", "verified" },
            result.EnumerateObject().Select(p => p.Name).OrderBy(p => p, StringComparer.Ordinal).ToArray());
        Assert.False(result.GetProperty("verified").GetBoolean());
        Assert.Equal(Generic, result.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("43210")]
    [InlineData("4321\n")]
    [InlineData(" 4321")]
    [InlineData("4321 ")]
    [InlineData("４３２１")]
    [InlineData("٤٣٢١")]
    [InlineData("43a1")]
    [InlineData("0000")]
    public async Task MissingInvalidOrWrongSuffixReturnsOnlyGenericFailure(string? suffix)
        => AssertDenied(await Status("SYN-UNIQUE", suffix));

    [Theory]
    [InlineData("SYN-MISSING", "4321")]
    [InlineData("", "4321")]
    [InlineData("   ", "4321")]
    [InlineData("SYN-DUP", "4321")]
    [InlineData("SYN-DUP", "9876")]
    [InlineData("SYN-SAME", "4321")]
    [InlineData(" syn-case ", "4321")]
    [InlineData("SYN-CASE", "9876")]
    [InlineData("SYN-ALIAS", "4321")]
    [InlineData("syn-alias", "9876")]
    [InlineData("SYN-SPACE", "4321")]
    [InlineData(" syn-space ", "9876")]
    [InlineData("SYN-LOWER-ONLY", "4321")]
    [InlineData("syn-lower-only", "4321")]
    [InlineData("SYN-SPACE-ONLY", "4321")]
    [InlineData(" SYN-SPACE-ONLY ", "4321")]
    [InlineData("SYN-\u00dc", "4321")]
    [InlineData("SYN-\u017f", "4321")]
    [InlineData("SYN-WITH SPACE", "4321")]
    [InlineData("\tSYN-UNIQUE", "4321")]
    [InlineData("SYN-UNIQUE\n", "4321")]
    [InlineData("\u00a0SYN-UNIQUE", "4321")]
    [InlineData("SYN-UNIQUE\u00a0", "4321")]
    [InlineData("\uff33YN-UNIQUE", "4321")]
    [InlineData("SYN-SHORT", "0123")]
    public async Task UnknownBlankDuplicateAcrossOrgOrNormalizedCodeCannotDisclose(string code, string suffix)
        => AssertDenied(await Status(code, suffix));

    [Fact]
    public async Task UniqueVerifiedCrossOrgReturnsExactlyExistingDtoShape()
    {
        var r = await Status(" syn-unique ", "4321");
        var expected = new[] { "code", "verified", "customerName", "phoneMasked", "plate", "serviceType",
           "preferredAt", "plannedEndAt", "dealerCode", "status", "statusText", "engineer", "bayCode",
           "advisorName", "roNo", "estimatedMinutes", "estimatedCost" };
        Assert.Equal(expected.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            r.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.True(r.GetProperty("verified").GetBoolean());
        Assert.Equal("SYN-UNIQUE", r.GetProperty("code").GetString());
        Assert.Equal("SYN-NAME-UNIQUE", r.GetProperty("customerName").GetString());
        Assert.Equal("SYN-PLATE-UNIQUE", r.GetProperty("plate").GetString());
        Assert.Equal(new string('*', "SYN-PHONE-4321".Length - 4) + "4321", r.GetProperty("phoneMasked").GetString());
        Assert.Equal("Confirmed", r.GetProperty("status").GetString());
        Assert.Equal("SYN-SERVICE", r.GetProperty("serviceType").GetString());
        Assert.Equal(preferred, r.GetProperty("preferredAt").GetDateTime());
        Assert.Equal(137m, r.GetProperty("estimatedCost").GetDecimal());
    }

    [Theory]
    [InlineData(" ap2702030900001234 ", "AP2702030900001234")]
    [InlineData("ap-wl-27020309000001", "AP-WL-27020309000001")]
    [InlineData("syn.import+123", "SYN.IMPORT+123")]
    public async Task NativeGeneratedRecoveryAndPrintableAsciiImportedCodesRemainUsable(string entered, string expected)
    {
        var r = await Status(entered, "4321");
        Assert.True(r.GetProperty("verified").GetBoolean());
        Assert.Equal(expected, r.GetProperty("code").GetString());
    }

    [Fact]
    public async Task LeadingZeroSuffixIsNotConvertedToInteger()
    {
        var r = await Status("SYN-ZERO", "0000");
        Assert.True(r.GetProperty("verified").GetBoolean());
        Assert.Equal("0000", r.GetProperty("phoneMasked").GetString());
    }

    public void Dispose() { db.Dispose(); conn.Dispose(); }
}
