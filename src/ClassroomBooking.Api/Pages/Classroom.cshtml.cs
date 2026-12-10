using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages;

public class ClassroomModel : PageModel
{
    private readonly IClassroomService _classroomService;
    private readonly IScheduleQueryService _scheduleQueryService;
    private readonly IBookingService _bookingService;

    public ClassroomModel(
        IClassroomService classroomService,
        IScheduleQueryService scheduleQueryService,
        IBookingService bookingService)
    {
        _classroomService = classroomService;
        _scheduleQueryService = scheduleQueryService;
        _bookingService = bookingService;
    }

    public ClassroomDto Classroom { get; private set; } = default!;
    public IReadOnlyList<ScheduleSlotDto> Slots { get; private set; } = [];

    [BindProperty] public DateTime StartTime { get; set; }
    [BindProperty] public DateTime EndTime { get; set; }
    [BindProperty] public string Purpose { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        var classroom = await _classroomService.GetClassroomAsync(id, cancellationToken);
        if (classroom is null)
        {
            return NotFound();
        }
        Classroom = classroom;
        Slots = await _scheduleQueryService.GetClassroomSlotsAsync(id, null, null, cancellationToken);
        StartTime = DateTime.UtcNow.AddHours(1);
        EndTime = DateTime.UtcNow.AddHours(2);
        return Page();
    }

    public async Task<IActionResult> OnPostBookAsync(Guid id, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }
        try
        {
            var request = new CreateBookingRequest(User.GetUserId(), id, StartTime, EndTime, Purpose);
            var booking = await _bookingService.CreateBookingAsync(request, cancellationToken);
            TempData["SuccessMessage"] = $"Заявка {booking.Id} создана и ожидает подтверждения.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage(new { id });
    }
}
