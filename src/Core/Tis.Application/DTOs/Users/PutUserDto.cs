namespace Tis.Application.DTOs.Users;

// Admin mövcud istifadəçinin məlumatlarını düzəldir. Rol dəyişmir (rol dəyişikliyi ayrı və daha həssas əməliyyatdır).
public class PutUserDto
{
    public string? StudentNumber { get; set; }          // yalnız tələbə üçün
    public int? GroupId { get; set; }                   // yalnız tələbə üçün; boş = qrupdan çıxarılır
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
