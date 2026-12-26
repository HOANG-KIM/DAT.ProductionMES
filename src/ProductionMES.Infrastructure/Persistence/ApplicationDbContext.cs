using Microsoft.EntityFrameworkCore;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Infrastructure.Persistence;

/// <summary>
/// DbContext chính của hệ thống (EF Core, MySQL qua Pomelo).
/// EF Core Migrations là nguồn schema duy nhất của toàn hệ thống (kể cả bảng chỉ dùng Dapper để query).
/// </summary>
public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Line> Lines => Set<Line>();

    public DbSet<BreakWindow> BreakWindows => Set<BreakWindow>();

    public DbSet<Stage> Stages => Set<Stage>();

    public DbSet<WorkStation> WorkStations => Set<WorkStation>();

    public DbSet<StationApiKey> StationApiKeys => Set<StationApiKey>();

    public DbSet<ProductionPlan> ProductionPlans => Set<ProductionPlan>();

    public DbSet<ProductionPlanStage> ProductionPlanStages => Set<ProductionPlanStage>();

    public DbSet<Lot> Lots => Set<Lot>();

    public DbSet<LotHistory> LotHistories => Set<LotHistory>();

    public DbSet<LineStageSequence> LineStageSequences => Set<LineStageSequence>();

    public DbSet<PackingModelConfig> PackingModelConfigs => Set<PackingModelConfig>();

    /// <summary>US-38: thư viện mẫu tem đóng thùng Thiết kế + lịch sử sửa + lệch in theo trạm Đóng thùng.</summary>
    public DbSet<PackingLabelTemplate> PackingLabelTemplates => Set<PackingLabelTemplate>();

    public DbSet<PackingLabelTemplateRevision> PackingLabelTemplateRevisions => Set<PackingLabelTemplateRevision>();

    public DbSet<PackingLabelStationCalibration> PackingLabelStationCalibrations => Set<PackingLabelStationCalibration>();

    public DbSet<PackingLabelCalibrationLog> PackingLabelCalibrationLogs => Set<PackingLabelCalibrationLog>();

    public DbSet<ModelTaktTime> ModelTaktTimes => Set<ModelTaktTime>();

    public DbSet<GeneratedTag> GeneratedTags => Set<GeneratedTag>();

    public DbSet<LotTagCounter> LotTagCounters => Set<LotTagCounter>();

    public DbSet<QrLabelSettings> QrLabelSettings => Set<QrLabelSettings>();

    public DbSet<QrLabelLineCode> QrLabelLineCodes => Set<QrLabelLineCode>();

    public DbSet<QrLabelEquipmentCode> QrLabelEquipmentCodes => Set<QrLabelEquipmentCode>();

    public DbSet<TesterLabelTemplate> TesterLabelTemplates => Set<TesterLabelTemplate>();

    public DbSet<TesterLabelTemplateRevision> TesterLabelTemplateRevisions => Set<TesterLabelTemplateRevision>();

    public DbSet<TesterLabelStationCalibration> TesterLabelStationCalibrations => Set<TesterLabelStationCalibration>();

    public DbSet<TesterLabelCalibrationLog> TesterLabelCalibrationLogs => Set<TesterLabelCalibrationLog>();

    public DbSet<PackingBox> PackingBoxes => Set<PackingBox>();

    /// <summary>US-42 AC10: log in lại tem thùng (chỉ thêm).</summary>
    public DbSet<PackingLabelReprintLog> PackingLabelReprintLogs => Set<PackingLabelReprintLog>();

    // US-27 (25/08/2026): DbSet<PackingDuplicateScanConfirmation> đã bị XÓA (bảng superseded bởi
    // Scan.ConfirmedByUserId/ConfirmedByUserName, xem US-27 AC12) — migration DropPackingDuplicateScanConfirmation
    // xóa bảng tương ứng khỏi schema.

    public DbSet<Scan> Scans => Set<Scan>();

    public DbSet<ReworkUnlock> ReworkUnlocks => Set<ReworkUnlock>();

    /// <summary>US-11 AC4: log đổi công tắc "Đang sử dụng máy thông điện" theo trạm.</summary>
    public DbSet<TesterModeChangeLog> TesterModeChangeLogs => Set<TesterModeChangeLog>();

    /// <summary>US-14 AC12: event log sự kiện máy thông điện (VOID_REMOVED, LINK_LOST, SCAN_ON_NG...).</summary>
    public DbSet<TesterEventLog> TesterEventLogs => Set<TesterEventLog>();

    /// <summary>US-34 AC3: mẫu chuẩn (golden) của máy thông điện, 1 dòng mỗi GM.</summary>
    public DbSet<TesterGoldenSample> TesterGoldenSamples => Set<TesterGoldenSample>();

    /// <summary>US-34 AC4: log thông điện — 1 dòng mỗi kết quả máy (OK/NG/REJECTED).</summary>
    public DbSet<TesterTestLog> TesterTestLogs => Set<TesterTestLog>();

    /// <summary>US-35 AC4: lịch sử Tổ trưởng xác nhận mẫu chuẩn theo (trạm, kế hoạch).</summary>
    public DbSet<TesterGoldenConfirmation> TesterGoldenConfirmations => Set<TesterGoldenConfirmation>();

    /// <summary>US-46: hàng mẫu (sợi đầu tiên) của từng kế hoạch.</summary>
    public DbSet<FirstArticle> FirstArticles => Set<FirstArticle>();

    /// <summary>US-44: bản lưu trữ dòng log thông điện (+Scan) đã xoá — chỉ để truy vết, KHÔNG dùng để đếm/xuất.</summary>
    public DbSet<TesterLogDeletion> TesterLogDeletions => Set<TesterLogDeletion>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
