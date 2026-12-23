namespace BookShoppingCart.Business.Services;

// Signals that a book write may have committed, so uploaded files must not be deleted immediately.
public sealed class BookWriteUnconfirmedException : Exception
{
    public BookWriteUnconfirmedException(Exception cause)
        : base("We could not confirm the save. Check the book list before retrying.", cause)
    {
    }
}
