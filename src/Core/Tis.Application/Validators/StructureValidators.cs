using FluentValidation;
using Tis.Application.DTOs.Structure;
using Tis.Domain.Enums;

namespace Tis.Application.Validators;

// Akademik struktur DTO-larının doğrulayıcıları. Ortaq qaydalar aşağıdakı genişləndirmələrdədir.
public static class StructureRules
{
    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule, int max = 200) => rule
        .NotEmpty().WithMessage(_ => Loc.T("validation.nameRequired"))
        .MaximumLength(max).WithMessage(_ => Loc.T("validation.tooLong", max));

    public static IRuleBuilderOptions<T, string?> ValidProgramCode<T>(this IRuleBuilder<T, string?> rule) => rule
        .MaximumLength(20).WithMessage(_ => Loc.T("validation.tooLong", 20))
        .Matches("^[A-Za-z0-9.-]*$").WithMessage(_ => Loc.T("validation.programCodeFormat"));

    public static IRuleBuilderOptions<T, DegreeLevel> ValidDegree<T>(this IRuleBuilder<T, DegreeLevel> rule) => rule
        .IsInEnum().WithMessage(_ => Loc.T("validation.degreeInvalid"));

    public static IRuleBuilderOptions<T, int> ValidDuration<T>(this IRuleBuilder<T, int> rule) => rule
        .InclusiveBetween(1, 8).WithMessage(_ => Loc.T("validation.durationInvalid", 8));

    // Qəbul ili: 1990-dan gələn ilə qədər (gələn ilin qəbulu əvvəlcədən yaradıla bilər).
    public static IRuleBuilderOptions<T, int> ValidAdmissionYear<T>(this IRuleBuilder<T, int> rule) => rule
        .Must(year => year >= 1990 && year <= DateTime.UtcNow.Year + 1)
        .WithMessage(_ => Loc.T("validation.admissionYearInvalid", 1990, DateTime.UtcNow.Year + 1));
}

public class PostFacultyDtoValidator : AbstractValidator<PostFacultyDto>
{
    public PostFacultyDtoValidator() => RuleFor(x => x.Name).ValidName();
}

public class PutFacultyDtoValidator : AbstractValidator<PutFacultyDto>
{
    public PutFacultyDtoValidator() => RuleFor(x => x.Name).ValidName();
}

public class PostDepartmentDtoValidator : AbstractValidator<PostDepartmentDto>
{
    public PostDepartmentDtoValidator()
    {
        RuleFor(x => x.FacultyId).GreaterThan(0).WithMessage(_ => Loc.T("validation.parentRequired"));
        RuleFor(x => x.Name).ValidName();
    }
}

public class PutDepartmentDtoValidator : AbstractValidator<PutDepartmentDto>
{
    public PutDepartmentDtoValidator() => RuleFor(x => x.Name).ValidName();
}

public class PostProgramDtoValidator : AbstractValidator<PostProgramDto>
{
    public PostProgramDtoValidator()
    {
        RuleFor(x => x.FacultyId).GreaterThan(0).WithMessage(_ => Loc.T("validation.parentRequired"));
        RuleFor(x => x.Name).ValidName();
        RuleFor(x => x.Code).ValidProgramCode();
        RuleFor(x => x.Degree).ValidDegree();
        RuleFor(x => x.DurationYears).ValidDuration();
    }
}

public class PutProgramDtoValidator : AbstractValidator<PutProgramDto>
{
    public PutProgramDtoValidator()
    {
        RuleFor(x => x.Name).ValidName();
        RuleFor(x => x.Code).ValidProgramCode();
        RuleFor(x => x.Degree).ValidDegree();
        RuleFor(x => x.DurationYears).ValidDuration();
    }
}

public class PostGroupDtoValidator : AbstractValidator<PostGroupDto>
{
    public PostGroupDtoValidator()
    {
        RuleFor(x => x.ProgramId).GreaterThan(0).WithMessage(_ => Loc.T("validation.parentRequired"));
        RuleFor(x => x.Name).ValidName(50);
        RuleFor(x => x.AdmissionYear).ValidAdmissionYear();
    }
}

public class PutGroupDtoValidator : AbstractValidator<PutGroupDto>
{
    public PutGroupDtoValidator()
    {
        RuleFor(x => x.Name).ValidName(50);
        RuleFor(x => x.AdmissionYear).ValidAdmissionYear();
    }
}
