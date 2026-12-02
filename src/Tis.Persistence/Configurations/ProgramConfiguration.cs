using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tis.Domain.Entities;

namespace Tis.Persistence.Configurations;

public class ProgramConfiguration : IEntityTypeConfiguration<Program>
{
    public void Configure(EntityTypeBuilder<Program> builder)
    {
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Code).HasMaxLength(20);

        // Eyni fakültədə eyni adla iki ixtisas olmaz.
        builder.HasIndex(p => new { p.FacultyId, p.Name }).IsUnique();

        // Fakültə silinəndə ixtisaslar zəncirvari silinmir (Restrict): servis əvvəlcə boş olduğunu yoxlayır.
        builder.HasOne(p => p.Faculty)
            .WithMany(f => f.Programs)
            .HasForeignKey(p => p.FacultyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
