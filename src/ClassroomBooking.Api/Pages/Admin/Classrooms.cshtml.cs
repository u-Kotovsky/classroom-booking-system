using System.ComponentModel.DataAnnotations;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    public IReadOnlyList<string> Buildings { get; private set; } = [];
    public IReadOnlyList<string> Types { get; private set; } = [];

    [BindProperty]
    [Required(ErrorMessage = "Укажите название.")]
    [StringLength(64, MinimumLength = 1, ErrorMessage = "Название должно быть от 1 до 64 символов.")]
    public string Name { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Укажите здание.")]
    [StringLength(64, MinimumLength = 1, ErrorMessage = "Здание должно быть от 1 до 64 символов.")]
    public string Building { get; set; } = string.Empty;

    [BindProperty]
    [Range(1, 10000, ErrorMessage = "Вместимость должна быть не менее 1.")]
    public int Capacity { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Укажите тип.")]
    [StringLength(64, MinimumLength = 1, ErrorMessage = "Тип должен быть от 1 до 64 символов.")]
    public string Type { get; set; } = string.Empty;

    [BindProperty]
    [StringLength(512, ErrorMessage = "Описание оборудования не должно превышать 512 символов.")]
    public string? Equipment { get; set; }

    [BindProperty] public Guid EditId { get; set; }
    [BindProperty] public string EditName { get; set; } = string.Empty;
    [BindProperty] public string EditBuilding { get; set; } = string.Empty;
    [BindProperty] public int EditCapacity { get; set; }
    [BindProperty] public string EditType { get; set; } = string.Empty;
    [BindProperty] public string? EditEquipment { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Classrooms = await _classroomService.GetClassroomsAsync(null, cancellationToken);
        Buildings = Classrooms.Select(c => c.Building).Distinct().OrderBy(b => b).ToList();
        Types = Classrooms.Select(c => c.Type).Distinct().OrderBy(t => t).ToList();
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await OnGetAsync(cancellationToken);
            return Page();
        }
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
