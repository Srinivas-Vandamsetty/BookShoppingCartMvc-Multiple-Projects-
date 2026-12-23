using System.ComponentModel.DataAnnotations;

namespace BookShoppingCart.Models.Models.DTOs;

// Contains the customer, payment-test, and quote data required to confirm checkout.
public class CheckoutModel
{
    [Required]
    [MaxLength(30)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(30)]
    public string Email { get; set; } = string.Empty;
    [Required]
    [Phone, MaxLength(30)]
    public string MobileNumber { get; set; } = string.Empty;
    [Required]
    [MaxLength(200)]
    public string Address { get; set; } = string.Empty;

    [Required]
    // Card and UPI values are validated for the sandbox only and must never be persisted or logged.
    public string PaymentMethod { get; set; } = string.Empty;
    [StringLength(80)] public string? CardholderName { get; set; }
    [StringLength(25)] public string? CardNumber { get; set; }
    [StringLength(5)] public string? CardExpiry { get; set; }
    [StringLength(4)] public string? CardCvv { get; set; }
    [StringLength(100)] public string? UpiId { get; set; }

    // Display only; posted totals are never used to place an order.
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public decimal TotalAmount { get; set; }
    [MaxLength(20)] public string? CouponCode { get; set; }
    // Prevents the same confirmed checkout from creating duplicate orders on retry.
    public Guid CheckoutKey { get; set; }
    // Protects the server-generated quote from client-side modification.
    public string QuoteToken { get; set; } = "";
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public string? ExpectedCartFingerprint { get; set; }
}
