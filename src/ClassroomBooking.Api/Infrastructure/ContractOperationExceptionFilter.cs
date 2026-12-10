using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ClassroomBooking.Api.Infrastructure;

public sealed class ContractOperationExceptionFilter : IExceptionFilter
{
    private readonly ILogger<ContractOperationExceptionFilter> _logger;

    public ContractOperationExceptionFilter(ILogger<ContractOperationExceptionFilter> logger)
    {
        _logger = logger;
    }

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ContractOperationException contractException)
        {
            var statusCode = MapStatusCode(contractException.ErrorCode);

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(
                    context.Exception,
                    "Unknown contract error: {Operation} {Result} ErrorCode={ErrorCode}",
                    context.ActionDescriptor.DisplayName,
                    "Failed",
                    contractException.ErrorCode);
            }
            else
            {
                _logger.LogWarning(
                    "Request rejected: {Operation} {Result} ErrorCode={ErrorCode}",
                    context.ActionDescriptor.DisplayName,
                    "Rejected",
                    contractException.ErrorCode);
            }

            context.Result = CreateResult(statusCode, contractException.ErrorCode);
            context.ExceptionHandled = true;
            return;
        }

        _logger.LogError(
            context.Exception,
            "Unhandled error: {Operation} {Result}",
            context.ActionDescriptor.DisplayName,
            "Failed");

        context.Result = CreateResult(StatusCodes.Status500InternalServerError, ErrorCodes.InternalError);
        context.ExceptionHandled = true;
    }

    private static int MapStatusCode(string errorCode)
    {
        return errorCode switch
        {
            ErrorCodes.InvalidTimeInterval => StatusCodes.Status400BadRequest,
            ErrorCodes.InvalidRequest => StatusCodes.Status400BadRequest,
            ErrorCodes.InvalidBookingStatus => StatusCodes.Status400BadRequest,
            ErrorCodes.InvalidClassroomStatus => StatusCodes.Status400BadRequest,
            ErrorCodes.InvalidUserRole => StatusCodes.Status400BadRequest,
            ErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            ErrorCodes.BookingNotFound => StatusCodes.Status404NotFound,
            ErrorCodes.ClassroomNotFound => StatusCodes.Status404NotFound,
            ErrorCodes.UserNotFound => StatusCodes.Status404NotFound,
            ErrorCodes.ScheduleConflict => StatusCodes.Status409Conflict,
            ErrorCodes.SlotAlreadyReserved => StatusCodes.Status409Conflict,
            ErrorCodes.SlotNotReserved => StatusCodes.Status409Conflict,
            ErrorCodes.ClassroomUnavailable => StatusCodes.Status409Conflict,
            ErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
            ErrorCodes.BookingExpired => StatusCodes.Status409Conflict,
            ErrorCodes.ClassroomAlreadyExists => StatusCodes.Status409Conflict,
            ErrorCodes.StorageBusy => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };
    }

    private static ObjectResult CreateResult(int statusCode, string errorCode)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = "Ошибка выполнения операции",
            Detail = errorCode
        };

        problem.Extensions["errorCode"] = errorCode;

        return new ObjectResult(problem) { StatusCode = statusCode };
    }
}
