using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;

namespace ProductionMES.Station.Wpf.Services.PackingBoxes;

/// <inheritdoc cref="IPackingBoxApiClient"/>
public class PackingBoxApiClient : ApiClientBase, IPackingBoxApiClient
{
    private const string BasePath = "api/v1/packing-boxes";

    public PackingBoxApiClient(HttpClient httpClient) : base(httpClient)
    {
    }

    /// <summary>Cùng lý do <c>ScanApiClient</c>: 401 ở scheme StationApiKey không liên quan đăng nhập Tổ trưởng.</summary>
    protected override string UnauthorizedMessage =>
        "Trạm chưa được cấp API Key hợp lệ (kiểm tra StationApiKeyValue trong appsettings.json của trạm) hoặc API Key đã bị thu hồi — không liên quan tới đăng nhập Tổ trưởng.";

    public async Task<PackingBoxStateDto> GetStateAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/state");
        return await SendAsync<PackingBoxStateDto>(request, cancellationToken);
    }

    public async Task<PackingBoxDto> SetStartingBoxNoAsync(int startingBoxNo, CancellationToken cancellationToken = default)
    {
        var body = new SetStartingBoxNoRequest { StartingBoxNo = startingBoxNo };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/starting-box-no")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        return await SendAsync<PackingBoxDto>(request, cancellationToken);
    }

    /// <summary>
    /// AC7: KHÁC <see cref="SetStartingBoxNoAsync"/> — endpoint <c>POST api/v1/packing-boxes/box-no</c> yêu cầu
    /// Bearer Tổ trưởng (cùng lý do <c>ScanApiClient.CreateNgAsync</c>) thay vì StationApiKey — token gắn tường
    /// minh vào ĐÚNG request này, không dùng <c>SupervisorAuthHandler</c>.
    /// </summary>
    public async Task<PackingBoxDto> UpdateCurrentBoxNoAsync(int workStationId, int newBoxNo, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new UpdateCurrentBoxNoRequest { WorkStationId = workStationId, NewBoxNo = newBoxNo };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/box-no")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);

        try
        {
            return await SendAsync<PackingBoxDto>(request, cancellationToken);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new ApiException(ex.StatusCode, "Phiên đăng nhập Tổ trưởng dùng để sửa số thùng đã hết hạn — vui lòng thử lại.");
        }
    }

    // US-27 (25/08/2026): ConfirmDuplicateAsync (US-25 AC8) đã bị XÓA — xem ghi chú tại IPackingBoxApiClient.

    public async Task DownloadLabelAsync(int boxId, string destinationFilePath, CancellationToken cancellationToken = default)
    {
        using var response = await HttpClient.GetAsync($"{BasePath}/{boxId}/label", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await ToApiExceptionAsync(response, cancellationToken);
        }

        await using var httpStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None);
        await httpStream.CopyToAsync(fileStream, cancellationToken);
    }

    public async Task<PackingLabelPrintSpecDto> GetPrintSpecAsync(int boxId, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/{boxId}/print-spec");
        return await SendAsync<PackingLabelPrintSpecDto>(request, cancellationToken);
    }

    public async Task<PackingLabelPrintSpecDto> GetTestPrintSpecAsync(int? templateId, CancellationToken cancellationToken = default)
    {
        var url = templateId is { } id ? $"{BasePath}/test-print-spec?templateId={id}" : $"{BasePath}/test-print-spec";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        return await SendAsync<PackingLabelPrintSpecDto>(request, cancellationToken);
    }

    public async Task<PackingLabelCalibrationDto> GetLabelCalibrationAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/label-calibration");
        return await SendAsync<PackingLabelCalibrationDto>(request, cancellationToken);
    }

    public async Task<IReadOnlyList<PackingLabelTemplateSummaryDto>> GetLabelTemplatesAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/label-templates");
        return await SendAsync<List<PackingLabelTemplateSummaryDto>>(request, cancellationToken);
    }

    /// <summary>Cùng idiom <see cref="UpdateCurrentBoxNoAsync"/>: Bearer Tổ trưởng gắn tường minh vào đúng request này.</summary>
    public async Task<PackingLabelCalibrationDto> UpdateLabelCalibrationAsync(
        int workStationId, decimal offsetXMm, decimal offsetYMm, bool rotate180, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new StationPackingLabelCalibrationRequest { WorkStationId = workStationId, OffsetXMm = offsetXMm, OffsetYMm = offsetYMm, Rotate180 = rotate180 };
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/v1/packing-label-templates/station-calibration")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        return await SendAsync<PackingLabelCalibrationDto>(request, cancellationToken);
    }

    private const string ReprintPath = "api/v1/packing-label-reprints";

    public async Task<IReadOnlyList<string>> GetReprintModelSuggestionsAsync(string? keyword, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var url = string.IsNullOrWhiteSpace(keyword)
            ? $"{ReprintPath}/model-suggestions"
            : $"{ReprintPath}/model-suggestions?keyword={Uri.EscapeDataString(keyword.Trim())}";
        using var request = WithBearer(new HttpRequestMessage(HttpMethod.Get, url), supervisorAccessToken);
        return await SendAsync<List<string>>(request, cancellationToken);
    }

    public async Task<IReadOnlyList<PackingReprintLotSuggestionDto>> GetReprintLotSuggestionsAsync(string model, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        using var request = WithBearer(
            new HttpRequestMessage(HttpMethod.Get, $"{ReprintPath}/lot-suggestions?model={Uri.EscapeDataString(model.Trim())}"), supervisorAccessToken);
        return await SendAsync<List<PackingReprintLotSuggestionDto>>(request, cancellationToken);
    }

    public async Task<PackingReprintBoxDto> FindReprintBoxAsync(string model, string lot, int boxNo, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var url = $"{ReprintPath}/box?model={Uri.EscapeDataString(model.Trim())}&lot={Uri.EscapeDataString(lot.Trim())}&boxNo={boxNo}";
        using var request = WithBearer(new HttpRequestMessage(HttpMethod.Get, url), supervisorAccessToken);
        return await SendAsync<PackingReprintBoxDto>(request, cancellationToken);
    }

    public async Task<PackingLabelReprintResultDto> RecordReprintAsync(CreatePackingLabelReprintRequest body, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        using var request = WithBearer(new HttpRequestMessage(HttpMethod.Post, ReprintPath)
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        }, supervisorAccessToken);
        return await SendAsync<PackingLabelReprintResultDto>(request, cancellationToken);
    }

    public async Task RecordQuickReprintAsync(int boxId, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/{boxId}/quick-reprints");
        await SendAsync(request, cancellationToken);
    }

    /// <summary>Cùng idiom <see cref="UpdateCurrentBoxNoAsync"/>: Bearer Tổ trưởng gắn tường minh vào đúng request này.</summary>
    private static HttpRequestMessage WithBearer(HttpRequestMessage request, string supervisorAccessToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        return request;
    }
}
