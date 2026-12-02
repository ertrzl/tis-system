using Microsoft.EntityFrameworkCore;
using Tis.Application.DTOs.Structure;
using Tis.Application.Exceptions;
using Tis.Application.Interfaces.Services;
using Tis.Domain.Entities;
using Tis.Domain.Enums;
using Tis.Persistence.Contexts;

namespace Tis.Persistence.Implementations.Services;

public class StructureService(TisDbContext db, ICurrentUser currentUser) : IStructureService
{
    // ---- Ağac ----

    public async Task<List<GetFacultyNodeDto>> GetTreeAsync(CancellationToken ct = default)
    {
        EnsureAdmin();

        // Universitet süzgəci Include olunan qeydlərə də tətbiq olunur: admin yalnız öz strukturunu görür.
        var faculties = await db.Faculties.AsNoTracking()
            .Include(f => f.Departments)
            .Include(f => f.Programs).ThenInclude(p => p.Groups)
            .OrderBy(f => f.Name)
            .ToListAsync(ct);

        // Hər qrupdakı tələbə sayı (bir sorğu ilə).
        var studentCounts = await db.Users
            .Where(u => u.GroupId != null)
            .GroupBy(u => u.GroupId!.Value)
            .Select(g => new { GroupId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GroupId, x => x.Count, ct);

        return faculties.Select(f => new GetFacultyNodeDto
        {
            Id = f.Id,
            Name = f.Name,
            Departments = f.Departments.OrderBy(d => d.Name)
                .Select(d => new GetDepartmentNodeDto { Id = d.Id, Name = d.Name }).ToList(),
            Programs = f.Programs.OrderBy(p => p.Name).Select(p => new GetProgramNodeDto
            {
                Id = p.Id,
                Name = p.Name,
                Code = p.Code,
                Degree = p.Degree.ToString(),
                DurationYears = p.DurationYears,
                Groups = p.Groups.OrderBy(g => g.AdmissionYear).ThenBy(g => g.Name).Select(g => new GetGroupNodeDto
                {
                    Id = g.Id,
                    Name = g.Name,
                    AdmissionYear = g.AdmissionYear,
                    StudentCount = studentCounts.GetValueOrDefault(g.Id)
                }).ToList()
            }).ToList()
        }).ToList();
    }

    // ---- Fakültə ----

    public async Task<GetStructureItemDto> CreateFacultyAsync(PostFacultyDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        var name = dto.Name.Trim();

        if (await db.Faculties.AnyAsync(f => f.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.facultyNameExists"));

        var faculty = new Faculty { Name = name };
        db.Faculties.Add(faculty);
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = faculty.Id, Name = faculty.Name };
    }

    public async Task<GetStructureItemDto> UpdateFacultyAsync(int id, PutFacultyDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct)
                      ?? throw new NotFoundException(Loc.T("structure.facultyNotFound"));
        var name = dto.Name.Trim();

        if (await db.Faculties.AnyAsync(f => f.Id != id && f.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.facultyNameExists"));

        faculty.Name = name;
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = faculty.Id, Name = faculty.Name };
    }

    public async Task DeleteFacultyAsync(int id, CancellationToken ct = default)
    {
        EnsureAdmin();
        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct)
                      ?? throw new NotFoundException(Loc.T("structure.facultyNotFound"));

        if (await db.Departments.AnyAsync(d => d.FacultyId == id, ct) || await db.Programs.AnyAsync(p => p.FacultyId == id, ct))
            throw new ConflictException(Loc.T("structure.facultyHasChildren"));

        db.Faculties.Remove(faculty);
        await db.SaveChangesAsync(ct);
    }

    // ---- Kafedra ----

    public async Task<GetStructureItemDto> CreateDepartmentAsync(PostDepartmentDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        if (!await db.Faculties.AnyAsync(f => f.Id == dto.FacultyId, ct))
            throw new NotFoundException(Loc.T("structure.facultyNotFound"));

        var name = dto.Name.Trim();
        if (await db.Departments.AnyAsync(d => d.FacultyId == dto.FacultyId && d.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.departmentNameExists"));

        var department = new Department { FacultyId = dto.FacultyId, Name = name };
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = department.Id, Name = department.Name };
    }

    public async Task<GetStructureItemDto> UpdateDepartmentAsync(int id, PutDepartmentDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
                         ?? throw new NotFoundException(Loc.T("structure.departmentNotFound"));
        var name = dto.Name.Trim();

        if (await db.Departments.AnyAsync(d => d.Id != id && d.FacultyId == department.FacultyId && d.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.departmentNameExists"));

        department.Name = name;
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = department.Id, Name = department.Name };
    }

    // Kafedranın altında hələ heç nə yoxdur (müəllim və fənlər sonra gələcək: onda burada yoxlama əlavə olunacaq).
    public async Task DeleteDepartmentAsync(int id, CancellationToken ct = default)
    {
        EnsureAdmin();
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
                         ?? throw new NotFoundException(Loc.T("structure.departmentNotFound"));

        db.Departments.Remove(department);
        await db.SaveChangesAsync(ct);
    }

    // ---- İxtisas ----

    public async Task<GetStructureItemDto> CreateProgramAsync(PostProgramDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        if (!await db.Faculties.AnyAsync(f => f.Id == dto.FacultyId, ct))
            throw new NotFoundException(Loc.T("structure.facultyNotFound"));

        var name = dto.Name.Trim();
        if (await db.Programs.AnyAsync(p => p.FacultyId == dto.FacultyId && p.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.programNameExists"));

        var program = new Program
        {
            FacultyId = dto.FacultyId,
            Name = name,
            Code = NormalizeCode(dto.Code),
            Degree = dto.Degree,
            DurationYears = dto.DurationYears
        };
        db.Programs.Add(program);
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = program.Id, Name = program.Name };
    }

    public async Task<GetStructureItemDto> UpdateProgramAsync(int id, PutProgramDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        var program = await db.Programs.FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException(Loc.T("structure.programNotFound"));
        var name = dto.Name.Trim();

        if (await db.Programs.AnyAsync(p => p.Id != id && p.FacultyId == program.FacultyId && p.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.programNameExists"));

        program.Name = name;
        program.Code = NormalizeCode(dto.Code);
        program.Degree = dto.Degree;
        program.DurationYears = dto.DurationYears;
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = program.Id, Name = program.Name };
    }

    public async Task DeleteProgramAsync(int id, CancellationToken ct = default)
    {
        EnsureAdmin();
        var program = await db.Programs.FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException(Loc.T("structure.programNotFound"));

        if (await db.StudyGroups.AnyAsync(g => g.ProgramId == id, ct))
            throw new ConflictException(Loc.T("structure.programHasGroups"));

        db.Programs.Remove(program);
        await db.SaveChangesAsync(ct);
    }

    // ---- Qrup ----

    public async Task<GetStructureItemDto> CreateGroupAsync(PostGroupDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        if (!await db.Programs.AnyAsync(p => p.Id == dto.ProgramId, ct))
            throw new NotFoundException(Loc.T("structure.programNotFound"));

        var name = dto.Name.Trim();
        if (await db.StudyGroups.AnyAsync(g => g.ProgramId == dto.ProgramId && g.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.groupNameExists"));

        var group = new StudyGroup { ProgramId = dto.ProgramId, Name = name, AdmissionYear = dto.AdmissionYear };
        db.StudyGroups.Add(group);
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = group.Id, Name = group.Name };
    }

    public async Task<GetStructureItemDto> UpdateGroupAsync(int id, PutGroupDto dto, CancellationToken ct = default)
    {
        EnsureAdmin();
        var group = await db.StudyGroups.FirstOrDefaultAsync(g => g.Id == id, ct)
                    ?? throw new NotFoundException(Loc.T("structure.groupNotFound"));
        var name = dto.Name.Trim();

        if (await db.StudyGroups.AnyAsync(g => g.Id != id && g.ProgramId == group.ProgramId && g.Name.ToLower() == name.ToLowerInvariant(), ct))
            throw new ConflictException(Loc.T("structure.groupNameExists"));

        group.Name = name;
        group.AdmissionYear = dto.AdmissionYear;
        await db.SaveChangesAsync(ct);
        return new GetStructureItemDto { Id = group.Id, Name = group.Name };
    }

    public async Task DeleteGroupAsync(int id, CancellationToken ct = default)
    {
        EnsureAdmin();
        var group = await db.StudyGroups.FirstOrDefaultAsync(g => g.Id == id, ct)
                    ?? throw new NotFoundException(Loc.T("structure.groupNotFound"));

        if (await db.Users.AnyAsync(u => u.GroupId == id, ct))
            throw new ConflictException(Loc.T("structure.groupHasStudents"));

        db.StudyGroups.Remove(group);
        await db.SaveChangesAsync(ct);
    }

    // Controller-dəki [Authorize(Roles)] ilə yanaşı ikinci qat: servis başqa yerdən çağırılsa belə yoxlama qalır.
    private void EnsureAdmin()
    {
        if (currentUser.Role != nameof(UserRole.Admin))
            throw new ForbiddenException(Loc.T("auth.forbidden"));
    }

    // Boş kod null olaraq saxlanılır; böyük hərflə yazılır.
    private static string? NormalizeCode(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
}
