using BookShoppingCart.Data.Repositories;
using BookStoreCore.Shared;
using Microsoft.Extensions.Logging;

namespace BookShoppingCart.Business.Services;

/// <summary>Removes cover images only when no catalogue record still references them.</summary>
public sealed class BookImageCleanupService : IBookImageCleanupService
{
    private readonly IBookRepository _books;
    private readonly IFileService _files;
    private readonly ILogger<BookImageCleanupService> _logger;

    public BookImageCleanupService(
        IBookRepository books,
        IFileService files,
        ILogger<BookImageCleanupService> logger)
    {
        _books = books;
        _files = files;
        _logger = logger;
    }

    // Performs safe best-effort cleanup after an image replacement or deletion.
    public async Task DeleteIfUnreferencedAsync(string image, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(image))
        {
            return;
        }

        // Never delete a shared image while an active or historical book still references it.
        var imageIsReferenced = await _books.IsImageReferenced(image);

        if (imageIsReferenced)
        {
            return;
        }

        try
        {
            // Honors request cancellation before touching file-system storage.
            cancellationToken.ThrowIfCancellationRequested();
            _files.DeleteFile(image);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // File cleanup must not undo an already-successful database operation.
            _logger.LogWarning(exception, "Could not remove unreferenced book image {Image}", image);
        }
    }
}
