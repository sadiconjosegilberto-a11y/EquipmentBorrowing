using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EquipmentBorrowing.Api.Infrastructure;
using EquipmentBorrowing.Api.Models;
using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EquipmentBorrowing.Api.Controllers;

[ApiController]
[Route("api/v1/borrowings")]
[Produces("application/json")]
public sealed class BorrowingsController : ControllerBase
{
    private readonly IBorrowingRepository _borrowingRepository;
    private readonly BorrowEquipmentService _borrowService;
    private readonly ReturnEquipmentService _returnService;
    private readonly BorrowingQueryService _queryService;

    public BorrowingsController(
        IBorrowingRepository borrowingRepository,
        BorrowEquipmentService borrowService,
        ReturnEquipmentService returnService,
        BorrowingQueryService queryService)
    {
        _borrowingRepository = borrowingRepository;
        _borrowService = borrowService;
        _returnService = returnService;
        _queryService = queryService;
    }

    // API-14: GET /api/v1/borrowings
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BorrowingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<BorrowingDto>>> GetBorrowings(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? sort,
        [FromQuery] string? direction,
        CancellationToken cancellationToken)
    {
        BorrowingStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                statusFilter = BorrowingStatus.Active;
            else if (status.Equals("Returned", StringComparison.OrdinalIgnoreCase))
                statusFilter = BorrowingStatus.Returned;
            else
                return BadRequest(new ApiErrorResponse("INVALID_STATUS", "status must be Active, Returned, or All."));
        }
        else if (Request.Query.ContainsKey("status") && string.IsNullOrWhiteSpace(status))
        {
            return BadRequest(new ApiErrorResponse("INVALID_STATUS", "status must be Active, Returned, or All."));
        }

        var sortField = BorrowingSortField.CheckoutDate;
        if (!string.IsNullOrWhiteSpace(sort))
        {
            if (sort.Equals("borrowedDate", StringComparison.OrdinalIgnoreCase))
                sortField = BorrowingSortField.CheckoutDate;
            else if (sort.Equals("expectedReturnDate", StringComparison.OrdinalIgnoreCase))
                sortField = BorrowingSortField.ExpectedReturnDate;
            else
                return BadRequest(new ApiErrorResponse("INVALID_SORT", "sort must be borrowedDate or expectedReturnDate."));
        }
        else if (Request.Query.ContainsKey("sort") && string.IsNullOrWhiteSpace(sort))
        {
            return BadRequest(new ApiErrorResponse("INVALID_SORT", "sort must be borrowedDate or expectedReturnDate."));
        }

        var ascending = true; // Default per API-14 contract
        if (!string.IsNullOrWhiteSpace(direction))
        {
            if (direction.Equals("asc", StringComparison.OrdinalIgnoreCase))
                ascending = true;
            else if (direction.Equals("desc", StringComparison.OrdinalIgnoreCase))
                ascending = false;
            else
                return BadRequest(new ApiErrorResponse("INVALID_DIRECTION", "direction must be asc or desc."));
        }
        else if (Request.Query.ContainsKey("direction") && string.IsNullOrWhiteSpace(direction))
        {
            return BadRequest(new ApiErrorResponse("INVALID_DIRECTION", "direction must be asc or desc."));
        }

        var records = await _queryService.SearchBorrowingsAsync(
            search,
            statusFilter,
            sortField,
            ascending,
            cancellationToken);

