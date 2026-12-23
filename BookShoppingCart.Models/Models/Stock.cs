using System.ComponentModel.DataAnnotations.Schema;

namespace BookShoppingCart.Models.Models
{
    // Stores the current available quantity for one catalogue book.
    [Table("Stock")]
    public class Stock
    {
        public int Id { get; set; }
        public int BookId { get; set; }
        public int Quantity { get; set; }

        // EF Core navigation to the catalogue book whose inventory is tracked.
        public Book Book { get; set; } = null!;
    }
}
