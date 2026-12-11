using System.IO;
using System.Net.Http;
using ProductionMES.Station.Wpf.Services.Http;

namespace ProductionMES.Station.Wpf.Services.PackingBoxes;

/// <inheritdoc cref="IPackingLabelPrintService"/>
/// <remarks>
/// US-28 (thay cách in ShellExecute <c>Verb = "print"</c> của US-25 — phụ thuộc ứng dụng mặc định của Windows, không
/// biết in xong chưa): in qua Excel COM hoặc LibreOffice headless ra máy in mặc định của Windows, theo
/// <c>LabelPrint:Engine</c> cấu hình cục bộ tại trạm. Mọi lỗi của CHÍNH lệnh gọi in (thiếu template ở server, thiếu
/// Excel/LibreOffice, quá thời gian) đều bọc thành <see cref="PackingLabelPrintException"/> (AC13) — lỗi vật lý kẹt/hết giấy
/// xảy ra sau khi Windows đã nhận lệnh in, vẫn không phát hiện được ở tầng này. Phần chọn cách in + in tuần tự đã tách sang
/// <see cref="ILabelFilePrinter"/> (US-29 dùng chung).
/// </remarks>
public class PackingLabelPrintService : IPackingLabelPrintService
{
    private readonly IPackingBoxApiClient _apiClient;
    private readonly ILabelFilePrinter _filePrinter;

    public PackingLabelPrintService(IPackingBoxApiClient apiClient, ILabelFilePrinter filePrinter)
    {
        _apiClient = apiClient;
        _filePrinter = filePrinter;
    }

    public async Task PrintAsync(int boxId, CancellationToken cancellationToken = default)
    {
        var tempFilePath = Path.Combine(Path.GetTempPath(), $"tem-thung-{boxId}-{Guid.NewGuid():N}.xlsx");
        try
        {
            try
            {
                await _apiClient.DownloadLabelAsync(boxId, tempFilePath, cancellationToken);
            }
            catch (ApiException ex)
            {
                // AC13 "thiếu template/Excel" — server không tạo được file tem (thường do Model chưa có mẫu tem).
                throw new PackingLabelPrintException($"Không tải được tem thùng để in: {ex.Message}", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new PackingLabelPrintException($"Không kết nối được server để tải tem thùng: {ex.Message}", ex);
            }

            await _filePrinter.PrintFileAsync(tempFilePath, cancellationToken);
        }
        finally
        {
            LabelFilePrinter.TryDeleteFile(tempFilePath);
        }
    }
}
