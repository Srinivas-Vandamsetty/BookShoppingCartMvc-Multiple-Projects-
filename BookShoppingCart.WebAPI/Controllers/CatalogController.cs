using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BookShoppingCart.Business.Services;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookShoppingCart.WebAPI.Controllers;

/// <summary>
/// Provides the public catalogue endpoints while preserving the existing Home API routes.
/// </summary>
[ApiController]
[Route("api/home")]
public sealed class CatalogController(HomeService home) : ControllerBase
{
    // Keeps the original list-shaped catalogue response for existing clients.
    [HttpGet("GetBooks")]
    [AllowAnonymous]
    [EnableRateLimiting("BooksPolicy")]
    public async Task<ActionResult<IEnumerable<Book>>> GetBooks([FromQuery] LegacyBooksQuery query, CancellationToken ct)
    {
        // An omitted search term means "show every book", not a validation error.
        var result = await home.SearchBooks(query.STerm ?? string.Empty, query.GenreId, query.Page, query.PageSize, ct: ct);

        Response.Headers["X-Total-Count"] = result.TotalCount.ToString(CultureInfo.InvariantCulture);

        // Preserves the legacy list-shaped response while newer clients use GetBooksPage.
        var books = result.Items.Select(book => new Book
        {
            Id = book.Id,
            BookName = book.BookName,
            AuthorName = book.AuthorName,
            Price = book.Price,
            GenreId = book.GenreId,
            GenreName = book.GenreName,
            Image = book.Image,
            Quantity = book.Quantity
        });

        return Ok(books);
    }

    // Returns the paged and filterable catalogue response used by newer screens.
    [HttpGet("GetBooksPage")]
    [AllowAnonymous]
    [EnableRateLimiting("BooksPolicy")]
    public async Task<ActionResult<PagedBooks>> GetBooksPage([FromQuery] CatalogBooksPageQuery query, CancellationToken ct)
    {
        var genreIds = (query.GenreIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => int.TryParse(value, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToArray();

        var filters = new CatalogSearchFilters
        {
            GenreIds = genreIds,
            Author = query.Author ?? string.Empty,
            MinPrice = query.MinPrice,
            MaxPrice = query.MaxPrice,
            InStock = query.InStock,
            Sort = query.Sort
        };

        // An omitted search term means "show every book", not a validation error.
        return Ok(await home.SearchBooks(query.STerm ?? string.Empty, query.GenreId, query.Page, query.PageSize, filters, ct));
    }

    // Returns genres for public catalogue filters.
    [HttpGet("GetGenres")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<GenreDTO>>> GetGenres(CancellationToken ct)
    {
        var genres = await home.GetGenres(ct);
        return Ok(genres.Select(genre => new GenreDTO { Id = genre.Id, GenreName = genre.GenreName }));
    }
}

/// <summary>
/// Query parameters supported by the legacy list-shaped catalogue endpoint.
/// </summary>
public class LegacyBooksQuery
{
    [StringLength(100)]
    // Nullable avoids ASP.NET Core treating an empty optional query value as required.
    public string? STerm { get; init; }

    [Range(0, int.MaxValue)]
    public int GenreId { get; init; }

    [Range(1, 100000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 10;
}

/// <summary>
/// Query parameters used by the modern paged catalogue endpoint.
/// </summary>
public sealed class CatalogBooksPageQuery : LegacyBooksQuery
{
    [StringLength(250)]
    public string? GenreIds { get; init; }

    [StringLength(100)]
    public string? Author { get; init; }

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal? MinPrice { get; init; }

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal? MaxPrice { get; init; }

    public bool? InStock { get; init; }

    [Required, RegularExpression("^(id|title|price-asc|price-desc|newest)$")]
    public string Sort { get; init; } = "id";
}
