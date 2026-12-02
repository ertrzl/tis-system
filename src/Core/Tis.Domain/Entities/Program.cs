using Tis.Domain.Enums;

namespace Tis.Domain.Entities;

// İxtisas (təhsil proqramı): fakültənin altında durur, tələbə qrupları ona bağlıdır.
// Kafedra ilə ixtisas qardaşdır: kafedra müəllim və fənləri, ixtisas isə tələbələri qruplaşdırır.
public class Program : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }                         // ixtisas kodu, məs: "060601"
    public DegreeLevel Degree { get; set; } = DegreeLevel.Bachelor;
    public int DurationYears { get; set; } = 4;

    public int FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    public List<StudyGroup> Groups { get; set; } = new();
}
