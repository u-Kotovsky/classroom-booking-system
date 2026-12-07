using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClassroomBooking.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/bookings")]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpPost]
    public async Task<ActionResult<BookingDto>> Create(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.CreateBookingAsync(
            request with { UserId = User.GetUserId() },
            cancellationToken);
        return Created($"/api/bookings/{booking.Id}", booking);
    }

    [HttpGet]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> GetAll(CancellationToken cancellationToken)
    {
        var bookings = await _bookingService.GetAllBookingsAsync(cancellationToken);
        return Ok(bookings);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BookingDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.GetBookingAsync(id, cancellationToken);
        if (!User.IsInRole(UserRoles.Admin) && booking.UserId != User.GetUserId())
        {
            throw new ContractOperationException(ErrorCodes.Forbidden);
        }
        return Ok(booking);
    }

    [HttpGet("user/{userId:guid}")]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> GetByUser(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (!User.IsInRole(UserRoles.Admin) && userId != User.GetUserId())
        {
            throw new ContractOperationException(ErrorCodes.Forbidden);
        }
        var bookings = await _bookingService.GetUserBookingsAsync(userId, cancellationToken);
        return Ok(bookings);
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<ActionResult<BookingDto>> Approve(
        Guid id,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.ApproveBookingAsync(
            new ApproveBookingRequest(id, User.GetUserId()),
            cancellationToken);
        return Ok(booking);
    }

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<ActionResult<BookingDto>> Reject(
        Guid id,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.RejectBookingAsync(
            new RejectBookingRequest(id, User.GetUserId()),
            cancellationToken);
        return Ok(booking);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingDto>> Cancel(
        Guid id,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.CancelBookingAsync(
            id,
            User.GetUserId(),
            User.IsInRole(UserRoles.Admin),
            cancellationToken);
        return Ok(booking);
    }
}
