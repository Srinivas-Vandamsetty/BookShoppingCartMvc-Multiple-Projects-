using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;

namespace BookShoppingCart.Business.Services;

/// <summary>Provides the allowed order statuses for order-management screens.</summary>
public sealed class OrderStatusService
{
    private readonly OrderStatusRepository _orderStatuses;

    public OrderStatusService(OrderStatusRepository orderStatuses)
    {
        _orderStatuses = orderStatuses;
    }

    // Checks cancellation before issuing the read-only database query.
    public Task<IEnumerable<OrderStatus>> GetOrderStatuses(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return _orderStatuses.GetAllAsync(cancellationToken);
    }
}
