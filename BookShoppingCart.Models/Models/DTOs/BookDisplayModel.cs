using System.Collections.Generic;

namespace BookShoppingCart.Models.Models.DTOs
{
    // Holds the catalogue page data and the active filter selections for the MVC view.
    public class BookDisplayModel
    {
        public IEnumerable<Book> Books { get; set; } = [];
        public IEnumerable<Genre> Genres { get; set; } = [];
        public string STerm { get; set; } = string.Empty;
        public int Page { get; set; } = 1;
        public int TotalCount { get; set; }
        // Supports selecting more than one genre in the catalogue filter.
        public IReadOnlyCollection<int> GenreIds { get; set; } = [];
        public string Author { get; set; } = string.Empty;
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
        public bool InStockOnly { get; set; }
        public string Sort { get; set; } = "title";
    }
}
