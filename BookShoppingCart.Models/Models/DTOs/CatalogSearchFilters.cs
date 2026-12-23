namespace BookShoppingCart.Models.Models.DTOs;

// Normalized optional filters used by the catalogue query.
public sealed class CatalogSearchFilters
{
    public IReadOnlyCollection<int> GenreIds { get; init; } = [];
    public string Author { get; init; } = string.Empty;
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public bool? InStock { get; init; }
    // The repository validates this against its permitted database sort options.
    public string Sort { get; init; } = "id";
}
