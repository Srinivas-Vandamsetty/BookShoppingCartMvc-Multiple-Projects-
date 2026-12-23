using BookShoppingCart.Business.Services;
using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookShoppingCart.WebAPI.Controllers;

// Manages books; catalogue reads are public while writes require an administrator.
[ApiController, Route("api/books"), Authorize(Roles = "Admin")]
public sealed class BooksController(BookCatalogService books, IGenreService genres, CommerceOperations operations) : ControllerBase
{
    // Returns one active book for a public details page.
    [HttpGet("{bookId:int}"), AllowAnonymous, EnableRateLimiting("BooksPolicy")]
    public async Task<BookResponse> Get(int bookId, CancellationToken ct) => (await Find(bookId, ct)).ToResponse();

    // Returns current stock availability without exposing administrative inventory details.
    [HttpGet("{bookId:int}/availability"), AllowAnonymous, EnableRateLimiting("BooksPolicy")]
    public async Task<AvailabilityResponse> Availability(int bookId, CancellationToken ct)
    {
        var book = await Find(bookId, ct);
        var stock = book.Stock?.Quantity ?? 0;
        return new(bookId, stock, Math.Min(stock, 1000), stock > 0);
    }

    // Returns a paged list for the administrator's book-management page.
    [HttpGet("/api/admin/books")]
    public async Task<CommercePage<BookResponse>> AdminList(
        [FromQuery] int page = 1,
        CancellationToken ct = default) =>
        // Request cancellation reaches the EF Core query through the catalog service.
        CommercePage<BookResponse>.From((await books.GetBooksAsync(page, ct)).Select(b => b.ToResponse()), page);

    // Creates a book after validating the genre and cover filename.
    [HttpPost]
    public async Task<ActionResult<BookResponse>> Create(BookWriteRequest request, CancellationToken ct)
    {
        var book = await Map(request, 0, ct);
        await books.AddBookAsync(book, ct);
        return CreatedAtAction(nameof(Get), new { bookId = book.Id }, (await Find(book.Id, ct)).ToResponse());
    }

    // Updates an existing book using only approved request fields.
    [HttpPut("{bookId:int}")]
    public async Task<BookResponse> Update(int bookId, BookWriteRequest request, CancellationToken ct)
    {
        await books.UpdateBookAsync(await Map(request, bookId, ct), ct);
        return (await Find(bookId, ct)).ToResponse();
    }

    // Archives a book instead of removing order-history data.
    [HttpDelete("{bookId:int}")]
    public async Task<IActionResult> Archive(int bookId, CancellationToken ct)
    {
        // The service archives the book to preserve historical order information.
        await books.DeleteBookAsync(bookId, ct);
        return NoContent();
    }

    private async Task<Book> Find(int id, CancellationToken ct) => await operations.FindBook(id, ct)
        ?? throw new KeyNotFoundException("Book not found.");

    private async Task<Book> Map(BookWriteRequest request, int id, CancellationToken ct)
    {
        // Covers are managed by the existing MVC upload workflow. Accept filenames only.
        if (request.Image.Length > 0 && (!System.Text.RegularExpressions.Regex.IsMatch(request.Image,
                @"\A[a-zA-Z0-9][a-zA-Z0-9_.-]*\.(?:jpg|jpeg|png)\z", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                request.Image.Contains("..", StringComparison.Ordinal)))
            throw new ArgumentException("Invalid cover filename.");
        // Confirm that the referenced genre exists before creating or updating the book.
        if (await genres.GetGenreById(request.GenreId, ct) is null) throw new ArgumentException("Select a valid genre.");
        return new Book
        {
            Id = id,
            BookName = request.BookName,
            AuthorName = request.AuthorName,
            Price = request.Price,
            GenreId = request.GenreId,
            Image = request.Image
        };
    }
}
