using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UniversalPOS.Application.Abstractions;
using UniversalPOS.Infrastructure.Catalog;
using UniversalPOS.Infrastructure.Identity;
using UniversalPOS.Infrastructure.Inventory;
using UniversalPOS.Infrastructure.Organization;
using UniversalPOS.Infrastructure.Persistence;
using UniversalPOS.Infrastructure.Reporting;
using UniversalPOS.Infrastructure.Sales;

namespace UniversalPOS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? "Sqlite";
        var connectionString = configuration["Database:ConnectionString"] ?? "Data Source=data/universalpos.db";
        services.AddDbContext<AppDbContext>(options =>
        {
            if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
                options.UseNpgsql(connectionString);
            else
                options.UseSqlite(connectionString);
        });

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IBusinessService, BusinessService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<IReportService, ReportService>();
        return services;
    }

    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var provider = configuration["Database:Provider"] ?? "Sqlite";
        if (!provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration["Database:ConnectionString"] ?? "Data Source=data/universalpos.db";
            var source = connectionString.Split(';').Select(part => part.Trim()).FirstOrDefault(part => part.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase));
            if (source is not null)
            {
                var path = source["Data Source=".Length..];
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);
            }
        }

        await db.Database.EnsureCreatedAsync();
        await RoleSeeder.EnsureAsync(db, CancellationToken.None);
    }
}
