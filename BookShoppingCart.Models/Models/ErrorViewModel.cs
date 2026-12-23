namespace BookShoppingCart.Models.Models
{
    // Minimal data required by the shared MVC error page.
    public class ErrorViewModel
    {
        public string RequestId { get; set; } = string.Empty;

        // Avoids rendering an empty request ID in the error page.
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}
