using Core.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace Api.Middlewares;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;
    private readonly IDbContextFactory<ApplicationDbContext> _contextFactory;

    public ExceptionMiddleware(
        RequestDelegate next,
        ILogger<ExceptionMiddleware> logger,
        IDbContextFactory<ApplicationDbContext> contextFactory)
    {
        _next = next;
        _logger = logger;
        _contextFactory = contextFactory;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation(
                "La solicitud fue cancelada por el cliente.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Excepción no controlada al procesar la solicitud.");

            // No es posible reemplazar una respuesta que ya comenzó
            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();

            // Intentar guardar la excepción sin impedir la respuesta 500
            try
            {
                await using var dbContext =
                    await _contextFactory.CreateDbContextAsync();

                var error = new Error
                {
                    ExceptionType = ex.GetType().FullName ?? ex.GetType().Name,
                    RequestPath = context.Request.Path,
                    TraceId = Activity.Current?.TraceId.ToString(),
                    OccurredAtUtc = DateTime.UtcNow
                };

                dbContext.Add(error);
                await dbContext.SaveChangesAsync();
            }
            catch (Exception loggingException)
            {
                _logger.LogError(
                    loggingException,
                    "No se pudo guardar la excepción en la base de datos.");
            }

            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Error interno del servidor",
                Detail = "Ha ocurrido un error inesperado."
            };

            await Results.Problem(problemDetails).ExecuteAsync(context);
        }
    }
}
