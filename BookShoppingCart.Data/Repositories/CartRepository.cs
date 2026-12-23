using System.Data;
using System.ComponentModel.DataAnnotations;
using BookShoppingCart.Data.Data;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using BookStoreCore.Pricing;
using BookStoreCore.Security;
using Microsoft.EntityFrameworkCore;

namespace BookShoppingCart.Data.Repositories;

/// <summary>Persists the current user's cart and executes atomic checkout operations.</summary>
public class CartRepository : ICartRepository
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUser _currentUser;

    // Replaces the primary constructor with a normal constructor and explicit fields.
    public CartRepository(ApplicationDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    // Adds a book line while checking the current catalogue and available stock.
    public async Task<int> AddItem(int bookId, int qty, CancellationToken cancellationToken = default)
    {
        // Validate the input.
        if (bookId <= 0 || qty is < 1 or > CartPricing.MaxQuantity)
        {
            throw new ArgumentException("Invalid book or quantity (maximum 1000).");
        }

        var userId = _currentUser.UserId;

        // Keep the cart write and returned quantity in one transaction.
        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Make sure the book exists and read its stock.
        var (book, available) = await GetAvailableBookAsync(bookId, cancellationToken);

        // Load the cart, or create it if the user has none.
        var cart = await GetCart(userId, cancellationToken);

        if (cart is null)
        {
            cart = new ShoppingCart { UserId = userId };
            _db.ShoppingCarts.Add(cart);
        }

        // Calculate the new quantity and check the limits.
        var line = cart.CartDetails.SingleOrDefault(d => d.BookId == bookId);
        var quantity = checked((line?.Quantity ?? 0) + qty);

        if (quantity > CartPricing.MaxQuantity || quantity > available)
        {
            throw new InvalidOperationException("Requested quantity is not available.");
        }

        if (line is null && cart.CartDetails.Count >= 100)
        {
            throw new InvalidOperationException("A cart can contain at most 100 different books.");
        }

        // Add a new line or update the existing one.
        if (line is null)
        {
            cart.CartDetails.Add(new CartDetail { BookId = bookId, Quantity = quantity });
        }
        else
        {
            line.Quantity = quantity;
        }

        await _db.SaveChangesAsync(cancellationToken);

        // Calculates the current item count before returning it to the caller.
        var itemCount = cart.CartDetails.Sum(detail => detail.Quantity);

        await tx.CommitAsync(cancellationToken);

        return itemCount;
    }

    // Replaces a line quantity; zero removes the line from the cart.
    public async Task<int> SetQuantity(int bookId, int quantity, CancellationToken cancellationToken = default)
    {
        if (bookId <= 0 || quantity is < 0 or > CartPricing.MaxQuantity)
        {
            throw new ArgumentException("Invalid quantity.");
        }

        var owner = _currentUser.UserId;

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var cart = await GetCart(owner, cancellationToken);
        var line = cart?.CartDetails.SingleOrDefault(d => d.BookId == bookId);

        if (line is null && quantity > 0)
        {
            throw new KeyNotFoundException("Cart item not found.");
        }

        if (line is not null)
        {
            if (quantity == 0)
            {
                // Quantity zero means remove the line.
                _db.CartDetails.Remove(line);
                cart!.CartDetails.Remove(line);
            }
            else
            {
                var (book, available) = await GetAvailableBookAsync(bookId, cancellationToken);

                if (quantity > available)
                {
                    throw new InvalidOperationException("Requested quantity is not available.");
                }

                line.Quantity = quantity;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        var itemCount = cart?.CartDetails.Sum(detail => detail.Quantity) ?? 0;

        await tx.CommitAsync(cancellationToken);

        return itemCount;
    }

    // Removes one unit or the final cart line for a book.
    public async Task<int> RemoveItem(int bookId, CancellationToken cancellationToken = default)
    {
        if (bookId <= 0)
        {
            throw new ArgumentException("Invalid book.");
        }

        var userId = _currentUser.UserId;

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var cart = await GetCart(userId, cancellationToken);
        var line = cart?.CartDetails.SingleOrDefault(d => d.BookId == bookId);

        if (line is not null)
        {
            if (line.Quantity <= 1)
            {
                // Last unit: remove the whole line.
                _db.CartDetails.Remove(line);
                cart!.CartDetails.Remove(line);
            }
            else
            {
                // More than one unit: remove just one.
                line.Quantity--;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        var itemCount = cart?.CartDetails.Sum(detail => detail.Quantity) ?? 0;

        await tx.CommitAsync(cancellationToken);

        return itemCount;
    }

    // Loads a read-only cart graph for display, returning an empty cart when none exists.
    public async Task<ShoppingCart> GetUserCart(CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;

        var cart = await _db.ShoppingCarts
            .AsNoTracking()
            .Include(c => c.CartDetails).ThenInclude(d => d.Book).ThenInclude(b => b.Stock)
            .Include(c => c.CartDetails).ThenInclude(d => d.Book).ThenInclude(b => b.Genre)
            .AsSplitQuery()
            .SingleOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        return cart ?? new ShoppingCart { UserId = userId };
    }

    // Loads a tracked cart only for its owner so mutations can be persisted safely.
    public Task<ShoppingCart?> GetCart(string userId, CancellationToken cancellationToken = default)
    {
        if (userId != _currentUser.UserId)
        {
            throw new UnauthorizedAccessException();
        }

        return _db.ShoppingCarts
            .Include(c => c.CartDetails)
            .SingleOrDefaultAsync(c => c.UserId == userId, cancellationToken);
    }

    // Sums quantities rather than lines so the header shows the true item count.
    public async Task<int> GetCartItemCount(CancellationToken cancellationToken = default)
    {
        var owner = _currentUser.UserId;

        var total = await _db.CartDetails
            .Where(d => d.ShoppingCart.UserId == owner)
            .SumAsync(d => (int?)d.Quantity, cancellationToken);

        return total ?? 0;
    }

    // Converts the cart into one idempotent order after payment and stock validation.
    public async Task<bool> DoCheckout(CheckoutModel model, CancellationToken cancellationToken = default)
    {
        // Validate the checkout form.
        ArgumentNullException.ThrowIfNull(model);

        Validator.ValidateObject(model, new ValidationContext(model), true);

        var paymentMethod = CheckoutPaymentMethods.Normalize(model.PaymentMethod);

        if (model.CheckoutKey == Guid.Empty)
        {
            throw new ArgumentException("Checkout key is required.");
        }

        var userId = _currentUser.UserId;

        // Start a transaction.
        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        // A retry with the same key returns success without creating a duplicate order.
        var alreadyOrdered = await _db.Orders
            .AnyAsync(o => o.UserId == userId && o.CheckoutKey == model.CheckoutKey, cancellationToken);

        if (alreadyOrdered)
        {
            await tx.CommitAsync(cancellationToken);

            return true;
        }

        // Load the cart and make sure it is valid.
        var cart = await GetCart(userId, cancellationToken);

        if (cart is null || cart.CartDetails.Count == 0)
        {
            throw new InvalidOperationException("Your cart is empty.");
        }

        var lines = cart.CartDetails.OrderBy(d => d.BookId).ToList();

        if (lines.Count > 100)
        {
            throw new InvalidOperationException("A cart can contain at most 100 different books.");
        }

        if (lines.Any(d => d.Quantity is < 1 or > CartPricing.MaxQuantity))
        {
            throw new InvalidOperationException("Invalid cart quantity.");
        }

        // Load the current books (active only) for the cart lines.
        var ids = lines.Select(d => d.BookId).ToArray();

        var books = await _db.Books
            .AsNoTracking()
            .Include(b => b.Genre)
            .Where(b => ids.Contains(b.Id) && !b.IsArchived)
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        if (books.Count != lines.Count)
        {
            throw new InvalidOperationException("A book in your cart is no longer available.");
        }

        // Reject checkout when prices changed after the customer reviewed the cart.
        if (model.ExpectedCartFingerprint is not null)
        {
            var currentFingerprint = CartPricing.Fingerprint(
                lines.Select(d => (d.BookId, d.Quantity, books[d.BookId].Price)));

            if (model.ExpectedCartFingerprint != currentFingerprint)
            {
                throw new InvalidOperationException("Cart prices changed. Please review the updated total.");
            }
        }

        // Calculate all totals server-side; never trust a total supplied by the browser.
        var subtotal = lines.Sum(d => books[d.BookId].Price * d.Quantity);
        var quote = CartPricing.Quote(subtotal, model.CouponCode);

        if (!CheckoutPaymentMethods.AuthorizeSandbox(model, quote.Total))
        {
            throw new InvalidOperationException("Payment could not be authorized.");
        }

        // Find the "Pending" order status.
        var pending = await _db.OrderStatuses
            .SingleOrDefaultAsync(s => s.StatusName == "Pending", cancellationToken);

        if (pending is null)
        {
            throw new InvalidOperationException("Order statuses are not initialized.");
        }

        // Build the order.
        var order = new Order
        {
            UserId = userId,
            CheckoutKey = model.CheckoutKey,
            Name = model.Name.Trim(),
            Email = model.Email.Trim(),
            MobileNumber = model.MobileNumber.Trim(),
            Address = model.Address.Trim(),
            PaymentMethod = paymentMethod,
            IsPaid = paymentMethod != CheckoutPaymentMethods.Cash,
            OrderStatusId = pending.Id,
            Subtotal = quote.Subtotal,
            Discount = quote.Discount,
            Shipping = quote.Shipping,
            Total = quote.Total,
            CouponCode = model.CouponCode?.Trim().ToUpperInvariant()
        };

        // Conditionally decrease each stock row to prevent overselling during concurrent checkout.
        foreach (var line in lines)
        {
            var changed = await _db.Stocks
                .Where(s => s.BookId == line.BookId && s.Quantity >= line.Quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(s => s.Quantity, s => s.Quantity - line.Quantity),
                    cancellationToken);

            if (changed != 1)
            {
                throw new InvalidOperationException("Stock changed. Please review your cart.");
            }

            var book = books[line.BookId];

            // Copy the book details into the order line, so history stays correct if the book changes later.
            order.OrderDetail.Add(new OrderDetail
            {
                BookId = book.Id,
                Quantity = line.Quantity,
                UnitPrice = book.Price,
                BookName = book.BookName,
                AuthorName = book.AuthorName,
                GenreName = book.Genre.GenreName
            });
        }

        // Save the order, empty the cart, and commit.
        _db.Orders.Add(order);
        _db.CartDetails.RemoveRange(lines);

        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return true;
    }

    // Retrieves a purchasable book and its current stock level for cart validation.
    private async Task<(Book Book, int Available)> GetAvailableBookAsync(int bookId, CancellationToken cancellationToken)
    {
        var book = await _db.Books
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == bookId && !candidate.IsArchived, cancellationToken);

        if (book is null)
        {
            throw new KeyNotFoundException("Book not found.");
        }

        var available = await _db.Stocks
            .Where(stock => stock.BookId == bookId)
            .Select(stock => stock.Quantity)
            .SingleOrDefaultAsync(cancellationToken);

        return (book, available);
    }
}