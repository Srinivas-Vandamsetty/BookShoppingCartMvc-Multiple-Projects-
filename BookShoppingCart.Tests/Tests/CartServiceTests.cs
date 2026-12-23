using BookShoppingCart.Business.Services;
using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using Moq;

namespace BookShoppingCart.Tests.Tests
{
    // Verifies cart-service validation and repository calls without using a real database.
    public class CartServiceTests
    {
        private readonly Mock<ICartRepository> _cartRepoMock;
        private readonly CartService _cartService;

        public CartServiceTests()
        {
            _cartRepoMock = new Mock<ICartRepository>();
            _cartService = new CartService(_cartRepoMock.Object);
        }

        [Fact]
        public async Task AddItem_ValidInput_ReturnsResult()
        {
            _cartRepoMock
                .Setup(r => r.AddItem(1, 2, It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var result = await _cartService.AddItem(1, 2);

            Assert.Equal(1, result);
            _cartRepoMock.Verify(r => r.AddItem(1, 2, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task AddItem_InvalidBookId_ThrowsException()
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                _cartService.AddItem(0, 1));
        }

        [Fact]
        public async Task AddItem_InvalidQty_ThrowsException()
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                _cartService.AddItem(1, 0));
        }

        [Fact]
        public async Task RemoveItem_ValidId_ReturnsResult()
        {
            _cartRepoMock
                .Setup(r => r.RemoveItem(1, It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var result = await _cartService.RemoveItem(1);

            Assert.Equal(1, result);
        }

        [Fact]
        public async Task RemoveItem_InvalidId_ThrowsException()
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                _cartService.RemoveItem(0));
        }

        [Fact]
        public async Task GetUserCart_Valid_ReturnsCart()
        {
            var cart = new ShoppingCart { Id = 1 };

            _cartRepoMock
                .Setup(r => r.GetUserCart(It.IsAny<CancellationToken>()))
                .ReturnsAsync(cart);

            var result = await _cartService.GetUserCart();

            Assert.Equal(1, result.Id);
        }

        [Fact]
        public async Task GetUserCart_Null_ThrowsException()
        {
            _cartRepoMock
                .Setup(r => r.GetUserCart(It.IsAny<CancellationToken>()))
                .ReturnsAsync((ShoppingCart)null!);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _cartService.GetUserCart());
        }

        [Fact]
        public async Task GetCartItemCount_ReturnsCountForCurrentUser()
        {
            _cartRepoMock
                .Setup(r => r.GetCartItemCount(It.IsAny<CancellationToken>()))
                .ReturnsAsync(5);

            var result = await _cartService.GetCartItemCount();

            Assert.Equal(5, result);
        }

        [Fact]
        public async Task SetQuantity_ValidInput_ReturnsResult()
        {
            _cartRepoMock.Setup(r => r.SetQuantity(1, 3, It.IsAny<CancellationToken>())).ReturnsAsync(3);

            var result = await _cartService.SetQuantity(1, 3);

            Assert.Equal(3, result);
            _cartRepoMock.Verify(r => r.SetQuantity(1, 3, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task DoCheckout_InvalidPaymentMethod_ThrowsException()
        {
            var model = new CheckoutModel
            {
                PaymentMethod = "",
                TotalAmount = 100
            };

            await Assert.ThrowsAsync<ArgumentException>(() =>
                _cartService.DoCheckout(model));
        }
    }
}
