using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using System;
using System.Threading.Tasks;

namespace BookShoppingCart.Business.Services
{
    /// <summary>Validates cart requests before delegating persistence to the cart repository.</summary>
    public class CartService : ICartService
    {
        private readonly ICartRepository _cartRepo;

        public CartService(ICartRepository cartRepo)
        {
            _cartRepo = cartRepo;
        }

        // Adds a positive quantity while enforcing the shared maximum cart quantity.
        public Task<int> AddItem(int bookId, int quantity, CancellationToken cancellationToken = default)
        {
            if (bookId <= 0)
            {
                throw new ArgumentException("Invalid book id.");
            }

            if (quantity <= 0 || quantity > BookStoreCore.Pricing.CartPricing.MaxQuantity)
            {
                throw new ArgumentException("Quantity must be greater than zero.");
            }

            return _cartRepo.AddItem(bookId, quantity, cancellationToken);
        }

        // Allows zero to remove a line, but never accepts a negative quantity.
        public Task<int> SetQuantity(int bookId, int quantity, CancellationToken cancellationToken = default)
        {
            if (bookId <= 0)
            {
                throw new ArgumentException("Invalid book id.");
            }

            if (quantity is < 0 or > BookStoreCore.Pricing.CartPricing.MaxQuantity)
            {
                throw new ArgumentException("Invalid quantity.");
            }

            return _cartRepo.SetQuantity(bookId, quantity, cancellationToken);
        }

        // Removes one unit or the final line through the repository.
        public Task<int> RemoveItem(int bookId, CancellationToken cancellationToken = default)
        {
            if (bookId <= 0)
            {
                throw new ArgumentException("Invalid book id.");
            }

            return _cartRepo.RemoveItem(bookId, cancellationToken);
        }

        // Returns the current user's cart, including an empty cart when none has been persisted.
        public async Task<ShoppingCart> GetUserCart(CancellationToken cancellationToken = default)
        {
            var cart = await _cartRepo.GetUserCart(cancellationToken);

            if (cart == null)
            {
                throw new InvalidOperationException("Cart repository returned no cart.");
            }

            return cart;
        }

        public Task<int> GetCartItemCount(CancellationToken cancellationToken = default)
        {
            return _cartRepo.GetCartItemCount(cancellationToken);
        }

        // Verifies the minimum checkout request before payment and order processing begins.
        public Task<bool> DoCheckout(CheckoutModel model, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(model);

            if (string.IsNullOrWhiteSpace(model.PaymentMethod))
            {
                throw new ArgumentException("Payment method is required.");
            }

            return _cartRepo.DoCheckout(model, cancellationToken);
        }
    }
}
