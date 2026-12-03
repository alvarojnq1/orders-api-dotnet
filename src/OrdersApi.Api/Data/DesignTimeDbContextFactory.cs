using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OrdersApi.Api.Data;

// Usado pelo `dotnet ef` e pelo migration bundle: cria o DbContext sem subir a API inteira
// (que exigiria JWT, Redis etc. só para rodar migrations).
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<OrdersDbContext>
{
    public OrdersDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<OrdersDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__Orders")
                       ?? "Host=localhost;Port=5432;Database=orders;Username=orders;Password=orders")
            .Options);
}
