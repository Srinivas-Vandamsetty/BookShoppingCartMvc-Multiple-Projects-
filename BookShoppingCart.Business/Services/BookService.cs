using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookStoreCore.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BookShoppingCart.Business.Services;

/// <summary>Applies catalogue validation and archive rules to books.</summary>
public class BookCatalogService : IBookService
{
    private readonly IBookRepository _books;
    private readonly ILogger<BookCatalogService> _logger;

    public BookCatalogService(
        IBookRepository books,
        ILogger<BookCatalogService>? logger = null)
    {
        _books = books;
        _logger = logger ?? NullLogger<BookCatalogService>.Instance;
    }

    // Reads fresh immutable database state because genres can be edited by a separate host.
    public Task<IEnumerable<Book>> GetBooks(int page = 1)
    {
        if (page is < 1 or > 100000)
        {
            throw new ArgumentException("Invalid page.");
        }

        return _books.GetBooksWithGenres(page, 50);
    }

    /// <summary>
    /// Returns an administrator page while allowing an aborted HTTP request to cancel the database query.
    /// </summary>
    public Task<IEnumerable<Book>> GetBooksAsync(int page, CancellationToken cancellationToken)
    {
        if (page is < 1 or > 100000)
        {
            throw new ArgumentException("Invalid page.");
        }

        return _books.GetBooksWithGenresAsync(page, 50, cancellationToken);
    }

    // Returns an active book and hides archived books from normal operations.
    public async Task<Book> GetBookById(int id)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Invalid book id.");
        }

        var book = await _books.GetByIdAsync(id);

        if (book is null || book.IsArchived)
        {
            throw new KeyNotFoundException("Book not found.");
        }

        return book;
    }

    /// <summary>
    /// Returns one active book and forwards cancellation to the repository query.
    /// </summary>
    public async Task<Book> GetBookByIdAsync(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Invalid book id.");
        }

        var book = await _books.GetByIdAsync(id, cancellationToken);

        if (book is null || book.IsArchived)
        {
            throw new KeyNotFoundException("Book not found.");
        }

        return book;
    }

    // Lets derived/internal workflows check whether a cover image is still in use.
    protected Task<bool> IsImageReferenced(string image)
    {
        return _books.IsImageReferenced(image);
    }

    // Validates and normalizes fields before they reach the repository.
    private static void Validate(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        if (string.IsNullOrWhiteSpace(book.BookName) || book.BookName.Trim().Length > 40)
        {
            throw new ArgumentException("Book name must contain 1–40 characters.");
        }

        if (string.IsNullOrWhiteSpace(book.AuthorName) || book.AuthorName.Trim().Length > 40)
        {
            throw new ArgumentException("Author name must contain 1–40 characters.");
        }

        if (book.Price <= 0 || book.Price > 999999999.99m || decimal.Round(book.Price, 2) != book.Price)
        {
            throw new ArgumentException("Price must be positive with at most two decimal places.");
        }

        if (book.GenreId <= 0)
        {
            throw new ArgumentException("Select a valid genre.");
        }

        // Stores normalized text so validation and database values stay consistent.
        book.BookName = book.BookName.Trim();
        book.AuthorName = book.AuthorName.Trim();
    }

    // Validates, persists, and records creation of a catalogue item.
    public async Task AddBook(Book book)
    {
        Validate(book);
        await _books.AddAsync(book);
        _logger.LogInformation("Created book {BookId}", book.Id);
    }

    /// <summary>
    /// Creates a book and propagates API-request cancellation to the database write.
    /// </summary>
    public async Task AddBookAsync(Book book, CancellationToken cancellationToken)
    {
        Validate(book);
        await _books.AddAsync(book, cancellationToken);

        _logger.LogInformation("Created book {BookId}", book.Id);
    }

    // Confirms the book is active before applying validated updates.
    public async Task UpdateBook(Book book)
    {
        Validate(book);
        await GetBookById(book.Id);
        await _books.UpdateAsync(book);
        _logger.LogInformation("Updated book {BookId}", book.Id);
    }

    /// <summary>
    /// Updates a book and propagates API-request cancellation to each database operation.
    /// </summary>
    public async Task UpdateBookAsync(Book book, CancellationToken cancellationToken)
    {
        Validate(book);
        await GetBookByIdAsync(book.Id, cancellationToken);
        await _books.UpdateAsync(book, cancellationToken);

        _logger.LogInformation("Updated book {BookId}", book.Id);
    }

    // Archives rather than physically deletes books to preserve order history.
    public async Task DeleteBook(int id)
    {
        var book = await GetBookById(id);
        book.IsArchived = true;
        await _books.UpdateAsync(book);
        _logger.LogInformation("Archived book {BookId}; order history and assets retained", id);
    }

    /// <summary>
    /// Archives a book while allowing a cancelled API request to stop the write operation.
    /// </summary>
    public async Task DeleteBookAsync(int id, CancellationToken cancellationToken)
    {
        var book = await GetBookByIdAsync(id, cancellationToken);
        book.IsArchived = true;

        await _books.UpdateAsync(book, cancellationToken);

        _logger.LogInformation("Archived book {BookId}; order history and assets retained", id);
    }
}
