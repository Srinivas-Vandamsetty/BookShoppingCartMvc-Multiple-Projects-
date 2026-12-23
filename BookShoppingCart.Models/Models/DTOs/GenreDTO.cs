using System.ComponentModel.DataAnnotations;

namespace BookShoppingCart.Models.Models.DTOs
{
    // Request and form model for creating or updating a genre.
    public class GenreDTO
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(40)]
        public string GenreName { get; set; } = string.Empty;
    }
}
