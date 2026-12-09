using GymX.Domain.Common.Models;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Common.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public abstract class ApiControllerBase : ControllerBase
    {
        private ISender? _sender;
        protected ISender Sender => _sender ??= HttpContext.RequestServices.GetRequiredService<ISender>();
        protected IActionResult HandleResult<T>(Result<T> result, string? message = null)
        {
            if (result.IsSuccess)
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    return Ok(new { success = true, data = result.Value, message });
                }
                return Ok(new { success = true, data = result.Value });
            }
            return MapErrorToResponse(result.Error);
        }

        protected IActionResult HandleResult(Result result, string? message = null)
        {
            if (result.IsSuccess)
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    return Ok(new { success = true, message });
                }
                return Ok(new { success = true });
            }
            return MapErrorToResponse(result.Error);
        }

        protected IActionResult HandleCreatedResult<T>(string actionName, object routeValues, Result<T> result, string? message = null)
        {
            if (result.IsSuccess)
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    return CreatedAtAction(actionName, routeValues, new { success = true, data = result.Value, message });
                }
                return CreatedAtAction(actionName, routeValues, new { success = true, data = result.Value });
            }
            return MapErrorToResponse(result.Error);
        }

        private IActionResult MapErrorToResponse(Error error)
        {
            var response = new
            {
                success = false,
                error = new
                {
                    code = error.Code,
                    messageKey = error.ResolvedMessageKey,
                    description = error.Description,
                    type = error.Type.ToString()
                }
            };
            return error.Type switch
            {
                ErrorType.NotFound => NotFound(response),
                ErrorType.Validation => BadRequest(response),
                ErrorType.Unauthorized => Unauthorized(response),
                ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, response),
                ErrorType.Conflict => Conflict(response),
                _ => BadRequest(response)
            };
        }
    }
}
