using System.Collections.Generic;

namespace BookShoppingCart.Models.Models.DTOs;

// Supplies a unique modal element ID and its selected order lines to the admin order view.
public class OrderDetailModalDTO
{
    public string DivId { get; set; } = string.Empty;
    public IEnumerable<OrderDetail> OrderDetail { get; set; } = [];
}
