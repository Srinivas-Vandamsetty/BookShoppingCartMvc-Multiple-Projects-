using System.ComponentModel.DataAnnotations;


namespace BookShoppingCartMvcUI.Models;

public sealed class AccountProfileViewModel
{
    public string UserName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    [Phone]
    [StringLength(30)]
    [Display(Name = "Phone number")]
    public string? PhoneNumber { get; set; }
}
