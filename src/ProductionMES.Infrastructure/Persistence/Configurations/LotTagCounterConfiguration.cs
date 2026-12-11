using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API cho LotTagCounter (US-29/AC4). UNIQUE theo LotKey là bắt buộc để cấp số nguyên tử.</summary>
public class LotTagCounterConfiguration : IEntityTypeConfiguration<LotTagCounter>
{
    public void Configure(EntityTypeBuilder<LotTagCounter> builder)
    {
        builder.ToTable("LotTagCounter");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.LotKey).IsRequired().HasMaxLength(100);
        builder.HasIndex(c => c.LotKey).IsUnique();
    }
}
