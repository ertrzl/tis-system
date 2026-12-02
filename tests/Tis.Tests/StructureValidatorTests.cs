using Tis.Application.DTOs.Structure;
using Tis.Application.Validators;
using Tis.Domain.Enums;

namespace Tis.Tests;

public class StructureValidatorTests
{
    [Theory]
    [InlineData("Science", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void Faculty_name_is_required(string name, bool valid)
        => Assert.Equal(valid, new PostFacultyDtoValidator().Validate(new PostFacultyDto { Name = name }).IsValid);

    [Fact]
    public void Names_cannot_be_longer_than_200_characters()
        => Assert.False(new PostFacultyDtoValidator().Validate(new PostFacultyDto { Name = new string('a', 201) }).IsValid);

    [Fact]
    public void A_department_needs_a_parent_faculty()
    {
        Assert.False(new PostDepartmentDtoValidator().Validate(new PostDepartmentDto { FacultyId = 0, Name = "Algebra" }).IsValid);
        Assert.True(new PostDepartmentDtoValidator().Validate(new PostDepartmentDto { FacultyId = 1, Name = "Algebra" }).IsValid);
    }

    private static PostProgramDto Program(string? code = "060601", DegreeLevel degree = DegreeLevel.Bachelor, int years = 4) =>
        new() { FacultyId = 1, Name = "Computer Science", Code = code, Degree = degree, DurationYears = years };

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("060601", true)]
    [InlineData("06.06-01", true)]
    [InlineData("bad code!", false)]
    [InlineData("ÜÖ", false)]
    [InlineData("123456789012345678901", false)] // 20 simvoldan çox
    public void Program_code_rules(string? code, bool valid)
        => Assert.Equal(valid, new PostProgramDtoValidator().Validate(Program(code)).IsValid);

    [Theory]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(0, false)]
    [InlineData(9, false)]
    public void Program_duration_must_be_between_1_and_8_years(int years, bool valid)
        => Assert.Equal(valid, new PostProgramDtoValidator().Validate(Program(years: years)).IsValid);

    [Fact]
    public void Program_degree_must_be_a_known_level()
    {
        Assert.True(new PostProgramDtoValidator().Validate(Program(degree: DegreeLevel.Master)).IsValid);
        Assert.False(new PostProgramDtoValidator().Validate(Program(degree: (DegreeLevel)99)).IsValid);
    }

    private static PostGroupDto Group(int year) => new() { ProgramId = 1, Name = "B-101", AdmissionYear = year };

    [Theory]
    [InlineData(1989, false)]
    [InlineData(1990, true)]
    [InlineData(2025, true)]
    public void Group_admission_year_has_a_lower_bound(int year, bool valid)
        => Assert.Equal(valid, new PostGroupDtoValidator().Validate(Group(year)).IsValid);

    [Fact]
    public void Group_admission_year_may_be_next_year_but_not_later()
    {
        var thisYear = DateTime.UtcNow.Year;

        Assert.True(new PostGroupDtoValidator().Validate(Group(thisYear + 1)).IsValid);
        Assert.False(new PostGroupDtoValidator().Validate(Group(thisYear + 2)).IsValid);
    }

    [Fact]
    public void Group_name_is_required_and_limited_to_50_characters()
    {
        Assert.False(new PostGroupDtoValidator().Validate(new PostGroupDto { ProgramId = 1, Name = "", AdmissionYear = 2025 }).IsValid);
        Assert.False(new PostGroupDtoValidator().Validate(new PostGroupDto { ProgramId = 1, Name = new string('x', 51), AdmissionYear = 2025 }).IsValid);
    }
}
