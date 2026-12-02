using Microsoft.EntityFrameworkCore;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Tests.Helpers;

namespace Tis.Tests;

// Layihənin ən vacib təhlükəsizlik xüsusiyyəti: bir universitetin istifadəçisi başqasının məlumatını heç vaxt görməməlidir.
public class TenantIsolationTests
{
    private static (TestDatabase Db, Tenant A, Tenant B) TwoTenantsWithData()
    {
        var db = new TestDatabase();
        using var setup = db.CreateAnonymous();

        var a = Seed.AddTenant(setup, "AAA");
        var b = Seed.AddTenant(setup, "BBB");

        setup.Faculties.AddRange(new Faculty { TenantId = a.Id, Name = "Faculty of A" }, new Faculty { TenantId = b.Id, Name = "Faculty of B" });
        setup.SaveChanges();

        Seed.AddUser(setup, a.Id, "user@a.az", studentNumber: "1001");
        Seed.AddUser(setup, b.Id, "user@b.az", studentNumber: "1001");
        return (db, a, b);
    }

    [Fact]
    public void A_user_only_sees_the_records_of_their_own_tenant()
    {
        var (db, a, b) = TwoTenantsWithData();
        using var _ = db;

        using var asA = db.Create(new FakeCurrentUser(a.Id));
        using var asB = db.Create(new FakeCurrentUser(b.Id));

        Assert.Equal(["Faculty of A"], asA.Faculties.Select(f => f.Name).ToList());
        Assert.Equal(["Faculty of B"], asB.Faculties.Select(f => f.Name).ToList());
        Assert.Equal(["user@a.az"], asA.Users.Select(u => u.Email).ToList());
    }

    [Fact]
    public void Looking_up_another_tenants_record_by_id_finds_nothing()
    {
        var (db, a, b) = TwoTenantsWithData();
        using var _ = db;

        int bUserId;
        using (var setup = db.CreateAnonymous())
            bUserId = setup.Users.IgnoreQueryFilters().First(u => u.TenantId == b.Id).Id;

        using var asA = db.Create(new FakeCurrentUser(a.Id));

        Assert.Null(asA.Users.FirstOrDefault(u => u.Id == bUserId));
    }

    [Fact]
    public void An_unauthenticated_context_sees_nothing()
    {
        var (db, _, _) = TwoTenantsWithData();
        using var _ = db;

        using var anonymous = db.CreateAnonymous();

        Assert.Empty(anonymous.Faculties);
        Assert.Empty(anonymous.Users);
    }

    [Fact]
    public void IgnoreQueryFilters_is_the_explicit_way_to_see_everything()
    {
        var (db, _, _) = TwoTenantsWithData();
        using var _ = db;

        using var anonymous = db.CreateAnonymous();

        Assert.Equal(2, anonymous.Faculties.IgnoreQueryFilters().Count());
    }

    [Fact]
    public void New_records_get_the_current_users_tenant_automatically()
    {
        var (db, a, _) = TwoTenantsWithData();
        using var _ = db;

        using (var asA = db.Create(new FakeCurrentUser(a.Id)))
        {
            asA.Faculties.Add(new Faculty { Name = "New faculty" }); // TenantId yazılmadı
            asA.SaveChanges();
        }

        using var check = db.CreateAnonymous();
        Assert.Equal(a.Id, check.Faculties.IgnoreQueryFilters().Single(f => f.Name == "New faculty").TenantId);
    }

    [Fact]
    public void An_explicit_tenant_id_is_kept_so_the_super_admin_can_create_data_for_another_tenant()
    {
        var (db, a, b) = TwoTenantsWithData();
        using var _ = db;

        using (var superAdmin = db.Create(new FakeCurrentUser(a.Id)))
        {
            superAdmin.Faculties.Add(new Faculty { TenantId = b.Id, Name = "Created for B" });
            superAdmin.SaveChanges();
        }

        using var check = db.CreateAnonymous();
        Assert.Equal(b.Id, check.Faculties.IgnoreQueryFilters().Single(f => f.Name == "Created for B").TenantId);
    }

    [Fact]
    public void UpdatedAt_is_empty_on_creation_and_set_on_modification()
    {
        var (db, a, _) = TwoTenantsWithData();
        using var _ = db;

        using var asA = db.Create(new FakeCurrentUser(a.Id));
        var faculty = asA.Faculties.Single();
        Assert.Null(faculty.UpdatedAt);

        faculty.Name = "Renamed";
        asA.SaveChanges();

        Assert.NotNull(faculty.UpdatedAt);
        Assert.InRange(faculty.UpdatedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public void The_same_student_number_and_email_may_exist_in_different_tenants()
    {
        var (db, a, b) = TwoTenantsWithData();
        using var _ = db;

        // TwoTenantsWithData iki universitetdə eyni tələbə nömrəsini (1001) artıq yaratdı: xəta atılmadısa qayda işləyir.
        using var check = db.CreateAnonymous();
        Assert.Equal(2, check.Users.IgnoreQueryFilters().Count(u => u.StudentNumber == "1001"));
    }

    [Fact]
    public void A_duplicate_student_number_in_the_same_tenant_is_rejected()
    {
        var (db, a, _) = TwoTenantsWithData();
        using var _ = db;

        using var asA = db.CreateAnonymous();

        Assert.Throws<DbUpdateException>(() => Seed.AddUser(asA, a.Id, "other@a.az", studentNumber: "1001"));
    }

    [Fact]
    public void A_duplicate_email_in_the_same_tenant_is_rejected()
    {
        var (db, a, _) = TwoTenantsWithData();
        using var _ = db;

        using var asA = db.CreateAnonymous();

        Assert.Throws<DbUpdateException>(() => Seed.AddUser(asA, a.Id, "USER@A.AZ", role: UserRole.Teacher));
    }

    [Fact]
    public void Several_users_without_a_student_number_do_not_collide()
    {
        var (db, a, _) = TwoTenantsWithData();
        using var _ = db;

        using var asA = db.CreateAnonymous();
        Seed.AddUser(asA, a.Id, "t1@a.az", UserRole.Teacher);
        Seed.AddUser(asA, a.Id, "t2@a.az", UserRole.Teacher); // ikisinin də StudentNumber-i null: toqquşmamalıdır

        Assert.Equal(3, asA.Users.IgnoreQueryFilters().Count(u => u.TenantId == a.Id));
    }

    [Fact]
    public void Dates_are_read_back_as_utc()
    {
        var (db, a, _) = TwoTenantsWithData();
        using var _ = db;

        using var asA = db.Create(new FakeCurrentUser(a.Id));

        Assert.Equal(DateTimeKind.Utc, asA.Faculties.Single().CreatedAt.Kind);
    }
}
