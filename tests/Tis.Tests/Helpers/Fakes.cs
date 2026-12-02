using Microsoft.AspNetCore.Identity;
using Tis.Application.Common;
using Tis.Application.Interfaces.Services;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Persistence.Contexts;

namespace Tis.Tests.Helpers;

public class FakeCurrentUser(int tenantId = 0, int userId = 0, string? role = null) : ICurrentUser
{
    public bool IsAuthenticated => TenantId != 0;
    public int UserId { get; set; } = userId;
    public int TenantId { get; set; } = tenantId;
    public string? Role { get; set; } = role;
}

public class FakeClientInfo : IClientInfo
{
    public string? IpAddress => "127.0.0.1";
    public string? UserAgent => "tests";
}

// Davət xidmətinin saxtası: e-poçt göndərmir, yalnız kimə çağırıldığını yadda saxlayır.
public class FakeInvitationService : IInvitationService
{
    public List<string> InvitedEmails { get; } = new();

    public Task<InvitationResult> CreateAndSendAsync(User user, string tenantName, CancellationToken ct = default)
    {
        InvitedEmails.Add(user.Email);
        return Task.FromResult(new InvitationResult(true, $"http://test/accept-invite?token={user.Id}"));
    }
}

public class FakeAccountStatus : IAccountStatusService
{
    public List<int> InvalidatedUsers { get; } = new();
    public List<int> InvalidatedTenants { get; } = new();

    public Task<bool> IsActiveAsync(int userId, int tenantId, CancellationToken ct = default) => Task.FromResult(true);
    public void InvalidateUser(int userId) => InvalidatedUsers.Add(userId);
    public void InvalidateTenant(int tenantId) => InvalidatedTenants.Add(tenantId);
}

// Testlər üçün qısa qeyd yaratma köməkçiləri. Qeydlər TenantId açıq verilməklə yazılır.
public static class Seed
{
    public const string DefaultPassword = "Pass1234x";

    public static Tenant AddTenant(TisDbContext db, string code = "DEMO", bool active = true)
    {
        var tenant = new Tenant { Code = code, Name = $"{code} University", IsActive = active };
        db.Tenants.Add(tenant);
        db.SaveChanges();
        return tenant;
    }

    // password = null → hələ dəvəti qəbul etməyib (boş hash).
    public static User AddUser(TisDbContext db, int tenantId, string email, UserRole role = UserRole.Student,
        string? studentNumber = null, string? password = DefaultPassword, bool active = true)
    {
        var user = new User
        {
            TenantId = tenantId,
            Email = email.ToLowerInvariant(),
            StudentNumber = studentNumber?.ToUpperInvariant(),
            FirstName = "Test",
            LastName = "User",
            Role = role,
            IsActive = active,
            PasswordHash = string.Empty
        };

        if (password is not null)
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);

        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }
}
