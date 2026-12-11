using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API cho GeneratedTag (US-29/AC19). Không FK, không unique (tem Pending/Cancelled có thể trùng khoá máy theo lịch sử).</summary>
public class GeneratedTagConfiguration : IEntityTypeConfiguration<GeneratedTag>
{
    public void Configure(EntityTypeBuilder<GeneratedTag> builder)
    {
        builder.ToTable("GeneratedTag");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.TagCode).IsRequired().HasMaxLength(150);
        builder.Property(t => t.Lot).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Model).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Revision).HasMaxLength(50);
        builder.Property(t => t.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.ManualPrintApprovedBy).HasMaxLength(100);
        builder.Property(t => t.TesterBootId).HasMaxLength(32);
        builder.Property(t => t.CancelledBy).HasMaxLength(100);
        builder.Property(t => t.CancelReason).HasMaxLength(500);

        builder.HasIndex(t => t.TagCode);
        builder.HasIndex(t => new { t.WorkStationId, t.Status });
        builder.HasIndex(t => new { t.WorkStationId, t.TesterBootId, t.TesterSeq });
    }
}
