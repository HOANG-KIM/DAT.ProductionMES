using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <inheritdoc cref="ITesterLabelApiClient"/>
public class TesterLabelApiClient : ApiClientBase, ITesterLabelApiClient
{
    private const string BasePath = "api/v1/tester/labels";

    private readonly StationOptions _options;

    public TesterLabelApiClient(HttpClient httpClient, StationOptions options) : base(httpClient)
    {
        _options = options;
    }

    /// <summary>Cùng lý do <c>TesterApiClient</c>: 401 ở các endpoint StationApiKey luôn là lỗi cấu hình API Key của trạm.</summary>
    protected override string UnauthorizedMessage =>
        "Trạm chưa được cấp API Key hợp lệ (kiểm tra StationApiKeyValue trong appsettings.json của trạm) hoặc API Key đã bị thu hồi — không liên quan tới đăng nhập Tổ trưởng.";

    public async Task<TesterLabelDto> IssueAsync(TesterLabelIssue issue, CancellationToken cancellationToken = default)
    {
        var body = new IssueTesterLabelRequest
        {
            WorkStationId = _options.WorkStationId,
            TesterBootId = issue.BootId,
            TesterSeq = issue.Seq,
            TestStartedAt = issue.StartedAt,
            TestEndedAt = issue.EndedAt,
            GoldenCrc = issue.GoldenCrc,
            Nets = issue.Nets,
            FirmwareVersion = issue.FirmwareVersion,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, BasePath) { Content = JsonContent.Create(body, options: JsonDefaults.Options) };
        return await SendAsync<TesterLabelDto>(request, cancellationToken);
    }

    public async Task<TesterLabelDto?> GetPendingAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/pending");
        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw await ToApiExceptionAsync(response, cancellationToken);
        }

        return await response.Content.ReadFromJsonAsync<TesterLabelDto>(JsonDefaults.Options, cancellationToken);
    }

    public async Task DownloadFileAsync(int labelId, string destinationFilePath, CancellationToken cancellationToken = default)
    {
        using var response = await HttpClient.GetAsync($"{BasePath}/{labelId}/file", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await ToApiExceptionAsync(response, cancellationToken);
        }

        await using var httpStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None);
        await httpStream.CopyToAsync(fileStream, cancellationToken);
    }

    public async Task<TesterLabelPrintSpecDto> GetPrintSpecAsync(int labelId, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/{labelId}/print-spec");
        return await SendAsync<TesterLabelPrintSpecDto>(request, cancellationToken);
    }

    public async Task<TesterLabelPrintSpecDto> GetTestPrintSpecAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/test-print-spec");
        return await SendAsync<TesterLabelPrintSpecDto>(request, cancellationToken);
    }

    public async Task<TesterLabelCalibrationDto> GetCalibrationAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/calibration");
        return await SendAsync<TesterLabelCalibrationDto>(request, cancellationToken);
    }

    public async Task<TesterLabelCalibrationDto> UpdateCalibrationAsync(
        decimal offsetXMm, decimal offsetYMm, bool rotate180, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new StationCalibrationRequest { WorkStationId = _options.WorkStationId, OffsetXMm = offsetXMm, OffsetYMm = offsetYMm, Rotate180 = rotate180 };
        using var request = new HttpRequestMessage(HttpMethod.Put, $"{BasePath}/calibration")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        return await SendAsync<TesterLabelCalibrationDto>(request, cancellationToken);
    }

    public async Task<TesterLabelDto> RegisterPrintedAsync(int labelId, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/{labelId}/printed");
        return await SendAsync<TesterLabelDto>(request, cancellationToken);
    }

    public async Task<TesterLabelDto> CountReprintAsync(int labelId, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new TesterLabelApprovalRequest { WorkStationId = _options.WorkStationId };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/{labelId}/reprint-approved")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        return await SendWithSupervisorAsync(request, supervisorAccessToken, cancellationToken);
    }

    public async Task<TesterLabelDto> CancelAsync(int labelId, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new CancelTesterLabelRequest { WorkStationId = _options.WorkStationId, Reason = reason };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/{labelId}/cancel")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        return await SendWithSupervisorAsync(request, supervisorAccessToken, cancellationToken);
    }

    public async Task<TesterLabelDto> IssueManualAsync(string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new TesterLabelApprovalRequest { WorkStationId = _options.WorkStationId };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/manual")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        return await SendWithSupervisorAsync(request, supervisorAccessToken, cancellationToken);
    }

    public async Task<ConfirmedLabelDto> FindConfirmedAsync(string tagCode, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{BasePath}/confirmed?workStationId={_options.WorkStationId}&tagCode={Uri.EscapeDataString(tagCode)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        return await SendAsync<ConfirmedLabelDto>(request, cancellationToken);
    }

    public async Task DownloadConfirmedFileAsync(int labelId, string destinationFilePath, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BasePath}/confirmed/{labelId}/file");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        using var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await ToApiExceptionAsync(response, cancellationToken);
        }

        await using var httpStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None);
        await httpStream.CopyToAsync(fileStream, cancellationToken);
    }

    public async Task<TesterLabelDto> RecordConfirmedReprintAsync(int labelId, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new RecordConfirmedReprintRequest { WorkStationId = _options.WorkStationId, Reason = reason };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/confirmed/{labelId}/reprints")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        return await SendAsync<TesterLabelDto>(request, cancellationToken);
    }

    public async Task VerifyConfirmedReprintAsync(
        int labelId, string scannedTagCode, bool textConfirmed, string supervisorAccessToken, CancellationToken cancellationToken = default)
    {
        var body = new VerifyConfirmedReprintRequest { WorkStationId = _options.WorkStationId, ScannedTagCode = scannedTagCode, TextConfirmed = textConfirmed };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BasePath}/confirmed/{labelId}/verifications")
        {
            Content = JsonContent.Create(body, options: JsonDefaults.Options),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await ToApiExceptionAsync(response, cancellationToken);
        }
    }

    private async Task<TesterLabelDto> SendWithSupervisorAsync(HttpRequestMessage request, string supervisorAccessToken, CancellationToken cancellationToken)
    {
        // Ghi đè header Authorization của StationApiKeyHandler bằng Bearer Tổ trưởng cho riêng request này (cùng TesterApiClient.SetEnabledAsync).
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", supervisorAccessToken);
        try
        {
            return await SendAsync<TesterLabelDto>(request, cancellationToken);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new ApiException(ex.StatusCode, "Phiên đăng nhập Tổ trưởng cho thao tác này đã hết hạn — vui lòng thao tác lại để đăng nhập.");
        }
    }
}
