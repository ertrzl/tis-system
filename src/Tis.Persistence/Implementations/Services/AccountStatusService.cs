using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Tis.Application.Interfaces.Services;
using Tis.Persistence.Contexts;

namespace Tis.Persistence.Implementations.Services;

public class AccountStatusService(TisDbContext db, IMemoryCache cache) : IAccountStatusService
{
    // Cache müddəti: status dəyişəndə cache dərhal təmizlənir, bu müddət yalnız başqa serverdə dəyişiklik olanda (çoxlu
    // nüsxə) və ya təmizləmə unudulanda "ən pis halda gecikmə"dir.
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(30);

    public async Task<bool> IsActiveAsync(int userId, int tenantId, CancellationToken ct = default)
    {
        var userActive = await cache.GetOrCreateAsync(UserKey(userId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTime;

            // Token yoxlananda hələ istifadəçi tanınmır: universitet süzgəci söndürülür və universitet açıq yoxlanılır
            // (tokendəki universitetlə bazadakı uyğun gəlməlidir).
            return await db.Users.IgnoreQueryFilters()
                .AnyAsync(u => u.Id == userId && u.TenantId == tenantId && u.IsActive, ct);
        });

        if (!userActive)
            return false;

        return await cache.GetOrCreateAsync(TenantKey(tenantId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTime;
            return await db.Tenants.AnyAsync(t => t.Id == tenantId && t.IsActive, ct);
        });
    }

    public void InvalidateUser(int userId) => cache.Remove(UserKey(userId));

    public void InvalidateTenant(int tenantId) => cache.Remove(TenantKey(tenantId));

    private static string UserKey(int userId) => $"account-status:user:{userId}";

    private static string TenantKey(int tenantId) => $"account-status:tenant:{tenantId}";
}
