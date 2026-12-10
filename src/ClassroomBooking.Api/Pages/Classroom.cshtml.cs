using System.ComponentModel.DataAnnotations;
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
    private readonly OrganizationTime _orgTime;

    public ClassroomModel(
        IClassroomService classroomService,
        IScheduleQueryService scheduleQueryService,
        IBookingService bookingService,
        OrganizationTime orgTime)
    {
        _classroomService = classroomService;
        _scheduleQueryService = scheduleQueryService;
        _bookingService = bookingService;
        _orgTime = orgTime;
    }

    public ClassroomDto Classroom { get; private set; } = default!;
    public IReadOnlyList<ScheduleSlotDto> Slots { get; private set; } = [];
    public ILookup<string, ScheduleSlotDto> SlotsByDay { get; private set; } =
        Enumerable.Empty<ScheduleSlotDto>().ToLookup(s => s.StartTime.ToString("dd.MM.yyyy"));
    public bool CanBook { get; private set; }

    [BindProperty]
    [Required(ErrorMessage = "Укажите время начала.")]
    public DateTime StartTime { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Укажите время окончания.")]
    public DateTime EndTime { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Укажите цель бронирования.")]
    [StringLength(256, MinimumLength = 1, ErrorMessage = "Цель должна быть от 1 до 256 символов.")]
    public string Purpose { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)] public DateTime? ScheduleFrom { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? ScheduleTo { get; set; }

    public string FormatSlotTime(DateTime utc) => _orgTime.FormatTime(utc);
    public string FormatSlotDate(DateTime utc) => _orgTime.FormatDate(utc);
    public string FormatForInput(DateTime utc) => _orgTime.FormatForInput(utc);

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        var classroom = await _classroomService.GetClassroomAsync(id, cancellationToken);
        if (classroom is null)
        {
            return NotFound();
        }
        Classroom = classroom;
        CanBook = classroom.Status == ClassroomStatuses.Available;

        var from = ScheduleFrom.HasValue ? ContractTime.ToUtc(ScheduleFrom.Value) : (DateTime?)null;
        var to = ScheduleTo.HasValue ? ContractTime.ToUtc(ScheduleTo.Value.Date.AddDays(1)) : (DateTime?)null;

        Slots = await _scheduleQueryService.GetClassroomSlotsAsync(id, from, to, cancellationToken);
        SlotsByDay = Slots.ToLookup(s => _orgTime.FormatDate(s.StartTime));

        StartTime = _orgTime.ToOrg(DateTime.UtcNow.AddHours(1));
        EndTime = _orgTime.ToOrg(DateTime.UtcNow.AddHours(2));
        return Page();
    }

    public async Task<IActionResult> OnPostBookAsync(Guid id, CancellationToken cancellationToken)
    {
        var classroom = await _classroomService.GetClassroomAsync(id, cancellationToken);
        if (classroom is null)
        {
            return NotFound();
        }
        Classroom = classroom;
        CanBook = classroom.Status == ClassroomStatuses.Available;

        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }

        if (!CanBook)
        {
            TempData["ErrorMessage"] = "Аудитория недоступна для бронирования.";
            return RedirectToPage(new { id });
        }

        if (!ModelState.IsValid)
        {
            await LoadScheduleAsync(id, cancellationToken);
            return Page();
        }

        if (EndTime <= StartTime)
        {
            ModelState.AddModelError(string.Empty, "Время окончания должно быть позже времени начала.");
            await LoadScheduleAsync(id, cancellationToken);
            return Page();
        }

        try
        {
            var startUtc = _orgTime.ToUtc(StartTime);
            var endUtc = _orgTime.ToUtc(EndTime);
            var request = new CreateBookingRequest(User.GetUserId(), id, startUtc, endUtc, Purpose);
            var booking = await _bookingService.CreateBookingAsync(request, cancellationToken);
            TempData["SuccessMessage"] = $"Заявка создана и ожидает подтверждения администратора.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage("/Classroom", new { id });
    }

    private async Task LoadScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        var from = ScheduleFrom.HasValue ? ContractTime.ToUtc(ScheduleFrom.Value) : (DateTime?)null;
        var to = ScheduleTo.HasValue ? ContractTime.ToUtc(ScheduleTo.Value.Date.AddDays(1)) : (DateTime?)null;
        Slots = await _scheduleQueryService.GetClassroomSlotsAsync(id, from, to, cancellationToken);
        SlotsByDay = Slots.ToLookup(s => _orgTime.FormatDate(s.StartTime));
    }
}
