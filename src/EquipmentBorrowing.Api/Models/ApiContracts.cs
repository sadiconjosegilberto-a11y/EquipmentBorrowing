using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using EquipmentBorrowing.Domain;

namespace EquipmentBorrowing.Api.Models;

public sealed record ApiErrorResponse(string Code, string Message);

public sealed record StudentDto(
    int Id,
    string StudentNumber,
    string FullName,
    string? Contact,
    bool IsEligible)
{
    public static StudentDto FromEntity(Student student) => new(
        student.Id,
        student.StudentNumber,
        student.Name,
        student.ContactInfo,
        student.IsAllowedToBorrow);
}

public sealed record EquipmentDto(
    int Id,
    string EquipmentCode,
    string Name,
    string? Description,
    bool IsAvailable)
{
    public static EquipmentDto FromEntity(Equipment equipment) => new(
        equipment.Id,
        equipment.Identifier,
        equipment.Name,
        equipment.Description,
        equipment.IsAvailable);
}

public sealed record BorrowingDto(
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
    string Status)
{
    public static BorrowingDto FromEntity(Borrowing borrowing) => new(
        borrowing.Id,
        borrowing.StudentId,
        borrowing.Student?.StudentNumber,
        borrowing.Student?.Name,
        borrowing.EquipmentId,
        borrowing.Equipment?.Identifier,
        borrowing.Equipment?.Name,
        DateOnly.FromDateTime(borrowing.DateBorrowed),
        DateOnly.FromDateTime(borrowing.ExpectedReturnDate),
        borrowing.ReturnedDate.HasValue ? DateOnly.FromDateTime(borrowing.ReturnedDate.Value) : null,
        borrowing.Status.ToString());
}

public sealed record CheckoutResponseDto(IReadOnlyList<BorrowingDto> Borrowings);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpsertStudentRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "studentNumber is required.")]
    public string StudentNumber { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false, ErrorMessage = "fullName is required.")]
    public string FullName { get; init; } = string.Empty;

    public string? Contact { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateStudentEligibilityRequest
{
    [Required(ErrorMessage = "isEligible is required.")]
    public bool? IsEligible { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpsertEquipmentRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "equipmentCode is required.")]
    public string EquipmentCode { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false, ErrorMessage = "name is required.")]
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateBorrowingRequest
{
    [Required(ErrorMessage = "studentId is required.")]
    public int? StudentId { get; init; }

    [Required(ErrorMessage = "equipmentId is required.")]
    public int? EquipmentId { get; init; }

    [Required(ErrorMessage = "expectedReturnDate is required.")]
    public DateOnly? ExpectedReturnDate { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateCheckoutRequest
{
    [Required(ErrorMessage = "studentId is required.")]
    public int? StudentId { get; init; }

    [Required(ErrorMessage = "equipmentIds is required.")]
    public List<int>? EquipmentIds { get; init; }

    [Required(ErrorMessage = "expectedReturnDate is required.")]
    public DateOnly? ExpectedReturnDate { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ReturnBorrowingRequest
{
}