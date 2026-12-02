using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Tis.Domain.Enums;
using Tis.Persistence.Implementations.Services;
using Tis.Tests.Helpers;

namespace Tis.Tests;

// Pasif edilən istifadəçinin/universitetin köhnə giriş tokeni dərhal rədd edilməlidir.
public class AccountStatusServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly MemoryCache _cache = new(Options.Create(new MemoryCacheOptions()));

    public void Dispose()
    {
        _cache.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task An_active_user_of_an_active_tenant_is_active()
    {
        using var db = _database.CreateAnonymous();
        var tenant = Seed.AddTenant(db);
        var user = Seed.AddUser(db, tenant.Id, "a@u.az");

        Assert.True(await new AccountStatusService(db, _cache).IsActiveAsync(user.Id, tenant.Id));
    }

    [Fact]
    public async Task A_token_with_a_wrong_tenant_or_unknown_user_is_not_active()
    {
        using var db = _database.CreateAnonymous();
        var tenant = Seed.AddTenant(db);
        var user = Seed.AddUser(db, tenant.Id, "a@u.az");
        var service = new AccountStatusService(db, _cache);

        Assert.False(await service.IsActiveAsync(user.Id, tenant.Id + 99)); // token başqa universitetə aid iddia edir
        Assert.False(await service.IsActiveAsync(9999, tenant.Id));         // belə istifadəçi yoxdur
    }

    [Fact]
    public async Task A_deactivated_user_is_rejected_as_soon_as_the_cache_is_invalidated()
    {
        using var db = _database.CreateAnonymous();
        var tenant = Seed.AddTenant(db);
        var user = Seed.AddUser(db, tenant.Id, "a@u.az");
        var service = new AccountStatusService(db, _cache);

        Assert.True(await service.IsActiveAsync(user.Id, tenant.Id)); // cache-ə düşdü

        user.IsActive = false;
        db.SaveChanges();
        Assert.True(await service.IsActiveAsync(user.Id, tenant.Id)); // cache hələ köhnə cavabı verir (30 san-ə qədər)

        service.InvalidateUser(user.Id);
        Assert.False(await service.IsActiveAsync(user.Id, tenant.Id)); // təmizlənəndə dərhal rədd edilir
    }

    [Fact]
    public async Task Deactivating_a_tenant_rejects_all_its_users_after_invalidation()
    {
        using var db = _database.CreateAnonymous();
        var tenant = Seed.AddTenant(db);
        var user = Seed.AddUser(db, tenant.Id, "a@u.az", UserRole.Admin);
        var service = new AccountStatusService(db, _cache);

        Assert.True(await service.IsActiveAsync(user.Id, tenant.Id));

        tenant.IsActive = false;
        db.SaveChanges();
        service.InvalidateTenant(tenant.Id);

        Assert.False(await service.IsActiveAsync(user.Id, tenant.Id));
    }
}
