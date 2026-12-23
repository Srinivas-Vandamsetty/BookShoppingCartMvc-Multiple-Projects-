using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
namespace BookShoppingCart.Business.Services;

/// <summary>Applies genre validation and protects genres that are in use.</summary>
public class GenreService : IGenreService
{
    private readonly IGenreRepository _genres;

    public GenreService(IGenreRepository genres)
    {
        _genres = genres;
    }

    // Returns genres for catalogue selection and display.
    public Task<IEnumerable<Genre>> GetGenres(CancellationToken cancellationToken = default)
    {
        return _genres.GetAllAsync(cancellationToken);
    }

    public Task<IEnumerable<Genre>> GetGenresWithBookCounts(CancellationToken cancellationToken = default)
    {
        return _genres.GetAllWithBookCounts(cancellationToken);
    }

    public Task<Genre?> GetGenreById(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Invalid genre id.");
        }

        return _genres.GetByIdAsync(id, cancellationToken);
    }

    // Normalizes the name and prevents duplicate genres before a write.
    private async Task<string> Validate(Genre genre, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(genre);

        var name = genre.GenreName?.Trim();

        if (string.IsNullOrEmpty(name) || name.Length > 40)
        {
            throw new ArgumentException("Genre name must contain 1–40 characters.");
        }

        // Excludes the current genre during updates while enforcing unique names.
        if (await _genres.NameExists(name, genre.Id, cancellationToken))
        {
            throw new InvalidOperationException("Genre already exists.");
        }

        return name;
    }

    // Creates a new scalar entity instead of persisting a request-supplied object graph.
    public async Task AddGenre(Genre genre, CancellationToken cancellationToken = default)
    {
        var name = await Validate(genre, cancellationToken);

        var created = new Genre { GenreName = name };
        await _genres.AddAsync(created, cancellationToken);

        genre.Id = created.Id;
        genre.GenreName = created.GenreName;
    }

    // Updates only an existing genre after uniqueness validation.
    public async Task UpdateGenre(Genre genre, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(genre);

        if (genre.Id <= 0)
        {
            throw new ArgumentException("Invalid genre id.");
        }

        var name = await Validate(genre, cancellationToken);
        var existing = await _genres.GetByIdAsync(genre.Id, cancellationToken);

        if (existing is null)
        {
            throw new InvalidOperationException("Genre not found.");
        }

        existing.GenreName = name;
        await _genres.UpdateAsync(existing, cancellationToken);
    }

    // Rejects deletion when books still reference the genre.
    public async Task DeleteGenre(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            throw new ArgumentException("Invalid genre id.");
        }

        var genre = await _genres.GetByIdAsync(id, cancellationToken);

        if (genre is null)
        {
            throw new InvalidOperationException("Genre not found.");
        }

        // Checks the relationship before deleting to avoid deleting related books.
        var bookCount = await _genres.GetBookCount(id, cancellationToken);

        if (bookCount > 0)
        {
            throw new InvalidOperationException($"This genre is used by {bookCount} book(s) and cannot be deleted. Move or delete those books first.");
        }

        await _genres.DeleteAsync(genre, cancellationToken);
    }
}
