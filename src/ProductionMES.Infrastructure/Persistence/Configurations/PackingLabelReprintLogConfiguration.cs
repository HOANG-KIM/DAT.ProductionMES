using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API configuration cho entity PackingLabelReprintLog (US-42 AC10).</summary>
public class PackingLabelReprintLogConfiguration : IEntityTypeConfiguration<PackingLabelReprintLog>
{
    public void Configure(EntityTypeBuilder<PackingLabelReprintLog> builder)
    {
        builder.ToTable("PackingLabelReprintLog");

        builder.HasKey(l => l.Id);

        // Lưu dạng chuỗi — cùng quy ước Scan.Result/PackingBox.Status.
        builder.Property(l => l.Source).IsRequired().HasConversion<string>().HasMaxLength(20);

        builder.Property(l => l.Reason).HasMaxLength(200);

        // Khớp User.Username (snapshot).
        builder.Property(l => l.ReprintedByUserName).HasMaxLength(100);

        // Không dùng khoá ngoại ở DB (CLAUDE.md). Đếm số lần in lại theo thùng.
        builder.HasIndex(l => l.PackingBoxId);
    }
}
