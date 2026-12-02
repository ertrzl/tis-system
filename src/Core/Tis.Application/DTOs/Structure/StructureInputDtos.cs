using Tis.Domain.Enums;

namespace Tis.Application.DTOs.Structure;

// Akademik strukturun yaradılma/dəyişmə sorğuları. Valideyn (məs: kafedranın fakültəsi) yaradanda verilir, sonradan dəyişmir.

public class PostFacultyDto
{
    public string Name { get; set; } = string.Empty;
}

public class PutFacultyDto
{
    public string Name { get; set; } = string.Empty;
}

public class PostDepartmentDto
{
    public int FacultyId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class PutDepartmentDto
{
    public string Name { get; set; } = string.Empty;
}

public class PostProgramDto
{
    public int FacultyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public DegreeLevel Degree { get; set; } = DegreeLevel.Bachelor;
    public int DurationYears { get; set; } = 4;
}

public class PutProgramDto
{
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public DegreeLevel Degree { get; set; } = DegreeLevel.Bachelor;
    public int DurationYears { get; set; } = 4;
}

public class PostGroupDto
{
    public int ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int AdmissionYear { get; set; }
}

public class PutGroupDto
{
    public string Name { get; set; } = string.Empty;
    public int AdmissionYear { get; set; }
}
