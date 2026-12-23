using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using System.Threading.Tasks;

namespace BookShoppingCart.Data.Repositories
{
    /// <summary>Defines persistence operations for the authenticated user's shopping cart.</summary>
    public interface ICartRepository
    {
        Task<int> AddItem(int bookId, int qty, CancellationToken cancellationToken = default);
        Task<int> SetQuantity(int bookId, int quantity, CancellationToken cancellationToken = default);
        Task<int> RemoveItem(int bookId, CancellationToken cancellationToken = default);
        Task<ShoppingCart> GetUserCart(CancellationToken cancellationToken = default);
        Task<int> GetCartItemCount(CancellationToken cancellationToken = default);
        Task<bool> DoCheckout(CheckoutModel model, CancellationToken cancellationToken = default);
    }
}
