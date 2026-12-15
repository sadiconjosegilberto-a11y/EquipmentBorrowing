using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EquipmentBorrowing.Api.Tests.Fixtures;
using EquipmentBorrowing.Desktop.Services;
using EquipmentBorrowing.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EquipmentBorrowing.Api.Tests;

[Collection("Lab6PostgresSequential")]
public sealed class EdgeAndRecoveryTests
{
    private readonly Lab6ApiFactory _factory;
    private readonly HttpClient _client;

    public EdgeAndRecoveryTests(Lab6ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TC6_E01_Normalized_Uniqueness_Rejects_Case_Whitespace_Variants_And_Direct_Sql_Duplicates()
    {
        await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();

        // API duplicate student number with leading/trailing spaces & lowercase
        var dupStudent = await _client.PostAsJsonAsync("/api/v1/students", new
        {
            studentNumber = "  st-100  ",
            fullName = "Duplicate Ada",
            contact = (string?)null
        });
        Assert.Equal(HttpStatusCode.Conflict, dupStudent.StatusCode);

        // API duplicate equipment code with whitespace & lowercase
        var dupEquip = await _client.PostAsJsonAsync("/api/v1/equipment", new
        {
            equipmentCode = "  eq-001 ",
            name = "Duplicate Camera",
            description = (string?)null
        });
        Assert.Equal(HttpStatusCode.Conflict, dupEquip.StatusCode);

        // Direct PostgreSQL unique index rejection (SQLSTATE 23505)
        await using var conn = await _factory.OpenFreshNpgsqlConnectionAsync();
        await using var cmdStudent = new NpgsqlCommand(
            """INSERT INTO "Students" ("StudentNumber", "NormalizedStudentNumber", "Name", "IsAllowedToBorrow") VALUES ('st-100', 'ST-100', 'Bypass', TRUE);""",
            conn);
        var studentPgEx = await Assert.ThrowsAsync<PostgresException>(() => cmdStudent.ExecuteNonQueryAsync());
        Assert.Equal("23505", studentPgEx.SqlState);

        await using var cmdEquip = new NpgsqlCommand(
            """INSERT INTO "Equipment" ("Identifier", "NormalizedIdentifier", "Name", "IsAvailable") VALUES ('eq-001', 'EQ-001', 'Bypass', TRUE);""",
            conn);
        var equipPgEx = await Assert.ThrowsAsync<PostgresException>(() => cmdEquip.ExecuteNonQueryAsync());
        Assert.Equal("23505", equipPgEx.SqlState);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task TC6_E02_Limit_Boundaries_Enforce_Exact_Three_Active_Items_With_Independent_Resets()
    {
        var due = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD.AddDays(2));

        // Subcase 1: S3 has 2 active (E4, E5) + 1 single item (E2) = 3 active -> 201 Created
        var ids1 = await _factory.ResetAndSeedAsync(_client);
        var sub1 = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids1.S3Id,
            equipmentId = ids1.E2Id,
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Created, sub1.StatusCode);
        await using (var db1 = _factory.CreateFreshDbContext())
        {
            Assert.Equal(3, await db1.Borrowings.AsNoTracking().CountAsync(b => b.StudentId == ids1.S3Id && b.Status == BorrowingStatus.Active));
            Assert.False((await db1.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids1.E2Id)).IsAvailable);
        }

