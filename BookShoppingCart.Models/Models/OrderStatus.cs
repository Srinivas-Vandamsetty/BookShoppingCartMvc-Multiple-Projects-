using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookShoppingCart.Models.Models
{
        // Lookup entity describing the current lifecycle state of an order.
        [Table("OrderStatus")]
        public class OrderStatus
        {
            public int Id { get; set; }
            [Required]
            public int StatusId { get; set; }
            [Required, MaxLength(20)]
            public string StatusName { get; set; } = string.Empty;
        }
}
