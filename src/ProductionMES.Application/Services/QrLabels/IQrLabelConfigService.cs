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

    Task<(Stream Content, string FileName)> DownloadTemplateAsync(int id, CancellationToken cancellationToken = default);
}
