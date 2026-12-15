using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using EquipmentBorrowing.Domain;
using EquipmentBorrowing.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace EquipmentBorrowing.Api.Tests.Fixtures;

public sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _utcNow;
    private readonly TimeZoneInfo _localZone;

    public FixedTimeProvider(DateTime localDate, TimeSpan offset)
    {
        _localZone = TimeZoneInfo.CreateCustomTimeZone("Lab6FixedZone", offset, "Lab6", "Lab6");
        var localDto = new DateTimeOffset(localDate.Year, localDate.Month, localDate.Day, 9, 0, 0, offset);
        _utcNow = localDto.ToUniversalTime();
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;
    public override TimeZoneInfo LocalTimeZone => _localZone;
}

public sealed record SeededFixtureIds(
    int S1Id, int S2Id, int S3Id, int S4Id,
    int E1Id, int E2Id, int E3Id, int E4Id, int E5Id, int E6Id, int E7Id,
    int B1Id, int B3Id, int B4Id, int B5Id);

public sealed record DatabaseSnapshot(
    int StudentCount,
    int EquipmentCount,
    int BorrowingCount,
    int ActiveBorrowingCount);

public sealed class Lab6ApiFactory : WebApplicationFactory<Program>
{
    public static readonly DateTime FixedDateD = new(2026, 12, 16);
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ConnectionString { get; }

    public Lab6ApiFactory()
    {
        ConnectionString = Environment.GetEnvironmentVariable("EQUIPMENT_BORROWING_CONNECTION")
            ?? throw new InvalidOperationException(
                "Set EQUIPMENT_BORROWING_CONNECTION to the disposable equipment_borrowing_lab6_test PostgreSQL database before running Lab 6 tests.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedDateD, TimeSpan.FromHours(8)));
        });
    }

    public EquipmentBorrowingDbContext CreateFreshDbContext()
    {
        var options = new DbContextOptionsBuilder<EquipmentBorrowingDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new EquipmentBorrowingDbContext(options);
    }

    public async Task<NpgsqlConnection> OpenFreshNpgsqlConnectionAsync()
    {
        var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    public async Task<DatabaseSnapshot> CaptureFreshSnapshotAsync()
    {
        await using var db = CreateFreshDbContext();
        return new DatabaseSnapshot(
            StudentCount: await db.Students.AsNoTracking().CountAsync(),
            EquipmentCount: await db.Equipment.AsNoTracking().CountAsync(),
            BorrowingCount: await db.Borrowings.AsNoTracking().CountAsync(),
            ActiveBorrowingCount: await db.Borrowings.AsNoTracking().CountAsync(b => b.Status == BorrowingStatus.Active));
    }

    /// <summary>
    /// Resets PostgreSQL tables independently and seeds S1-S4 and E1-E7 relative to D = 2026-12-16.
    /// Resolves IDs back through the live REST API.
    /// </summary>
    public async Task<SeededFixtureIds> ResetAndSeedAsync(HttpClient client)
    {
        await using (var db = CreateFreshDbContext())
        {
            await db.Database.MigrateAsync();
            await db.Database.ExecuteSqlRawAsync(
                """TRUNCATE TABLE "Borrowings", "Equipment", "Students" RESTART IDENTITY CASCADE;""");

            var s1 = new Student("ST-100", "Ada", "ada@campus.edu");
            var s2 = new Student("ST-200", "Ben", "ben@campus.edu");
            s2.RestrictBorrowing();
            var s3 = new Student("ST-300", "Cara", "cara@campus.edu");
            var s4 = new Student("ST-400", "Dani", "dani@campus.edu");

            db.Students.AddRange(s1, s2, s3, s4);

            var e1 = new Equipment("EQ-001", "Camera", "DSLR Camera Kit");
            e1.MarkBorrowed();
            var e2 = new Equipment("EQ-002", "Laptop", "Developer Laptop");
            var e3 = new Equipment("EQ-003", "Projector", "HDMI Projector");
            var e4 = new Equipment("EQ-004", "Tablet", "Drawing Tablet");
            e4.MarkBorrowed();
            var e5 = new Equipment("EQ-005", "Microphone", "USB Condenser Mic");
            e5.MarkBorrowed();
            var e6 = new Equipment("EQ-006", "Tripod", "Heavy-Duty Tripod");
            var e7 = new Equipment("EQ-007", "Speaker", "Portable PA Speaker");

            db.Equipment.AddRange(e1, e2, e3, e4, e5, e6, e7);
            await db.SaveChangesAsync();

            var d = FixedDateD;
            var b1 = new Borrowing(s1.Id, e1.Id, d.AddDays(-9), d.AddDays(-1));
            var b3 = new Borrowing(s1.Id, e3.Id, d.AddDays(-8), d.AddDays(2));
            b3.MarkReturned(d.AddDays(-2));
            var b4 = new Borrowing(s3.Id, e4.Id, d.AddDays(-7), d.AddDays(2));
            var b5 = new Borrowing(s3.Id, e5.Id, d.AddDays(-7), d.AddDays(2));

            db.Borrowings.AddRange(b1, b3, b4, b5);
            await db.SaveChangesAsync();
        }

        // Resolve IDs from the live REST API as required by the test suite
        var students = await client.GetFromJsonAsync<List<StudentApiDto>>("/api/v1/students", JsonOptions)
            ?? throw new InvalidOperationException("Failed to resolve seeded students from API.");
        var equipment = await client.GetFromJsonAsync<List<EquipmentApiDto>>("/api/v1/equipment", JsonOptions)
            ?? throw new InvalidOperationException("Failed to resolve seeded equipment from API.");
        var borrowings = await client.GetFromJsonAsync<List<BorrowingApiDto>>("/api/v1/borrowings?status=All", JsonOptions)
            ?? throw new InvalidOperationException("Failed to resolve seeded borrowings from API.");

        int S(string code) => students.Single(x => x.StudentNumber == code).Id;
        int E(string code) => equipment.Single(x => x.EquipmentCode == code).Id;
        int B(string eqCode) => borrowings.Single(x => x.EquipmentCode == eqCode).Id;

        return new SeededFixtureIds(
            S1Id: S("ST-100"), S2Id: S("ST-200"), S3Id: S("ST-300"), S4Id: S("ST-400"),
            E1Id: E("EQ-001"), E2Id: E("EQ-002"), E3Id: E("EQ-003"), E4Id: E("EQ-004"),
            E5Id: E("EQ-005"), E6Id: E("EQ-006"), E7Id: E("EQ-007"),
            B1Id: B("EQ-001"), B3Id: B("EQ-003"), B4Id: B("EQ-004"), B5Id: B("EQ-005"));
    }
}

public sealed record StudentApiDto(int Id, string StudentNumber, string FullName, string? Contact, bool IsEligible);
public sealed record EquipmentApiDto(int Id, string EquipmentCode, string Name, string? Description, bool IsAvailable);
public sealed record BorrowingApiDto(
    int Id,
    int StudentId,
    string? StudentNumber,
    string? StudentName,
    int EquipmentId,
    string? EquipmentCode,
    string? EquipmentName,
    DateOnly BorrowedDate,
    DateOnly ExpectedReturnDate,
    DateOnly? ReturnedDate,
    string Status);
public sealed record CheckoutApiDto(List<BorrowingApiDto> Borrowings);
public sealed record ApiErrorDto(string Code, string Message);