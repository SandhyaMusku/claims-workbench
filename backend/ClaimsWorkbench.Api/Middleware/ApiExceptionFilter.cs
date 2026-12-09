using ClaimsWorkbench.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ClaimsWorkbench.Api.Middleware;

// One place that turns domain exceptions into consistent ProblemDetails responses.
public class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var (status, title) = context.Exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            BadRequestException => (StatusCodes.Status400BadRequest, "Invalid request"),
            InvalidTransitionException => (StatusCodes.Status409Conflict, "Invalid transition"),
            ConcurrencyConflictException => (StatusCodes.Status409Conflict, "Stale data"),
            _ => (0, "")
        };

        if (status == 0) return; // unknown errors keep ASP.NET's default 500 handling

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = context.Exception.Message
        })
        { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
