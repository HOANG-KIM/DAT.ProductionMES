using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API configuration cho entity ModelTaktTime (US-30/FR-30).</summary>
public class ModelTaktTimeConfiguration : IEntityTypeConfiguration<ModelTaktTime>
{
    public void Configure(EntityTypeBuilder<ModelTaktTime> builder)
    {
        builder.ToTable("ModelTaktTime");
        builder.HasKey(k => k.Id);

        builder.Property(k => k.Model).IsRequired().HasMaxLength(200);
        builder.Property(k => k.ModelNormalized).IsRequired().HasMaxLength(200);
        builder.Property(k => k.TaktTimeSeconds).HasColumnType("decimal(10,2)");
        builder.Property(k => k.UpdatedByUserName).HasMaxLength(100);

        // Không unique constraint — tính duy nhất theo ModelNormalized do Service đảm bảo (cùng PackingModelConfig).
        builder.HasIndex(k => k.ModelNormalized);
    }
}
