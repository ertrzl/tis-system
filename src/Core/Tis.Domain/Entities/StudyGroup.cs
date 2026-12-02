namespace Tis.Domain.Entities;

// Tələbə qrupu (məs: "B-101"): bir ixtisasın bir qəbul ilinin tələbələri.
// (Ad "Group" yox "StudyGroup"dur: "Group" System.Text.RegularExpressions-dakı sinflə qarışardı.)
public class StudyGroup : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public int AdmissionYear { get; set; }                    // qəbul ili, məs: 2025

    public int ProgramId { get; set; }
    public Program? Program { get; set; }
}
