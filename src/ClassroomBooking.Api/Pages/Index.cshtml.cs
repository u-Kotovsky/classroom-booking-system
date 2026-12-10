using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages;

public class IndexModel : PageModel
{
    private readonly IClassroomService _classroomService;

    public IndexModel(IClassroomService classroomService)
    {
        _classroomService = classroomService;
    }

    [BindProperty(SupportsGet = true)] public string? Building { get; set; }
    [BindProperty(SupportsGet = true)] public string? Type { get; set; }
    [BindProperty(SupportsGet = true)] public int? MinCapacity { get; set; }
    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    [BindProperty(SupportsGet = true)] public string? Equipment { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? StartTime { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? EndTime { get; set; }

    public IReadOnlyList<ClassroomDto> Classrooms { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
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
