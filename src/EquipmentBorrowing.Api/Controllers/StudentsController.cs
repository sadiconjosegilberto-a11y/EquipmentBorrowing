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
[Route("api/v1/students")]
[Produces("application/json")]
public sealed class StudentsController : ControllerBase
{
    private readonly IStudentRepository _studentRepository;
    private readonly StudentManagementService _studentService;
    private readonly BorrowingQueryService _queryService;

    public StudentsController(
        IStudentRepository studentRepository,
        StudentManagementService studentService,
        BorrowingQueryService queryService)
    {
        _studentRepository = studentRepository;
        _studentService = studentService;
        _queryService = queryService;
    }

    // API-02: GET /api/v1/students
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<StudentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<StudentDto>>> GetStudents(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (Request.Query.ContainsKey("search") &&
            ((!string.IsNullOrEmpty(search) && string.IsNullOrWhiteSpace(search)) || (search?.Length > 100)))
        {
            return BadRequest(new ApiErrorResponse("INVALID_QUERY", "Search query must be non-blank text up to 100 characters."));
        }

        var students = await _studentRepository.GetAllAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            students = students
                .Where(s => s.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            s.StudentNumber.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return Ok(students.Select(StudentDto.FromEntity).ToList());
    }

    // API-03: GET /api/v1/students/{id}
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(StudentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StudentDto>> GetStudentById(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Student #{id} was not found."));

        var student = await _studentRepository.GetByIdAsync(id, cancellationToken);
        if (student is null)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Student #{id} was not found."));

        return Ok(StudentDto.FromEntity(student));
    }

    // API-04: POST /api/v1/students
    [HttpPost]
    [ProducesResponseType(typeof(StudentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StudentDto>> CreateStudent(
        [FromBody] UpsertStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _studentService.RegisterAsync(
            request.StudentNumber,
            request.FullName,
            request.Contact,
            cancellationToken);

        if (!result.Success || result.Student is null)
            return ApiErrorMapper.ToActionResult(result.Message, result.IsUnknownOutcome);

        var dto = StudentDto.FromEntity(result.Student);
        return CreatedAtAction(nameof(GetStudentById), new { id = dto.Id }, dto);
    }

    // API-05: PUT /api/v1/students/{id}
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(StudentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StudentDto>> UpdateStudent(
        int id,
        [FromBody] UpsertStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Student #{id} was not found."));

        var result = await _studentService.UpdateAsync(
            id,
            request.StudentNumber,
            request.FullName,
            request.Contact,
            cancellationToken);

        if (!result.Success || result.Student is null)
            return ApiErrorMapper.ToActionResult(result.Message, result.IsUnknownOutcome);

        return Ok(StudentDto.FromEntity(result.Student));
    }

    // API-06: PATCH /api/v1/students/{id}/eligibility
    [HttpPatch("{id}/eligibility")]
    [ProducesResponseType(typeof(StudentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<StudentDto>> UpdateStudentEligibility(
        int id,
        [FromBody] UpdateStudentEligibilityRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Student #{id} was not found."));

        var result = await _studentService.ChangeEligibilityAsync(
            id,
            request.IsEligible!.Value,
            cancellationToken);

        if (!result.Success || result.Student is null)
            return ApiErrorMapper.ToActionResult(result.Message, result.IsUnknownOutcome);

        return Ok(StudentDto.FromEntity(result.Student));
    }

    // API-15: GET /api/v1/students/{id}/borrowings
    [HttpGet("{id}/borrowings")]
    [ProducesResponseType(typeof(IReadOnlyList<BorrowingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<BorrowingDto>>> GetStudentBorrowings(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound(new ApiErrorResponse("NOT_FOUND", $"Student #{id} was not found."));

        try
        {
            var records = await _queryService.GetStudentHistoryAsync(id, cancellationToken);
            return Ok(records.Select(BorrowingDto.FromEntity).ToList());
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new ApiErrorResponse("NOT_FOUND", ex.Message));
        }
    }
}