using System.Text.Json;
using GymX.Application.Common.Exceptions;
using GymX.Domain.Constants;
using GymX.Domain.Exceptions;

namespace GymX.Api.Common.Middleware;

public class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IHostEnvironment environment)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception occurred while processing request: {Path}", context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    private Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var (statusCode, payload) = exception switch
        {
            ValidationException validationEx => (
                StatusCodes.Status400BadRequest,
                (object)new
                {
                    success = false,
                    error = new
                    {
                        code = ErrorCodes.Common.ValidationError,
                        messageKey = ErrorCodes.Common.ValidationError,
                        description = validationEx.Errors.Values.SelectMany(v => v).FirstOrDefault() ?? "Dữ liệu đầu vào không hợp lệ.",
                        type = "Validation"
                    },
                    errors = validationEx.Errors
                }
            ),
            UniqueConstraintException uniqueEx => (
                StatusCodes.Status409Conflict,
                new
                {
                    success = false,
                    error = new
                    {
                        code = "common.unique_constraint",
                        messageKey = "common.unique_constraint",
                        description = uniqueEx.Message,
                        type = "Conflict"
                    }
                }
            ),
            DomainException domainEx => (
                StatusCodes.Status400BadRequest,
                new
                {
                    success = false,
                    error = new
                    {
                        code = domainEx.Code,
                        messageKey = domainEx.Code,
                        description = domainEx.Message,
                        type = "Validation"
                    }
                }
            ),
            NotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                new
                {
                    success = false,
                    error = new
                    {
                        code = ErrorCodes.Common.NotFound,
                        messageKey = ErrorCodes.Common.NotFound,
                        description = notFoundEx.Message,
                        type = "NotFound"
                    }
                }
            ),
            ForbiddenAccessException => (
                StatusCodes.Status403Forbidden,
                new
                {
                    success = false,
                    error = new
                    {
                        code = ErrorCodes.Common.Forbidden,
                        messageKey = ErrorCodes.Common.Forbidden,
                        description = "Bạn không có quyền truy cập tài nguyên này.",
                        type = "Forbidden"
                    }
                }
            ),
            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                new
                {
                    success = false,
                    error = new
                    {
                        code = ErrorCodes.Common.Unauthorized,
                        messageKey = ErrorCodes.Common.Unauthorized,
                        description = "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.",
                        type = "Unauthorized"
                    }
                }
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                new
                {
                    success = false,
                    error = new
                    {
                        code = ErrorCodes.Common.InternalServerError,
                        messageKey = ErrorCodes.Common.InternalServerError,
                        description = environment.IsDevelopment() ? exception.Message : "Đã xảy ra lỗi hệ thống.",
                        type = "Failure"
                    }
                }
            )
        };

        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }
}
