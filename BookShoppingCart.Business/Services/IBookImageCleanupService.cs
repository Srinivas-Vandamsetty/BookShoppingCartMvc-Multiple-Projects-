namespace BookShoppingCart.Business.Services;

/// <summary>Defines safe removal of unused book-cover images.</summary>
public interface IBookImageCleanupService
{
    Task DeleteIfUnreferencedAsync(string image, CancellationToken cancellationToken = default);
}
