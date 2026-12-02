namespace Tis.Application.Common;

// Dəvət göndərmənin nəticəsi.
//  - EmailSent: e-poçt həqiqətən çatdırılıb (SMTP qurulub və ya Development-də konsola yazılıb).
//  - Link: dəvət bağlantısı. YALNIZ Development-də doldurulur ki, SMTP olmadan axını sınamaq asan olsun. Production-da
//    bağlantı heç vaxt API cavabında qaytarılmır: onu bilən adam parolu özü təyin edib hesabı ələ keçirə bilərdi.
public record InvitationResult(bool EmailSent, string? Link);
