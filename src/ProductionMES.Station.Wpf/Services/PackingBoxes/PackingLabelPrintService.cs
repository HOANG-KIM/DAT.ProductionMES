using System.IO;
using System.Net.Http;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;

namespace ProductionMES.Station.Wpf.Services.PackingBoxes;

/// <inheritdoc cref="IPackingLabelPrintService"/>
/// <remarks>
/// US-38/AC1/AC6: hỏi server print-spec của thùng trước — Model dùng mẫu Thiết kế thì trạm tự vẽ + in trực tiếp
/// (<see cref="IPackingDesignedLabelPrinter"/>); Model dùng mẫu Excel thì giữ nguyên luồng US-28: tải file .xlsx đã merge rồi in qua
/// Excel COM / LibreOffice headless theo <c>LabelPrint:Engine</c>. Mọi lỗi của CHÍNH lệnh gọi in (thiếu mẫu, thiếu khổ giấy trong driver,
/// thiếu Excel/LibreOffice, quá thời gian) đều bọc thành <see cref="PackingLabelPrintException"/> (US-25/AC13 — không chặn thùng kế tiếp,
/// luôn có In lại).
/// </remarks>
public class PackingLabelPrintService : IPackingLabelPrintService
{
    private readonly IPackingBoxApiClient _apiClient;
    private readonly ILabelFilePrinter _filePrinter;
    private readonly IPackingDesignedLabelPrinter _designedPrinter;

    public PackingLabelPrintService(IPackingBoxApiClient apiClient, ILabelFilePrinter filePrinter, IPackingDesignedLabelPrinter designedPrinter)
    {
        _apiClient = apiClient;
        _filePrinter = filePrinter;
        _designedPrinter = designedPrinter;
    }

    public async Task PrintAsync(int boxId, CancellationToken cancellationToken = default)
    {
        var spec = await CallServerAsync(() => _apiClient.GetPrintSpecAsync(boxId, cancellationToken));
        if (spec.TemplateType == PackingLabelTemplateType.Designed)
        {
            await _designedPrinter.PrintAsync(spec, cancellationToken);
            return;
        }

        var tempFilePath = Path.Combine(Path.GetTempPath(), $"tem-thung-{boxId}-{Guid.NewGuid():N}.xlsx");
        try
        {
            await CallServerAsync(async () =>
            {
                await _apiClient.DownloadLabelAsync(boxId, tempFilePath, cancellationToken);
                return true;
            });

            await _filePrinter.PrintFileAsync(tempFilePath, cancellationToken);
        }
        finally
        {
            LabelFilePrinter.TryDeleteFile(tempFilePath);
        }
    }

    /// <summary>AC13 "thiếu template" / mất mạng — đổi lỗi gọi server thành <see cref="PackingLabelPrintException"/> có thông báo tiếng Việt.</summary>
    private static async Task<T> CallServerAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (ApiException ex)
        {
            throw new PackingLabelPrintException($"Không lấy được tem thùng để in: {ex.Message}", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new PackingLabelPrintException($"Không kết nối được server để lấy tem thùng: {ex.Message}", ex);
        }
    }
}
