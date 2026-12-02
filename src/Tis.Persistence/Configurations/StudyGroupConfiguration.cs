using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tis.Domain.Entities;

namespace Tis.Persistence.Configurations;

public class StudyGroupConfiguration : IEntityTypeConfiguration<StudyGroup>
{
    public void Configure(EntityTypeBuilder<StudyGroup> builder)
    {
        builder.ToTable("Groups");

        builder.Property(g => g.Name).IsRequired().HasMaxLength(50);

        // Eyni ixtisasda eyni adla iki qrup olmaz.
        builder.HasIndex(g => new { g.ProgramId, g.Name }).IsUnique();

        builder.HasOne(g => g.Program)
            .WithMany(p => p.Groups)
            .HasForeignKey(g => g.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
