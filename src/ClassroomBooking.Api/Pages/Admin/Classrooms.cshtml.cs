using System.Xml.Linq;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages.Admin;

[Authorize(Roles = UserRoles.Admin)]
public class ClassroomsModel : PageModel
{
    private readonly IClassroomService _classroomService;

    public ClassroomsModel(IClassroomService classroomService)
    {
        _classroomService = classroomService;
    }

    public IReadOnlyList<ClassroomDto> Classrooms { get; private set; } = [];

    [BindProperty] public string Name { get; set; } = string.Empty;
    [BindProperty] public string Building { get; set; } = string.Empty;
    [BindProperty] public int Capacity { get; set; }
    [BindProperty] public string Type { get; set; } = string.Empty;
    [BindProperty] public string? Equipment { get; set; }

    [BindProperty] public Guid EditId { get; set; }
    [BindProperty] public string EditName { get; set; } = string.Empty;
    [BindProperty] public string EditBuilding { get; set; } = string.Empty;
    [BindProperty] public int EditCapacity { get; set; }
    [BindProperty] public string EditType { get; set; } = string.Empty;
    [BindProperty] public string? EditEquipment { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Classrooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _classroomService.CreateClassroomAsync(
                new CreateClassroomRequest(Name, Building, Capacity, Type, Equipment), cancellationToken);
            TempData["SuccessMessage"] = "Аудитория добавлена.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostStatusAsync(Guid classroomId, string status, CancellationToken cancellationToken)
    {
        try
        {
            await _classroomService.SetClassroomStatusAsync(classroomId, status, cancellationToken);
            TempData["SuccessMessage"] = "Состояние изменено.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _classroomService.UpdateClassroomAsync(
                EditId,
                new UpdateClassroomRequest(EditName, EditBuilding, EditCapacity, EditType, EditEquipment),
                cancellationToken);
            TempData["SuccessMessage"] = "Аудитория изменена.";
        }
        catch (ContractOperationException exception)
        {
            TempData["ErrorMessage"] = ErrorMessages.GetUserMessage(exception.ErrorCode);
        }
        return RedirectToPage();
    }
}
