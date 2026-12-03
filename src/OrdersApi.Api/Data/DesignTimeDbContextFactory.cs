using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OrdersApi.Api.Data;

// Usado pelo `dotnet ef` e pelo migration bundle: cria o DbContext sem subir a API inteira
// (que exigiria JWT, Redis etc. só para rodar migrations).
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<OrdersDbContext>
{
    public OrdersDbContext CreateDbContext(string[] args)
    {
        DotEnv.Load();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Orders")
            ?? throw new InvalidOperationException(
                "Missing ConnectionStrings__Orders. Copy .env.example to .env (local) or set the environment variable.");

        return new(new DbContextOptionsBuilder<OrdersDbContext>().UseNpgsql(connectionString).Options);
    }
}
