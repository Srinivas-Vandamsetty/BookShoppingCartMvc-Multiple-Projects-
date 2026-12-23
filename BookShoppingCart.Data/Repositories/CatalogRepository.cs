using BookShoppingCart.Data.Data;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BookShoppingCart.Data.Repositories;

/// <summary>
/// Defines simple asynchronous CRUD operations for integer-keyed entities.
/// </summary>
public interface IBaseRepository<T>
    where T : class, IEntity
{
    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    Task UpdateAsync(T entity, CancellationToken cancellationToken = default);

    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);

    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Defines persistence queries used by the book catalogue.
/// </summary>
public interface IBookRepository : IBaseRepository<Book>
{
    Task<IEnumerable<Book>> GetBooksWithGenres(int page = 1, int pageSize = 50);

    Task<IEnumerable<Book>> GetBooksWithGenresAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<bool> IsImageReferenced(string image);
}

/// <summary>
/// Defines lookup and relationship queries used by genre management.
/// </summary>
public interface IGenreRepository : IBaseRepository<Genre>
{
    Task<int> GetBookCount(
        int genreId,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<Genre>> GetAllWithBookCounts(
        CancellationToken cancellationToken = default);

    Task<bool> NameExists(
        string name,
        int exceptId = 0,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Provides reusable EF Core CRUD operations for catalogue entities.
/// </summary>
public class BaseRepository<T> : IBaseRepository<T>
    where T : class, IEntity
{
    protected readonly ApplicationDbContext Context;

    private readonly DbSet<T> _dbSet;

    public BaseRepository(ApplicationDbContext context)
    {
        Context = context;
        _dbSet = context.Set<T>();
    }

    public async Task AddAsync(
        T entity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        await _dbSet.AddAsync(entity, cancellationToken);
        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        T entity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var existing = await _dbSet.FindAsync(
            [entity.Id],
            cancellationToken);

        if (existing is null)
        {
            throw new KeyNotFoundException("Entity not found.");
        }

        Context.Entry(existing).CurrentValues.SetValues(entity);

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(
        T entity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        _dbSet.Remove(entity);

        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task<T?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _dbSet.FindAsync([id], cancellationToken);
    }

    public async Task<IEnumerable<T>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }
}

/// <summary>
/// Provides book-specific catalogue queries on top of basic CRUD operations.
/// </summary>
public class BookRepository : BaseRepository<Book>, IBookRepository
{
    public BookRepository(ApplicationDbContext context)
        : base(context)
    {
    }

    public Task<bool> IsImageReferenced(string image)
    {
        return Context.Books.AnyAsync(book => book.Image == image);
    }

    public Task<IEnumerable<Book>> GetBooksWithGenres(
        int page = 1,
        int pageSize = 50)
    {
        return GetBooksWithGenresAsync(
            page,
            pageSize,
            CancellationToken.None);
    }

    public async Task<IEnumerable<Book>> GetBooksWithGenresAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        return await Context.Books
            .AsNoTracking()
            .Where(book => !book.IsArchived)
            .Include(book => book.Genre)
            .OrderBy(book => book.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);
    }
}

/// <summary>
/// Provides genre lookups and book-reference counts.
/// </summary>
public sealed class GenreRepository : BaseRepository<Genre>, IGenreRepository
{
    public GenreRepository(ApplicationDbContext context)
        : base(context)
    {
    }

    public Task<bool> NameExists(
        string name,
        int exceptId = 0,
        CancellationToken cancellationToken = default)
    {
        return Context.Genres.AnyAsync(
            genre => genre.Id != exceptId && genre.GenreName == name,
            cancellationToken);
    }

    public Task<int> GetBookCount(
        int genreId,
        CancellationToken cancellationToken = default)
    {
        return Context.Books.CountAsync(
            book => book.GenreId == genreId,
            cancellationToken);
    }

    public async Task<IEnumerable<Genre>> GetAllWithBookCounts(
        CancellationToken cancellationToken = default)
    {
        return await Context.Genres
            .AsNoTracking()
            .OrderBy(genre => genre.GenreName)
            .Select(genre => new Genre
            {
                Id = genre.Id,
                GenreName = genre.GenreName,
                BookCount = genre.Books.Count()
            })
            .ToListAsync(cancellationToken);
    }
}

/// <summary>
/// Builds paged, filtered, read-only queries for the public catalogue.
/// </summary>
public class HomeRepository
{
    private readonly ApplicationDbContext _db;

    public HomeRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<Genre>> Genres(
        CancellationToken cancellationToken = default)
    {
        return await _db.Genres
            .AsNoTracking()
            .OrderBy(genre => genre.GenreName)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedBooks> SearchBooks(
        string sTerm = "",
        int genreId = 0,
        int page = 1,
        int pageSize = 12,
        CatalogSearchFilters? filters = null,
        CancellationToken ct = default)
    {
        var search = (sTerm ?? string.Empty).Trim();
        filters ??= new CatalogSearchFilters();

        var genreIds = filters.GenreIds
            .Where(id => id > 0)
            .Distinct()
            .Take(25)
            .ToArray();

        var author = (filters.Author ?? string.Empty).Trim();
        var sort = (filters.Sort ?? "id").Trim().ToLowerInvariant();

        if (search.Length > 100 ||
            author.Length > 100 ||
            genreId < 0 ||
            page < 1 ||
            page > 100000 ||
            pageSize is < 1 or > 100 ||
            filters.MinPrice is < 0 ||
            filters.MaxPrice is < 0 ||
            (filters.MinPrice.HasValue &&
             filters.MaxPrice.HasValue &&
             filters.MinPrice > filters.MaxPrice) ||
            sort is not ("id" or "title" or "price-asc" or "price-desc" or "newest"))
        {
            throw new ArgumentException("Invalid search or page parameters.");
        }

        var query = _db.Books
            .AsNoTracking()
            .Where(book => !book.IsArchived);

        if (genreId > 0)
        {
            query = query.Where(book => book.GenreId == genreId);
        }

        if (genreIds.Length > 0)
        {
            query = query.Where(book => genreIds.Contains(book.GenreId));
        }

        if (search.Length > 0)
        {
            query = query.Where(book =>
                book.BookName.Contains(search) ||
                book.AuthorName.Contains(search) ||
                book.Genre.GenreName.Contains(search));
        }

        if (author.Length > 0)
        {
            query = query.Where(book => book.AuthorName.Contains(author));
        }

        if (filters.MinPrice.HasValue)
        {
            query = query.Where(book => book.Price >= filters.MinPrice.Value);
        }

        if (filters.MaxPrice.HasValue)
        {
            query = query.Where(book => book.Price <= filters.MaxPrice.Value);
        }

        if (filters.InStock == true)
        {
            query = query.Where(book =>
                book.Stock != null &&
                book.Stock.Quantity > 0);
        }

        var count = await query.CountAsync(ct);
        var maximumPage = Math.Max(1, (count + pageSize - 1) / pageSize);
        page = Math.Min(page, maximumPage);

        query = sort switch
        {
            "price-asc" => query.OrderBy(book => book.Price),
            "price-desc" => query.OrderByDescending(book => book.Price),
            "newest" => query.OrderByDescending(book => book.Id),
            "title" => query.OrderBy(book => book.BookName).ThenBy(book => book.Id),
            _ => query.OrderBy(book => book.Id)
        };

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(book => new BookListDTO
            {
                Id = book.Id,
                BookName = book.BookName,
                AuthorName = book.AuthorName,
                Price = book.Price,
                Image = book.Image,
                GenreId = book.GenreId,
                GenreName = book.Genre.GenreName,
                Quantity = book.Stock == null ? 0 : book.Stock.Quantity
            })
            .ToListAsync(ct);

        return new PagedBooks
        {
            Items = items,
            TotalCount = count,
            Page = page,
            PageSize = pageSize
        };
    }
}
