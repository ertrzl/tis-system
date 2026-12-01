using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tis.Application.Common;
using Tis.Application.DTOs.Users;
using Tis.Application.Exceptions;
using Tis.Application.Interfaces.Services;
using Tis.Domain.Enums;

namespace Tis.Api.Controllers;

// Universitetin istifadəçiləri: yalnız həmin universitetin admini. Universitet süzgəci DbContext-dədir,
// ona görə admin başqa universitetin istifadəçisini görə bilməz.
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class UsersController(IUserService userService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<GetUserDto>>> GetPaged([FromQuery] UserQuery query, CancellationToken ct)
        => Ok(await userService.GetPagedAsync(query, ct));

    // Yeni istifadəçi (tələbə, müəllim və ya admin) əlavə edir, ona parol təyin etmə dəvəti göndərir.
    [HttpPost]
    public async Task<ActionResult<GetUserDto>> Create(PostUserDto dto, CancellationToken ct)
        => Ok(await userService.CreateAsync(dto, ct));

    // İstifadəçinin ad, soyad, e-poçt və (tələbədirsə) tələbə nömrəsini düzəldir.
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GetUserDto>> Update(int id, PutUserDto dto, CancellationToken ct)
        => Ok(await userService.UpdateAsync(id, dto, ct));

    // İstifadəçini aktiv/pasif edir (silmək əvəzinə: tarixçə qalır). Admin özünü pasif edə bilməz.
    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<GetUserDto>> SetStatus(int id, PutUserStatusDto dto, CancellationToken ct)
        => Ok(await userService.SetStatusAsync(id, dto, ct));

    // CSV ilə toplu əlavə (multipart/form-data, sahə adı "file"). Düzgün sətirlər yaradılır, səhvlər sətir-sətir qaytarılır.
    [HttpPost("import")]
    [RequestSizeLimit(2_000_000)]
    public async Task<ActionResult<ImportUsersResultDto>> Import(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException(Loc.T("import.fileRequired"));

        await using var stream = file.OpenReadStream();
        return Ok(await userService.ImportAsync(stream, ct));
    }

    // Parolunu hələ təyin etməyən istifadəçiyə dəvəti yenidən göndərir.
    [HttpPost("{id:int}/invite")]
    public async Task<ActionResult<GetUserDto>> ResendInvite(int id, CancellationToken ct)
        => Ok(await userService.ResendInviteAsync(id, ct));
}
