using System.Security.Claims;
using BookStoreCore.Security;

namespace BookShoppingCart.WebAPI.Security;

// Reads the authenticated user's identity and roles from the current JWT request.
public sealed class ApiCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ApiCurrentUser(
        IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string UserId
    {
        get
        {
            // The subject claim is the application's user ID.
            return _httpContextAccessor.HttpContext?.User.FindFirstValue("sub")
                ?? throw new UnauthorizedAccessException("Please sign in.");
        }
    }

    public bool IsAdmin
    {
        get
        {
            return _httpContextAccessor.HttpContext?.User.IsInRole("Admin") == true;
        }
    }

    public bool IsEmployee
    {
        get
        {
            return _httpContextAccessor.HttpContext?.User.IsInRole("Employee") == true;
        }
    }

    public bool CanManageOrders
    {
        get
        {
            return IsAdmin || IsEmployee;
        }
    }
}
