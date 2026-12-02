using System.Globalization;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using Tis.Application.DTOs.Structure;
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

public class StructureServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly Tenant _tenant;
    private readonly Tenant _other;
    private readonly User _admin;

    public StructureServiceTests()
    {
        using var db = _database.CreateAnonymous();
        _tenant = Seed.AddTenant(db, "DEMO");
        _other = Seed.AddTenant(db, "OTHER");
        _admin = Seed.AddUser(db, _tenant.Id, "admin@demo.az", UserRole.Admin);
    }

    public void Dispose() => _database.Dispose();

    private (StructureService Service, TisDbContext Db) Create(string role = "Admin", Tenant? tenant = null)
    {
        var current = new FakeCurrentUser((tenant ?? _tenant).Id, _admin.Id, role);
        var db = _database.Create(current);
        return (new StructureService(db, current), db);
    }

    // Tələbəni qrupa təyin etmək UserService-in işidir: eyni verilənlər bazası üzərində onu da qururuq.
    private UserService CreateUserService(TisDbContext db, string role = "Admin", Tenant? tenant = null)
    {
        var mapper = new MapperConfiguration(cfg => cfg.AddMaps(typeof(UserProfile).Assembly), NullLoggerFactory.Instance).CreateMapper();
        return new UserService(db, new FakeCurrentUser((tenant ?? _tenant).Id, _admin.Id, role), mapper, new FakeInvitationService(),
            new PostUserDtoValidator(), new FakeAccountStatus(), NullLogger<UserService>.Instance);
    }

    private static async Task<(int Faculty, int Department, int Program, int Group)> BuildBranch(StructureService s)
    {
        var faculty = await s.CreateFacultyAsync(new PostFacultyDto { Name = "Science" });
        var department = await s.CreateDepartmentAsync(new PostDepartmentDto { FacultyId = faculty.Id, Name = "Algebra" });
        var program = await s.CreateProgramAsync(new PostProgramDto { FacultyId = faculty.Id, Name = "Computer Science", Code = " 060601 " });
        var group = await s.CreateGroupAsync(new PostGroupDto { ProgramId = program.Id, Name = "B-101", AdmissionYear = 2025 });
        return (faculty.Id, department.Id, program.Id, group.Id);
    }

    // ---- Ağac ----

    [Fact]
    public async Task The_tree_has_departments_and_programs_as_siblings_under_the_faculty()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);

        var tree = await s.GetTreeAsync();

        var faculty = Assert.Single(tree);
        Assert.Equal("Algebra", Assert.Single(faculty.Departments).Name);
        var program = Assert.Single(faculty.Programs);
        Assert.Equal("060601", program.Code);            // kod kəsilib böyük hərflə saxlanılır
        Assert.Equal("Bachelor", program.Degree);
        Assert.Equal("B-101", Assert.Single(program.Groups).Name);
        Assert.Equal(ids.Group, program.Groups[0].Id);
    }

    [Fact]
    public async Task The_tree_shows_the_number_of_students_in_each_group()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);
        var users = CreateUserService(db);

        for (var i = 1; i <= 3; i++)
            await users.CreateAsync(new PostUserDto { Role = UserRole.Student, StudentNumber = $"10{i}", GroupId = ids.Group, FirstName = "A", LastName = "B", Email = $"s{i}@demo.az" });

        var group = (await s.GetTreeAsync()).Single().Programs.Single().Groups.Single();
        Assert.Equal(3, group.StudentCount);
    }

    // ---- Ad təkrarı ----

    [Fact]
    public async Task Names_must_be_unique_where_they_matter_but_may_repeat_elsewhere()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);
        var other = await s.CreateFacultyAsync(new PostFacultyDto { Name = "Law" });

        // Eyni fakültədə eyni adla kafedra/ixtisas və eyni ixtisasda eyni adla qrup olmaz
        await Assert.ThrowsAsync<ConflictException>(() => s.CreateDepartmentAsync(new PostDepartmentDto { FacultyId = ids.Faculty, Name = "algebra" }));
        await Assert.ThrowsAsync<ConflictException>(() => s.CreateProgramAsync(new PostProgramDto { FacultyId = ids.Faculty, Name = "COMPUTER SCIENCE" }));
        await Assert.ThrowsAsync<ConflictException>(() => s.CreateGroupAsync(new PostGroupDto { ProgramId = ids.Program, Name = "b-101", AdmissionYear = 2024 }));
        await Assert.ThrowsAsync<ConflictException>(() => s.CreateFacultyAsync(new PostFacultyDto { Name = "SCIENCE" }));

        // Amma başqa fakültədə eyni adlı kafedra/ixtisas mümkündür
        await s.CreateDepartmentAsync(new PostDepartmentDto { FacultyId = other.Id, Name = "Algebra" });
        await s.CreateProgramAsync(new PostProgramDto { FacultyId = other.Id, Name = "Computer Science" });
    }

    // Reqressiya testi: Azərbaycan dilində "I".ToLower() = "ı" (nöqtəsiz) olur və ad müqayisəsi səssizcə səhv işləyirdi.
    [Fact]
    public async Task Name_comparison_is_not_affected_by_the_azerbaijani_dotless_i()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("az-Latn-AZ");
        try
        {
            var (s, db) = Create();
            using var _ = db;
            var faculty = await s.CreateFacultyAsync(new PostFacultyDto { Name = "Science" });
            await s.CreateDepartmentAsync(new PostDepartmentDto { FacultyId = faculty.Id, Name = "Riyaziyyat kafedrasi" });

            await Assert.ThrowsAsync<ConflictException>(() =>
                s.CreateDepartmentAsync(new PostDepartmentDto { FacultyId = faculty.Id, Name = "RIYAZIYYAT KAFEDRASI" }));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task Renaming_to_an_existing_name_is_rejected_but_keeping_your_own_name_is_fine()
    {
        var (s, db) = Create();
        using var _ = db;
        var a = await s.CreateFacultyAsync(new PostFacultyDto { Name = "A" });
        await s.CreateFacultyAsync(new PostFacultyDto { Name = "B" });

        await s.UpdateFacultyAsync(a.Id, new PutFacultyDto { Name = "A" });          // öz adı: xəta yoxdur
        await s.UpdateFacultyAsync(a.Id, new PutFacultyDto { Name = "A renamed" });
        await Assert.ThrowsAsync<ConflictException>(() => s.UpdateFacultyAsync(a.Id, new PutFacultyDto { Name = "b" }));
    }

    // ---- Silmə qaydaları ----

    [Fact]
    public async Task Deleting_is_blocked_while_something_still_depends_on_the_item()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);
        var users = CreateUserService(db);
        var student = await users.CreateAsync(new PostUserDto { Role = UserRole.Student, StudentNumber = "101", GroupId = ids.Group, FirstName = "A", LastName = "B", Email = "s@demo.az" });

        await Assert.ThrowsAsync<ConflictException>(() => s.DeleteGroupAsync(ids.Group));        // qrupda tələbə var
        await Assert.ThrowsAsync<ConflictException>(() => s.DeleteProgramAsync(ids.Program));    // ixtisasda qrup var
        await Assert.ThrowsAsync<ConflictException>(() => s.DeleteFacultyAsync(ids.Faculty));    // fakültədə kafedra/ixtisas var

        // Tələbə qrupdan çıxarılandan sonra yuxarıdan aşağıya hamısı silinir
        await users.UpdateAsync(student.Id, new PutUserDto { StudentNumber = "101", FirstName = "A", LastName = "B", Email = "s@demo.az", GroupId = null });
        await s.DeleteGroupAsync(ids.Group);
        await s.DeleteProgramAsync(ids.Program);
        await s.DeleteDepartmentAsync(ids.Department);
        await s.DeleteFacultyAsync(ids.Faculty);

        Assert.Empty(await s.GetTreeAsync());
    }

    // ---- Universitet izolasiyası ----

    [Fact]
    public async Task Another_tenants_admin_sees_nothing_and_cannot_reach_the_branch_by_id()
    {
        var (demo, demoDb) = Create();
        using var _ = demoDb;
        var ids = await BuildBranch(demo);

        var (other, otherDb) = Create(tenant: _other);
        using var __ = otherDb;

        Assert.Empty(await other.GetTreeAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => other.CreateDepartmentAsync(new PostDepartmentDto { FacultyId = ids.Faculty, Name = "Hack" }));
        await Assert.ThrowsAsync<NotFoundException>(() => other.UpdateFacultyAsync(ids.Faculty, new PutFacultyDto { Name = "Hack" }));
        await Assert.ThrowsAsync<NotFoundException>(() => other.DeleteGroupAsync(ids.Group));

        // Başqa universitetdə eyni adlı fakültə açmaq olar
        await other.CreateFacultyAsync(new PostFacultyDto { Name = "Science" });
    }

    [Theory]
    [InlineData("Teacher")]
    [InlineData("Student")]
    public async Task Only_admins_manage_the_structure(string role)
    {
        var (s, db) = Create(role);
        using var _ = db;

        await Assert.ThrowsAsync<ForbiddenException>(() => s.GetTreeAsync());
        await Assert.ThrowsAsync<ForbiddenException>(() => s.CreateFacultyAsync(new PostFacultyDto { Name = "X" }));
    }

    // ---- Tələbənin qrupu ----

    [Fact]
    public async Task A_student_can_be_assigned_to_a_group_and_the_group_name_is_returned()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);

        var created = await CreateUserService(db).CreateAsync(new PostUserDto
        {
            Role = UserRole.Student, StudentNumber = "101", GroupId = ids.Group, FirstName = "A", LastName = "B", Email = "s@demo.az"
        });

        Assert.Equal(ids.Group, created.GroupId);
        Assert.Equal("B-101", created.GroupName);
    }

    [Fact]
    public async Task Only_students_get_groups_and_the_group_must_exist_in_the_same_tenant()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);
        var users = CreateUserService(db);

        await Assert.ThrowsAsync<BadRequestException>(() => users.CreateAsync(new PostUserDto { Role = UserRole.Teacher, GroupId = ids.Group, FirstName = "T", LastName = "T", Email = "t@demo.az" }));
        await Assert.ThrowsAsync<BadRequestException>(() => users.CreateAsync(new PostUserDto { Role = UserRole.Student, StudentNumber = "102", GroupId = 9999, FirstName = "S", LastName = "S", Email = "x@demo.az" }));

        // Başqa universitetin admini həmin qrupa tələbə təyin edə bilməz (süzgəc qrupu "tapılmadı" edir)
        var (_, otherDb) = Create(tenant: _other);
        using var __ = otherDb;
        await Assert.ThrowsAsync<BadRequestException>(() => CreateUserService(otherDb, tenant: _other).CreateAsync(new PostUserDto
        {
            Role = UserRole.Student, StudentNumber = "103", GroupId = ids.Group, FirstName = "S", LastName = "S", Email = "y@other.az"
        }));
    }

    [Fact]
    public async Task Updating_a_student_can_move_them_between_groups_and_remove_them_from_a_group()
    {
        var (s, db) = Create();
        using var _ = db;
        var ids = await BuildBranch(s);
        var second = await s.CreateGroupAsync(new PostGroupDto { ProgramId = ids.Program, Name = "B-102", AdmissionYear = 2025 });
        var users = CreateUserService(db);
        var student = await users.CreateAsync(new PostUserDto { Role = UserRole.Student, StudentNumber = "101", GroupId = ids.Group, FirstName = "A", LastName = "B", Email = "s@demo.az" });

        var moved = await users.UpdateAsync(student.Id, new PutUserDto { StudentNumber = "101", FirstName = "A", LastName = "B", Email = "s@demo.az", GroupId = second.Id });
        Assert.Equal("B-102", moved.GroupName);

        var removed = await users.UpdateAsync(student.Id, new PutUserDto { StudentNumber = "101", FirstName = "A", LastName = "B", Email = "s@demo.az", GroupId = null });
        Assert.Null(removed.GroupId);
    }
}
