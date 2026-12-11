using System.ComponentModel.DataAnnotations;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages.Admin;

[Authorize(Roles = UserRoles.Admin)]
public class UsersModel : PageModel
{
    private readonly IUserService _userService;

    public UsersModel(IUserService userService)
    {
        _userService = userService;
    }

    public IReadOnlyList<UserDto> Users { get; private set; } = [];

    [BindProperty]
    [Required(ErrorMessage = "Укажите ФИО.")]
    [StringLength(128, MinimumLength = 1, ErrorMessage = "ФИО должно быть от 1 до 128 символов.")]
    public string FullName { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Укажите e-mail.")]
    [EmailAddress(ErrorMessage = "Некорректный формат e-mail.")]
    [StringLength(128, ErrorMessage = "E-mail не должен превышать 128 символов.")]
    public string Email { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Выберите роль.")]
    public string Role { get; set; } = UserRoles.Student;

    [BindProperty]
    [Required(ErrorMessage = "Укажите пароль.")]
    [MinLength(8, ErrorMessage = "Пароль должен быть не менее 8 символов.")]
    public string Password { get; set; } = string.Empty;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Users = await _userService.GetUsersAsync(cancellationToken);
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
            await _userService.CreateUserAsync(new CreateUserRequest(FullName, Email, Role, Password), cancellationToken);
            TempData["SuccessMessage"] = "Пользователь добавлен.";
        }
        catch (ContractOperationException exception)
        {
            ModelState.AddModelError(string.Empty, ErrorMessages.GetUserMessage(exception.ErrorCode));
            await OnGetAsync(cancellationToken);
            return Page();
        }
        return RedirectToPage();
    }
}
