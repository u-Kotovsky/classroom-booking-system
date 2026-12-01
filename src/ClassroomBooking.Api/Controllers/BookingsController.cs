using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace ClassroomBooking.Api.Controllers;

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
        var booking = await _bookingService.CreateBookingAsync(request, cancellationToken);
        return Created($"/api/bookings/{booking.Id}", booking);
    }

    [HttpGet]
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
        return Ok(booking);
    }

    [HttpGet("user/{userId:guid}")]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> GetByUser(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var bookings = await _bookingService.GetUserBookingsAsync(userId, cancellationToken);
        return Ok(bookings);
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<BookingDto>> Approve(
        Guid id,
        ApproveBookingRequest request,
        CancellationToken cancellationToken)
    {
        var approveRequest = request with { BookingId = id };
        var booking = await _bookingService.ApproveBookingAsync(approveRequest, cancellationToken);
        return Ok(booking);
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<BookingDto>> Reject(
        Guid id,
        RejectBookingRequest request,
        CancellationToken cancellationToken)
    {
        var rejectRequest = request with { BookingId = id };
        var booking = await _bookingService.RejectBookingAsync(rejectRequest, cancellationToken);
        return Ok(booking);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingDto>> Cancel(
        Guid id,
        [FromQuery] Guid userId,
        [FromQuery] bool isAdmin,
        CancellationToken cancellationToken)
    {
        var booking = await _bookingService.CancelBookingAsync(id, userId, isAdmin, cancellationToken);
        return Ok(booking);
    }
}
