using ProductionMES.Application.DTOs.PackingLabelTemplates;

namespace ProductionMES.Application.Services.PackingLabelTemplates;

/// <summary>
/// Thư viện mẫu tem đóng thùng Thiết kế (US-38/AC2–AC5) + chỉnh lệch in theo trạm Đóng thùng (AC7) + dữ liệu In thử.
/// In tem thật của 1 thùng: xem <c>IPackingBoxService.GetPrintSpecAsync</c>.
/// </summary>
public interface IPackingLabelTemplateService
{
    Task<IReadOnlyList<PackingLabelTemplateDto>> GetAllAsync(bool includeInactive, CancellationToken cancellationToken = default);

    Task<PackingLabelTemplateDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<PackingLabelTemplateDto> CreateAsync(SavePackingLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>Sửa mẫu (kể cả kích hoạt lại). Ngừng dùng mẫu đang có Model chọn bị từ chối — phải dùng <see cref="DeactivateAsync"/> để chọn mẫu thay thế.</summary>
    Task<PackingLabelTemplateDto> UpdateAsync(int id, SavePackingLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    Task<PackingLabelTemplateDto> DuplicateAsync(int id, string newName, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>AC2: ngừng dùng ngay; Model đang chọn mẫu chuyển sang <paramref name="replacementTemplateId"/> trong cùng 1 lần lưu (bắt buộc khi còn Model dùng).</summary>
    Task<PackingLabelTemplateDto> DeactivateAsync(int id, int? replacementTemplateId, string? updatedByUserName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PackingLabelTemplateRevisionDto>> GetRevisionsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>AC7: lệch in của mọi trạm Đóng thùng (web-admin).</summary>
    Task<IReadOnlyList<PackingLabelCalibrationDto>> GetCalibrationsAsync(CancellationToken cancellationToken = default);

    Task<PackingLabelCalibrationDto> GetStationCalibrationAsync(int workStationId, CancellationToken cancellationToken = default);

    /// <summary>AC7: đổi lệch (làm tròn 0,1 mm, ±20 mm), ghi log khi có thay đổi. Chỉ trạm Đóng thùng.</summary>
    Task<PackingLabelCalibrationDto> UpdateStationCalibrationAsync(
        int workStationId, UpdatePackingLabelCalibrationRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>
    /// AC7 "In thử": dữ liệu mẫu theo <paramref name="templateId"/>, hoặc (null) theo mẫu Thiết kế của Model kế hoạch đang chạy tại trạm,
    /// kèm lệch của trạm. Không tạo thùng, không cấp số thùng.
    /// </summary>
    Task<PackingLabelPrintSpecDto> GetTestPrintSpecAsync(int workStationId, int? templateId, CancellationToken cancellationToken = default);

    /// <summary>Dựng print-spec từ mẫu + dữ liệu thùng + lệch trạm (dùng chung cho in thật và In thử).</summary>
    Task<PackingLabelPrintSpecDto> BuildPrintSpecAsync(
        int templateId, Services.PackingBoxes.PackingLabelData data, int workStationId, bool isTest, CancellationToken cancellationToken = default);
}
