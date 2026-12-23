using BookShoppingCart.Models.Models.DTOs;

using BookShoppingCartMvcUI.Models;
using BookShoppingCartMvcUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookShoppingCartMvcUI.Controllers;

[Authorize]
// Lets a signed-in customer view and update their own contact details.
public sealed class AccountController(CommerceApiClient api) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var profile = await LoadProfileAsync();
        return profile is null ? RedirectToAction("Login", "Auth") : View(profile);
    }

    [HttpPost]
    public async Task<IActionResult> Index(AccountProfileViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var profile = await LoadProfileAsync();
            model = profile is null
                ? model
                : new AccountProfileViewModel
                {
                    UserName = profile.UserName,
                    Email = profile.Email,
                    PhoneNumber = model.PhoneNumber
                };
            return View(model);
        }

        try
        {
            await api.Exchange<CustomerProfileResponse>(
                HttpMethod.Patch,
                "customers/me",
                new CustomerProfileRequest { PhoneNumber = model.PhoneNumber });

            TempData["successMessage"] = "Your profile has been updated.";
            return RedirectToAction(nameof(Index));
        }
        catch (CommerceApiException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            var profile = await LoadProfileAsync();
            model = profile is null
                ? model
                : new AccountProfileViewModel
                {
                    UserName = profile.UserName,
                    Email = profile.Email,
                    PhoneNumber = model.PhoneNumber
                };
            return View(model);
        }
    }

    private async Task<AccountProfileViewModel?> LoadProfileAsync()
    {
        // Always reload the profile from the API so the UI shows the latest saved data.
        try
        {
            var profile = await api.Get<CustomerProfileResponse>("customers/me");
            return new AccountProfileViewModel
            {
                UserName = profile.UserName,
                Email = profile.Email,
                PhoneNumber = profile.PhoneNumber
            };
        }
        catch (CommerceApiException exception)
        {
            TempData["errorMessage"] = exception.Message;
            return null;
        }
    }
}
