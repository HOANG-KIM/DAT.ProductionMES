using System.Net.Http;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;

namespace ProductionMES.Station.Wpf.Services.QrLabels;

/// <summary>Danh sách template tem QR trạm thông điện (US-29/AC8-AC9) cho màn "Chọn kế hoạch" — Bearer Tổ trưởng (permission <c>QrLabelConfig.View</c>).</summary>
public interface IQrLabelTemplateApiClient
{
    /// <summary>Chỉ template đang dùng.</summary>
    Task<IReadOnlyList<TesterLabelTemplateDto>> GetActiveTemplatesAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IQrLabelTemplateApiClient"/>
public class QrLabelTemplateApiClient : ApiClientBase, IQrLabelTemplateApiClient
{
    public QrLabelTemplateApiClient(HttpClient httpClient) : base(httpClient)
    {
    }

    public async Task<IReadOnlyList<TesterLabelTemplateDto>> GetActiveTemplatesAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/qr-label-config/templates");
        return await SendAsync<IReadOnlyList<TesterLabelTemplateDto>>(request, cancellationToken);
    }
}
