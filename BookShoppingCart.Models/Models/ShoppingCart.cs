using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookShoppingCart.Models.Models
{
    [Table("ShoppingCart")]
    public class ShoppingCart
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        // Each cart owns zero or more book-quantity lines.
        public ICollection<CartDetail> CartDetails { get; set; } = [];

        // Used only when a legacy MVC view needs a calculated display total.
        [NotMapped]
        public decimal TotalAmount { get; set; }

    }
}
