using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using BookStoreCore.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookShoppingCart.WebAPI.Controllers;

// Lets a signed-in customer view and update only their own profile.
[ApiController]
[Authorize]
[Route("api/customers/me")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CustomersController(
    IAuthenticationUserRepository users,
    ICurrentUser currentUser) : ControllerBase
{
    private readonly IAuthenticationUserRepository _users = users;
    private readonly ICurrentUser _currentUser = currentUser;

    // Returns the current customer's non-sensitive profile information.
    [HttpGet]
    public async Task<CustomerProfileResponse> Get(
        CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);

        return Map(user);
    }

    // Updates the current customer's optional phone number.
    [HttpPatch]
    public async Task<CustomerProfileResponse> Update(
        CustomerProfileRequest request,
        CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);
        var phoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
            ? null
            : request.PhoneNumber.Trim();

        if (phoneNumber != user.PhoneNumber)
        {
            // Only the phone number is editable through this endpoint.
            await _users.UpdatePhoneNumberAsync(
                user.Id,
                phoneNumber,
                cancellationToken);

            user.PhoneNumber = phoneNumber;
        }

        return Map(user);
    }

    // Loads the caller's record using the user ID from the validated JWT.
    private async Task<AuthenticationUser> FindCurrentUserAsync(
        CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(
            _currentUser.UserId,
            cancellationToken);

        return user ?? throw new KeyNotFoundException("Customer not found.");
    }

    private static CustomerProfileResponse Map(
        AuthenticationUser user)
    {
        return new CustomerProfileResponse(
            user.Id,
            user.UserName,
            user.Email,
            user.PhoneNumber,
            user.EmailConfirmed);
    }
}
