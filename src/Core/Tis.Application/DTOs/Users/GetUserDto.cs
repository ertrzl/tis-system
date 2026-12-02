namespace Tis.Application.DTOs.Users;

public class GetUserDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? StudentNumber { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public int? GroupId { get; set; }
    public string? GroupName { get; set; }

    // Parol hələ təyin olunmayıb: dəvət gözlənilir.
    public bool InvitationPending { get; set; }
    public DateTime CreatedAt { get; set; }

    // Yalnız yaratma / yenidən göndərmə cavabında doludur.
    public bool? InviteEmailSent { get; set; }
    public string? InviteLink { get; set; }   // yalnız Development-də
}
