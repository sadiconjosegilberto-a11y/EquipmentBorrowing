using System;
using System.Linq;
using System.Text.Json;
using EquipmentBorrowing.Api.Models;
using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Infrastructure.Persistence;
using EquipmentBorrowing.Infrastructure.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

var connectionString = Environment.GetEnvironmentVariable("EQUIPMENT_BORROWING_CONNECTION")
    ?? throw new InvalidOperationException(
        "Set the EQUIPMENT_BORROWING_CONNECTION environment variable before starting the API.");

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContextFactory<EquipmentBorrowingDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

builder.Services.AddSingleton<IDatabaseInitializer, PostgresDatabaseInitializer>();

builder.Services.AddScoped<IStudentRepository, EfStudentRepository>();
builder.Services.AddScoped<IEquipmentRepository, EfEquipmentRepository>();
builder.Services.AddScoped<IBorrowingRepository, EfBorrowingRepository>();

builder.Services.AddScoped<BorrowEquipmentService>();
builder.Services.AddScoped<ReturnEquipmentService>();
builder.Services.AddScoped<StudentManagementService>();
builder.Services.AddScoped<EquipmentManagementService>();
builder.Services.AddScoped<BorrowingQueryService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var firstError = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid request payload or parameter." : e.ErrorMessage)
                .FirstOrDefault() ?? "Invalid request payload or parameter.";

            return new BadRequestObjectResult(new ApiErrorResponse("VALIDATION_ERROR", firstError));
        };
    });

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        context.Response.ContentType = "application/json; charset=utf-8";

        if (exception is BadHttpRequestException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(
                new ApiErrorResponse("BAD_REQUEST", "Malformed HTTP request or JSON payload."));
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(
            new ApiErrorResponse("INTERNAL_ERROR", "Database or server operation failed. Verify PostgreSQL availability and try again."));
    });
});

app.UseStatusCodePages(async statusContext =>
{
    var response = statusContext.HttpContext.Response;
    if (response.HasStarted)
        return;

    response.ContentType = "application/json; charset=utf-8";

    if (response.StatusCode == StatusCodes.Status404NotFound)
    {
        await response.WriteAsJsonAsync(
            new ApiErrorResponse("NOT_FOUND", "The requested endpoint or resource was not found."));
    }
    else if (response.StatusCode == StatusCodes.Status405MethodNotAllowed)
    {
        await response.WriteAsJsonAsync(
            new ApiErrorResponse("METHOD_NOT_ALLOWED", "The HTTP method is not supported for this endpoint."));
    }
});

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
    await initializer.InitializeAsync();
}

app.MapOpenApi();
app.MapControllers();

app.Run();

public partial class Program { }