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

    [BindProperty] public string CurrentPassword { get; set; } = string.Empty;
    [BindProperty] public string NewPassword { get; set; } = string.Empty;
    [BindProperty] public string ConfirmPassword { get; set; } = string.Empty;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (NewPassword != ConfirmPassword)
        {
            ModelState.AddModelError(string.Empty, "Новый пароль и повтор не совпадают.");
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
            ModelState.AddModelError(string.Empty, exception.ErrorCode);
            return Page();
        }
    }
}
