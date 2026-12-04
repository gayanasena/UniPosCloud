using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using UniversalPOS.Application.Abstractions;

namespace UniversalPOS.Infrastructure.Persistence;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=universalpos;Username=pos;Password=pos")
            .Options;
        return new AppDbContext(options, new DesignTimeTenant());
    }

    private sealed class DesignTimeTenant : ITenantContext
    {
        public Guid? TenantId => null;
        public Guid? UserId => null;
        public IReadOnlyCollection<string> Permissions => [];
        public IReadOnlyCollection<string> Roles => [];
        public bool Has(string permission) => false;
        public bool IsOwner => false;
    }
}
