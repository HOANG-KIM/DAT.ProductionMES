using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API cho <see cref="TesterGoldenSample"/> (US-34 AC3) — GM unique, không khoá ngoại.</summary>
public class TesterGoldenSampleConfiguration : IEntityTypeConfiguration<TesterGoldenSample>
{
    public void Configure(EntityTypeBuilder<TesterGoldenSample> builder)
    {
        builder.ToTable("TesterGoldenSample");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.GoldenCrc).IsRequired().HasMaxLength(8);
        builder.Property(e => e.Nets).IsRequired().HasMaxLength(400);
        builder.Property(e => e.FirstSeenBootId).HasMaxLength(16);
        builder.Property(e => e.FirmwareVersion).HasMaxLength(50);

        builder.HasIndex(e => e.GoldenCrc).IsUnique();
    }
}

/// <summary>Fluent API cho <see cref="TesterTestLog"/> (US-34 AC4) — unique (trạm, BOOT, SEQ) chống ghi trùng khi retry.</summary>
public class TesterTestLogConfiguration : IEntityTypeConfiguration<TesterTestLog>
{
    public void Configure(EntityTypeBuilder<TesterTestLog> builder)
    {
        builder.ToTable("TesterTestLog");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Customer).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Model).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Lot).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Revision).HasMaxLength(50);
        builder.Property(e => e.OperatorNames).IsRequired().HasMaxLength(500);
        builder.Property(e => e.TagCode).HasMaxLength(150);
        builder.Property(e => e.Result).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.RejectReason).HasMaxLength(500);
        builder.Property(e => e.GoldenCrc).IsRequired().HasMaxLength(8);
        // 64 pin <= 183 ký tự (spec mục 4.5); chừa dư cho định dạng lệch.
        builder.Property(e => e.Nets).HasMaxLength(400);
        builder.Property(e => e.DefectText).HasMaxLength(500);
        builder.Property(e => e.FirmwareVersion).HasMaxLength(50);
        builder.Property(e => e.TesterBootId).IsRequired().HasMaxLength(16);
        // US-37 AC10: lý do NG không có tem (lưu chuỗi) + người duyệt "Bỏ qua quét tem".
        builder.Property(e => e.NoTagReason).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.NoTagApprovedByUserName).HasMaxLength(100);

        builder.HasIndex(e => new { e.WorkStationId, e.TesterBootId, e.TesterSeq }).IsUnique();
        builder.HasIndex(e => e.TagCode);
        builder.HasIndex(e => e.Lot);
        builder.HasIndex(e => e.EndedAtUtc);
    }
}

/// <summary>Fluent API cho <see cref="TesterGoldenConfirmation"/> (US-35 AC4).</summary>
public class TesterGoldenConfirmationConfiguration : IEntityTypeConfiguration<TesterGoldenConfirmation>
{
    public void Configure(EntityTypeBuilder<TesterGoldenConfirmation> builder)
    {
        builder.ToTable("TesterGoldenConfirmation");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Model).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Revision).HasMaxLength(50);
        builder.Property(e => e.GoldenCrc).IsRequired().HasMaxLength(8);
        builder.Property(e => e.ConfirmedByUserName).IsRequired().HasMaxLength(100);

        builder.HasIndex(e => new { e.WorkStationId, e.ProductionPlanId, e.ConfirmedAtUtc });
    }
}

/// <summary>Fluent API cho <see cref="TesterLogDeletion"/> (US-44) — bảng lưu trữ chỉ thêm, không khoá ngoại.</summary>
public class TesterLogDeletionConfiguration : IEntityTypeConfiguration<TesterLogDeletion>
{
    public void Configure(EntityTypeBuilder<TesterLogDeletion> builder)
    {
        builder.ToTable("TesterLogDeletion");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.BatchId).IsRequired().HasMaxLength(36);
        builder.Property(e => e.Model).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Lot).IsRequired().HasMaxLength(100);
        builder.Property(e => e.TagCode).HasMaxLength(150);
        builder.Property(e => e.Result).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.TesterBootId).IsRequired().HasMaxLength(16);
        builder.Property(e => e.LogSnapshotJson).IsRequired().HasColumnType("longtext");
        builder.Property(e => e.ScanSnapshotJson).HasColumnType("longtext");
        builder.Property(e => e.Reason).IsRequired().HasMaxLength(200);
        builder.Property(e => e.DeletedByUserName).IsRequired().HasMaxLength(100);

        builder.HasIndex(e => new { e.WorkStationId, e.TesterBootId, e.TesterSeq });
        builder.HasIndex(e => e.Lot);
        builder.HasIndex(e => e.TagCode);
        builder.HasIndex(e => e.DeletedAtUtc);
        builder.HasIndex(e => e.BatchId);
    }
}
