using System.IO;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Services.PackingBoxes.Printing;

namespace ProductionMES.Station.Wpf.Services.PackingBoxes;

/// <summary>In 1 file tem .xlsx đã merge sẵn ra máy in mặc định của Windows (US-28) — dùng chung cho tem đóng thùng (US-25) và tem QR trạm thông điện (US-29).</summary>
public interface ILabelFilePrinter
{
    /// <summary>
    /// Chọn cách in theo <c>LabelPrint:Engine</c> rồi in <paramref name="filePath"/>. Ném <see cref="PackingLabelPrintException"/>
    /// (thông báo tiếng Việt) khi chính lệnh gọi in thất bại: thiếu Excel/LibreOffice, quá thời gian, ứng dụng in báo lỗi.
    /// </summary>
    Task PrintFileAsync(string filePath, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ILabelFilePrinter"/>
/// <remarks>
/// Tách từ <see cref="PackingLabelPrintService"/> (US-28) để US-29 tái sử dụng đúng cơ chế in, không nhân bản. In tuần tự từng
/// file qua 1 semaphore dùng chung: LibreOffice dùng chung 1 profile nên 2 tiến trình song song sẽ tranh khoá profile; "In lại"
/// có thể bấm trong lúc tem khác còn đang in.
/// </remarks>
public class LabelFilePrinter : ILabelFilePrinter
{
    private readonly LabelPrintOptions _options;
    private readonly ExcelComLabelPrinter _excelPrinter;
    private readonly LibreOfficeLabelPrinter _libreOfficePrinter;
    private readonly SemaphoreSlim _printLock = new(1, 1);

    public LabelFilePrinter(StationOptions stationOptions, ExcelComLabelPrinter excelPrinter, LibreOfficeLabelPrinter libreOfficePrinter)
    {
        _options = stationOptions.LabelPrint;
        _excelPrinter = excelPrinter;
        _libreOfficePrinter = libreOfficePrinter;
    }

    public async Task PrintFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var printer = ResolvePrinter();

        await _printLock.WaitAsync(cancellationToken);
        try
        {
            await printer.PrintAsync(filePath, TimeSpan.FromSeconds(Math.Max(10, _options.TimeoutSeconds)), cancellationToken);
        }
        catch (TimeoutException ex)
        {
            throw new PackingLabelPrintException(
                $"{printer.DisplayName} không in xong sau {_options.TimeoutSeconds} giây — kiểm tra máy in rồi bấm \"In lại\".", ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PackingLabelPrintException($"{printer.DisplayName} báo lỗi khi in: {ex.Message}", ex);
        }
        finally
        {
            _printLock.Release();
        }
    }

    private ILabelPrinter ResolvePrinter()
    {
        switch (_options.Engine)
        {
            case LabelPrintEngine.Excel:
                return _excelPrinter.IsAvailable()
                    ? _excelPrinter
                    : throw new PackingLabelPrintException("Trạm cấu hình in bằng Excel (LabelPrint:Engine = Excel) nhưng máy này chưa cài Microsoft Excel.");

            case LabelPrintEngine.LibreOffice:
                return _libreOfficePrinter.IsAvailable()
                    ? _libreOfficePrinter
                    : throw new PackingLabelPrintException("Trạm cấu hình in bằng LibreOffice (LabelPrint:Engine = LibreOffice) nhưng không tìm thấy soffice.exe.");

            default:
                if (_excelPrinter.IsAvailable())
                {
                    return _excelPrinter;
                }

                return _libreOfficePrinter.IsAvailable()
                    ? _libreOfficePrinter
                    : throw new PackingLabelPrintException("Máy này chưa cài Microsoft Excel hoặc LibreOffice — cần cài 1 trong 2 để in tem.");
        }
    }

    /// <summary>Xoá file tạm sau khi in; Excel/LibreOffice có thể còn giữ file vài giây — để lại file tạm, không ảnh hưởng nghiệp vụ.</summary>
    public static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
