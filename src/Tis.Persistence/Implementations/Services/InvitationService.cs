using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tis.Application.Interfaces.Services;
using Tis.Domain.Entities;
using Tis.Persistence.Contexts;

namespace Tis.Persistence.Implementations.Services;

public class InvitationService(
    TisDbContext db,
    ITokenService tokenService,
    IEmailSender emailSender,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<InvitationService> logger) : IInvitationService
{
    public async Task<InvitationResult> CreateAndSendAsync(User user, string tenantName, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var days = configuration.GetValue("Auth:InviteDays", 7);
        var (token, hash) = tokenService.CreateOneTimeToken();

        // Yeni dəvət gedəndə köhnə istifadə olunmamış dəvətlər keçərsiz olur: yalnız ən son bağlantı işləyir.
        await db.UserInvitations
            .Where(i => i.UserId == user.Id && i.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedAt, now), ct);

        db.UserInvitations.Add(new UserInvitation
        {
            UserId = user.Id,
            TenantId = user.TenantId,
            TokenHash = hash,
            ExpiresAt = now.AddDays(days)
        });
        await db.SaveChangesAsync(ct);

        // E-poçtdakı bağlantı React saytının ünvanına yönəlir ("App:PublicBaseUrl").
        var baseUrl = (configuration["App:PublicBaseUrl"] ?? string.Empty).TrimEnd('/');
        var link = $"{baseUrl}/accept-invite?token={token}";

        // Bağlantı API cavabında yalnız Development-də qaytarılır (bax: InvitationResult).
        var exposedLink = environment.IsDevelopment() ? link : null;

        try
        {
            await emailSender.SendAsync(new EmailMessage(
                user.Email,
                Loc.T("email.invite.subject", tenantName),
                Loc.T("email.invite.body", user.FirstName, tenantName, days, link)));

            return new InvitationResult(emailSender.CanDeliver, exposedLink);
        }
        catch (Exception ex)
        {
            // Dəvət yaradılıb: e-poçt uğursuz olsa belə əməliyyat uğurludur, bağlantı sonra təkrar göndərilə bilər.
            logger.LogError(ex, "Invitation e-mail to user {UserId} could not be sent", user.Id);
            return new InvitationResult(false, exposedLink);
        }
    }
}
