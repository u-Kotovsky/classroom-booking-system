using System.ComponentModel.DataAnnotations;
using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClassroomBooking.Api.Pages.Account;

[Authorize]
public class ChangePasswordModel : PageModel
{
    private readonly IUserService _userService;

    public ChangePasswordModel(IUserService userService)
    {
        _userService = userService;
    }

    [BindProperty]
    [Required(ErrorMessage = "Укажите текущий пароль.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Укажите новый пароль.")]
    [MinLength(8, ErrorMessage = "Новый пароль должен быть не менее 8 символов.")]
    public string NewPassword { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Повторите новый пароль.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Пароли не совпадают.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            await _userService.ChangePasswordAsync(
                User.GetUserId(), CurrentPassword, NewPassword, cancellationToken);
            TempData["SuccessMessage"] = "Пароль изменён.";
            return RedirectToPage("/MyBookings");
        }
        catch (ContractOperationException exception)
        {
            ModelState.AddModelError(string.Empty, ErrorMessages.GetUserMessage(exception.ErrorCode));
            return Page();
        }
    }
}
