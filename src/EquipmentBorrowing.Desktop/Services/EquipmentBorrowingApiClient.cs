using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EquipmentBorrowing.Desktop.ViewModels;
using EquipmentBorrowing.Domain;

namespace EquipmentBorrowing.Desktop.Services;

public sealed class ApiClientException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public string? ErrorCode { get; }
    public bool IsUnreachable { get; }
    public bool IsUnknownOutcome { get; }

    public ApiClientException(
        string message,
        HttpStatusCode? statusCode = null,
        string? errorCode = null,
        bool isUnreachable = false,
        bool isUnknownOutcome = false,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        IsUnreachable = isUnreachable;
        IsUnknownOutcome = isUnknownOutcome;
    }
}

public sealed record ApiOperationResult<T>(
    bool Success,
    string Message,
    T? Data = default,
    bool IsUnreachable = false,
    bool IsUnknownOutcome = false);

public sealed class EquipmentBorrowingApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;

    public EquipmentBorrowingApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public string BaseUrl => _httpClient.BaseAddress?.ToString().TrimEnd('/') ?? "http://localhost:5000";

    // API-01: GET /api/v1/equipment (?available=true)
    public async Task<IReadOnlyList<Equipment>> GetEquipmentAsync(bool availableOnly = false, CancellationToken cancellationToken = default)
    {
        var path = availableOnly ? "api/v1/equipment?available=true" : "api/v1/equipment";
        var dtos = await SendForDataAsync<List<EquipmentResponseDto>>(HttpMethod.Get, path, null, isMutation: false, cancellationToken);
        return dtos.Select(MapEquipment).ToList();
    }

    // API-07: GET /api/v1/equipment/{id}
    public async Task<Equipment> GetEquipmentByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var dto = await SendForDataAsync<EquipmentResponseDto>(HttpMethod.Get, $"api/v1/equipment/{id}", null, isMutation: false, cancellationToken);
        return MapEquipment(dto);
    }

    // API-08: POST /api/v1/equipment
    public async Task<ApiOperationResult<Equipment>> CreateEquipmentAsync(
        string equipmentCode,
        string name,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            equipmentCode = equipmentCode?.Trim() ?? string.Empty,
            name = name?.Trim() ?? string.Empty,
            description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };

        try
        {
            var dto = await SendForDataAsync<EquipmentResponseDto>(HttpMethod.Post, "api/v1/equipment", payload, isMutation: true, cancellationToken);
            return new ApiOperationResult<Equipment>(true, $"Equipment '{dto.EquipmentCode}' registered successfully.", MapEquipment(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<Equipment>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-09: PUT /api/v1/equipment/{id}
    public async Task<ApiOperationResult<Equipment>> UpdateEquipmentAsync(
        int id,
        string equipmentCode,
        string name,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            equipmentCode = equipmentCode?.Trim() ?? string.Empty,
            name = name?.Trim() ?? string.Empty,
            description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };

        try
        {
            var dto = await SendForDataAsync<EquipmentResponseDto>(HttpMethod.Put, $"api/v1/equipment/{id}", payload, isMutation: true, cancellationToken);
            return new ApiOperationResult<Equipment>(true, $"Equipment '{dto.EquipmentCode}' updated successfully.", MapEquipment(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<Equipment>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-02: GET /api/v1/students (?search=...)
    public async Task<IReadOnlyList<Student>> GetStudentsAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        var path = string.IsNullOrWhiteSpace(search)
            ? "api/v1/students"
            : $"api/v1/students?search={Uri.EscapeDataString(search.Trim())}";

        var dtos = await SendForDataAsync<List<StudentResponseDto>>(HttpMethod.Get, path, null, isMutation: false, cancellationToken);
        return dtos.Select(MapStudent).ToList();
    }

    // API-03: GET /api/v1/students/{id}
    public async Task<Student> GetStudentByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var dto = await SendForDataAsync<StudentResponseDto>(HttpMethod.Get, $"api/v1/students/{id}", null, isMutation: false, cancellationToken);
        return MapStudent(dto);
    }

    // API-04: POST /api/v1/students
    public async Task<ApiOperationResult<Student>> CreateStudentAsync(
        string studentNumber,
        string fullName,
        string? contact,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            studentNumber = studentNumber?.Trim() ?? string.Empty,
            fullName = fullName?.Trim() ?? string.Empty,
            contact = string.IsNullOrWhiteSpace(contact) ? null : contact.Trim()
        };

        try
        {
            var dto = await SendForDataAsync<StudentResponseDto>(HttpMethod.Post, "api/v1/students", payload, isMutation: true, cancellationToken);
            return new ApiOperationResult<Student>(true, $"Student '{dto.FullName}' registered successfully.", MapStudent(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<Student>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-05: PUT /api/v1/students/{id}
    public async Task<ApiOperationResult<Student>> UpdateStudentAsync(
        int id,
        string studentNumber,
        string fullName,
        string? contact,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            studentNumber = studentNumber?.Trim() ?? string.Empty,
            fullName = fullName?.Trim() ?? string.Empty,
            contact = string.IsNullOrWhiteSpace(contact) ? null : contact.Trim()
        };

        try
        {
            var dto = await SendForDataAsync<StudentResponseDto>(HttpMethod.Put, $"api/v1/students/{id}", payload, isMutation: true, cancellationToken);
            return new ApiOperationResult<Student>(true, $"Student '{dto.FullName}' updated successfully.", MapStudent(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<Student>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-06: PATCH /api/v1/students/{id}/eligibility
    public async Task<ApiOperationResult<Student>> UpdateStudentEligibilityAsync(
        int id,
        bool isEligible,
        CancellationToken cancellationToken = default)
    {
        var payload = new { isEligible };

        try
        {
            var dto = await SendForDataAsync<StudentResponseDto>(HttpMethod.Patch, $"api/v1/students/{id}/eligibility", payload, isMutation: true, cancellationToken);
            var msg = dto.IsEligible
                ? $"Student '{dto.FullName}' is permitted to borrow."
                : $"Student '{dto.FullName}' is restricted from borrowing.";
            return new ApiOperationResult<Student>(true, msg, MapStudent(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<Student>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-10: POST /api/v1/borrowings
    public async Task<ApiOperationResult<BorrowingDisplayItem>> CreateBorrowingAsync(
        int studentId,
        int equipmentId,
        DateTime expectedReturnDate,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            studentId,
            equipmentId,
            expectedReturnDate = DateOnly.FromDateTime(expectedReturnDate.Date)
        };

        try
        {
            var dto = await SendForDataAsync<BorrowingResponseDto>(HttpMethod.Post, "api/v1/borrowings", payload, isMutation: true, cancellationToken);
            return new ApiOperationResult<BorrowingDisplayItem>(
                true,
                $"Borrowing #{dto.Id} created successfully.",
                MapBorrowing(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<BorrowingDisplayItem>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-11: POST /api/v1/checkout-requests
    public async Task<ApiOperationResult<IReadOnlyList<BorrowingDisplayItem>>> CreateCheckoutAsync(
        int studentId,
        IReadOnlyList<int> equipmentIds,
        DateTime expectedReturnDate,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            studentId,
            equipmentIds,
            expectedReturnDate = DateOnly.FromDateTime(expectedReturnDate.Date)
        };

        try
        {
            var dto = await SendForDataAsync<CheckoutResponseDto>(HttpMethod.Post, "api/v1/checkout-requests", payload, isMutation: true, cancellationToken);
            var items = dto.Borrowings.Select(MapBorrowing).ToList();
            return new ApiOperationResult<IReadOnlyList<BorrowingDisplayItem>>(
                true,
                $"Checked out {items.Count} items atomically.",
                items);
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<IReadOnlyList<BorrowingDisplayItem>>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-12: POST /api/v1/borrowings/{id}/return
    public async Task<ApiOperationResult<BorrowingDisplayItem>> ReturnBorrowingAsync(
        int borrowingId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var dto = await SendForDataAsync<BorrowingResponseDto>(
                HttpMethod.Post,
                $"api/v1/borrowings/{borrowingId}/return",
                new { },
                isMutation: true,
                cancellationToken);

            return new ApiOperationResult<BorrowingDisplayItem>(
                true,
                "Equipment returned successfully.",
                MapBorrowing(dto));
        }
        catch (ApiClientException ex)
        {
            return new ApiOperationResult<BorrowingDisplayItem>(false, ex.Message, default, ex.IsUnreachable, ex.IsUnknownOutcome);
        }
    }

    // API-13: GET /api/v1/borrowings/{id}
    public async Task<BorrowingDisplayItem> GetBorrowingByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var dto = await SendForDataAsync<BorrowingResponseDto>(HttpMethod.Get, $"api/v1/borrowings/{id}", null, isMutation: false, cancellationToken);
        return MapBorrowing(dto);
    }

    // API-14: GET /api/v1/borrowings
    public async Task<IReadOnlyList<BorrowingDisplayItem>> GetBorrowingsAsync(
        string? search,
        string status,
        string sort,
        string direction,
        CancellationToken cancellationToken = default)
    {
        var queryParts = new List<string>
        {
            $"status={Uri.EscapeDataString(status)}",
            $"sort={Uri.EscapeDataString(sort)}",
            $"direction={Uri.EscapeDataString(direction)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
            queryParts.Add($"search={Uri.EscapeDataString(search.Trim())}");

        var path = $"api/v1/borrowings?{string.Join("&", queryParts)}";
        var dtos = await SendForDataAsync<List<BorrowingResponseDto>>(HttpMethod.Get, path, null, isMutation: false, cancellationToken);
        return dtos.Select(MapBorrowing).ToList();
    }

    // API-15: GET /api/v1/students/{id}/borrowings
    public async Task<IReadOnlyList<BorrowingDisplayItem>> GetStudentBorrowingsAsync(int studentId, CancellationToken cancellationToken = default)
    {
        var dtos = await SendForDataAsync<List<BorrowingResponseDto>>(
            HttpMethod.Get,
            $"api/v1/students/{studentId}/borrowings",
            null,
            isMutation: false,
            cancellationToken);

        return dtos.Select(MapBorrowing).ToList();
    }

    // API-16: GET /api/v1/equipment/{id}/borrowings
    public async Task<IReadOnlyList<BorrowingDisplayItem>> GetEquipmentBorrowingsAsync(int equipmentId, CancellationToken cancellationToken = default)
    {
        var dtos = await SendForDataAsync<List<BorrowingResponseDto>>(
            HttpMethod.Get,
            $"api/v1/equipment/{equipmentId}/borrowings",
            null,
            isMutation: false,
            cancellationToken);

        return dtos.Select(MapBorrowing).ToList();
    }

    private async Task<T> SendForDataAsync<T>(
        HttpMethod method,
        string relativePath,
        object? body,
        bool isMutation,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, relativePath);
        if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex) when (IsConnectionRefusedOrHostUnavailable(ex))
        {
            throw new ApiClientException(
                $"API unreachable (no HTTP response received from {BaseUrl}). Start the API service and retry.",
                isUnreachable: true,
                innerException: ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            if (isMutation)
            {
                throw new ApiClientException(
                    "Connection to the API was lost during commit; outcome is unknown. Do not automatically retry—refresh data before deciding.",
                    isUnknownOutcome: true,
                    innerException: ex);
            }

            throw new ApiClientException(
                $"API unreachable or connection interrupted ({BaseUrl}). Verify API availability and retry.",
                isUnreachable: true,
                innerException: ex);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
                if (data is null)
                    throw new ApiClientException("API returned an empty JSON response.", response.StatusCode);

                return data;
            }

            ApiErrorPayload? errorPayload = null;
            try
            {
                errorPayload = await response.Content.ReadFromJsonAsync<ApiErrorPayload>(JsonOptions, cancellationToken);
            }
            catch
            {
                // Non-JSON error body fallback handled below.
            }

            if (response.StatusCode == HttpStatusCode.InternalServerError)
            {
                var serverDetail = !string.IsNullOrWhiteSpace(errorPayload?.Message)
                    ? errorPayload.Message
                    : "Database or server operation failed. Verify PostgreSQL availability and try again.";

                throw new ApiClientException(
                    $"Server error (HTTP 500): {serverDetail}",
                    response.StatusCode,
                    errorPayload?.Code ?? "INTERNAL_ERROR");
            }

            var message = !string.IsNullOrWhiteSpace(errorPayload?.Message)
                ? errorPayload.Message
                : $"API request failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).";

            throw new ApiClientException(message, response.StatusCode, errorPayload?.Code);
        }
    }

    private static bool IsConnectionRefusedOrHostUnavailable(HttpRequestException ex)
    {
        if (ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
            return true;

        if (ex.InnerException is SocketException socketEx &&
            socketEx.SocketErrorCode is SocketError.ConnectionRefused
                or SocketError.HostNotFound
                or SocketError.HostUnreachable
                or SocketError.NetworkUnreachable
                or SocketError.TimedOut)
        {
            return true;
        }

        return false;
    }

    private static Student MapStudent(StudentResponseDto dto)
    {
        var student = new Student(dto.Id, dto.StudentNumber, dto.FullName, dto.Contact);
        if (!dto.IsEligible)
            student.RestrictBorrowing();
        return student;
    }

    private static Equipment MapEquipment(EquipmentResponseDto dto)
    {
        var equipment = new Equipment(dto.Id, dto.EquipmentCode, dto.Name, dto.Description);
        if (!dto.IsAvailable)
            equipment.MarkBorrowed();
        return equipment;
    }

    private static BorrowingDisplayItem MapBorrowing(BorrowingResponseDto dto) => new()
    {
        BorrowingId = dto.Id,
        StudentNumber = dto.StudentNumber ?? string.Empty,
        StudentName = dto.StudentName ?? $"Student #{dto.StudentId}",
        EquipmentIdentifier = dto.EquipmentCode ?? string.Empty,
        EquipmentName = dto.EquipmentName ?? $"Equipment #{dto.EquipmentId}",
        DateBorrowed = dto.BorrowedDate.ToDateTime(TimeOnly.MinValue),
        ExpectedReturnDate = dto.ExpectedReturnDate.ToDateTime(TimeOnly.MinValue),
        ReturnedDate = dto.ReturnedDate?.ToDateTime(TimeOnly.MinValue),
        Status = Enum.TryParse<BorrowingStatus>(dto.Status, ignoreCase: true, out var parsed)
            ? parsed
            : BorrowingStatus.Active
    };

    private sealed record ApiErrorPayload(string Code, string Message);

    private sealed record StudentResponseDto(
        int Id,
        string StudentNumber,
        string FullName,
        string? Contact,
        bool IsEligible);

    private sealed record EquipmentResponseDto(
        int Id,
        string EquipmentCode,
        string Name,
        string? Description,
        bool IsAvailable);

    private sealed record BorrowingResponseDto(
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

    private sealed record CheckoutResponseDto(List<BorrowingResponseDto> Borrowings);
}