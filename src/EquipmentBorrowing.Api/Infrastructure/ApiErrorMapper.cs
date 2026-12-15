using System;
using EquipmentBorrowing.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EquipmentBorrowing.Api.Infrastructure;

public static class ApiErrorMapper
{
    public static ObjectResult ToActionResult(string message, bool isUnknownOutcome = false)
    {
        if (isUnknownOutcome ||
            message.Contains("Database connection or operation failed", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Connection was interrupted", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Simulated fault", StringComparison.OrdinalIgnoreCase))
        {
            return new ObjectResult(new ApiErrorResponse("DATABASE_ERROR", message))
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }

        if (message.Contains("no longer exists", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("does not exist", StringComparison.OrdinalIgnoreCase))
        {
            return new ObjectResult(new ApiErrorResponse("NOT_FOUND", message))
            {
                StatusCode = StatusCodes.Status404NotFound
            };
        }

        if (message.Contains("already registered", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("already assigned", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("already exists", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("restricted from borrowing", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("limit exceeded", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("currently unavailable", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("already been returned", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("uniqueness or single-active-borrowing constraint", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("modified or removed by another operation", StringComparison.OrdinalIgnoreCase))
        {
            return new ObjectResult(new ApiErrorResponse("CONFLICT", message))
            {
                StatusCode = StatusCodes.Status409Conflict
            };
        }

        return new ObjectResult(new ApiErrorResponse("VALIDATION_ERROR", message))
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
    }
}