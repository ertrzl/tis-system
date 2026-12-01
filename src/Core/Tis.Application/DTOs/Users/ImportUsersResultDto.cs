namespace Tis.Application.DTOs.Users;

// CSV ilə toplu yükləmənin nəticəsi: düzgün sətirlər yaradılır, səhv sətirlər isə səbəbi ilə qaytarılır (qismən uğur).
public class ImportUsersResultDto
{
    public int Total { get; set; }
    public int Created { get; set; }
    public int Failed { get; set; }
    public List<ImportRowResultDto> Rows { get; set; } = new();
}

public class ImportRowResultDto
{
    // Faylın sətir nömrəsi (başlıq sətri 1-dir, ilk məlumat sətri 2).
    public int Row { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Error { get; set; }

    // Yalnız Development-də (bax: InvitationResult).
    public string? InviteLink { get; set; }
}