        // Subcase 2: Reset -> S1 has 1 active (E1) + 2 multi items (E2, E6) = 3 active -> 201 Created
        var ids2 = await _factory.ResetAndSeedAsync(_client);
        var sub2 = await _client.PostAsJsonAsync("/api/v1/checkout-requests", new
        {
            studentId = ids2.S1Id,
            equipmentIds = new[] { ids2.E2Id, ids2.E6Id },
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Created, sub2.StatusCode);
        await using (var db2 = _factory.CreateFreshDbContext())
        {
            Assert.Equal(3, await db2.Borrowings.AsNoTracking().CountAsync(b => b.StudentId == ids2.S1Id && b.Status == BorrowingStatus.Active));
            Assert.False((await db2.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids2.E2Id)).IsAvailable);
            Assert.False((await db2.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids2.E6Id)).IsAvailable);
        }

        // Subcase 3: Reset -> S3 has 2 active (E4, E5) + 2 multi items (E2, E6) = 4 active -> 409 Conflict, 0 partial writes
        var ids3 = await _factory.ResetAndSeedAsync(_client);
        var sub3 = await _client.PostAsJsonAsync("/api/v1/checkout-requests", new
        {
            studentId = ids3.S3Id,
            equipmentIds = new[] { ids3.E2Id, ids3.E6Id },
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Conflict, sub3.StatusCode);
        await using (var db3 = _factory.CreateFreshDbContext())
        {
            Assert.Equal(2, await db3.Borrowings.AsNoTracking().CountAsync(b => b.StudentId == ids3.S3Id && b.Status == BorrowingStatus.Active));
            Assert.True((await db3.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids3.E2Id)).IsAvailable);
            Assert.True((await db3.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids3.E6Id)).IsAvailable);
        }
    }

    [Fact]
    public async Task TC6_E03_Protocol_Errors_Return_400_404_405_409_Without_Database_Changes()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();
        var d = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD);

        // 400: Malformed JSON
        var badJson = await _client.PostAsync("/api/v1/borrowings", new StringContent("{ invalid-json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, badJson.StatusCode);

        // 400: Invalid date (today D, not > D) & invalid query status
        var sameDayDue = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids.S4Id,
            equipmentId = ids.E2Id,
            expectedReturnDate = d
        });
        Assert.Equal(HttpStatusCode.BadRequest, sameDayDue.StatusCode);

        var badStatusQuery = await _client.GetAsync("/api/v1/borrowings?status=BogusStatus");
        Assert.Equal(HttpStatusCode.BadRequest, badStatusQuery.StatusCode);

        // 404: Missing resource and unknown route
        var missingBorrowing = await _client.GetAsync("/api/v1/borrowings/99999");
        Assert.Equal(HttpStatusCode.NotFound, missingBorrowing.StatusCode);

        var unknownRoute = await _client.GetAsync("/api/v1/unknown-endpoint");
        Assert.Equal(HttpStatusCode.NotFound, unknownRoute.StatusCode);

        // 405: Unsupported HTTP method on known route
        var wrongMethod = await _client.DeleteAsync($"/api/v1/borrowings/{ids.B1Id}");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, wrongMethod.StatusCode);

        // 409: Business conflict (restricted student S2 borrowing E2)
        var restrictedConflict = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids.S2Id,
            equipmentId = ids.E2Id,
            expectedReturnDate = d.AddDays(2)
        });
        Assert.Equal(HttpStatusCode.Conflict, restrictedConflict.StatusCode);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task TC6_E04_Postgres_Rollback_Reverts_Multi_Item_Writes_On_PreCommit_Fault()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();
        var due = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD.AddDays(2));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout-requests")
        {
            Content = JsonContent.Create(new
            {
                studentId = ids.S4Id,
                equipmentIds = new[] { ids.E2Id, ids.E6Id },
                expectedReturnDate = due
            })
        };
        request.Headers.Add("X-Test-Fault", "before-commit");

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiErrorDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(error);
        Assert.Equal("DATABASE_ERROR", error.Code);

        // Dispose context and verify independent fresh PostgreSQL readback shows zero partial changes
        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);

        await using var freshDb = _factory.CreateFreshDbContext();
        Assert.Empty(await freshDb.Borrowings.AsNoTracking().Where(b => b.StudentId == ids.S4Id).ToListAsync());
        Assert.True((await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E2Id)).IsAvailable);
        Assert.True((await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E6Id)).IsAvailable);
    }

    [Fact]
    public async Task TC6_E05_Stale_And_Conflicting_Active_Item_Rejected_By_Api_And_Postgres_Filtered_Index()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var due = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD.AddDays(2));

        // 1. E2 is initially available; S1 issues E2 first -> 201 Created
        var firstIssue = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids.S1Id,
            equipmentId = ids.E2Id,
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Created, firstIssue.StatusCode);

        // 2. Stale request by S4 trying to checkout E2 + E6 -> 409 Conflict, E6 remains untouched/available
        var staleMulti = await _client.PostAsJsonAsync("/api/v1/checkout-requests", new
        {
            studentId = ids.S4Id,
            equipmentIds = new[] { ids.E2Id, ids.E6Id },
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Conflict, staleMulti.StatusCode);

        await using (var freshDb = _factory.CreateFreshDbContext())
        {
            Assert.Equal(1, await freshDb.Borrowings.AsNoTracking().CountAsync(b => b.EquipmentId == ids.E2Id && b.Status == BorrowingStatus.Active));
            Assert.True((await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E6Id)).IsAvailable);
        }

        // 3. Direct SQL attempt to insert a second active borrowing for E2 -> rejected by filtered unique index (23505)
        await using var conn = await _factory.OpenFreshNpgsqlConnectionAsync();
        await using var cmd = new NpgsqlCommand(
            $"""INSERT INTO "Borrowings" ("StudentId", "EquipmentId", "DateBorrowed", "ExpectedReturnDate", "Status") VALUES ({ids.S4Id}, {ids.E2Id}, '2026-12-16', '2026-12-18', 'Active');""",
            conn);
        var pgEx = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Equal("23505", pgEx.SqlState);
    }

    [Fact]
    public async Task TC6_E06_Optional_Fields_Clear_To_Null_And_Protected_IsAvailable_Cannot_Be_Overwritten()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);

        // Clear optional student Contact -> null
        var clearStudentContact = await _client.PutAsJsonAsync($"/api/v1/students/{ids.S1Id}", new
        {
            studentNumber = "ST-100",
            fullName = "Ada",
            contact = ""
        });
        Assert.Equal(HttpStatusCode.OK, clearStudentContact.StatusCode);
        var studentDto = await clearStudentContact.Content.ReadFromJsonAsync<StudentApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(studentDto);
        Assert.Null(studentDto.Contact);

        // Clear optional equipment Description -> null
        var clearEquipDesc = await _client.PutAsJsonAsync($"/api/v1/equipment/{ids.E2Id}", new
        {
            equipmentCode = "EQ-002",
            name = "Laptop",
            description = ""
        });
        Assert.Equal(HttpStatusCode.OK, clearEquipDesc.StatusCode);
        var equipDto = await clearEquipDesc.Content.ReadFromJsonAsync<EquipmentApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(equipDto);
        Assert.Null(equipDto.Description);

        // Attempt to overwrite protected isAvailable on borrowed E1 -> 400 BadRequest, E1 remains unavailable
        var attemptOverride = await _client.PutAsJsonAsync($"/api/v1/equipment/{ids.E1Id}", new
        {
            equipmentCode = "EQ-001",
            name = "Camera",
            description = "Camera",
            isAvailable = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, attemptOverride.StatusCode);

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbStudent = await freshDb.Students.AsNoTracking().SingleAsync(s => s.Id == ids.S1Id);
        Assert.Null(dbStudent.ContactInfo);

        var dbE1 = await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E1Id);
        Assert.False(dbE1.IsAvailable);
    }

    [Fact]
    public async Task TC6_E07_Transport_Failures_Server_500_And_Unknown_Commit_Outcome_Handled_Without_AutoRetry()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var due = Lab6ApiFactory.FixedDateD.AddDays(2);

        // E07a: Controlled HTTP test double simulating unreachable API (no HTTP response)
        var unreachableHandler = new CountingFaultHandler(_ =>
            throw new HttpRequestException(
                HttpRequestError.ConnectionError,
                "Connection refused",
                new SocketException((int)SocketError.ConnectionRefused)));
        using var unreachableHttp = new HttpClient(unreachableHandler) { BaseAddress = new Uri("http://localhost:59998") };
        var unreachableClient = new EquipmentBorrowingApiClient(unreachableHttp);

        var e07aEx = await Assert.ThrowsAsync<ApiClientException>(() => unreachableClient.GetEquipmentAsync());
        Assert.True(e07aEx.IsUnreachable);
        Assert.Null(e07aEx.StatusCode);
        Assert.Equal(1, unreachableHandler.CallCount);

        // E07b: Reachable API returning controlled HTTP 500 via EquipmentBorrowingApiClient
        using var server500Http = _factory.CreateClient();
        server500Http.DefaultRequestHeaders.Add("X-Test-Fault", "before-commit");
        var server500Client = new EquipmentBorrowingApiClient(server500Http);

        var e07bResult = await server500Client.CreateCheckoutAsync(ids.S4Id, new[] { ids.E2Id, ids.E6Id }, due);
        Assert.False(e07bResult.Success);
        Assert.False(e07bResult.IsUnreachable);
        Assert.False(e07bResult.IsUnknownOutcome);
        Assert.StartsWith("Server error (HTTP 500):", e07bResult.Message);

        // E07c: Simulated loss of commit acknowledgement after server write -> unknown outcome, NO auto-retry, fresh DB check
        var innerHandler = _factory.Server.CreateHandler();
        var dropAckHandler = new CountingFaultHandler(async req =>
        {
            // Forward request to real API & PostgreSQL so commit executes, then simulate dropped response stream
            using var realResponse = await new HttpMessageInvoker(innerHandler).SendAsync(req, CancellationToken.None);
            throw new IOException("Simulated network drop before HTTP commit acknowledgement was received.");
        });
        using var dropAckHttp = new HttpClient(dropAckHandler) { BaseAddress = new Uri("http://localhost:5000") };
        var dropAckClient = new EquipmentBorrowingApiClient(dropAckHttp);

        var e07cResult = await dropAckClient.CreateBorrowingAsync(ids.S4Id, ids.E2Id, due);
        Assert.False(e07cResult.Success);
        Assert.True(e07cResult.IsUnknownOutcome);
        Assert.Equal(1, dropAckHandler.CallCount); // Proves client did NOT automatically retry

        // Fresh independent PostgreSQL read verifies actual persisted state before taking any follow-up action
        await using var freshDb = _factory.CreateFreshDbContext();
        var committedBorrowing = await freshDb.Borrowings.AsNoTracking()
            .SingleOrDefaultAsync(b => b.StudentId == ids.S4Id && b.EquipmentId == ids.E2Id && b.Status == BorrowingStatus.Active);
        Assert.NotNull(committedBorrowing);
        Assert.False((await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E2Id)).IsAvailable);
    }

    [Fact]
    public async Task TC6_E08_Fresh_Connections_And_Api_Host_Restart_Preserve_Persisted_And_Returned_State()
    {
        await _factory.ResetAndSeedAsync(_client);
        var due = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD.AddDays(3));

        // 1. Create student, equipment, and active borrowing through API
        var studentRes = await _client.PostAsJsonAsync("/api/v1/students", new
        {
            studentNumber = "ST-808",
            fullName = "Grace Hopper",
            contact = "grace@campus.edu"
        });
        Assert.Equal(HttpStatusCode.Created, studentRes.StatusCode);
        var student = (await studentRes.Content.ReadFromJsonAsync<StudentApiDto>(Lab6ApiFactory.JsonOptions))!;

        var equipRes = await _client.PostAsJsonAsync("/api/v1/equipment", new
        {
            equipmentCode = "EQ-808",
            name = "Logic Analyzer",
            description = "16-Channel USB Analyzer"
        });
        Assert.Equal(HttpStatusCode.Created, equipRes.StatusCode);
        var equip = (await equipRes.Content.ReadFromJsonAsync<EquipmentApiDto>(Lab6ApiFactory.JsonOptions))!;

        var borrowRes = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = student.Id,
            equipmentId = equip.Id,
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Created, borrowRes.StatusCode);
        var borrowing = (await borrowRes.Content.ReadFromJsonAsync<BorrowingApiDto>(Lab6ApiFactory.JsonOptions))!;

        // 2. Dispose context and verify active state through a fresh PostgreSQL connection/context
        await using (var freshDb1 = _factory.CreateFreshDbContext())
        {
            var dbBorrowing = await freshDb1.Borrowings.AsNoTracking().SingleAsync(b => b.Id == borrowing.Id);
            Assert.Equal(BorrowingStatus.Active, dbBorrowing.Status);
            Assert.False((await freshDb1.Equipment.AsNoTracking().SingleAsync(e => e.Id == equip.Id)).IsAvailable);
        }

        // 3. Return the item and verify retained history & availability using another fresh PostgreSQL connection
        var returnRes = await _client.PostAsJsonAsync($"/api/v1/borrowings/{borrowing.Id}/return", new { });
        Assert.Equal(HttpStatusCode.OK, returnRes.StatusCode);

        await using (var freshDb2 = _factory.CreateFreshDbContext())
        {
            var dbReturned = await freshDb2.Borrowings.AsNoTracking().SingleAsync(b => b.Id == borrowing.Id);
            Assert.Equal(BorrowingStatus.Returned, dbReturned.Status);
            Assert.NotNull(dbReturned.ReturnedDate);
            Assert.True((await freshDb2.Equipment.AsNoTracking().SingleAsync(e => e.Id == equip.Id)).IsAvailable);
        }

        // 4. Actual API host restart verification: spin up a brand-new WebApplicationFactory host against the same DB
        await using var restartedHost = new Lab6ApiFactory();
        using var restartedClient = restartedHost.CreateClient();

        var afterRestartBorrowing = await restartedClient.GetAsync($"/api/v1/borrowings/{borrowing.Id}");
        Assert.Equal(HttpStatusCode.OK, afterRestartBorrowing.StatusCode);
        var dto = await afterRestartBorrowing.Content.ReadFromJsonAsync<BorrowingApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(dto);
        Assert.Equal("Returned", dto.Status);
        Assert.Equal(student.Id, dto.StudentId);
        Assert.Equal(equip.Id, dto.EquipmentId);

        var afterRestartEquip = await restartedClient.GetFromJsonAsync<EquipmentApiDto>($"/api/v1/equipment/{equip.Id}", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(afterRestartEquip);
        Assert.True(afterRestartEquip.IsAvailable);
    }

    private sealed class CountingFaultHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;
        public int CallCount { get; private set; }

        public CountingFaultHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return _handler(request);
        }
    }
}