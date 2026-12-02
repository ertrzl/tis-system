namespace Tis.Application.DTOs.Structure;

// Yaratma/dəyişmə cavabı: yeni qeydin id-si və adı (səhifə sonra ağacı yenidən yükləyir).
public class GetStructureItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

// Bütün struktur bir sorğu ilə ağac kimi gəlir: Fakültə → (Kafedralar) və (İxtisaslar → Qruplar).
public class GetFacultyNodeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<GetDepartmentNodeDto> Departments { get; set; } = new();
    public List<GetProgramNodeDto> Programs { get; set; } = new();
}

public class GetDepartmentNodeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class GetProgramNodeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string Degree { get; set; } = string.Empty;   // "Bachelor" / "Master" / "Doctorate"
    public int DurationYears { get; set; }
    public List<GetGroupNodeDto> Groups { get; set; } = new();
}

public class GetGroupNodeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int AdmissionYear { get; set; }
    public int StudentCount { get; set; }
}
