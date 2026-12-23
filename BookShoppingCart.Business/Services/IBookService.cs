using BookShoppingCart.Models.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BookShoppingCart.Business.Services
{
    // Manages book operations: retrieve, add, update, and delete books 
/// <summary>Defines catalogue operations for active books.</summary>
public interface IBookService
    {
        Task<IEnumerable<Book>> GetBooks(int page = 1);
        Task<Book> GetBookById(int id);
        Task AddBook(Book book);
        Task UpdateBook(Book book);
        Task DeleteBook(int id);
    }
}
