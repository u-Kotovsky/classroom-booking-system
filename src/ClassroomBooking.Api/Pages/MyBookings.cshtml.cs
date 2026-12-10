using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages;

[Authorize]
public class MyBookingsModel : PageModel
{
    private readonly IBookingService _bookingService;
    private readonly IClassroomService _classroomService;
    private readonly OrganizationTime _orgTime;
    private Dictionary<Guid, string> _classroomNames = new();

    public MyBookingsModel(
        IBookingService bookingService,
        IClassroomService classroomService,
        OrganizationTime orgTime)
    {
        _bookingService = bookingService;
        _classroomService = classroomService;
        _orgTime = orgTime;
    }

    public IReadOnlyList<BookingDto> Bookings { get; private set; } = [];
    public string ClassroomName(Guid classroomId) =>
        _classroomNames.GetValueOrDefault(classroomId, classroomId.ToString());
    public string FormatTime(DateTime utc) => _orgTime.Format(utc);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Bookings = await _bookingService.GetUserBookingsAsync(User.GetUserId(), cancellationToken);
        var rooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
        _classroomNames = rooms.ToDictionary(room => room.Id, room => room.Name);
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        try
        {
            await _bookingService.CancelBookingAsync(
                bookingId,
                User.GetUserId(),
                User.IsInRole(UserRoles.Admin),
                cancellationToken);
            TempData["SuccessMessage"] = "Заявка отменена.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage();
    }
}
