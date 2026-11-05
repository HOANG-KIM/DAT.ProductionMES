using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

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
    }
}
