using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence.Configurations;

/// <summary>Fluent API configuration cho entity WorkStation (FR-04/US-04).</summary>
public class WorkStationConfiguration : IEntityTypeConfiguration<WorkStation>
{
    public void Configure(EntityTypeBuilder<WorkStation> builder)
    {
        builder.ToTable("WorkStation");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.ComPort)
            .HasMaxLength(50);

        builder.Property(t => t.CommandProtocol)
            .HasMaxLength(200);

        builder.Property(t => t.UseArduino)
            .IsRequired()
            .HasDefaultValue(false);

        // US-11 AC10: công tắc runtime mặc định BẬT (xem WorkStation.TesterEnabled).
        builder.Property(t => t.TesterEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        // US-33 AC1: lần thông điện, lưu số (1/2), mặc định Lần 1 cho trạm hiện có.
        builder.Property(t => t.TesterRound)
            .IsRequired()
            .HasConversion<int>()
            .HasDefaultValue(ProductionMES.Domain.Enums.TesterRound.First);

        builder.Property(t => t.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        // Không dùng khoá ngoại ở DB — LineId/StageId là cột tham chiếu thuần; Line/Stage tra cứu độc lập qua
        // repository generic tương ứng khi cần.
    }
}
