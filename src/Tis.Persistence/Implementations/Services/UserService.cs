using AutoMapper;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tis.Application.Common;
using Tis.Application.DTOs.Users;
using Tis.Application.Exceptions;
using Tis.Application.Exceptions.Base;
using Tis.Application.Interfaces.Services;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Persistence.Contexts;
using Tis.Persistence.Extensions;

namespace Tis.Persistence.Implementations.Services;

public class UserService(
    TisDbContext db,
    ICurrentUser currentUser,
    IMapper mapper,
    IInvitationService invitations,
    IValidator<PostUserDto> validator,
    IAccountStatusService accountStatus,
    ILogger<UserService> logger) : IUserService
{
    private const int MaxImportRows = 500;
    private const int MaxImportMegabytes = 1;

    // CSV başlıq sətrində olmalı olan sütunlar (sıra əhəmiyyətsizdir, böyük/kiçik hərf fərq etmir).
    private static readonly string[] ImportColumns = ["role", "studentNumber", "firstName", "lastName", "email"];

    public async Task<PagedResult<GetUserDto>> GetPagedAsync(UserQuery query, CancellationToken ct = default)
    {
        EnsureAdmin();

        // db.Users universitet süzgəci ilə gəlir: admin yalnız öz universitetinin istifadəçilərini görür.
        IQueryable<User> users = db.Users.AsNoTracking().Include(u => u.StudyGroup);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            users = users.Where(u =>
                u.Email.Contains(search)
                || u.FirstName.Contains(search)
                || u.LastName.Contains(search)
                || (u.StudentNumber != null && u.StudentNumber.Contains(search)));
        }

        var total = await users.CountAsync(ct);

        var items = await users
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ThenBy(u => u.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<GetUserDto>
        {
            Items = mapper.Map<List<GetUserDto>>(items),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    public async Task<GetUserDto> CreateAsync(PostUserDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        return await CreateOneAsync(dto, await GetTenantNameAsync(ct), ct);
    }

    public async Task<GetUserDto> UpdateAsync(int id, PutUserDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException(Loc.T("user.notFound"));

        // Əlavə etmədəki qaydalar təkrar işlədilir: mövcud rolla PostUserDto qurulub eyni doğrulayıcıdan keçirilir.
        var candidate = new PostUserDto
        {
            Role = user.Role,
            StudentNumber = dto.StudentNumber,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Email = dto.Email
        };
        var validation = await validator.ValidateAsync(candidate, ct);
        if (!validation.IsValid)
            throw new BadRequestException(validation.Errors[0].ErrorMessage);

        var email = dto.Email.Trim().ToLowerInvariant();
        var studentNumber = user.Role == UserRole.Student ? dto.StudentNumber?.Trim().ToUpperInvariant() : null;

        // E-poçt və tələbə nömrəsi universitetdə unikaldır: istifadəçinin özü sayılmır.
        if (await db.Users.AnyAsync(u => u.Id != id && u.Email == email, ct))
            throw new ConflictException(Loc.T("user.emailExists"));

        if (studentNumber is not null && await db.Users.AnyAsync(u => u.Id != id && u.StudentNumber == studentNumber, ct))
            throw new ConflictException(Loc.T("user.studentNumberExists"));

        await EnsureGroupIsValidAsync(user.Role, dto.GroupId, ct);

        user.Email = email;
        user.StudentNumber = studentNumber;
        user.GroupId = dto.GroupId;
        user.FirstName = dto.FirstName.Trim();
        user.LastName = dto.LastName.Trim();
        await db.SaveChangesAsync(ct);
        await db.Entry(user).Reference(u => u.StudyGroup).LoadAsync(ct);

        return mapper.Map<GetUserDto>(user);
    }

    public async Task<GetUserDto> SetStatusAsync(int id, PutUserStatusDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();

        // Admin özünü pasif etsə universitetdə heç kim idarə edə bilməyə bilər.
        if (id == currentUser.UserId && !dto.IsActive)
            throw new BadRequestException(Loc.T("user.cannotDeactivateSelf"));

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException(Loc.T("user.notFound"));

        user.IsActive = dto.IsActive;

        // Pasif edilən istifadəçinin açıq sessiyaları bağlanır: yenilənmə tokenləri ləğv olunur.
        if (!dto.IsActive)
        {
            var now = DateTime.UtcNow;
            await db.RefreshTokens
                .Where(t => t.UserId == user.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        }

        await db.SaveChangesAsync(ct);

        // Köhnə giriş tokeni artıq işləməsin: status cache-i dərhal təmizlənir.
        accountStatus.InvalidateUser(user.Id);
        logger.LogInformation("User {UserId} set to active={Active} by {AdminId}", user.Id, user.IsActive, currentUser.UserId);

        return mapper.Map<GetUserDto>(user);
    }

    public async Task<GetUserDto> ResendInviteAsync(int id, CancellationToken ct = default)
    {
        EnsureAdmin();

        // Universitet süzgəci: başqa universitetin istifadəçisi "tapılmadı" olur.
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException(Loc.T("user.notFound"));

        if (user.PasswordHash != string.Empty)
            throw new BadRequestException(Loc.T("user.alreadyActive"));

        var invite = await invitations.CreateAndSendAsync(user, await GetTenantNameAsync(ct), ct);

        var result = mapper.Map<GetUserDto>(user);
        result.InviteEmailSent = invite.EmailSent;
        result.InviteLink = invite.Link;
        return result;
    }

    public async Task<ImportUsersResultDto> ImportAsync(Stream csv, CancellationToken ct = default)
    {
        EnsureAdmin();

        if (csv.CanSeek && csv.Length > MaxImportMegabytes * 1024 * 1024)
            throw new BadRequestException(Loc.T("import.tooLarge", MaxImportMegabytes));

        var rows = SimpleCsv.Parse(csv);
        if (rows.Count == 0)
            throw new BadRequestException(Loc.T("import.empty"));

        // Başlıq sətri: hər sütunun harada olduğunu tapırıq, beləliklə sütun sırası əhəmiyyətsizdir.
        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        var columns = new Dictionary<string, int>();
        foreach (var name in ImportColumns)
        {
            var index = header.IndexOf(name.ToLowerInvariant());
            if (index < 0)
                throw new BadRequestException(Loc.T("import.badHeader", string.Join(", ", ImportColumns)));
            columns[name] = index;
        }

        var dataRows = rows.Skip(1).ToList();
        if (dataRows.Count == 0)
            throw new BadRequestException(Loc.T("import.empty"));
        if (dataRows.Count > MaxImportRows)
            throw new BadRequestException(Loc.T("import.tooManyRows", MaxImportRows));

        var tenantName = await GetTenantNameAsync(ct);
        var result = new ImportUsersResultDto { Total = dataRows.Count };

        for (var i = 0; i < dataRows.Count; i++)
        {
            var row = dataRows[i];
            string Cell(string column) => columns[column] < row.Length ? row[columns[column]] : string.Empty;

            var line = new ImportRowResultDto { Row = i + 2, Email = Cell("email") };

            try
            {
                if (!TryParseRole(Cell("role"), out var role))
                    throw new BadRequestException(Loc.T("validation.roleInvalid"));

                var dto = new PostUserDto
                {
                    Role = role,
                    StudentNumber = Cell("studentNumber"),
                    FirstName = Cell("firstName"),
                    LastName = Cell("lastName"),
                    Email = Cell("email")
                };

                var validation = await validator.ValidateAsync(dto, ct);
                if (!validation.IsValid)
                    throw new BadRequestException(validation.Errors[0].ErrorMessage);

                var created = await CreateOneAsync(dto, tenantName, ct);
                line.Success = true;
                line.InviteLink = created.InviteLink;
                result.Created++;
            }
            catch (BaseException ex)
            {
                // Bu sətir səhvdir: səbəbi yazılır, qalan sətirlər davam edir.
                line.Error = ex.Message;
                result.Failed++;
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // Unikal indeks tutdu (yoxlama ilə yazma arasında eyni qeyd yarandı). Uğursuz qeyd izləmədən çıxarılır.
                db.ChangeTracker.Clear();
                line.Error = Loc.T("server.exists");
                result.Failed++;
            }

            result.Rows.Add(line);
        }

        logger.LogInformation("User import by {AdminId}: {Created} created, {Failed} failed", currentUser.UserId, result.Created, result.Failed);
        return result;
    }

    // Bir istifadəçini yaradır və dəvət göndərir. Yoxlamalar universitet süzgəci ilə aparılır: e-poçt və tələbə nömrəsi
    // hər universitetdə ayrı-ayrı unikaldır.
    private async Task<GetUserDto> CreateOneAsync(PostUserDto dto, string tenantName, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var studentNumber = dto.Role == UserRole.Student ? dto.StudentNumber?.Trim().ToUpperInvariant() : null;

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException(Loc.T("user.emailExists"));

        if (studentNumber is not null && await db.Users.AnyAsync(u => u.StudentNumber == studentNumber, ct))
            throw new ConflictException(Loc.T("user.studentNumberExists"));

        await EnsureGroupIsValidAsync(dto.Role, dto.GroupId, ct);

        // Boş PasswordHash = dəvət gözlənilir: istifadəçi parolunu bağlantıda özü təyin edir.
        var user = new User
        {
            TenantId = currentUser.TenantId,
            Email = email,
            StudentNumber = studentNumber,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            Role = dto.Role,
            GroupId = dto.GroupId,
            PasswordHash = string.Empty
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        await db.Entry(user).Reference(u => u.StudyGroup).LoadAsync(ct); // cavabda qrupun adı görünsün

        var invite = await invitations.CreateAndSendAsync(user, tenantName, ct);

        var result = mapper.Map<GetUserDto>(user);
        result.InviteEmailSent = invite.EmailSent;
        result.InviteLink = invite.Link;
        return result;
    }

    // Qrup yalnız tələbəyə təyin olunur və həmin universitetdə mövcud olmalıdır (süzgəc başqa universitetin qrupunu "tapılmadı" edir).
    private async Task EnsureGroupIsValidAsync(UserRole role, int? groupId, CancellationToken ct)
    {
        if (groupId is null)
            return;

        if (role != UserRole.Student)
            throw new BadRequestException(Loc.T("user.groupOnlyForStudents"));

        if (!await db.StudyGroups.AnyAsync(g => g.Id == groupId, ct))
            throw new BadRequestException(Loc.T("user.groupNotFound"));
    }

    private async Task<string> GetTenantNameAsync(CancellationToken ct) =>
        await db.Tenants.Where(t => t.Id == currentUser.TenantId).Select(t => t.Name).FirstAsync(ct);

    // Controller-dəki [Authorize(Roles)] ilə yanaşı ikinci qat: servis başqa yerdən çağırılsa belə yoxlama qalır.
    private void EnsureAdmin()
    {
        if (currentUser.Role != nameof(UserRole.Admin))
            throw new ForbiddenException(Loc.T("auth.forbidden"));
    }

    // CSV-də rolu ingilis, Azərbaycan və ya rus adı ilə yazmaq olar.
    private static bool TryParseRole(string text, out UserRole role)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case "student" or "tələbə" or "telebe" or "студент":
                role = UserRole.Student;
                return true;
            case "teacher" or "müəllim" or "muellim" or "преподаватель":
                role = UserRole.Teacher;
                return true;
            case "admin" or "администратор":
                role = UserRole.Admin;
                return true;
            default:
                role = default;
                return false;
        }
    }
}
