using Tis.Application.Common;
using Tis.Application.DTOs.Users;

namespace Tis.Application.Interfaces.Services;

// Hazırkı universitetin istifadəçiləri. Universitet süzgəci DbContext-də olduğu üçün admin yalnız öz universitetini görür.
public interface IUserService
{
    Task<PagedResult<GetUserDto>> GetPagedAsync(UserQuery query, CancellationToken ct = default);

    // Yeni istifadəçi əlavə edir və ona dəvət göndərir.
    Task<GetUserDto> CreateAsync(PostUserDto dto, CancellationToken ct = default);

    // CSV faylından toplu əlavə (başlıq sətri: role, studentNumber, firstName, lastName, email). Qismən uğur mümkündür.
    Task<ImportUsersResultDto> ImportAsync(Stream csv, CancellationToken ct = default);

    // Ad, soyad, e-poçt və (tələbədirsə) tələbə nömrəsini düzəldir. Qaydalar əlavə etmədəki ilə eynidir.
    Task<GetUserDto> UpdateAsync(int id, PutUserDto dto, CancellationToken ct = default);

    // İstifadəçini aktiv/pasif edir. Pasif istifadəçi daxil ola bilmir, açıq sessiyaları bağlanır. Admin özünü pasif edə bilməz.
    Task<GetUserDto> SetStatusAsync(int id, PutUserStatusDto dto, CancellationToken ct = default);

    // Parolunu hələ təyin etməyən istifadəçiyə dəvəti yenidən göndərir (köhnə bağlantı keçərsiz olur).
    Task<GetUserDto> ResendInviteAsync(int id, CancellationToken ct = default);
}
