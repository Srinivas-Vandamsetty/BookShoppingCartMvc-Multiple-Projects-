namespace BookShoppingCart.Models.Models;

// Records an idempotent administrative operation for traceability and safe retries.
public sealed class CommerceAuditEvent
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = "";
    public int EntityId { get; set; }
    public string ActorId { get; set; } = "";
    // Hashes request content instead of retaining a duplicate sensitive request payload.
    public string RequestHash { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
