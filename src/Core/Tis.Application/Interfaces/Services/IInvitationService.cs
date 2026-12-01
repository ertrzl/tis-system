using Tis.Application.Common;
using Tis.Domain.Entities;

namespace Tis.Application.Interfaces.Services;

public interface IInvitationService
{
    // İstifadəçi üçün dəvət yaradır və e-poçtla göndərir. Dəvət bazaya YAZILIR (SaveChanges çağırılır).
    // E-poçt göndərmə uğursuz olsa xəta atmır: dəvət yaradılıb, sonra təkrar göndərilə bilər (EmailSent=false).
    Task<InvitationResult> CreateAndSendAsync(User user, string tenantName, CancellationToken ct = default);
}
