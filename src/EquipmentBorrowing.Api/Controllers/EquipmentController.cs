using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EquipmentBorrowing.Api.Infrastructure;
using EquipmentBorrowing.Api.Models;
using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EquipmentBorrowing.Api.Controllers;

[ApiController]
[Route("api/v1/equipment")]
[Produces("application/json")]
public sealed class EquipmentController : ControllerBase
{
    private readonly IEquipmentRepository _equipmentRepository;
    private readonly EquipmentManagementService _equipmentService;
    private readonly BorrowingQueryService _queryService;

    public EquipmentController(
        IEquipmentRepository equipmentRepository,
        EquipmentManagementService equipmentService,
        BorrowingQueryService queryService)
    {
        _equipmentRepository = equipmentRepository;
        _equipmentService = equipmentService;
        _queryService = queryService;
    }

    // API-01: GET /api/v1/equipment
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<EquipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<EquipmentDto>>> GetEquipment(
        [FromQuery] bool? available,
        CancellationToken cancellationToken)
    {
        if (available == true)
        {
            var availableItems = await _equipmentRepository.GetAvailableAsync(cancellationToken);
            return Ok(availableItems.Select(EquipmentDto.FromEntity).ToList());
        }

        var allItems = await _equipmentRepository.GetAllAsync(cancellationToken);
        if (available == false)
        {
            allItems = allItems.Where(e => !e.IsAvailable).ToList();
        }

        return Ok(allItems.Select(EquipmentDto.FromEntity).ToList());
    }

    // API-07: GET /api/v1/equipment/{id}
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(EquipmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EquipmentDto>> GetEquipmentById(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Equipment item #{id} was not found."));

        var item = await _equipmentRepository.GetByIdAsync(id, cancellationToken);
        if (item is null)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Equipment item #{id} was not found."));

        return Ok(EquipmentDto.FromEntity(item));
    }

    // API-08: POST /api/v1/equipment
    [HttpPost]
    [ProducesResponseType(typeof(EquipmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EquipmentDto>> CreateEquipment(
        [FromBody] UpsertEquipmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _equipmentService.RegisterAsync(
            request.EquipmentCode,
            request.Name,
            request.Description,
            cancellationToken);

        if (!result.Success || result.Equipment is null)
            return ApiErrorMapper.ToActionResult(result.Message, result.IsUnknownOutcome);

        var dto = EquipmentDto.FromEntity(result.Equipment);
        return CreatedAtAction(nameof(GetEquipmentById), new { id = dto.Id }, dto);
    }

    // API-09: PUT /api/v1/equipment/{id}
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(EquipmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EquipmentDto>> UpdateEquipment(
        int id,
        [FromBody] UpsertEquipmentRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Equipment item #{id} was not found."));

        var result = await _equipmentService.UpdateAsync(
            id,
            request.EquipmentCode,
            request.Name,
            request.Description,
            cancellationToken);

        if (!result.Success || result.Equipment is null)
            return ApiErrorMapper.ToActionResult(result.Message, result.IsUnknownOutcome);

        return Ok(EquipmentDto.FromEntity(result.Equipment));
    }

    // API-16: GET /api/v1/equipment/{id}/borrowings
    [HttpGet("{id}/borrowings")]
    [ProducesResponseType(typeof(IReadOnlyList<BorrowingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<BorrowingDto>>> GetEquipmentBorrowings(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Equipment item #{id} was not found."));

        try
        {
            var records = await _queryService.GetEquipmentHistoryAsync(id, cancellationToken);
            return Ok(records.Select(BorrowingDto.FromEntity).ToList());
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new ApiErrorResponse("NOT_FOUND", ex.Message));
        }
    }
}