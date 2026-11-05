using System.IO;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.PackingBoxes;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>
/// Cầu nối <see cref="ITesterLabelGateway"/> (thư viện Station.Tester, không biết HTTP/máy in) với API client + máy in của
/// Station.Wpf (US-29). Mọi lỗi mạng/HTTP/in được đổi thành exception với <see cref="Exception.Message"/> là thông báo tiếng
/// Việt sẵn để hiển thị (không có hàng đợi offline).
/// </summary>
public class TesterLabelGateway : ITesterLabelGateway
{
    private readonly ITesterLabelApiClient _apiClient;
    private readonly ILabelFilePrinter _filePrinter;
    private readonly IDesignedLabelPrinter _designedPrinter;

    public TesterLabelGateway(ITesterLabelApiClient apiClient, ILabelFilePrinter filePrinter, IDesignedLabelPrinter designedPrinter)
    {
        _apiClient = apiClient;
        _filePrinter = filePrinter;
        _designedPrinter = designedPrinter;
    }

    public async Task<TesterLabel> IssueAsync(TesterLabelIssue issue, CancellationToken cancellationToken)
    {
        var dto = await TesterServerApiAdapter.WrapAsync(
            () => _apiClient.IssueAsync(issue.BootId, issue.Seq, issue.StartedAt, issue.EndedAt, cancellationToken));
        return ToLabel(dto);
    }

    public async Task PrintAsync(TesterLabel label, CancellationToken cancellationToken)
    {
        // US-31/AC4: template Thiết kế -> trạm tự vẽ + in thẳng ra máy in mặc định (không Excel/LibreOffice, không tải .xlsx).
        var spec = await TesterServerApiAdapter.WrapAsync(() => _apiClient.GetPrintSpecAsync(label.Id, cancellationToken));
        if (spec.TemplateType == TesterLabelTemplateType.Designed)
        {
            await _designedPrinter.PrintAsync(spec, cancellationToken);
            return;
        }

        var tempFilePath = Path.Combine(Path.GetTempPath(), $"tem-thong-dien-{label.Id}-{Guid.NewGuid():N}.xlsx");
        try
        {
            // Tải file đã merge (Model bỏ dấu '-' + QR) từ server rồi in bằng đúng cơ chế đóng thùng (US-28).
            await TesterServerApiAdapter.WrapAsync(async () =>
            {
                await _apiClient.DownloadFileAsync(label.Id, tempFilePath, cancellationToken);
                return true;
            });

            await _filePrinter.PrintFileAsync(tempFilePath, cancellationToken);
        }
        finally
        {
            LabelFilePrinter.TryDeleteFile(tempFilePath);
        }
    }

    public async Task<TesterLabel> RegisterPrintedAsync(int labelId, CancellationToken cancellationToken)
        => ToLabel(await TesterServerApiAdapter.WrapAsync(() => _apiClient.RegisterPrintedAsync(labelId, cancellationToken)));

    public async Task<TesterLabel> CountReprintAsync(int labelId, string? approverAccessToken, CancellationToken cancellationToken)
        => ToLabel(await TesterServerApiAdapter.WrapAsync(() => _apiClient.CountReprintAsync(labelId, approverAccessToken, cancellationToken)));

    internal static TesterLabel ToLabel(TesterLabelDto dto)
        => new(dto.Id, dto.TagCode, dto.SequenceDisplay, dto.PrintCount, dto.IsReused);
}
