using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Application.Services.QrLabels;

/// <summary>
/// Cấu hình tem QR trạm thông điện (US-29/AC7/AC8): hằng số chung, Mã Line, Số hiệu thiết bị của trạm và thư viện
/// template tem. Chỉ Admin sửa.
/// </summary>
public interface IQrLabelConfigService
{
    /// <summary>Hằng số hiện hành (đã lưu, hoặc mặc định theo mẫu SELIM nếu chưa từng lưu).</summary>
    Task<QrLabelSettings> GetEffectiveSettingsAsync(CancellationToken cancellationToken = default);

    Task<QrLabelConfigDto> GetConfigAsync(CancellationToken cancellationToken = default);

    Task<QrLabelConfigDto> UpdateConfigAsync(UpdateQrLabelConfigRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TesterLabelTemplateDto>> GetTemplatesAsync(bool includeInactive, CancellationToken cancellationToken = default);

    Task<UploadTesterLabelTemplateResultDto> CreateTemplateAsync(
        string name, Stream content, string fileName, string? updatedByUserName, CancellationToken cancellationToken = default);

    Task<TesterLabelTemplateDto> UpdateTemplateAsync(
        int id, UpdateTesterLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    Task<UploadTesterLabelTemplateResultDto> ReplaceTemplateFileAsync(
        int id, Stream content, string fileName, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC2: tạo template loại Thiết kế (permission <c>QrLabelConfig.Design</c>).</summary>
    Task<TesterLabelTemplateDto> CreateDesignedTemplateAsync(SaveDesignedTesterLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC2/AC3: sửa (kể cả ngừng dùng) template Thiết kế, ghi lịch sử trước/sau.</summary>
    Task<TesterLabelTemplateDto> UpdateDesignedTemplateAsync(int id, SaveDesignedTesterLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC2: nhân bản template Thiết kế thành bản mới (cùng bố cục, tên mới).</summary>
    Task<TesterLabelTemplateDto> DuplicateDesignedTemplateAsync(int id, string newName, string? updatedByUserName, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC3: lịch sử sửa của template (mới nhất trước).</summary>
    Task<IReadOnlyList<TesterLabelTemplateRevisionDto>> GetTemplateRevisionsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC6: chỉnh lệch in tem của trạm (mặc định 0/0/false nếu chưa đặt).</summary>
    Task<TesterLabelCalibrationDto> GetStationCalibrationAsync(int workStationId, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC6: đổi chỉnh lệch của trạm, ghi log (người, thời điểm, cũ -> mới) khi có thay đổi.</summary>
    Task<TesterLabelCalibrationDto> UpdateStationCalibrationAsync(int workStationId, UpdateTesterLabelCalibrationRequest request, string? updatedByUserName, CancellationToken cancellationToken = default);

    Task<(Stream Content, string FileName)> DownloadTemplateAsync(int id, CancellationToken cancellationToken = default);
}
