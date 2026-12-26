using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API cho <see cref="FirstArticle"/> (US-46) — mỗi (Kế hoạch, Công đoạn) tối đa 1 hàng mẫu, không khoá ngoại.</summary>
public class FirstArticleConfiguration : IEntityTypeConfiguration<FirstArticle>
{
    public void Configure(EntityTypeBuilder<FirstArticle> builder)
    {
        builder.ToTable("FirstArticle");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.QcConfirmedByUserName).HasMaxLength(100);
        builder.Property(e => e.GoldenCrc).HasMaxLength(8);
        builder.Property(e => e.Nets).HasMaxLength(400);
        builder.Property(e => e.FirmwareVersion).HasMaxLength(50);

        builder.HasIndex(e => new { e.ProductionPlanId, e.StageId }).IsUnique();
        builder.HasIndex(e => e.GeneratedTagId);
    }
}
