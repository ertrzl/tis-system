namespace Tis.Domain.Entities;

// Fakültə. Altında iki ayrı qol var:
//  - kafedralar (Departments): müəllimlər və fənlər buraya bağlıdır;
//  - ixtisaslar (Programs): tələbə qrupları buraya bağlıdır.
public class Faculty : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public List<Department> Departments { get; set; } = new();
    public List<Program> Programs { get; set; } = new();
}
