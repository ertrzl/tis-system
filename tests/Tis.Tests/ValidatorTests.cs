using Tis.Application.DTOs.Auth;
using Tis.Application.DTOs.Tenants;
using Tis.Application.DTOs.Users;
using Tis.Application.Validators;
using Tis.Domain.Enums;

namespace Tis.Tests;

public class ValidatorTests
{
    // ---- Parol qaydası ----

    [Theory]
    [InlineData("Abcdefg1", true)]
    [InlineData("Sifrem2026", true)]
    [InlineData("short1A", false)]       // 8 simvoldan az
    [InlineData("alllowercase1", false)] // böyük hərf yoxdur
    [InlineData("ALLUPPERCASE1", false)] // kiçik hərf yoxdur
    [InlineData("NoDigitsHere", false)]  // rəqəm yoxdur
    [InlineData("", false)]
    public void Password_policy(string password, bool expectedValid)
    {
        var result = new PostAcceptInviteDtoValidator().Validate(new PostAcceptInviteDto { Token = "t", Password = password });

        Assert.Equal(expectedValid, result.IsValid);
    }

    // ---- İstifadəçi əlavə etmə ----

    private static PostUserDto Student(string? number = "20250001") => new()
    {
        Role = UserRole.Student, StudentNumber = number, FirstName = "Leyla", LastName = "Hasanova", Email = "leyla@u.az"
    };

    [Fact]
    public void Valid_student_passes() => Assert.True(new PostUserDtoValidator().Validate(Student()).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("12")]            // çox qısa
    [InlineData("has space 1")]   // boşluq olmaz
    public void Student_needs_a_valid_student_number(string? number)
        => Assert.False(new PostUserDtoValidator().Validate(Student(number)).IsValid);

    [Fact]
    public void Teacher_must_not_have_a_student_number()
    {
        var dto = Student("20250001");
        dto.Role = UserRole.Teacher;

        Assert.False(new PostUserDtoValidator().Validate(dto).IsValid);
    }

    [Fact]
    public void Teacher_without_student_number_passes()
    {
        var dto = Student(null);
        dto.Role = UserRole.Teacher;

        Assert.True(new PostUserDtoValidator().Validate(dto).IsValid);
    }

    [Fact]
    public void SuperAdmin_cannot_be_created_through_the_api()
    {
        var dto = Student(null);
        dto.Role = UserRole.SuperAdmin;

        Assert.False(new PostUserDtoValidator().Validate(dto).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Email_must_be_valid(string email)
    {
        var dto = Student();
        dto.Email = email;

        Assert.False(new PostUserDtoValidator().Validate(dto).IsValid);
    }

    // ---- Universitet yaratma ----

    private static PostTenantDto Tenant(string code) => new()
    {
        Code = code, Name = "Baku State University", AdminEmail = "admin@bsu.az", AdminFirstName = "A", AdminLastName = "B"
    };

    [Theory]
    [InlineData("BDU", true)]
    [InlineData("bdu-2", true)]
    [InlineData("B", false)]                       // çox qısa
    [InlineData("TOO-LONG-CODE-FOR-A-UNI", false)] // 20 simvoldan çox
    [InlineData("has space", false)]
    [InlineData("a_b", false)]
    [InlineData("platform", false)]                // sistem üçün ayrılıb (böyük/kiçik fərq etmir)
    [InlineData("PLATFORM", false)]
    public void Tenant_code_rules(string code, bool expectedValid)
        => Assert.Equal(expectedValid, new PostTenantDtoValidator().Validate(Tenant(code)).IsValid);

    // ---- Giriş ----

    [Fact]
    public void Login_requires_all_three_fields()
    {
        var empty = new PostLoginDtoValidator().Validate(new PostLoginDto());

        Assert.False(empty.IsValid);
        Assert.Equal(3, empty.Errors.Select(e => e.PropertyName).Distinct().Count());
    }
}
