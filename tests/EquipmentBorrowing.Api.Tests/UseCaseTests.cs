using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using EquipmentBorrowing.Api.Tests.Fixtures;
using EquipmentBorrowing.Domain;
using Microsoft.EntityFrameworkCore;

namespace EquipmentBorrowing.Api.Tests;

[CollectionDefinition("Lab6PostgresSequential", DisableParallelization = true)]
public sealed class Lab6PostgresCollection : ICollectionFixture<Lab6ApiFactory> { }

[Collection("Lab6PostgresSequential")]
public sealed class UseCaseTests
{
    private readonly Lab6ApiFactory _factory;
    private readonly HttpClient _client;

    public UseCaseTests(Lab6ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TC6_OpenApi_Specification_Covers_All_16_Endpoints()
    {
        var response = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = doc.RootElement.GetProperty("paths");

        void AssertOperation(string route, string method)
        {
            Assert.True(paths.TryGetProperty(route, out var pathObj), $"Missing OpenAPI route: {route}");
            Assert.True(pathObj.TryGetProperty(method, out _), $"Missing OpenAPI method {method.ToUpperInvariant()} on {route}");
        }

        AssertOperation("/api/v1/equipment", "get");
        AssertOperation("/api/v1/equipment", "post");
        AssertOperation("/api/v1/equipment/{id}", "get");
        AssertOperation("/api/v1/equipment/{id}", "put");
        AssertOperation("/api/v1/equipment/{id}/borrowings", "get");
        AssertOperation("/api/v1/students", "get");
        AssertOperation("/api/v1/students", "post");
        AssertOperation("/api/v1/students/{id}", "get");
        AssertOperation("/api/v1/students/{id}", "put");
        AssertOperation("/api/v1/students/{id}/eligibility", "patch");
        AssertOperation("/api/v1/students/{id}/borrowings", "get");
        AssertOperation("/api/v1/borrowings", "get");
        AssertOperation("/api/v1/borrowings", "post");
        AssertOperation("/api/v1/borrowings/{id}", "get");
        AssertOperation("/api/v1/borrowings/{id}/return", "post");
        AssertOperation("/api/v1/checkout-requests", "post");
    }

    [Fact]
    public async Task TC6_U01_Catalog_Returns_Exact_Seven_Items_And_Empty_When_Cleared()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();

        var response = await _client.GetAsync("/api/v1/equipment");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await response.Content.ReadFromJsonAsync<List<EquipmentApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(items);
        Assert.Equal(7, items.Count);

        Assert.Contains(items, e => e.Id == ids.E1Id && e.EquipmentCode == "EQ-001" && e.Name == "Camera" && !e.IsAvailable);
        Assert.Contains(items, e => e.Id == ids.E2Id && e.EquipmentCode == "EQ-002" && e.Name == "Laptop" && e.IsAvailable);
        Assert.Contains(items, e => e.Id == ids.E3Id && e.EquipmentCode == "EQ-003" && e.Name == "Projector" && e.IsAvailable);
        Assert.Contains(items, e => e.Id == ids.E4Id && e.EquipmentCode == "EQ-004" && e.Name == "Tablet" && !e.IsAvailable);
        Assert.Contains(items, e => e.Id == ids.E5Id && e.EquipmentCode == "EQ-005" && e.Name == "Microphone" && !e.IsAvailable);
        Assert.Contains(items, e => e.Id == ids.E6Id && e.EquipmentCode == "EQ-006" && e.Name == "Tripod" && e.IsAvailable);
        Assert.Contains(items, e => e.Id == ids.E7Id && e.EquipmentCode == "EQ-007" && e.Name == "Speaker" && e.IsAvailable);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);

        // Repeat with empty catalog
        await using (var db = _factory.CreateFreshDbContext())
        {
            await db.Database.ExecuteSqlRawAsync("""TRUNCATE TABLE "Borrowings", "Equipment" RESTART IDENTITY CASCADE;""");
        }

