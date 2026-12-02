using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tis.Application.DTOs.Auth;
using Tis.Application.Exceptions;
using Tis.Application.MappingProfiles;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Infrastructure.Services;
using Tis.Persistence.Contexts;
using Tis.Persistence.Implementations.Services;
using Tis.Tests.Helpers;

namespace Tis.Tests;

public class AuthServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly TokenService _tokens = new(Options.Create(new JwtOptions { SecretKey = new string('k', 40) }));
    private readonly Tenant _tenant;
    private readonly TisDbContext _db;

    public AuthServiceTests()
    {
        _db = _database.CreateAnonymous();
        _tenant = Seed.AddTenant(_db, "DEMO");
        Seed.AddUser(_db, _tenant.Id, "student@demo.az", UserRole.Student, "20240001");
        Seed.AddUser(_db, _tenant.Id, "admin@demo.az", UserRole.Admin);
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }

    // Ardıcıl 3 uğursuz cəhddən sonra hesab bağlanır (testdə kiçik rəqəmlər).
    private AuthService CreateService(TisDbContext? db = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:MaxFailedAttempts"] = "3",
            ["Auth:LockoutMinutes"] = "10"
        }).Build();

        var mapper = new MapperConfiguration(cfg => cfg.AddMaps(typeof(UserProfile).Assembly), NullLoggerFactory.Instance).CreateMapper();

        return new AuthService(db ?? _db, _tokens, new FakeCurrentUser(), new FakeClientInfo(), mapper, config, NullLogger<AuthService>.Instance);
    }

    private static PostLoginDto Login(string identifier, string password = Seed.DefaultPassword, string tenant = "DEMO") =>
        new() { TenantCode = tenant, Identifier = identifier, Password = password };

    // ---- Giriş ----

    [Fact]
    public async Task Login_with_student_number_succeeds_and_returns_both_tokens()
    {
        var result = await CreateService().LoginAsync(Login("20240001"));

        Assert.False(string.IsNullOrEmpty(result.AccessToken));
        Assert.False(string.IsNullOrEmpty(result.RefreshToken));
        Assert.Equal("Student", result.User.Role);
        Assert.Equal("20240001", result.User.StudentNumber);
    }

    [Theory]
    [InlineData("student@demo.az")]
    [InlineData("STUDENT@DEMO.AZ")]  // e-poçt böyük/kiçik hərf fərq etmir
    [InlineData("  student@demo.az ")]
    public async Task Login_with_email_succeeds_regardless_of_case_and_spaces(string identifier)
    {
        var result = await CreateService().LoginAsync(Login(identifier));

        Assert.Equal("student@demo.az", result.User.Email);
    }

    [Fact]
    public async Task Login_with_student_number_is_case_insensitive()
    {
        using var db = _database.CreateAnonymous();
        Seed.AddUser(db, _tenant.Id, "x@demo.az", UserRole.Student, "ab-123");

        var result = await CreateService().LoginAsync(Login("AB-123"));
        Assert.Equal("AB-123", result.User.StudentNumber);

        var lower = await CreateService().LoginAsync(Login("ab-123"));
        Assert.Equal("AB-123", lower.User.StudentNumber);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
        => await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("20240001", "WrongPass1")));

    [Fact]
    public async Task Unknown_tenant_and_unknown_user_are_rejected_the_same_way()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("20240001", tenant: "NOPE")));
        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("99999999")));
    }

    [Fact]
    public async Task The_same_student_number_in_another_tenant_does_not_log_you_in_there()
    {
        using var db = _database.CreateAnonymous();
        var other = Seed.AddTenant(db, "OTHER");

        // 20240001 yalnız DEMO-dadır, OTHER-də yoxdur.
        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("20240001", tenant: other.Code)));
    }

    [Fact]
    public async Task A_user_who_has_not_accepted_the_invitation_cannot_log_in()
    {
        Seed.AddUser(_db, _tenant.Id, "pending@demo.az", UserRole.Teacher, password: null);

        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("pending@demo.az", "")));
    }

    [Fact]
    public async Task An_inactive_user_cannot_log_in()
    {
        Seed.AddUser(_db, _tenant.Id, "gone@demo.az", UserRole.Teacher, active: false);

        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("gone@demo.az")));
    }

    [Fact]
    public async Task A_user_of_an_inactive_tenant_cannot_log_in()
    {
        using var db = _database.CreateAnonymous();
        var closed = Seed.AddTenant(db, "CLOSED", active: false);
        Seed.AddUser(db, closed.Id, "u@closed.az");

        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().LoginAsync(Login("u@closed.az", tenant: "CLOSED")));
    }

    // ---- Hesab kilidi ----

    [Fact]
    public async Task The_account_is_locked_after_too_many_failed_attempts_even_for_the_right_password()
    {
        var service = CreateService();

        for (var i = 0; i < 3; i++)
            await Assert.ThrowsAsync<UnauthorizedException>(() => service.LoginAsync(Login("20240001", "WrongPass1")));

        await Assert.ThrowsAsync<TooManyRequestsException>(() => service.LoginAsync(Login("20240001")));
    }

    [Fact]
    public async Task A_successful_login_resets_the_failed_attempt_counter()
    {
        var service = CreateService();

        for (var i = 0; i < 2; i++)
            await Assert.ThrowsAsync<UnauthorizedException>(() => service.LoginAsync(Login("20240001", "WrongPass1")));

        await service.LoginAsync(Login("20240001")); // sayğac sıfırlanır

        // 2 yeni uğursuz cəhd hələ kilid üçün kifayət deyil (hədd 3)
        for (var i = 0; i < 2; i++)
            await Assert.ThrowsAsync<UnauthorizedException>(() => service.LoginAsync(Login("20240001", "WrongPass1")));

        await service.LoginAsync(Login("20240001"));
    }

    [Fact]
    public async Task The_lock_ends_when_the_lockout_time_has_passed()
    {
        var service = CreateService();
        for (var i = 0; i < 3; i++)
            await Assert.ThrowsAsync<UnauthorizedException>(() => service.LoginAsync(Login("20240001", "WrongPass1")));

        var user = await _db.Users.IgnoreQueryFilters().SingleAsync(u => u.StudentNumber == "20240001");
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(-1);
        await _db.SaveChangesAsync();

        await service.LoginAsync(Login("20240001"));
    }

    // ---- Yenilənmə tokeni ----

    [Fact]
    public async Task Refresh_returns_a_new_pair_and_the_old_refresh_token_stops_working()
    {
        var service = CreateService();
        var first = await service.LoginAsync(Login("20240001"));

        var second = await service.RefreshAsync(new PostRefreshDto { RefreshToken = first.RefreshToken });

        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        await Assert.ThrowsAsync<UnauthorizedException>(() => service.RefreshAsync(new PostRefreshDto { RefreshToken = first.RefreshToken }));
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_revokes_every_session_of_that_user()
    {
        // Real tətbiqdə hər HTTP sorğusu yeni DbContext alır; burada da hər çağırış ayrı sorğu kimi ayrı context ilə işləyir
        // (paylaşılan context EF-in izlədiyi köhnə obyekti saxlayıb ExecuteUpdate ilə edilən ləğvi görməzdi).
        using var db1 = _database.CreateAnonymous();
        using var db2 = _database.CreateAnonymous();
        using var db3 = _database.CreateAnonymous();
        using var db4 = _database.CreateAnonymous();

        var first = await CreateService(db1).LoginAsync(Login("20240001"));
        var second = await CreateService(db2).RefreshAsync(new PostRefreshDto { RefreshToken = first.RefreshToken });

        // Köhnə token yenidən gəldi (oğurlanma əlaməti): ...
        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService(db3).RefreshAsync(new PostRefreshDto { RefreshToken = first.RefreshToken }));

        // ... ona görə hazırda etibarlı olan yeni token də ləğv olunur.
        await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService(db4).RefreshAsync(new PostRefreshDto { RefreshToken = second.RefreshToken }));
    }

    [Fact]
    public async Task An_unknown_refresh_token_is_rejected()
        => await Assert.ThrowsAsync<UnauthorizedException>(() => CreateService().RefreshAsync(new PostRefreshDto { RefreshToken = "made-up" }));

    [Fact]
    public async Task Logout_revokes_the_refresh_token_and_is_idempotent()
    {
        var service = CreateService();
        var login = await service.LoginAsync(Login("20240001"));
        var dto = new PostRefreshDto { RefreshToken = login.RefreshToken };

        await service.LogoutAsync(dto);
        await service.LogoutAsync(dto); // ikinci dəfə də xəta vermir

        await Assert.ThrowsAsync<UnauthorizedException>(() => service.RefreshAsync(dto));
    }

    [Fact]
    public async Task Refresh_is_refused_after_the_user_is_deactivated()
    {
        var service = CreateService();
        var login = await service.LoginAsync(Login("20240001"));

        var user = await _db.Users.IgnoreQueryFilters().SingleAsync(u => u.StudentNumber == "20240001");
        user.IsActive = false;
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<UnauthorizedException>(() => service.RefreshAsync(new PostRefreshDto { RefreshToken = login.RefreshToken }));
    }

    // ---- Dəvət ----

    private async Task<(string Token, User User)> CreateInvitation(string email, TimeSpan? lifetime = null)
    {
        var user = Seed.AddUser(_db, _tenant.Id, email, UserRole.Teacher, password: null);
        var (token, hash) = _tokens.CreateOneTimeToken();

        _db.UserInvitations.Add(new UserInvitation
        {
            UserId = user.Id, TenantId = _tenant.Id, TokenHash = hash, ExpiresAt = DateTime.UtcNow + (lifetime ?? TimeSpan.FromDays(7))
        });
        await _db.SaveChangesAsync();
        return (token, user);
    }

    [Fact]
    public async Task Accepting_an_invitation_sets_the_password_and_signs_the_user_in()
    {
        var service = CreateService();
        var (token, _) = await CreateInvitation("new@demo.az");

        var session = await service.AcceptInviteAsync(new PostAcceptInviteDto { Token = token, Password = "BrandNew123" });

        Assert.Equal("new@demo.az", session.User.Email);
        var login = await service.LoginAsync(Login("new@demo.az", "BrandNew123")); // yeni parolla giriş işləyir
        Assert.Equal("Teacher", login.User.Role);
    }

    [Fact]
    public async Task An_invitation_can_only_be_used_once()
    {
        var service = CreateService();
        var (token, _) = await CreateInvitation("once@demo.az");

        await service.AcceptInviteAsync(new PostAcceptInviteDto { Token = token, Password = "BrandNew123" });

        await Assert.ThrowsAsync<BadRequestException>(() => service.AcceptInviteAsync(new PostAcceptInviteDto { Token = token, Password = "Another123x" }));
    }

    [Fact]
    public async Task An_expired_invitation_is_rejected()
    {
        var (token, _) = await CreateInvitation("late@demo.az", lifetime: TimeSpan.FromMinutes(-5));

        await Assert.ThrowsAsync<BadRequestException>(() => CreateService().AcceptInviteAsync(new PostAcceptInviteDto { Token = token, Password = "BrandNew123" }));
    }

    [Fact]
    public async Task An_unknown_invitation_token_is_rejected()
        => await Assert.ThrowsAsync<BadRequestException>(() => CreateService().GetInviteAsync("made-up"));

    [Fact]
    public async Task The_invitation_info_shows_who_it_is_for()
    {
        var (token, _) = await CreateInvitation("info@demo.az");

        var info = await CreateService().GetInviteAsync(token);

        Assert.Equal("info@demo.az", info.Email);
        Assert.Equal("DEMO University", info.TenantName);
    }
}
