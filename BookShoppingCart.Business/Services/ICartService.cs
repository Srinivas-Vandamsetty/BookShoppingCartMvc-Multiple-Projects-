using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using System.Threading.Tasks;

namespace BookShoppingCart.Business.Services
{
    // Handles cart operations: add, remove, retrieve, count items, and checkout
/// <summary>Defines cart changes, totals, and checkout processing for the current user.</summary>
public interface ICartService
    {
        Task<int> AddItem(int bookId, int quantity, CancellationToken cancellationToken = default);
        Task<int> SetQuantity(int bookId, int quantity, CancellationToken cancellationToken = default);
        Task<int> RemoveItem(int bookId, CancellationToken cancellationToken = default);
        Task<ShoppingCart> GetUserCart(CancellationToken cancellationToken = default);
        Task<int> GetCartItemCount(CancellationToken cancellationToken = default);
        Task<bool> DoCheckout(CheckoutModel model, CancellationToken cancellationToken = default);
    }
}
