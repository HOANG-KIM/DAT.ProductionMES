using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API cho mẫu tem đóng thùng Thiết kế (US-38/AC2). Không FK; tên duy nhất do Service đảm bảo.</summary>
public class PackingLabelTemplateConfiguration : IEntityTypeConfiguration<PackingLabelTemplate>
{
    public void Configure(EntityTypeBuilder<PackingLabelTemplate> builder)
    {
        builder.ToTable("PackingLabelTemplate");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.UpdatedByUserName).HasMaxLength(100);
        builder.Property(s => s.LabelWidthMm).HasPrecision(6, 2);
        builder.Property(s => s.LabelHeightMm).HasPrecision(6, 2);
        builder.Property(s => s.LayoutJson).IsRequired().HasColumnType("longtext");
    }
}

/// <summary>Fluent API cho lịch sử sửa mẫu tem đóng thùng (US-38/AC5). Không FK.</summary>
public class PackingLabelTemplateRevisionConfiguration : IEntityTypeConfiguration<PackingLabelTemplateRevision>
{
    public void Configure(EntityTypeBuilder<PackingLabelTemplateRevision> builder)
    {
        builder.ToTable("PackingLabelTemplateRevision");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ChangedByUserName).HasMaxLength(100);
        builder.Property(s => s.Action).IsRequired().HasMaxLength(20);
        builder.Property(s => s.BeforeJson).HasColumnType("longtext");
        builder.Property(s => s.AfterJson).IsRequired().HasColumnType("longtext");
        builder.HasIndex(s => s.TemplateId);
    }
}

/// <summary>Fluent API cho lệch in tem đóng thùng theo trạm (US-38/AC7). Không FK.</summary>
public class PackingLabelStationCalibrationConfiguration : IEntityTypeConfiguration<PackingLabelStationCalibration>
{
    public void Configure(EntityTypeBuilder<PackingLabelStationCalibration> builder)
    {
        builder.ToTable("PackingLabelStationCalibration");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.OffsetXMm).HasPrecision(6, 2);
        builder.Property(s => s.OffsetYMm).HasPrecision(6, 2);
        builder.Property(s => s.UpdatedByUserName).HasMaxLength(100);
        builder.HasIndex(s => s.WorkStationId);
    }
}

/// <summary>Fluent API cho log đổi lệch in tem đóng thùng (US-38/AC7). Không FK.</summary>
public class PackingLabelCalibrationLogConfiguration : IEntityTypeConfiguration<PackingLabelCalibrationLog>
{
    public void Configure(EntityTypeBuilder<PackingLabelCalibrationLog> builder)
    {
        builder.ToTable("PackingLabelCalibrationLog");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ChangedByUserName).HasMaxLength(100);
        builder.Property(s => s.OldOffsetXMm).HasPrecision(6, 2);
        builder.Property(s => s.OldOffsetYMm).HasPrecision(6, 2);
        builder.Property(s => s.NewOffsetXMm).HasPrecision(6, 2);
        builder.Property(s => s.NewOffsetYMm).HasPrecision(6, 2);
        builder.HasIndex(s => s.WorkStationId);
    }
}
