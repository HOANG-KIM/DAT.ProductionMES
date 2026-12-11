using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API cho QrLabelSettings (US-29/AC2/AC7).</summary>
public class QrLabelSettingsConfiguration : IEntityTypeConfiguration<QrLabelSettings>
{
    public void Configure(EntityTypeBuilder<QrLabelSettings> builder)
    {
        builder.ToTable("QrLabelSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.IndustryCode).IsRequired().HasMaxLength(20);
        builder.Property(s => s.SupplierCode).IsRequired().HasMaxLength(20);
        builder.Property(s => s.ClassificationCode).IsRequired().HasMaxLength(20);
        builder.Property(s => s.ProductionPlaceCode).IsRequired().HasMaxLength(20);
        builder.Property(s => s.ItemCount).IsRequired().HasMaxLength(20);
        builder.Property(s => s.InspectionItemCode).IsRequired().HasMaxLength(20);
        builder.Property(s => s.MeasuredValue).IsRequired().HasMaxLength(20);
        builder.Property(s => s.UpperLimit).IsRequired().HasMaxLength(20);
        builder.Property(s => s.LowerLimit).IsRequired().HasMaxLength(20);
        builder.Property(s => s.ReworkHistory).IsRequired().HasMaxLength(20);
        builder.Property(s => s.UpdatedByUserName).HasMaxLength(100);
    }
}

/// <summary>Fluent API cho QrLabelLineCode (US-29/AC7). Không FK.</summary>
public class QrLabelLineCodeConfiguration : IEntityTypeConfiguration<QrLabelLineCode>
{
    public void Configure(EntityTypeBuilder<QrLabelLineCode> builder)
    {
        builder.ToTable("QrLabelLineCode");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(s => s.LineId);
    }
}

/// <summary>Fluent API cho QrLabelEquipmentCode (US-29/AC7). Không FK.</summary>
public class QrLabelEquipmentCodeConfiguration : IEntityTypeConfiguration<QrLabelEquipmentCode>
{
    public void Configure(EntityTypeBuilder<QrLabelEquipmentCode> builder)
    {
        builder.ToTable("QrLabelEquipmentCode");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(s => s.WorkStationId);
    }
}

/// <summary>Fluent API cho TesterLabelTemplate (US-29/AC8).</summary>
public class TesterLabelTemplateConfiguration : IEntityTypeConfiguration<TesterLabelTemplate>
{
    public void Configure(EntityTypeBuilder<TesterLabelTemplate> builder)
    {
        builder.ToTable("TesterLabelTemplate");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.FileName).IsRequired().HasMaxLength(260);
        builder.Property(s => s.UpdatedByUserName).HasMaxLength(100);
        // US-31: loại template + khổ tem + bố cục JSON (chỉ loại Designed). Dòng cũ (Excel) mặc định 70 x 15.
        builder.Property(s => s.TemplateType).IsRequired().HasConversion<string>().HasMaxLength(20).HasDefaultValue(TesterLabelTemplateType.Excel);
        builder.Property(s => s.LabelWidthMm).HasPrecision(6, 2).HasDefaultValue(70m);
        builder.Property(s => s.LabelHeightMm).HasPrecision(6, 2).HasDefaultValue(15m);
        builder.Property(s => s.LayoutJson).HasColumnType("longtext");
    }
}

/// <summary>Fluent API cho lịch sử sửa template tem thiết kế (US-31/AC3). Không FK.</summary>
public class TesterLabelTemplateRevisionConfiguration : IEntityTypeConfiguration<TesterLabelTemplateRevision>
{
    public void Configure(EntityTypeBuilder<TesterLabelTemplateRevision> builder)
    {
        builder.ToTable("TesterLabelTemplateRevision");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ChangedByUserName).HasMaxLength(100);
        builder.Property(s => s.Action).IsRequired().HasMaxLength(20);
        builder.Property(s => s.BeforeJson).HasColumnType("longtext");
        builder.Property(s => s.AfterJson).IsRequired().HasColumnType("longtext");
        builder.HasIndex(s => s.TemplateId);
    }
}

/// <summary>Fluent API cho chỉnh lệch in tem theo trạm (US-31/AC6). Không FK.</summary>
public class TesterLabelStationCalibrationConfiguration : IEntityTypeConfiguration<TesterLabelStationCalibration>
{
    public void Configure(EntityTypeBuilder<TesterLabelStationCalibration> builder)
    {
        builder.ToTable("TesterLabelStationCalibration");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.OffsetXMm).HasPrecision(6, 2);
        builder.Property(s => s.OffsetYMm).HasPrecision(6, 2);
        builder.Property(s => s.UpdatedByUserName).HasMaxLength(100);
        builder.HasIndex(s => s.WorkStationId);
    }
}

/// <summary>Fluent API cho log đổi chỉnh lệch trạm (US-31/AC6). Không FK.</summary>
public class TesterLabelCalibrationLogConfiguration : IEntityTypeConfiguration<TesterLabelCalibrationLog>
{
    public void Configure(EntityTypeBuilder<TesterLabelCalibrationLog> builder)
    {
        builder.ToTable("TesterLabelCalibrationLog");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ChangedByUserName).HasMaxLength(100);
        builder.Property(s => s.OldOffsetXMm).HasPrecision(6, 2);
        builder.Property(s => s.OldOffsetYMm).HasPrecision(6, 2);
        builder.Property(s => s.NewOffsetXMm).HasPrecision(6, 2);
        builder.Property(s => s.NewOffsetYMm).HasPrecision(6, 2);
        builder.HasIndex(s => s.WorkStationId);
    }
}
