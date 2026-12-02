using System.Text;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Tis.Application.DTOs.Users;
using Tis.Application.Exceptions;
using Tis.Application.MappingProfiles;
using Tis.Application.Validators;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Persistence.Contexts;
using Tis.Persistence.Implementations.Services;
using Tis.Tests.Helpers;

namespace Tis.Tests;

public class UserServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeInvitationService _invitations = new();
    private readonly FakeAccountStatus _status = new();
    private readonly Tenant _tenant;
    private readonly Tenant _other;
    private readonly User _admin;

    public UserServiceTests()
    {
        using var db = _database.CreateAnonymous();
        _tenant = Seed.AddTenant(db, "DEMO");
        _other = Seed.AddTenant(db, "OTHER");
        _admin = Seed.AddUser(db, _tenant.Id, "admin@demo.az", UserRole.Admin);
    }

    public void Dispose() => _database.Dispose();

    // Servis hazırkı universitetin admini kimi işləyir (süzgəc və rol yoxlaması real işləyir).
    private (UserService Service, TisDbContext Db) Create(string role = "Admin", int? tenantId = null, int? userId = null)
    {
        var db = _database.Create(new FakeCurrentUser(tenantId ?? _tenant.Id, userId ?? _admin.Id, role));
        var mapper = new MapperConfiguration(cfg => cfg.AddMaps(typeof(UserProfile).Assembly), NullLoggerFactory.Instance).CreateMapper();

        var service = new UserService(db, new FakeCurrentUser(tenantId ?? _tenant.Id, userId ?? _admin.Id, role), mapper, _invitations,
            new PostUserDtoValidator(), _status, NullLogger<UserService>.Instance);
        return (service, db);
    }

    private static PostUserDto Student(string number, string email) =>
        new() { Role = UserRole.Student, StudentNumber = number, FirstName = "Leyla", LastName = "Hasanova", Email = email };

    private static MemoryStream Csv(string text) => new(Encoding.UTF8.GetBytes(text));

    // ---- Əlavə etmə ----

    [Fact]
    public async Task Create_normalizes_values_marks_the_invitation_pending_and_sends_the_invitation()
    {
        var (service, db) = Create();
        using var _ = db;

        var created = await service.CreateAsync(Student("ab-1001", "  Leyla@Demo.AZ "));

        Assert.Equal("leyla@demo.az", created.Email);
        Assert.Equal("AB-1001", created.StudentNumber);
        Assert.True(created.InvitationPending);
        Assert.True(created.IsActive);
        Assert.True(created.InviteEmailSent);
        Assert.Equal(["leyla@demo.az"], _invitations.InvitedEmails);
    }

    [Fact]
    public async Task Create_assigns_the_users_to_the_admins_own_tenant()
    {
        var (service, db) = Create();
        using var _ = db;

        await service.CreateAsync(Student("1001", "a@demo.az"));

        using var check = _database.CreateAnonymous();
        Assert.Equal(_tenant.Id, check.Users.IgnoreQueryFilters().Single(u => u.Email == "a@demo.az").TenantId);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_email_in_any_letter_case()
    {
        var (service, db) = Create();
        using var _ = db;
        await service.CreateAsync(Student("1001", "a@demo.az"));

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(Student("1002", "A@DEMO.AZ")));
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_student_number()
    {
        var (service, db) = Create();
        using var _ = db;
        await service.CreateAsync(Student("1001", "a@demo.az"));

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(Student("1001", "b@demo.az")));
    }

    [Fact]
    public async Task Create_allows_the_same_email_and_number_in_a_different_tenant()
    {
        var (demo, demoDb) = Create();
        using var _ = demoDb;
        await demo.CreateAsync(Student("1001", "a@demo.az"));

        using var setup = _database.CreateAnonymous();
        var otherAdmin = Seed.AddUser(setup, _other.Id, "admin@other.az", UserRole.Admin);
        var (other, otherDb) = Create(tenantId: _other.Id, userId: otherAdmin.Id);
        using var __ = otherDb;

        var created = await other.CreateAsync(Student("1001", "a@demo.az")); // eyni e-poçt və nömrə, başqa universitet

        Assert.Equal("a@demo.az", created.Email);
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Teacher")]
    public async Task Only_admins_can_create_users(string role)
    {
        var (service, db) = Create(role);
        using var _ = db;

        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(Student("1001", "a@demo.az")));
    }

    // ---- Düzəliş ----

    [Fact]
    public async Task Update_may_keep_the_users_own_email_and_number_but_not_take_someone_elses()
    {
        var (service, db) = Create();
        using var _ = db;
        var leyla = await service.CreateAsync(Student("1001", "leyla@demo.az"));
        await service.CreateAsync(Student("1002", "aysel@demo.az"));

        // Öz e-poçtunu və nömrəsini saxlayıb adı dəyişmək olar
        var renamed = await service.UpdateAsync(leyla.Id, new PutUserDto { StudentNumber = "1001", FirstName = "New", LastName = "Name", Email = "leyla@demo.az" });
        Assert.Equal("New", renamed.FirstName);

        // Başqasının e-poçtunu / nömrəsini götürmək olmaz
        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(leyla.Id, new PutUserDto { StudentNumber = "1001", FirstName = "N", LastName = "N", Email = "aysel@demo.az" }));
        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(leyla.Id, new PutUserDto { StudentNumber = "1002", FirstName = "N", LastName = "N", Email = "leyla@demo.az" }));
    }

    [Fact]
    public async Task Update_applies_the_same_validation_rules_as_creation()
    {
        var (service, db) = Create();
        using var _ = db;
        var leyla = await service.CreateAsync(Student("1001", "leyla@demo.az"));

        // Tələbənin nömrəsi boş ola bilməz
        await Assert.ThrowsAsync<BadRequestException>(() => service.UpdateAsync(leyla.Id, new PutUserDto { StudentNumber = "", FirstName = "L", LastName = "H", Email = "leyla@demo.az" }));
    }

    [Fact]
    public async Task Update_cannot_reach_a_user_of_another_tenant()
    {
        using var setup = _database.CreateAnonymous();
        var foreign = Seed.AddUser(setup, _other.Id, "x@other.az", UserRole.Teacher);
        var (service, db) = Create();
        using var _ = db;

        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateAsync(foreign.Id, new PutUserDto { FirstName = "H", LastName = "H", Email = "x@other.az" }));
    }

    // ---- Aktiv / pasif ----

    [Fact]
    public async Task An_admin_cannot_deactivate_themselves()
    {
        var (service, db) = Create();
        using var _ = db;

        await Assert.ThrowsAsync<BadRequestException>(() => service.SetStatusAsync(_admin.Id, new PutUserStatusDto { IsActive = false }));
    }

    [Fact]
    public async Task Deactivating_revokes_refresh_tokens_and_clears_the_status_cache()
    {
        var (service, db) = Create();
        using var _ = db;
        var leyla = await service.CreateAsync(Student("1001", "leyla@demo.az"));

        using (var setup = _database.CreateAnonymous())
        {
            setup.RefreshTokens.Add(new RefreshToken { UserId = leyla.Id, TenantId = _tenant.Id, TokenHash = "h1", ExpiresAt = DateTime.UtcNow.AddDays(1) });
            setup.SaveChanges();
        }

        var result = await service.SetStatusAsync(leyla.Id, new PutUserStatusDto { IsActive = false });

        Assert.False(result.IsActive);
        Assert.Contains(leyla.Id, _status.InvalidatedUsers);

        using var check = _database.CreateAnonymous();
        Assert.NotNull(check.RefreshTokens.Single(t => t.TokenHash == "h1").RevokedAt);
    }

    // ---- Dəvəti yenidən göndərmə ----

    [Fact]
    public async Task Resend_is_only_for_users_who_have_not_set_a_password_yet()
    {
        var (service, db) = Create();
        using var _ = db;
        var pending = await service.CreateAsync(Student("1001", "p@demo.az"));
        _invitations.InvitedEmails.Clear();

        await service.ResendInviteAsync(pending.Id);
        Assert.Equal(["p@demo.az"], _invitations.InvitedEmails);

        // Parolunu artıq təyin etmiş admin üçün göndərmək olmaz
        await Assert.ThrowsAsync<BadRequestException>(() => service.ResendInviteAsync(_admin.Id));
    }

    // ---- Siyahı ----

    [Fact]
    public async Task The_list_is_paged_searchable_and_limited_to_the_admins_tenant()
    {
        var (service, db) = Create();
        using var _ = db;
        for (var i = 1; i <= 5; i++)
            await service.CreateAsync(Student($"100{i}", $"user{i}@demo.az"));

        using (var setup = _database.CreateAnonymous())
            Seed.AddUser(setup, _other.Id, "stranger@other.az", UserRole.Teacher);

        var page = await service.GetPagedAsync(new UserQuery { Page = 1, PageSize = 2 });
        Assert.Equal(6, page.TotalCount); // 5 tələbə + admin; başqa universitetin istifadəçisi sayılmır
        Assert.Equal(2, page.Items.Count);
        Assert.True(page.HasMore);

        var found = await service.GetPagedAsync(new UserQuery { Search = "1003" });
        Assert.Equal("user3@demo.az", Assert.Single(found.Items).Email);

        Assert.Empty((await service.GetPagedAsync(new UserQuery { Search = "stranger" })).Items);
    }

    // ---- CSV ilə toplu əlavə ----

    private const string Header = "role;studentNumber;firstName;lastName;email\n";

    [Fact]
    public async Task Import_creates_valid_rows_and_reports_the_invalid_ones_with_their_row_numbers()
    {
        var (service, db) = Create();
        using var _ = db;

        var result = await service.ImportAsync(Csv(Header +
            "Student;20260001;Samir;Babayev;samir@demo.az\n" +   // sətir 2: düzgün
            "Tələbə;20260002;Aysel;Əliyeva;aysel@demo.az\n" +     // sətir 3: Azərbaycan rol adı
            "Teacher;;Elnur;Quliyev;elnur@demo.az\n" +            // sətir 4: düzgün müəllim
            "Student;20260001;Dup;Number;dup@demo.az\n" +         // sətir 5: təkrar nömrə
            "Student;20260009;Same;Email;samir@demo.az\n" +       // sətir 6: təkrar e-poçt
            "Student;;No;Number;nonumber@demo.az\n" +             // sətir 7: nömrə yoxdur
            "Hacker;;Bad;Role;badrole@demo.az\n" +                // sətir 8: yanlış rol
            "Teacher;;Bad;Email;not-an-email\n"));                // sətir 9: yanlış e-poçt

        Assert.Equal(8, result.Total);
        Assert.Equal(3, result.Created);
        Assert.Equal(5, result.Failed);
        Assert.Equal([2, 3, 4], result.Rows.Where(r => r.Success).Select(r => r.Row));
        Assert.Equal([5, 6, 7, 8, 9], result.Rows.Where(r => !r.Success).Select(r => r.Row));
        Assert.All(result.Rows.Where(r => !r.Success), r => Assert.False(string.IsNullOrEmpty(r.Error)));
        Assert.Equal(3, _invitations.InvitedEmails.Count); // yalnız yaranan 3 nəfərə dəvət getdi
    }

    [Fact]
    public async Task Import_accepts_comma_separated_files_with_a_different_column_order()
    {
        var (service, db) = Create();
        using var _ = db;

        var result = await service.ImportAsync(Csv("email,lastName,firstName,studentNumber,role\nleyla@demo.az,Hasanova,Leyla,1001,Student\n"));

        Assert.Equal(1, result.Created);
    }

    [Fact]
    public async Task Import_treats_a_short_row_as_a_row_error_instead_of_failing_the_whole_file()
    {
        var (service, db) = Create();
        using var _ = db;

        var result = await service.ImportAsync(Csv(Header + "Student;20260001;OnlyName\nTeacher;;Ok;Ok;ok@demo.az\n"));

        Assert.Equal(1, result.Created);
        Assert.Equal(1, result.Failed);
    }

    [Fact]
    public async Task Import_rejects_a_file_with_a_missing_header_column()
        => await AssertBadRequest("name,email\nA,a@demo.az\n");

    [Fact]
    public async Task Import_rejects_an_empty_file_and_a_header_only_file()
    {
        await AssertBadRequest("");
        await AssertBadRequest(Header);
    }

    [Fact]
    public async Task Import_rejects_more_than_500_rows()
    {
        var rows = string.Concat(Enumerable.Range(1, 501).Select(i => $"Student;{10000 + i};A;B;u{i}@demo.az\n"));

        await AssertBadRequest(Header + rows);
    }

    [Fact]
    public async Task Import_is_for_admins_only()
    {
        var (service, db) = Create("Teacher");
        using var _ = db;

        await Assert.ThrowsAsync<ForbiddenException>(() => service.ImportAsync(Csv(Header + "Student;1;A;B;a@demo.az\n")));
    }

    private async Task AssertBadRequest(string csv)
    {
        var (service, db) = Create();
        using var _ = db;

        await Assert.ThrowsAsync<BadRequestException>(() => service.ImportAsync(Csv(csv)));
    }
}
