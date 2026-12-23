using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookShoppingCart.Data.Data;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using BookStoreCore.Security;
using Microsoft.EntityFrameworkCore;

namespace BookShoppingCart.Data.Repositories;

/// <summary>Defines the allowed forward transitions for order fulfillment.</summary>
public static class OrderTransitions
{
    public static bool Allows(string from, string to)
    {
        // Staying in the same status is always allowed.
        if (from == to)
        {
            return true;
        }

        return (from, to) is
            ("Pending", "Shipped") or
            ("Pending", "Cancelled") or
            ("Shipped", "Delivered");
    }
}

/// <summary>Executes audited, concurrency-safe order-management operations.</summary>
public sealed class CommerceOperations
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUser _user;

    // Replaces the primary constructor with a normal constructor and explicit fields.
    public CommerceOperations(ApplicationDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public Task<Book?> FindBook(int id, CancellationToken ct)
    {
        return _db.Books
            .AsNoTracking()
            .Include(b => b.Genre)
            .Include(b => b.Stock)
            .SingleOrDefaultAsync(b => b.Id == id && !b.IsArchived, ct);
    }

    public Task<Order?> FindOrder(int id, CancellationToken ct)
    {
        return _db.Orders
            .AsNoTracking()
            .Include(o => o.OrderStatus)
            .Include(o => o.OrderDetail).ThenInclude(d => d.Book).ThenInclude(b => b.Genre)
            .SingleOrDefaultAsync(
                o => o.Id == id && !o.IsDeleted && (_user.CanManageOrders || o.UserId == _user.UserId),
                ct);
    }

    public Task<Order> FindCheckout(Guid key, CancellationToken ct)
    {
        return _db.Orders
            .AsNoTracking()
            .SingleAsync(o => o.UserId == _user.UserId && o.CheckoutKey == key, ct);
    }

    // Limits customers to their own orders and requires elevated access for all-order searches.
    public async Task<List<Order>> SearchOrders(int page, bool admin, string? status, string? search, CancellationToken ct)
    {
        if (admin)
        {
            RequireOrderManager();
        }

        var query = _db.Orders
            .AsNoTracking()
            .Where(o => !o.IsDeleted);

        // Customers only see their own orders.
        if (!admin)
        {
            var owner = _user.UserId;

            query = query.Where(o => o.UserId == owner);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(o => o.OrderStatus.StatusName == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            // A number searches by order id; any other text searches name and email.
            if (int.TryParse(term, out var id))
            {
                query = query.Where(o => o.Id == id);
            }
            else
            {
                query = query.Where(o => o.Name.Contains(term) || o.Email.Contains(term));
            }
        }

        var orders = await query
            .OrderByDescending(o => o.CreateDate)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * 50)
            .Take(51)
            .Include(o => o.OrderStatus)
            .Include(o => o.OrderDetail).ThenInclude(d => d.Book).ThenInclude(b => b.Genre)
            .AsSplitQuery()
            .ToListAsync(ct);

        return orders;
    }

    // Records cash collection only for cash orders that have not changed since the UI loaded them.
    public Task RecordCash(int id, CashCollectionRequest request, CancellationToken ct)
    {
        return AuditAsync(
            "cash-collection",
            id,
            request.OperationId,
            request.Reason,
            request,
            async () =>
            {
                var order = await FindOrder(id, ct);

                if (order is null)
                {
                    throw new KeyNotFoundException("Order not found.");
                }

                if (order.PaymentMethod != "cash")
                {
                    throw new InvalidOperationException("Only cash orders can be marked collected here.");
                }

                if (order.IsPaid != request.ExpectedCollected ||
                    (request.Collected && order.OrderStatus.StatusName == "Cancelled"))
                {
                    throw new InvalidOperationException("The order changed or cannot collect cash. Reload and retry.");
                }

                // Updates only if the order is still in the state the UI saw.
                var updated = await _db.Orders
                    .Where(o => o.Id == id
                        && o.IsPaid == request.ExpectedCollected
                        && o.OrderStatusId == order.OrderStatusId)
                    .ExecuteUpdateAsync(set => set.SetProperty(o => o.IsPaid, request.Collected), ct);

                if (updated != 1)
                {
                    throw new InvalidOperationException("The order changed. Reload and retry.");
                }

                return (order.IsPaid.ToString(), request.Collected.ToString());
            },
            ct);
    }

    // Applies an allowed status transition and restores stock when an unpaid order is cancelled.
    public Task UpdateStatus(int id, OrderStatusRequest request, CancellationToken ct)
    {
        return AuditAsync(
            "order-status",
            id,
            request.OperationId,
            request.Reason,
            request,
            async () =>
            {
                var order = await FindOrder(id, ct);

                if (order is null)
                {
                    throw new KeyNotFoundException("Order not found.");
                }

                var next = await _db.OrderStatuses
                    .AsNoTracking()
                    .SingleOrDefaultAsync(s => s.Id == request.StatusId, ct);

                if (next is null)
                {
                    throw new ArgumentException("Unknown order status.");
                }

                var before = order.OrderStatus.StatusName;

                if (order.OrderStatusId != request.ExpectedStatusId || !OrderTransitions.Allows(before, next.StatusName))
                {
                    throw new InvalidOperationException("This order status transition is not allowed. Reload the order and try again.");
                }

                if (before != next.StatusName && next.StatusName == "Cancelled" && order.IsPaid)
                {
                    throw new InvalidOperationException("A paid order cannot be cancelled through fulfillment. Resolve its payment first.");
                }

                // Updates only if the order is still in the state we read.
                var updated = await _db.Orders
                    .Where(o => o.Id == id && o.OrderStatusId == order.OrderStatusId && o.IsPaid == order.IsPaid)
                    .ExecuteUpdateAsync(set => set.SetProperty(o => o.OrderStatusId, next.Id), ct);

                if (updated != 1)
                {
                    throw new InvalidOperationException("Order changed. Reload and retry.");
                }

                // Cancellation returns each ordered quantity to inventory under per-book locks.
                if (before != next.StatusName && next.StatusName == "Cancelled")
                {
                    foreach (var line in order.OrderDetail.OrderBy(d => d.BookId))
                    {
                        var stock = await _db.Stocks
                            .AsNoTracking()
                            .SingleOrDefaultAsync(s => s.BookId == line.BookId, ct);

                        if (stock is null)
                        {
                            _db.Stocks.Add(new Stock { BookId = line.BookId, Quantity = line.Quantity });
                        }
                        else
                        {
                            var restored = await _db.Stocks
                                .Where(s => s.Id == stock.Id && s.Quantity <= int.MaxValue - line.Quantity)
                                .ExecuteUpdateAsync(
                                    set => set.SetProperty(s => s.Quantity, s => s.Quantity + line.Quantity),
                                    ct);

                            if (restored != 1)
                            {
                                throw new InvalidOperationException("Stock could not be restored safely.");
                            }
                        }
                    }
                }

                return (before, next.StatusName);
            },
            ct);
    }

    private void RequireOrderManager()
    {
        if (!_user.CanManageOrders)
        {
            throw new UnauthorizedAccessException("Order-management access required.");
        }
    }

    // Runs a mutation once for an operation ID and records the before/after values for auditability.
    private async Task AuditAsync<T>(
        string kind,
        int id,
        Guid operationId,
        string reason,
        T request,
        Func<Task<(string Before, string After)>> mutate,
        CancellationToken ct)
    {
        RequireOrderManager();

        if (id <= 0 || operationId == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Length > 300)
        {
            throw new ArgumentException("A valid target, operation ID, and reason are required.");
        }

        var actor = _user.UserId;

        // Binds an operation ID to one exact request payload so it cannot be reused differently.
        var payload = new { kind, id, actor, request };
        var json = JsonSerializer.Serialize(payload);
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // If this operation ID was already processed, do not run it again.
        var prior = await _db.CommerceAuditEvents
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == operationId, ct);

        if (prior is not null)
        {
            if (prior.RequestHash != hash)
            {
                throw new InvalidOperationException("This operation ID was already used for a different request.");
            }

            await tx.CommitAsync(ct);

            return;
        }

        // Run the change, then record what it changed.
        var change = await mutate();

        _db.CommerceAuditEvents.Add(new CommerceAuditEvent
        {
            Id = operationId,
            EntityId = id,
            Kind = kind,
            ActorId = actor,
            Before = change.Before,
            After = change.After,
            Reason = reason.Trim(),
            RequestHash = hash
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}

/// <summary>
/// Provides read-only order-status values used by order-management screens.
/// </summary>
public sealed class OrderStatusRepository
{
    private readonly ApplicationDbContext _db;

    public OrderStatusRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<OrderStatus>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _db.OrderStatuses
            .AsNoTracking()
            .OrderBy(status => status.StatusId)
            .ToListAsync(cancellationToken);
    }
}
