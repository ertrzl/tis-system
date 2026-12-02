namespace Tis.Application.Interfaces.Services;

// Hesabın hələ aktiv olub-olmadığını yoxlayır. Giriş tokeni 15 dəqiqə yaşayır; bu xidmət olmasa pasif edilən istifadəçi və ya
// universitet köhnə tokenlə həmin müddət ərzində işləməyə davam edərdi. Hər sorğuda token yoxlananda çağırılır.
// Nəticə qısa müddətə (30 san) yaddaşda saxlanılır ki, hər sorğu bazaya getməsin; status dəyişəndə cache dərhal təmizlənir.
public interface IAccountStatusService
{
    // İstifadəçi aktivdir VƏ onun universiteti aktivdir? İstifadəçi tapılmasa false.
    Task<bool> IsActiveAsync(int userId, int tenantId, CancellationToken ct = default);

    // İstifadəçinin statusu dəyişəndə çağırılır: cache təmizlənir.
    void InvalidateUser(int userId);

    // Universitetin statusu dəyişəndə çağırılır: cache təmizlənir.
    void InvalidateTenant(int tenantId);
}
