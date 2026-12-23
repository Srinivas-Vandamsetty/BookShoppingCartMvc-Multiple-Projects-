using System.Security.Cryptography;
using System.Text.Json;
using BookShoppingCart.Business.Services;
using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using BookStoreCore.Pricing;
using BookStoreCore.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace BookShoppingCart.WebAPI.Controllers;

// Provides cart and checkout operations for the currently signed-in customer.
[ApiController, Authorize, Route("api/cart"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CartApiController(ICartService cart, CommerceOperations operations,
    ICurrentUser user, IDataProtectionProvider protection, TimeProvider clock) : ControllerBase
{
    private readonly ITimeLimitedDataProtector _quotes = protection.CreateProtector("BookVerse.ApiCheckoutQuote.v1").ToTimeLimitedDataProtector();
    private sealed record QuoteData(string Owner, Guid Key, string Coupon, string Fingerprint);

    // Returns cart lines and server-calculated totals.
    [HttpGet]
    public async Task<CartResponse> Get(
        [FromQuery, System.ComponentModel.DataAnnotations.StringLength(20)] string? coupon = null,
        CancellationToken ct = default)
    {
        // Pass the browser cancellation token through to the database query.
        var current = await cart.GetUserCart(ct);
        var quote = Price(current, coupon);
        return new(current.CartDetails.Select(d => new CartLineResponse(d.BookId, d.Quantity, d.Book.ToResponse())).ToList(),
            current.CartDetails.Sum(d => d.Quantity), quote.Subtotal, quote.Discount, quote.Shipping, quote.Total);
    }

    // Adds a quantity of a book to the current customer's cart.
    [HttpPost("items")]
    public Task<int> Add(CartItemRequest request, CancellationToken ct) => cart.AddItem(request.BookId, request.Quantity, ct);
    // Replaces the quantity for one cart item.
    [HttpPut("items/{bookId:int}")]
    public Task<int> Set(int bookId, CartQuantityRequest request, CancellationToken ct) => cart.SetQuantity(bookId, request.Quantity, ct);
    // Removes a cart item by setting its quantity to zero.
    [HttpDelete("items/{bookId:int}")]
    public async Task<IActionResult> Remove(int bookId, CancellationToken ct) { await cart.SetQuantity(bookId, 0, ct); return NoContent(); }
    // Decreases a cart item by one quantity.
    [HttpPost("items/{bookId:int}/decrement")]
    public Task<int> Decrement(int bookId, CancellationToken ct) => cart.RemoveItem(bookId, ct);

    // Creates a short-lived, tamper-protected quote before checkout.
    [HttpPost("quote")]
    public async Task<CheckoutQuoteResponse> Quote(QuoteRequest request, CancellationToken ct)
    {
        var current = await cart.GetUserCart(ct);
        if (current.CartDetails.Count == 0) throw new InvalidOperationException("Your cart is empty.");
        if (current.CartDetails.Any(d => d.Book.IsArchived || d.Quantity > (d.Book.Stock?.Quantity ?? 0)))
            throw new InvalidOperationException("Some cart quantities are no longer available. Review your cart.");
        var price = Price(current, request.CouponCode);
        var key = Guid.NewGuid();
        // Quotes expire after 15 minutes so an old price or cart cannot be checked out.
        var expires = clock.GetUtcNow().AddMinutes(15);
        var token = _quotes.Protect(JsonSerializer.Serialize(new QuoteData(user.UserId, key, Coupon(request.CouponCode),
            CartPricing.Fingerprint(current.CartDetails.Select(d => (d.BookId, d.Quantity, d.Book.Price))))), expires);
        return new(key, token, expires.UtcDateTime, price.Subtotal, price.Discount, price.Shipping, price.Total);
    }

    // Validates the quote and creates an order only after final customer confirmation.
    [HttpPost("checkout"), RequestSizeLimit(16384)]
    public async Task<ActionResult<CheckoutResponse>> Checkout(CheckoutModel request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.QuoteToken) || request.QuoteToken.Length > 4096)
            throw new ArgumentException("A valid checkout quote is required.");
        QuoteData? quote;
        try { quote = JsonSerializer.Deserialize<QuoteData>(_quotes.Unprotect(request.QuoteToken)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        { throw new ArgumentException("Your checkout quote expired or is invalid. Review your cart again."); }
        if (quote is null || quote.Owner != user.UserId || quote.Key != request.CheckoutKey || quote.Coupon != Coupon(request.CouponCode))
            throw new ArgumentException("Your checkout quote does not match this request.");
        // The fingerprint makes checkout fail safely if cart quantities or prices changed after quoting.
        request.ExpectedCartFingerprint = quote.Fingerprint;
        await cart.DoCheckout(request, ct);
        var order = await operations.FindCheckout(request.CheckoutKey, ct);
        return CreatedAtAction(nameof(OrdersController.Get), "Orders", new { orderId = order.Id }, new CheckoutResponse(order.Id, order.Total));
    }

    private static string Coupon(string? code) => code?.Trim().ToUpperInvariant() ?? "";
    private static CartQuote Price(ShoppingCart current, string? coupon) => CartPricing.Quote(
        current.CartDetails.Sum(d => d.Book.Price * d.Quantity), coupon, current.CartDetails.Count > 0);
}
