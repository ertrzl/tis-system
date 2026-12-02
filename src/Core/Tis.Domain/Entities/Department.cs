namespace Tis.Domain.Entities;

// Kafedra: fakültənin altında müəllimləri və fənləri birləşdirən tədris vahidi (məs: "Cəbr kafedrası").
// Tələbələr kafedraya yox, ixtisasa və qrupa bağlıdır.
public class Department : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public int FacultyId { get; set; }
    public Faculty? Faculty { get; set; }
}
