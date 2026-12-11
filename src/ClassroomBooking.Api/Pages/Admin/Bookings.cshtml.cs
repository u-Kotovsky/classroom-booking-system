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
    private readonly OrganizationTime _orgTime;
    private Dictionary<Guid, string> _classroomNames = new();
    private Dictionary<Guid, string> _userNames = new();

    public BookingsModel(
        IBookingService bookingService,
        IClassroomService classroomService,
        IUserService userService,
        OrganizationTime orgTime)
    {
        _bookingService = bookingService;
        _classroomService = classroomService;
        _userService = userService;
        _orgTime = orgTime;
    }

    [BindProperty(SupportsGet = true)] public string? FilterStatus { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? FilterClassroomId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? FilterFrom { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? FilterTo { get; set; }
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public int PageSize { get; set; } = 20;

    public IReadOnlyList<BookingDto> Bookings { get; private set; } = [];
    public IReadOnlyList<ClassroomDto> AllClassrooms { get; private set; } = [];
    public int TotalCount { get; private set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPrev => CurrentPage > 1;
    public bool HasNext => CurrentPage < TotalPages;

    public string ClassroomName(Guid id) => _classroomNames.GetValueOrDefault(id, id.ToString());
    public string UserName(Guid id) => _userNames.GetValueOrDefault(id, id.ToString());
    public string FormatTime(DateTime utc) => _orgTime.Format(utc);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        PageSize = Math.Clamp(PageSize, 1, 100);
        CurrentPage = Math.Max(1, CurrentPage);

        var allBookings = await _bookingService.GetAllBookingsAsync(cancellationToken);
        var filtered = allBookings.AsEnumerable();
        if (!string.IsNullOrEmpty(FilterStatus))
        {
            filtered = filtered.Where(b => b.Status == FilterStatus);
        }
        if (FilterClassroomId.HasValue)
        {
            filtered = filtered.Where(b => b.ClassroomId == FilterClassroomId.Value);
        }
        if (FilterFrom.HasValue)
        {
            var fromUtc = _orgTime.ToUtc(FilterFrom.Value.Date);
            filtered = filtered.Where(b => b.EndTime > fromUtc);
        }
        if (FilterTo.HasValue)
        {
            var toUtc = _orgTime.ToUtc(FilterTo.Value.Date.AddDays(1));
            filtered = filtered.Where(b => b.StartTime < toUtc);
        }
        var list = filtered.ToList();
        TotalCount = list.Count;
        CurrentPage = Math.Min(CurrentPage, Math.Max(1, TotalPages));
        Bookings = list.Skip((CurrentPage - 1) * PageSize).Take(PageSize).ToList();
        AllClassrooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
        _classroomNames = AllClassrooms.ToDictionary(r => r.Id, r => r.Name);
        var users = await _userService.GetUsersAsync(cancellationToken);
        _userNames = users.ToDictionary(u => u.Id, u => u.FullName);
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
        return RedirectToPage("/Admin/Bookings", new { FilterStatus, FilterClassroomId, FilterFrom, FilterTo, CurrentPage, PageSize });
    }
}
