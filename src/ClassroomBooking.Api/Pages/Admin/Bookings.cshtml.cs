using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages.Admin;

[Authorize(Roles = UserRoles.Admin)]
public class BookingsModel : PageModel
{
    private readonly IBookingService _bookingService;
    private readonly IClassroomService _classroomService;
    private readonly IUserService _userService;
    private Dictionary<Guid, string> _classroomNames = new();
    private Dictionary<Guid, string> _userNames = new();

    public BookingsModel(
        IBookingService bookingService,
        IClassroomService classroomService,
        IUserService userService)
    {
        _bookingService = bookingService;
        _classroomService = classroomService;
        _userService = userService;
    }

    public IReadOnlyList<BookingDto> Bookings { get; private set; } = [];

    public string ClassroomName(Guid id) => _classroomNames.GetValueOrDefault(id, id.ToString());
    public string UserName(Guid id) => _userNames.GetValueOrDefault(id, id.ToString());

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Bookings = await _bookingService.GetAllBookingsAsync(cancellationToken);
        var rooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
        _classroomNames = rooms.ToDictionary(room => room.Id, room => room.Name);
        var users = await _userService.GetUsersAsync(cancellationToken);
        _userNames = users.ToDictionary(user => user.Id, user => user.FullName);
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid bookingId, CancellationToken cancellationToken)
        => await ExecuteAsync(() => _bookingService.ApproveBookingAsync(
            new ApproveBookingRequest(bookingId, User.GetUserId()), cancellationToken), "Заявка подтверждена.");

    public async Task<IActionResult> OnPostRejectAsync(Guid bookingId, CancellationToken cancellationToken)
        => await ExecuteAsync(() => _bookingService.RejectBookingAsync(
            new RejectBookingRequest(bookingId, User.GetUserId()), cancellationToken), "Заявка отклонена.");

    public async Task<IActionResult> OnPostCancelAsync(Guid bookingId, CancellationToken cancellationToken)
        => await ExecuteAsync(() => _bookingService.CancelBookingAsync(
            bookingId, User.GetUserId(), isAdmin: true, cancellationToken), "Бронирование отменено.");

    private async Task<IActionResult> ExecuteAsync(Func<Task<BookingDto>> action, string successMessage)
    {
        try
        {
            await action();
            TempData["SuccessMessage"] = successMessage;
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage();
    }
}
