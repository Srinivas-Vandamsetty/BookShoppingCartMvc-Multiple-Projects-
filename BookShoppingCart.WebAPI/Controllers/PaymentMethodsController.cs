using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookShoppingCart.WebAPI.Controllers;

/// <summary>
/// Lists payment methods supported by the application's mock checkout workflow.
/// </summary>
[ApiController]
[Route("api/payment-methods")]
public sealed class PaymentMethodsController : ControllerBase
{
    // Returns the public list of supported mock payment methods.
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PaymentMethodResponse[]>(StatusCodes.Status200OK)]
    public PaymentMethodResponse[] Get()
    {
        return CheckoutPaymentMethods.Available;
    }
}
