using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BookShoppingCart.Business.Services;

/// <summary>Provides the public catalogue search and genre-listing operations.</summary>
public class HomeService
{
    private readonly HomeRepository _homeRepository;

    public HomeService(HomeRepository homeRepository)
    {
        _homeRepository = homeRepository;
    }

    // Passes validated search and paging options to the repository query.
    public Task<BookShoppingCart.Models.Models.DTOs.PagedBooks> SearchBooks(
        string sTerm = "",
        int genreId = 0,
        int page = 1,
        int pageSize = 12,
        BookShoppingCart.Models.Models.DTOs.CatalogSearchFilters? filters = null,
        CancellationToken ct = default)
    {
        return _homeRepository.SearchBooks(sTerm, genreId, page, pageSize, filters, ct);
    }

    // Returns genres used by catalogue filters and navigation.
    public Task<IEnumerable<Genre>> GetGenres(CancellationToken cancellationToken = default)
    {
        return _homeRepository.Genres(cancellationToken);
    }
}
