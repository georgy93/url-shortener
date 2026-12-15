namespace UrlShortener.Web.Middlewares;

using Domain.Exceptions;
using FluentValidation;
using Logging;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

internal sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var request = httpContext.Request;
        var response = httpContext.Response;
        var requestAborted = httpContext.RequestAborted;

        if (response.HasStarted)
        {
            logger.LogUnhandledExceptionAfterResponseStarted(exception, request.Method, request.Path);

            return false;
        }

        if (exception is OperationCanceledException && requestAborted.IsCancellationRequested)
        {
            logger.LogRequestAborted(request.Method, request.Path);

            response.StatusCode = StatusCodes.Status499ClientClosedRequest;

            return true;
        }

        var problemDetails = exception switch
        {
            ValidationException validationException => CreateValidationProblemDetails(validationException),
            // A body that isn't JSON or doesn't match the request type; thrown in Development, answered directly elsewhere.
            BadHttpRequestException badRequestException => CreateBadRequestProblemDetails(badRequestException),
            BusinessException businessException => CreateBusinessProblemDetails(request, businessException),
            _ => CreateUnexpectedProblemDetails(request, exception)
        };

        response.StatusCode = (int)problemDetails.Status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        });
    }

    private static HttpValidationProblemDetails CreateValidationProblemDetails(ValidationException exception)
    {
        var failures = exception.Errors;
        var errors = failures
            .GroupBy(failure => ToCamelCasePath(failure.PropertyName))
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());

        return new HttpValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred."
        };
    }

    private static ProblemDetails CreateBadRequestProblemDetails(BadHttpRequestException exception) => new()
    {
        Status = exception.StatusCode,
        Title = "The request is malformed.",
        Detail = exception.Message
    };

    private ProblemDetails CreateBusinessProblemDetails(HttpRequest request, BusinessException exception)
    {
        var exceptionType = exception.GetType();

        logger.LogHandledException(exceptionType.Name, request.Method, request.Path, exception.Message);

        return new ProblemDetails
        {
            Status = exception.HttpStatusCode,
            Detail = exception.Message
        };
    }

    private ProblemDetails CreateUnexpectedProblemDetails(HttpRequest request, Exception exception)
    {
        logger.LogUnhandledException(exception, request.Method, request.Path);

        return new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred."
        };
    }

    // "ExpiresAt" -> "expiresAt", matching the JSON the client sent.
    private static string ToCamelCasePath(string propertyName)
    {
        var segments = propertyName.Split('.');
        var namingPolicy = JsonNamingPolicy.CamelCase;

        return string.Join('.', segments.Select(namingPolicy.ConvertName));
    }
}