        var emptyResponse = await _client.GetAsync("/api/v1/equipment");
        Assert.Equal(HttpStatusCode.OK, emptyResponse.StatusCode);
        var emptyItems = await emptyResponse.Content.ReadFromJsonAsync<List<EquipmentApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(emptyItems);
        Assert.Empty(emptyItems);
    }

    [Fact]
    public async Task TC6_U02_Available_Filtering_Excludes_Borrowed_Items_And_Handles_None_Available()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();

        var response = await _client.GetAsync("/api/v1/equipment?available=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var available = await response.Content.ReadFromJsonAsync<List<EquipmentApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(available);
        Assert.Equal(4, available.Count);
        Assert.Equal(new[] { ids.E2Id, ids.E3Id, ids.E6Id, ids.E7Id }.OrderBy(x => x), available.Select(x => x.Id).OrderBy(x => x));
        Assert.DoesNotContain(available, e => e.Id == ids.E1Id || e.Id == ids.E4Id || e.Id == ids.E5Id);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);

        // Repeat with none available
        await using (var db = _factory.CreateFreshDbContext())
        {
            await db.Database.ExecuteSqlRawAsync("""UPDATE "Equipment" SET "IsAvailable" = FALSE;""");
        }

        var noneResponse = await _client.GetAsync("/api/v1/equipment?available=true");
        Assert.Equal(HttpStatusCode.OK, noneResponse.StatusCode);
        var noneItems = await noneResponse.Content.ReadFromJsonAsync<List<EquipmentApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(noneItems);
        Assert.Empty(noneItems);
    }

    [Fact]
    public async Task TC6_U03_Single_Borrowing_Persists_Active_Record_And_Marks_Item_Unavailable()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var d = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD);
        var due = d.AddDays(2);

        var createResponse = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids.S4Id,
            equipmentId = ids.E2Id,
            expectedReturnDate = due
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        var created = await createResponse.Content.ReadFromJsonAsync<BorrowingApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.Equal(ids.S4Id, created.StudentId);
        Assert.Equal(ids.E2Id, created.EquipmentId);
        Assert.Equal(d, created.BorrowedDate);
        Assert.Equal(due, created.ExpectedReturnDate);
        Assert.Equal("Active", created.Status);

        var getResponse = await _client.GetAsync(createResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<BorrowingApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal("Active", fetched.Status);

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbBorrowing = await freshDb.Borrowings.AsNoTracking().SingleAsync(b => b.Id == created.Id);
        Assert.Equal(ids.S4Id, dbBorrowing.StudentId);
        Assert.Equal(ids.E2Id, dbBorrowing.EquipmentId);
        Assert.Equal(BorrowingStatus.Active, dbBorrowing.Status);

        var dbEquipment = await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E2Id);
        Assert.False(dbEquipment.IsAvailable);
    }

    [Fact]
    public async Task TC6_U04_Active_Borrowings_Returns_Only_Active_Loans_With_Identities_And_Excludes_Returned()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();

        var response = await _client.GetAsync("/api/v1/borrowings?status=Active");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var active = await response.Content.ReadFromJsonAsync<List<BorrowingApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(active);
        Assert.Equal(3, active.Count);
        Assert.DoesNotContain(active, b => b.Id == ids.B3Id || b.EquipmentId == ids.E3Id);

        var b1 = active.Single(b => b.Id == ids.B1Id);
        Assert.Equal("Ada", b1.StudentName);
        Assert.Equal("ST-100", b1.StudentNumber);
        Assert.Equal("Camera", b1.EquipmentName);
        Assert.Equal("EQ-001", b1.EquipmentCode);

        var b4 = active.Single(b => b.Id == ids.B4Id);
        Assert.Equal("Cara", b4.StudentName);
        Assert.Equal("Tablet", b4.EquipmentName);

        var b5 = active.Single(b => b.Id == ids.B5Id);
        Assert.Equal("Cara", b5.StudentName);
        Assert.Equal("Microphone", b5.EquipmentName);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task TC6_U05_Return_Transitions_To_Returned_Dated_D_And_Rejects_Repeat_Return_With_409()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var d = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD);

        var returnResponse = await _client.PostAsJsonAsync($"/api/v1/borrowings/{ids.B1Id}/return", new { });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);

        var returnedDto = await returnResponse.Content.ReadFromJsonAsync<BorrowingApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(returnedDto);
        Assert.Equal(ids.B1Id, returnedDto.Id);
        Assert.Equal(ids.S1Id, returnedDto.StudentId);
        Assert.Equal(ids.E1Id, returnedDto.EquipmentId);
        Assert.Equal("Returned", returnedDto.Status);
        Assert.Equal(d, returnedDto.ReturnedDate);

        var getResponse = await _client.GetAsync($"/api/v1/borrowings/{ids.B1Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<BorrowingApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal("Returned", fetched.Status);
        Assert.Equal(d, fetched.ReturnedDate);

        var repeatResponse = await _client.PostAsJsonAsync($"/api/v1/borrowings/{ids.B1Id}/return", new { });
        Assert.Equal(HttpStatusCode.Conflict, repeatResponse.StatusCode);

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbBorrowing = await freshDb.Borrowings.AsNoTracking().SingleAsync(b => b.Id == ids.B1Id);
        Assert.Equal(BorrowingStatus.Returned, dbBorrowing.Status);
        Assert.Equal(d.ToDateTime(TimeOnly.MinValue), dbBorrowing.ReturnedDate);

        var dbEquipment = await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E1Id);
        Assert.True(dbEquipment.IsAvailable);
    }

    [Fact]
    public async Task TC6_U06_Atomic_Multi_Item_Checkout_Persists_Both_Borrowings_And_Updates_Both_Items()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var due = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD.AddDays(2));

        var response = await _client.PostAsJsonAsync("/api/v1/checkout-requests", new
        {
            studentId = ids.S4Id,
            equipmentIds = new[] { ids.E2Id, ids.E6Id },
            expectedReturnDate = due
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<CheckoutApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(checkout);
        Assert.Equal(2, checkout.Borrowings.Count);
        Assert.All(checkout.Borrowings, b =>
        {
            Assert.True(b.Id > 0);
            Assert.Equal(ids.S4Id, b.StudentId);
            Assert.Equal("Active", b.Status);
        });

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbBorrowings = await freshDb.Borrowings.AsNoTracking()
            .Where(b => b.StudentId == ids.S4Id && b.Status == BorrowingStatus.Active)
            .ToListAsync();
        Assert.Equal(2, dbBorrowings.Count);
        Assert.Contains(dbBorrowings, b => b.EquipmentId == ids.E2Id);
        Assert.Contains(dbBorrowings, b => b.EquipmentId == ids.E6Id);

        var e2 = await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E2Id);
        var e6 = await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E6Id);
        Assert.False(e2.IsAvailable);
        Assert.False(e6.IsAvailable);
    }

    [Fact]
    public async Task TC6_U07_Student_History_Returns_Active_And_Returned_For_S1_Empty_For_S4_And_404_For_Missing()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();

        var s1Response = await _client.GetAsync($"/api/v1/students/{ids.S1Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, s1Response.StatusCode);
        var s1History = await s1Response.Content.ReadFromJsonAsync<List<BorrowingApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(s1History);
        Assert.Equal(2, s1History.Count);
        Assert.Contains(s1History, b => b.EquipmentId == ids.E1Id && b.Status == "Active");
        Assert.Contains(s1History, b => b.EquipmentId == ids.E3Id && b.Status == "Returned");

        var s4Response = await _client.GetAsync($"/api/v1/students/{ids.S4Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, s4Response.StatusCode);
        var s4History = await s4Response.Content.ReadFromJsonAsync<List<BorrowingApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(s4History);
        Assert.Empty(s4History);

        var missingResponse = await _client.GetAsync("/api/v1/students/99999/borrowings");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task TC6_U08_Equipment_History_Returns_Associations_Empty_For_Unused_And_404_For_Missing()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var before = await _factory.CaptureFreshSnapshotAsync();

        var e1Response = await _client.GetAsync($"/api/v1/equipment/{ids.E1Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, e1Response.StatusCode);
        var e1History = await e1Response.Content.ReadFromJsonAsync<List<BorrowingApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(e1History);
        var b1 = Assert.Single(e1History);
        Assert.Equal(ids.S1Id, b1.StudentId);
        Assert.Equal("Active", b1.Status);

        var e3Response = await _client.GetAsync($"/api/v1/equipment/{ids.E3Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, e3Response.StatusCode);
        var e3History = await e3Response.Content.ReadFromJsonAsync<List<BorrowingApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(e3History);
        var b3 = Assert.Single(e3History);
        Assert.Equal(ids.S1Id, b3.StudentId);
        Assert.Equal("Returned", b3.Status);

        var e2Response = await _client.GetAsync($"/api/v1/equipment/{ids.E2Id}/borrowings");
        Assert.Equal(HttpStatusCode.OK, e2Response.StatusCode);
        var e2History = await e2Response.Content.ReadFromJsonAsync<List<BorrowingApiDto>>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(e2History);
        Assert.Empty(e2History);

        var missingResponse = await _client.GetAsync("/api/v1/equipment/99999/borrowings");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

        var after = await _factory.CaptureFreshSnapshotAsync();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task TC6_U09_Search_Filter_And_Sort_Supports_Case_Insensitive_Match_And_Stable_Id_TieBreak()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);

        // Partial case-insensitive search on student name ("aDa"), student number ("st-300"), and equipment name ("pRoJ")
        var byName = await _client.GetFromJsonAsync<List<BorrowingApiDto>>("/api/v1/borrowings?status=All&search=aDa", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(byName);
        Assert.Equal(2, byName.Count);
        Assert.All(byName, b => Assert.Equal("Ada", b.StudentName));

        var byNumber = await _client.GetFromJsonAsync<List<BorrowingApiDto>>("/api/v1/borrowings?status=All&search=st-300", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(byNumber);
        Assert.Equal(2, byNumber.Count);
        Assert.All(byNumber, b => Assert.Equal("ST-300", b.StudentNumber));

        var byEquip = await _client.GetFromJsonAsync<List<BorrowingApiDto>>("/api/v1/borrowings?status=All&search=pRoJ", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(byEquip);
        var singleEquip = Assert.Single(byEquip);
        Assert.Equal("Projector", singleEquip.EquipmentName);

        // Status filter: Returned
        var returnedOnly = await _client.GetFromJsonAsync<List<BorrowingApiDto>>("/api/v1/borrowings?status=Returned", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(returnedOnly);
        Assert.Equal(ids.B3Id, Assert.Single(returnedOnly).Id);

        // Deterministic sort + equal-date Id tie-break (B3, B4, B5 all have ExpectedReturnDate = D+2)
        var sortedByDueAsc = await _client.GetFromJsonAsync<List<BorrowingApiDto>>(
            "/api/v1/borrowings?status=All&sort=expectedReturnDate&direction=asc", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(sortedByDueAsc);
        Assert.Equal(new[] { ids.B1Id, ids.B3Id, ids.B4Id, ids.B5Id }, sortedByDueAsc.Select(b => b.Id).ToArray());

        // Equal checkout date tie-break (B4 and B5 both borrowed on D-7)
        var caraSortedDesc = await _client.GetFromJsonAsync<List<BorrowingApiDto>>(
            "/api/v1/borrowings?status=Active&search=Cara&sort=borrowedDate&direction=desc", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(caraSortedDesc);
        Assert.Equal(new[] { ids.B4Id, ids.B5Id }, caraSortedDesc.Select(b => b.Id).ToArray());

        // Non-matching search returns []
        var noMatch = await _client.GetFromJsonAsync<List<BorrowingApiDto>>("/api/v1/borrowings?status=All&search=ZZZ-NO-MATCH", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(noMatch);
        Assert.Empty(noMatch);
    }

    [Fact]
    public async Task TC6_U12_Register_Student_Returns_201_With_Location_And_Persists_Durable_Row()
    {
        await _factory.ResetAndSeedAsync(_client);

        var createResponse = await _client.PostAsJsonAsync("/api/v1/students", new
        {
            studentNumber = "ST-500",
            fullName = "Elena Reyes",
            contact = "elena@campus.edu"
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        var created = await createResponse.Content.ReadFromJsonAsync<StudentApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.Equal("ST-500", created.StudentNumber);
        Assert.Equal("Elena Reyes", created.FullName);
        Assert.Equal("elena@campus.edu", created.Contact);
        Assert.True(created.IsEligible);

        var followResponse = await _client.GetAsync(createResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, followResponse.StatusCode);

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbStudent = await freshDb.Students.AsNoTracking().SingleAsync(s => s.Id == created.Id);
        Assert.Equal("ST-500", dbStudent.StudentNumber);
        Assert.Equal("Elena Reyes", dbStudent.Name);
        Assert.True(dbStudent.IsAllowedToBorrow);
    }

    [Fact]
    public async Task TC6_U13_Search_And_Update_Student_Preserves_Identity_And_Borrowing_History()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);

        // API-02 matching and non-matching search
        var searchMatch = await _client.GetFromJsonAsync<List<StudentApiDto>>("/api/v1/students?search=ST-100", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(searchMatch);
        Assert.Contains(searchMatch, s => s.Id == ids.S1Id && s.StudentNumber == "ST-100");

        var searchEmpty = await _client.GetFromJsonAsync<List<StudentApiDto>>("/api/v1/students?search=NO-SUCH-STUDENT", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(searchEmpty);
        Assert.Empty(searchEmpty);

        var getResponse = await _client.GetAsync($"/api/v1/students/{ids.S1Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var putResponse = await _client.PutAsJsonAsync($"/api/v1/students/{ids.S1Id}", new
        {
            studentNumber = "ST-100",
            fullName = "Ada Lovelace",
            contact = "ada.updated@campus.edu"
        });
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);
        var updated = await putResponse.Content.ReadFromJsonAsync<StudentApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(ids.S1Id, updated.Id);
        Assert.Equal("Ada Lovelace", updated.FullName);

        var history = await _client.GetFromJsonAsync<List<BorrowingApiDto>>($"/api/v1/students/{ids.S1Id}/borrowings", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(history);
        Assert.Equal(2, history.Count);

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbStudent = await freshDb.Students.AsNoTracking().SingleAsync(s => s.Id == ids.S1Id);
        Assert.Equal("Ada Lovelace", dbStudent.Name);
        Assert.Equal("ada.updated@campus.edu", dbStudent.ContactInfo);
        Assert.Equal(2, await freshDb.Borrowings.AsNoTracking().CountAsync(b => b.StudentId == ids.S1Id));
    }

    [Fact]
    public async Task TC6_U14_Eligibility_Transitions_Block_New_Borrow_Allow_Return_And_Reenable_Borrow()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);
        var due = DateOnly.FromDateTime(Lab6ApiFactory.FixedDateD.AddDays(2));

        // 1. Restrict S1
        var restrictRes = await _client.PatchAsJsonAsync($"/api/v1/students/{ids.S1Id}/eligibility", new { isEligible = false });
        Assert.Equal(HttpStatusCode.OK, restrictRes.StatusCode);

        // 2. Attempt new issue of E2 -> 409 Conflict
        var blockedBorrow = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids.S1Id,
            equipmentId = ids.E2Id,
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Conflict, blockedBorrow.StatusCode);

        // 3. Return existing active loan B1 (E1) while restricted -> 200 OK
        var returnRes = await _client.PostAsJsonAsync($"/api/v1/borrowings/{ids.B1Id}/return", new { });
        Assert.Equal(HttpStatusCode.OK, returnRes.StatusCode);

        // 4. Re-permit S1 -> 200 OK
        var permitRes = await _client.PatchAsJsonAsync($"/api/v1/students/{ids.S1Id}/eligibility", new { isEligible = true });
        Assert.Equal(HttpStatusCode.OK, permitRes.StatusCode);

        // 5. Issue E2 -> 201 Created
        var allowedBorrow = await _client.PostAsJsonAsync("/api/v1/borrowings", new
        {
            studentId = ids.S1Id,
            equipmentId = ids.E2Id,
            expectedReturnDate = due
        });
        Assert.Equal(HttpStatusCode.Created, allowedBorrow.StatusCode);
    }

    [Fact]
    public async Task TC6_U15_Register_Equipment_Returns_201_Available_True_And_Rejects_Duplicate_With_409()
    {
        await _factory.ResetAndSeedAsync(_client);

        var createRes = await _client.PostAsJsonAsync("/api/v1/equipment", new
        {
            equipmentCode = "EQ-008",
            name = "Oscilloscope",
            description = "Digital Storage Oscilloscope"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        Assert.NotNull(createRes.Headers.Location);

        var created = await createRes.Content.ReadFromJsonAsync<EquipmentApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.Equal("EQ-008", created.EquipmentCode);
        Assert.True(created.IsAvailable);

        var followRes = await _client.GetAsync(createRes.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, followRes.StatusCode);

        var dupRes = await _client.PostAsJsonAsync("/api/v1/equipment", new
        {
            equipmentCode = "EQ-001",
            name = "Duplicate Camera",
            description = "Should be rejected"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);

        await using var freshDb = _factory.CreateFreshDbContext();
        Assert.True(await freshDb.Equipment.AsNoTracking().AnyAsync(e => e.Id == created.Id && e.IsAvailable));
    }

    [Fact]
    public async Task TC6_U16_Update_Equipment_Updates_Metadata_Without_Altering_Availability_Or_History()
    {
        var ids = await _factory.ResetAndSeedAsync(_client);

        var putRes = await _client.PutAsJsonAsync($"/api/v1/equipment/{ids.E1Id}", new
        {
            equipmentCode = "EQ-001",
            name = "Camera Pro",
            description = "Updated DSLR Body"
        });
        Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);

        var updated = await putRes.Content.ReadFromJsonAsync<EquipmentApiDto>(Lab6ApiFactory.JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(ids.E1Id, updated.Id);
        Assert.Equal("Camera Pro", updated.Name);
        Assert.False(updated.IsAvailable);

        var history = await _client.GetFromJsonAsync<List<BorrowingApiDto>>($"/api/v1/equipment/{ids.E1Id}/borrowings", Lab6ApiFactory.JsonOptions);
        Assert.NotNull(history);
        var activeRecord = Assert.Single(history);
        Assert.Equal(ids.B1Id, activeRecord.Id);
        Assert.Equal("Active", activeRecord.Status);

        await using var freshDb = _factory.CreateFreshDbContext();
        var dbItem = await freshDb.Equipment.AsNoTracking().SingleAsync(e => e.Id == ids.E1Id);
        Assert.Equal("Camera Pro", dbItem.Name);
        Assert.False(dbItem.IsAvailable);
    }
}