using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages.Admin;

[Authorize(Roles = UserRoles.Admin)]
public class BlocksModel : PageModel
{
    private readonly IClassroomService _classroomService;
    private readonly IScheduleQueryService _scheduleQueryService;
    private readonly IScheduleBlockService _blockService;
    private readonly OrganizationTime _orgTime;
    private Dictionary<Guid, string> _classroomNames = new();

    public BlocksModel(
        IClassroomService classroomService,
        IScheduleQueryService scheduleQueryService,
        IScheduleBlockService blockService,
        OrganizationTime orgTime)
    {
        _classroomService = classroomService;
        _scheduleQueryService = scheduleQueryService;
        _blockService = blockService;
        _orgTime = orgTime;
    }

    public IReadOnlyList<ClassroomDto> Classrooms { get; private set; } = [];
    public IReadOnlyList<ScheduleSlotDto> BlockedSlots { get; private set; } = [];

    [BindProperty] public Guid BlockClassroomId { get; set; }
    [BindProperty] public DateTime BlockStartTime { get; set; }
    [BindProperty] public DateTime BlockEndTime { get; set; }

    public string ClassroomName(Guid id) => _classroomNames.GetValueOrDefault(id, id.ToString());
    public string FormatTime(DateTime utc) => _orgTime.Format(utc);

    public async Task OnGetAsync(CancellationToken cancellationToken) => await LoadAsync(cancellationToken);

    public async Task<IActionResult> OnPostBlockAsync(CancellationToken cancellationToken)
    {
        if (BlockClassroomId == Guid.Empty)
        {
            ModelState.AddModelError(nameof(BlockClassroomId), "Выберите аудиторию.");
        }
        if (BlockStartTime == default)
        {
            ModelState.AddModelError(nameof(BlockStartTime), "Укажите время начала блокировки.");
        }
        if (BlockEndTime == default)
        {
            ModelState.AddModelError(nameof(BlockEndTime), "Укажите время окончания блокировки.");
        }
        if (BlockStartTime != default && BlockEndTime != default && BlockEndTime <= BlockStartTime)
        {
            ModelState.AddModelError(string.Empty, "Время окончания должно быть позже времени начала.");
        }
        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }
        try
        {
            var startUtc = _orgTime.ToUtc(BlockStartTime);
            var endUtc = _orgTime.ToUtc(BlockEndTime);
            await _blockService.BlockSlotAsync(
                new BlockSlotRequest(BlockClassroomId, startUtc, endUtc), cancellationToken);
            TempData["SuccessMessage"] = "Интервал заблокирован.";
            return RedirectToPage();
        }
        catch (ContractOperationException exception)
        {
            ModelState.AddModelError(string.Empty, ErrorMessages.GetUserMessage(exception.ErrorCode));
            await LoadAsync(cancellationToken);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostUnblockAsync(Guid classroomId, Guid slotId, CancellationToken cancellationToken)
    {
        try
        {
            await _blockService.UnblockSlotAsync(classroomId, slotId, cancellationToken);
            TempData["SuccessMessage"] = "Блокировка снята.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Classrooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
        _classroomNames = Classrooms.ToDictionary(room => room.Id, room => room.Name);
        var blocked = new List<ScheduleSlotDto>();
        foreach (var classroom in Classrooms)
        {
            var slots = await _scheduleQueryService.GetClassroomSlotsAsync(classroom.Id, null, null, cancellationToken);
            blocked.AddRange(slots.Where(slot => slot.Status == SlotStatuses.Blocked));
        }
        BlockedSlots = blocked.OrderBy(slot => slot.StartTime).ToList();
        if (BlockStartTime == default)
        {
            BlockStartTime = _orgTime.ToOrg(DateTime.UtcNow.AddHours(1));
        }
        if (BlockEndTime == default)
        {
            BlockEndTime = _orgTime.ToOrg(DateTime.UtcNow.AddHours(2));
        }
    }
}
