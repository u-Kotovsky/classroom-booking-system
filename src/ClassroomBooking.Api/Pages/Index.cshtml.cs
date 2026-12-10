using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages;

public class IndexModel : PageModel
{
    private readonly IClassroomService _classroomService;
    private readonly OrganizationTime _orgTime;

    public IndexModel(IClassroomService classroomService, OrganizationTime orgTime)
    {
        _classroomService = classroomService;
        _orgTime = orgTime;
    }

    [BindProperty(SupportsGet = true)] public string? Building { get; set; }
    [BindProperty(SupportsGet = true)] public string? Type { get; set; }
    [BindProperty(SupportsGet = true)] public int? MinCapacity { get; set; }
    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    [BindProperty(SupportsGet = true)] public string? Equipment { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? StartTime { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? EndTime { get; set; }

    public IReadOnlyList<ClassroomDto> Classrooms { get; private set; } = [];
    public IReadOnlyList<string> Buildings { get; private set; } = [];
    public IReadOnlyList<string> Types { get; private set; } = [];
    public string TimeZoneName => _orgTime.DisplayName;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var allClassrooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
        Buildings = allClassrooms.Select(c => c.Building).Distinct().OrderBy(b => b).ToList();
        Types = allClassrooms.Select(c => c.Type).Distinct().OrderBy(t => t).ToList();

        var filter = new ClassroomFilter(
            Building,
            Type,
            MinCapacity,
            Status,
            Equipment,
            StartTime,
            EndTime);
        Classrooms = await _classroomService.GetClassroomsAsync(filter, cancellationToken);
    }
}
