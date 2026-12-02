using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tis.Application.DTOs.Structure;
using Tis.Application.Interfaces.Services;
using Tis.Domain.Enums;

namespace Tis.Api.Controllers;

// Akademik struktur: Fakültə → (Kafedralar) və (İxtisaslar → Qruplar). Yalnız universitetin admini.
[ApiController]
[Route("api/structure")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class StructureController(IStructureService structure) : ControllerBase
{
    // Bütün struktur ağac kimi, bir sorğu ilə.
    [HttpGet]
    public async Task<ActionResult<List<GetFacultyNodeDto>>> GetTree(CancellationToken ct)
        => Ok(await structure.GetTreeAsync(ct));

    // ---- Fakültə ----

    [HttpPost("faculties")]
    public async Task<ActionResult<GetStructureItemDto>> CreateFaculty(PostFacultyDto dto, CancellationToken ct)
        => Ok(await structure.CreateFacultyAsync(dto, ct));

    [HttpPut("faculties/{id:int}")]
    public async Task<ActionResult<GetStructureItemDto>> UpdateFaculty(int id, PutFacultyDto dto, CancellationToken ct)
        => Ok(await structure.UpdateFacultyAsync(id, dto, ct));

    [HttpDelete("faculties/{id:int}")]
    public async Task<IActionResult> DeleteFaculty(int id, CancellationToken ct)
    {
        await structure.DeleteFacultyAsync(id, ct);
        return NoContent();
    }

    // ---- Kafedra ----

    [HttpPost("departments")]
    public async Task<ActionResult<GetStructureItemDto>> CreateDepartment(PostDepartmentDto dto, CancellationToken ct)
        => Ok(await structure.CreateDepartmentAsync(dto, ct));

    [HttpPut("departments/{id:int}")]
    public async Task<ActionResult<GetStructureItemDto>> UpdateDepartment(int id, PutDepartmentDto dto, CancellationToken ct)
        => Ok(await structure.UpdateDepartmentAsync(id, dto, ct));

    [HttpDelete("departments/{id:int}")]
    public async Task<IActionResult> DeleteDepartment(int id, CancellationToken ct)
    {
        await structure.DeleteDepartmentAsync(id, ct);
        return NoContent();
    }

    // ---- İxtisas ----

    [HttpPost("programs")]
    public async Task<ActionResult<GetStructureItemDto>> CreateProgram(PostProgramDto dto, CancellationToken ct)
        => Ok(await structure.CreateProgramAsync(dto, ct));

    [HttpPut("programs/{id:int}")]
    public async Task<ActionResult<GetStructureItemDto>> UpdateProgram(int id, PutProgramDto dto, CancellationToken ct)
        => Ok(await structure.UpdateProgramAsync(id, dto, ct));

    [HttpDelete("programs/{id:int}")]
    public async Task<IActionResult> DeleteProgram(int id, CancellationToken ct)
    {
        await structure.DeleteProgramAsync(id, ct);
        return NoContent();
    }

    // ---- Qrup ----

    [HttpPost("groups")]
    public async Task<ActionResult<GetStructureItemDto>> CreateGroup(PostGroupDto dto, CancellationToken ct)
        => Ok(await structure.CreateGroupAsync(dto, ct));

    [HttpPut("groups/{id:int}")]
    public async Task<ActionResult<GetStructureItemDto>> UpdateGroup(int id, PutGroupDto dto, CancellationToken ct)
        => Ok(await structure.UpdateGroupAsync(id, dto, ct));

    [HttpDelete("groups/{id:int}")]
    public async Task<IActionResult> DeleteGroup(int id, CancellationToken ct)
    {
        await structure.DeleteGroupAsync(id, ct);
        return NoContent();
    }
}
