using BookShoppingCart.Models.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BookShoppingCart.Business.Services
{
/// <summary>Defines validation and management operations for book genres.</summary>
public interface IGenreService
    {
        Task<IEnumerable<Genre>> GetGenres(CancellationToken cancellationToken = default);
        Task<IEnumerable<Genre>> GetGenresWithBookCounts(CancellationToken cancellationToken = default);
        Task<Genre?> GetGenreById(int id, CancellationToken cancellationToken = default);
        Task AddGenre(Genre genre, CancellationToken cancellationToken = default);
        Task UpdateGenre(Genre genre, CancellationToken cancellationToken = default);
        Task DeleteGenre(int id, CancellationToken cancellationToken = default);
    }
}
