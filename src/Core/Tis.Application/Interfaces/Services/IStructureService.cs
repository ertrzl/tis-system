using Tis.Application.DTOs.Structure;

namespace Tis.Application.Interfaces.Services;

// Universitetin akademik strukturu: Fakültə → (Kafedralar) və (İxtisaslar → Qruplar).
// Yalnız universitetin admini idarə edir; universitet süzgəci DbContext-dədir, ona görə hər admin yalnız öz strukturunu görür.
public interface IStructureService
{
    Task<List<GetFacultyNodeDto>> GetTreeAsync(CancellationToken ct = default);

    Task<GetStructureItemDto> CreateFacultyAsync(PostFacultyDto dto, CancellationToken ct = default);
    Task<GetStructureItemDto> UpdateFacultyAsync(int id, PutFacultyDto dto, CancellationToken ct = default);
    Task DeleteFacultyAsync(int id, CancellationToken ct = default);   // altında kafedra və ya ixtisas varsa 409

    Task<GetStructureItemDto> CreateDepartmentAsync(PostDepartmentDto dto, CancellationToken ct = default);
    Task<GetStructureItemDto> UpdateDepartmentAsync(int id, PutDepartmentDto dto, CancellationToken ct = default);
    Task DeleteDepartmentAsync(int id, CancellationToken ct = default);

    Task<GetStructureItemDto> CreateProgramAsync(PostProgramDto dto, CancellationToken ct = default);
    Task<GetStructureItemDto> UpdateProgramAsync(int id, PutProgramDto dto, CancellationToken ct = default);
    Task DeleteProgramAsync(int id, CancellationToken ct = default);   // altında qrup varsa 409

    Task<GetStructureItemDto> CreateGroupAsync(PostGroupDto dto, CancellationToken ct = default);
    Task<GetStructureItemDto> UpdateGroupAsync(int id, PutGroupDto dto, CancellationToken ct = default);
    Task DeleteGroupAsync(int id, CancellationToken ct = default);     // qrupda tələbə varsa 409
}
