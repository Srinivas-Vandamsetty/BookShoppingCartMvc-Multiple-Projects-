using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookShoppingCart.Models.Models
{
    [Table("Genre")]
    public class Genre : IEntity
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(40)]
        public string GenreName { get; set; } = string.Empty;
        // EF Core collection of books belonging to this genre.
        public List<Book> Books { get; set; } = [];

        // Calculated by catalogue/admin queries and intentionally not stored in the Genre table.
        [NotMapped]
        public int BookCount { get; set; }
    }
}