        return Ok(records.Select(BorrowingDto.FromEntity).ToList());
    }

    // API-13: GET /api/v1/borrowings/{id}
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(BorrowingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BorrowingDto>> GetBorrowingById(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Borrowing #{id} was not found."));

        var borrowing = await _borrowingRepository.GetByIdAsync(id, cancellationToken);
        if (borrowing is null)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Borrowing #{id} was not found."));

        return Ok(BorrowingDto.FromEntity(borrowing));
    }

    // API-10: POST /api/v1/borrowings
    [HttpPost]
    [ProducesResponseType(typeof(BorrowingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BorrowingDto>> CreateBorrowing(
        [FromBody] CreateBorrowingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StudentId!.Value <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", "Selected student does not exist."));

        if (request.EquipmentId!.Value <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", "Selected equipment item does not exist."));

        var expectedReturnDate = request.ExpectedReturnDate!.Value.ToDateTime(TimeOnly.MinValue);
        var result = await _borrowService.ExecuteAsync(
            request.StudentId.Value,
            request.EquipmentId.Value,
            expectedReturnDate,
            cancellationToken);

        if (!result.Success || result.Borrowing is null)
            return ApiErrorMapper.ToActionResult(result.FailureReason ?? "Borrowing failed.", result.IsUnknownOutcome);

        var hydrated = await _borrowingRepository.GetByIdAsync(result.Borrowing.Id, cancellationToken) ?? result.Borrowing;
        var dto = BorrowingDto.FromEntity(hydrated);
        return CreatedAtAction(nameof(GetBorrowingById), new { id = dto.Id }, dto);
    }

    // API-11: POST /api/v1/checkout-requests
    [HttpPost("/api/v1/checkout-requests")]
    [ProducesResponseType(typeof(CheckoutResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckoutResponseDto>> CreateCheckoutRequest(
        [FromBody] CreateCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StudentId!.Value <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", "Selected student does not exist."));

        if (request.EquipmentIds is null || request.EquipmentIds.Count < 2)
            return BadRequest(new ApiErrorResponse("VALIDATION_ERROR", "Multi-item checkout requires at least two distinct equipment items."));

        if (request.EquipmentIds.Distinct().Count() != request.EquipmentIds.Count)
            return BadRequest(new ApiErrorResponse("VALIDATION_ERROR", "Duplicate equipment items are not allowed in a multi-item checkout."));

        if (request.EquipmentIds.Any(id => id <= 0))
            return NotFound(new ApiErrorResponse("NOT_FOUND", "One or more selected equipment items do not exist."));

        Func<Task>? faultHook = null;
        var env = HttpContext.RequestServices.GetService<IWebHostEnvironment>();
        if (env?.IsDevelopment() == true &&
            string.Equals(Request.Headers["X-Test-Fault"], "before-commit", StringComparison.OrdinalIgnoreCase))
        {
            faultHook = () => throw new Exception("Simulated fault injected after write attempt before commit.");
        }

        var expectedReturnDate = request.ExpectedReturnDate!.Value.ToDateTime(TimeOnly.MinValue);
        var result = await _borrowService.CheckoutMultipleAsync(
            request.StudentId.Value,
            request.EquipmentIds,
            expectedReturnDate,
            faultHook,
            cancellationToken);

        if (!result.Success)
            return ApiErrorMapper.ToActionResult(result.FailureReason ?? "Multi-item checkout failed.", result.IsUnknownOutcome);

        var dtos = new List<BorrowingDto>(result.Borrowings.Count);
        foreach (var item in result.Borrowings)
        {
            var hydrated = await _borrowingRepository.GetByIdAsync(item.Id, cancellationToken) ?? item;
            dtos.Add(BorrowingDto.FromEntity(hydrated));
        }

        return StatusCode(StatusCodes.Status201Created, new CheckoutResponseDto(dtos));
    }

    // API-12: POST /api/v1/borrowings/{id}/return
    [HttpPost("{id}/return")]
    [ProducesResponseType(typeof(BorrowingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<BorrowingDto>> ReturnBorrowing(
        int id,
        [FromBody] ReturnBorrowingRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Borrowing #{id} was not found."));

        var result = await _returnService.ExecuteAsync(id, cancellationToken);
        if (!result.Success)
            return ApiErrorMapper.ToActionResult(result.FailureReason ?? "Return failed.", result.IsUnknownOutcome);

        var updated = await _borrowingRepository.GetByIdAsync(id, cancellationToken);
        if (updated is null)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Borrowing #{id} was not found."));

        return Ok(BorrowingDto.FromEntity(updated));
    }
}
