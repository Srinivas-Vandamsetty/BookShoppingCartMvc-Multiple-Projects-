using BookShoppingCart.Business.Services;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using BookStoreCore.Shared;
namespace BookShoppingCart.Business.Facades;

/// <summary>Coordinates book writes with cover-image storage and cleanup.</summary>
public class BookFacade : IBookFacade
{
    private readonly IBookService _books;
    private readonly IFileService _files;
    private readonly IBookImageCleanupService _imageCleanup;

    public BookFacade(
        IBookService books,
        IFileService files,
        IBookImageCleanupService imageCleanup)
    {
        _books = books;
        _files = files;
        _imageCleanup = imageCleanup;
    }

    // Returns a page of books through the catalogue service.
    public Task<IEnumerable<Book>> GetBooks(int page = 1)
    {
        return _books.GetBooks(page);
    }

    // Returns one active book through the catalogue service.
    public Task<Book> GetBookById(int id)
    {
        return _books.GetBookById(id);
    }

    // Saves an optional cover image and then creates the corresponding book.
    public async Task AddBook(BookDTO dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        // Tracks a newly created file so it can be removed if the database write fails.
        string? uploaded = null;

        try
        {
            // Stores only permitted cover-image formats.
            if (dto.ImageFile is not null)
            {
                uploaded = await _files.SaveFile(dto.ImageFile, [".jpeg", ".jpg", ".png"]);
            }

            // Maps UI input into the entity expected by the catalogue service.
            var book = Map(dto, uploaded ?? "");

            await _books.AddBook(book);
        }
        catch (BookWriteUnconfirmedException)
        {
            // A committed remote save may already reference this file. Let background cleanup verify it.
            throw;
        }
        catch
        {
            // Compensates for a failed database write by removing the newly uploaded file.
            if (uploaded is not null)
            {
                _files.DeleteFile(uploaded);
            }

            throw;
        }
    }

    // Updates book data and removes a replaced cover only after the update succeeds.
    public async Task UpdateBook(BookDTO dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        // Loads the existing image name before replacing it.
        var existing = await _books.GetBookById(dto.Id);
        var oldImage = existing.Image;
        string? uploaded = null;

        try
        {
            if (dto.ImageFile is not null)
            {
                uploaded = await _files.SaveFile(dto.ImageFile, [".jpeg", ".jpg", ".png"]);
            }

            var book = Map(dto, uploaded ?? oldImage);

            await _books.UpdateBook(book);
        }
        catch (BookWriteUnconfirmedException)
        {
            // A committed remote save may already reference this file. Let background cleanup verify it.
            throw;
        }
        catch
        {
            if (uploaded is not null)
            {
                _files.DeleteFile(uploaded);
            }

            throw;
        }

        // Deletes an old cover only when the new cover has been successfully persisted.
        if (uploaded is not null && !string.IsNullOrEmpty(oldImage))
        {
            await _imageCleanup.DeleteIfUnreferencedAsync(oldImage);
        }
    }

    // Archives the book through the catalogue service.
    public Task DeleteBook(int id)
    {
        return _books.DeleteBook(id);
    }

    // Creates a catalogue copy with a clear, length-safe title suffix.
    public async Task CloneBook(int id)
    {
        var original = await _books.GetBookById(id);
        var clone = original.Clone();
        const string suffix = " (Copy)";

        // Reserves enough title length for the suffix before naming the clone.
        clone.BookName = original.BookName[..Math.Min(original.BookName.Length, 40 - suffix.Length)] + suffix;

        await _books.AddBook(clone);
    }

    // Converts UI input to the persistence entity without carrying the uploaded file object downstream.
    private static Book Map(BookDTO dto, string image)
    {
        return new Book
        {
            Id = dto.Id,
            BookName = dto.BookName,
            AuthorName = dto.AuthorName,
            GenreId = dto.GenreId,
            Price = dto.Price,
            Image = image
        };
    }
}
