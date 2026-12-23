using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace BookShoppingCart.Data.Data;
/// <summary>Creates a context for EF Core migration tooling outside the running application.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        // Prefers an environment-specific connection string and falls back to the local development instance.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=COGNINE-L218\\SQLEXPRESS01;Database=BookShoppingCartMvc;Trusted_Connection=True;Encrypt=False";
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    }
}
