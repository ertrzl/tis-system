using FluentValidation;
using Tis.Application.DTOs.Users;
using Tis.Domain.Enums;

namespace Tis.Application.Validators;

public class PostUserDtoValidator : AbstractValidator<PostUserDto>
{
    // Admin yalnız bu rolları əlavə edə bilər. SuperAdmin yalnız seed ilə yaranır, API ilə əlavə olunmur.
    private static readonly UserRole[] AllowedRoles = [UserRole.Student, UserRole.Teacher, UserRole.Admin];

    public PostUserDtoValidator()
    {
        RuleFor(x => x.Role)
            .Must(role => AllowedRoles.Contains(role)).WithMessage(_ => Loc.T("validation.roleInvalid"));

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage(_ => Loc.T("validation.firstNameRequired"))
            .MaximumLength(100).WithMessage(_ => Loc.T("validation.tooLong", 100));

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage(_ => Loc.T("validation.lastNameRequired"))
            .MaximumLength(100).WithMessage(_ => Loc.T("validation.tooLong", 100));

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage(_ => Loc.T("validation.emailRequired"))
            .EmailAddress().WithMessage(_ => Loc.T("validation.emailInvalid"))
            .MaximumLength(256).WithMessage(_ => Loc.T("validation.tooLong", 256));

        // Tələbənin nömrəsi məcburidir (giriş onunla olur); digər rollarda nömrə olmamalıdır.
        When(x => x.Role == UserRole.Student, () =>
        {
            RuleFor(x => x.StudentNumber)
                .NotEmpty().WithMessage(_ => Loc.T("validation.studentNumberRequired"))
                .Matches("^[A-Za-z0-9-]{3,20}$").WithMessage(_ => Loc.T("validation.studentNumberFormat"));
        });

        When(x => x.Role != UserRole.Student, () =>
        {
            RuleFor(x => x.StudentNumber)
                .Must(number => string.IsNullOrWhiteSpace(number)).WithMessage(_ => Loc.T("validation.studentNumberNotAllowed"));
        });
    }
}
