using Tis.Domain.Enums;

namespace Tis.Application.DTOs.Users;

// Admin yeni istifadəçi əlavə edir. İstifadəçiyə parol təyin etmək üçün dəvət gedir.
public class PostUserDto
{
    public UserRole Role { get; set; }                  // Student, Teacher və ya Admin
    public string? StudentNumber { get; set; }          // yalnız tələbə üçün (universitet verir, universitetdə unikaldır)
    public int? GroupId { get; set; }                   // yalnız tələbə üçün; boş = qrupa təyin edilməyib
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;   // dəvət və parol bərpası bura gedir
}
