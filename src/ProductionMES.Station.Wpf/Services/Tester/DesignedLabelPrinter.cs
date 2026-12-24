using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using ProductionMES.Station.Tester.Labels;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.PackingBoxes;
using QRCoder;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>In tem QR thông điện loại Thiết kế (US-31/AC4): trạm tự vẽ tem theo bố cục rồi in thẳng ra máy in mặc định của Windows, không dùng Excel/LibreOffice.</summary>
public interface IDesignedLabelPrinter
{
    /// <summary>Ném <see cref="PackingLabelPrintException"/> (thông báo tiếng Việt) khi không in được: không có máy in mặc định, driver báo lỗi, quá thời gian.</summary>
    Task PrintAsync(TesterLabelPrintSpecDto spec, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC7: in ra máy in mặc định với khổ giấy do Tổ trưởng chọn (không tự dò theo khổ tem).</summary>
    Task PrintAsync(TesterLabelPrintSpecDto spec, LabelPaperOption paper, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC7: máy in mặc định + danh sách khổ giấy của driver, đánh dấu khổ khớp khổ tem. Ném <see cref="PackingLabelPrintException"/> nếu không có máy in.</summary>
    Task<LabelPrinterInfo> GetPrinterInfoAsync(decimal labelWidthMm, decimal labelHeightMm);
}

/// <inheritdoc cref="IDesignedLabelPrinter"/>
/// <remarks>
/// Vẽ bằng GDI+ <see cref="PrintDocument"/> ở ĐÚNG độ phân giải máy in (<c>Graphics.DpiX</c>), khổ giấy tuỳ chỉnh = khổ tem. QR vẽ từ ma
/// trận ô thành hình chữ nhật đặc, mỗi ô là số nguyên chấm in (làm tròn xuống), không dùng ảnh co giãn. In tuần tự qua 1 semaphore như
/// <see cref="LabelFilePrinter"/>.
/// </remarks>
public class DesignedLabelPrinter : IDesignedLabelPrinter
{
    private const string FallbackFontFamily = "Tahoma";

    /// <summary>QRCoder trả ma trận kèm viền 4 ô mỗi phía; chỉ lấy phần ô dữ liệu.</summary>
    private const int QrCoderQuietZone = 4;

    private readonly LabelPrintOptions _options;
    private readonly SemaphoreSlim _printLock = new(1, 1);

    public DesignedLabelPrinter(StationOptions stationOptions)
    {
        _options = stationOptions.LabelPrint;
    }

    public Task PrintAsync(TesterLabelPrintSpecDto spec, CancellationToken cancellationToken = default)
        => PrintLockedAsync(spec, null, cancellationToken);

    public Task PrintAsync(TesterLabelPrintSpecDto spec, LabelPaperOption paper, CancellationToken cancellationToken = default)
        => PrintLockedAsync(spec, paper, cancellationToken);

    public async Task<LabelPrinterInfo> GetPrinterInfoAsync(decimal labelWidthMm, decimal labelHeightMm)
    {
        try
        {
            // Hỏi driver có thể chậm -> không chạy trên UI thread.
            return await Task.Run(() =>
            {
                using var document = new PrintDocument();
                var settings = RequireDefaultPrinter(document);
                var sizes = settings.PaperSizes.Cast<PaperSize>().ToList();
                var match = DesignedLabelGeometry.FindPaperSizeIndex(
                    sizes.Select(p => (p.RawKind, p.Width, p.Height)).ToList(), (double)labelWidthMm, (double)labelHeightMm);
                return new LabelPrinterInfo(
                    settings.PrinterName,
                    sizes.Select((p, i) => new LabelPaperOption(p.PaperName, p.RawKind, p.Width, p.Height, i == match)).ToList());
            });
        }
        catch (Exception ex) when (ex is not PackingLabelPrintException)
        {
            throw new PackingLabelPrintException($"Không đọc được khổ giấy của máy in: {ex.Message}", ex);
        }
    }

    private async Task PrintLockedAsync(TesterLabelPrintSpecDto spec, LabelPaperOption? paper, CancellationToken cancellationToken)
    {
        if (spec.Layout is null || spec.Layout.Elements.Count == 0)
        {
            throw new PackingLabelPrintException("Template tem thiết kế chưa có bố cục — liên hệ Admin/Tổ trưởng mở lại màn hình thiết kế tem.");
        }

        var timeout = TimeSpan.FromSeconds(Math.Max(10, _options.TimeoutSeconds));
        await _printLock.WaitAsync(cancellationToken);
        try
        {
            var printTask = Task.Run(() => PrintCore(spec, paper), CancellationToken.None);
            var finished = await Task.WhenAny(printTask, Task.Delay(timeout, cancellationToken));
            if (finished != printTask)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new PackingLabelPrintException($"Máy in không phản hồi sau {_options.TimeoutSeconds} giây — kiểm tra máy in rồi bấm \"In lại\".");
            }

            await printTask;
        }
        catch (PackingLabelPrintException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PackingLabelPrintException($"Máy in báo lỗi khi in: {ex.Message}", ex);
        }
        finally
        {
            _printLock.Release();
        }
    }

    private static PrinterSettings RequireDefaultPrinter(PrintDocument document)
    {
        if (!document.PrinterSettings.IsValid || string.IsNullOrWhiteSpace(document.PrinterSettings.PrinterName))
        {
            throw new PackingLabelPrintException("Không tìm thấy máy in mặc định của Windows — đặt máy in nhãn làm máy in mặc định rồi bấm \"In lại\".");
        }

        return document.PrinterSettings;
    }

    private static void PrintCore(TesterLabelPrintSpecDto spec, LabelPaperOption? paper)
    {
        using var document = new PrintDocument();
        var settings = RequireDefaultPrinter(document);

        document.DocumentName = spec.IsTest ? "Tem thong dien - in thu" : $"Tem thong dien {spec.TagCode}";
        document.PrintController = new StandardPrintController();
        document.OriginAtMargins = false;
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        document.DefaultPageSettings.PaperSize = paper is null ? SelectPaperSize(settings, spec) : FindChosenPaperSize(settings, paper);
        document.PrintPage += (_, e) =>
        {
            Draw(e.Graphics!, spec);
            e.HasMorePages = false;
        };
        document.Print();
    }

    /// <summary>US-45: lấy lại đúng khổ đã chọn từ driver hiện tại — máy in mặc định có thể vừa bị đổi sau khi trang nạp danh sách.</summary>
    private static PaperSize FindChosenPaperSize(PrinterSettings settings, LabelPaperOption paper)
        => settings.PaperSizes.Cast<PaperSize>().FirstOrDefault(p =>
               p.RawKind == paper.RawKind && p.PaperName == paper.Name && p.Width == paper.Width && p.Height == paper.Height)
           ?? throw new PackingLabelPrintException(
               $"Máy in \"{settings.PrinterName}\" không còn khổ giấy \"{paper.Name}\" — bấm \"Làm mới\" rồi chọn lại khổ giấy.");

    /// <summary>
    /// Chọn khổ giấy có sẵn trong driver đúng khổ tem — KHÔNG tự tạo <see cref="PaperSize"/> mới vì driver BIXOLON bỏ qua khổ đó và in theo khổ
    /// mặc định (tem 20×15 trên khổ mặc định 70×15 ra giấy trắng). Driver chưa có khổ khớp -> báo lỗi rõ để Tổ trưởng tạo khổ trong driver.
    /// </summary>
    private static PaperSize SelectPaperSize(PrinterSettings settings, TesterLabelPrintSpecDto spec)
    {
        var paperSizes = settings.PaperSizes.Cast<PaperSize>().ToList();
        var index = DesignedLabelGeometry.FindPaperSizeIndex(
            paperSizes.Select(p => (p.RawKind, p.Width, p.Height)).ToList(), (double)spec.LabelWidthMm, (double)spec.LabelHeightMm);
        if (index is null)
        {
            throw new PackingLabelPrintException(
                $"Driver máy in \"{settings.PrinterName}\" chưa có khổ giấy {spec.LabelWidthMm:0.##} × {spec.LabelHeightMm:0.##} mm — vào " +
                "Printing Preferences của máy in, tạo khổ giấy đúng kích thước tem rồi bấm \"In lại\".");
        }

        return paperSizes[index.Value];
    }

    /// <summary>Vẽ toàn bộ tem lên <paramref name="g"/> (đơn vị chấm in).</summary>
    internal static void Draw(Graphics g, TesterLabelPrintSpecDto spec)
    {
        g.PageUnit = GraphicsUnit.Pixel;
        g.SmoothingMode = SmoothingMode.None;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var dpi = g.DpiX;
        var pageWidth = DesignedLabelGeometry.MmToDots((double)spec.LabelWidthMm, dpi);
        var pageHeight = DesignedLabelGeometry.MmToDots((double)spec.LabelHeightMm, dpi);
        var offsetX = DesignedLabelGeometry.MmToDots((double)spec.OffsetXMm, dpi);
        var offsetY = DesignedLabelGeometry.MmToDots((double)spec.OffsetYMm, dpi);

        foreach (var element in spec.Layout!.Elements)
        {
            var x = DesignedLabelGeometry.MmToDots((double)element.XMm, dpi) + offsetX;
            var y = DesignedLabelGeometry.MmToDots((double)element.YMm, dpi) + offsetY;

            if (element.Kind == TesterLabelElementKind.QrCode)
            {
                DrawQr(g, spec, element, x, y, dpi, pageWidth, pageHeight);
                continue;
            }

            var text = element.Kind == TesterLabelElementKind.Model ? spec.ModelText : element.Text ?? string.Empty;
            DrawText(g, spec.Rotate180, element, text, x, y, pageWidth, pageHeight);
        }
    }

    private static void DrawQr(Graphics g, TesterLabelPrintSpecDto spec, TesterLabelElementDto element, int x, int y, float dpi, int pageWidth, int pageHeight)
    {
        // US-31/AC5: chế độ chữ-số (không ép UTF-8; QRCoder tự rơi về byte nếu có ký tự ngoài bộ), ECC L.
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(spec.TagCode, QRCodeGenerator.ECCLevel.L, forceUtf8: false);
        var matrix = data.ModuleMatrix;
        var count = matrix.Count - 2 * QrCoderQuietZone;
        if (count <= 0)
        {
            return;
        }

        var moduleDots = Math.Max(1, DesignedLabelGeometry.ModuleDots((double)(element.SizeMm ?? 0m), count, dpi));
        var rotation = element.Rotation;

        g.ResetTransform();
        var rects = new List<Rectangle>(count * count / 2);
        for (var row = 0; row < count; row++)
        {
            for (var col = 0; col < count; col++)
            {
                if (!matrix[row + QrCoderQuietZone][col + QrCoderQuietZone])
                {
                    continue;
                }

                var (r, c) = DesignedLabelGeometry.RotateModule(row, col, count, rotation);
                var rx = x + c * moduleDots;
                var ry = y + r * moduleDots;
                if (spec.Rotate180)
                {
                    (rx, ry, _, _) = DesignedLabelGeometry.RotateRect180(rx, ry, moduleDots, moduleDots, pageWidth, pageHeight);
                }

                rects.Add(new Rectangle(rx, ry, moduleDots, moduleDots));
            }
        }

        g.FillRectangles(Brushes.Black, rects.ToArray());
    }

    private static void DrawText(Graphics g, bool rotate180, TesterLabelElementDto element, string text, int x, int y, int pageWidth, int pageHeight)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        using var font = CreateFont(element.FontFamily, (float)(element.FontSizePt ?? 6m), element.Bold);
        using var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces };
        var size = g.MeasureString(text, font, PointF.Empty, format);
        var width = (int)Math.Ceiling(size.Width);
        var height = (int)Math.Ceiling(font.GetHeight(g));
        var (boxWidth, boxHeight) = DesignedLabelGeometry.RotatedSize(width, height, element.Rotation);

        // (x, y) là góc trên-trái hình chữ nhật bao SAU khi xoay; xoay quanh tâm hình chữ nhật đó.
        var centerX = x + boxWidth / 2f;
        var centerY = y + boxHeight / 2f;

        g.ResetTransform();
        if (rotate180)
        {
            g.TranslateTransform(pageWidth, pageHeight);
            g.RotateTransform(180);
        }

        g.TranslateTransform(centerX, centerY);
        g.RotateTransform(element.Rotation);
        g.DrawString(text, font, Brushes.Black, -width / 2f, -height / 2f, format);
        g.ResetTransform();
    }

    private static Font CreateFont(string? family, float sizePt, bool bold)
    {
        var style = bold ? FontStyle.Bold : FontStyle.Regular;
        try
        {
            return new Font(string.IsNullOrWhiteSpace(family) ? FallbackFontFamily : family, sizePt, style, GraphicsUnit.Point);
        }
        catch (ArgumentException)
        {
            // Font không có trên máy này -> dùng Tahoma (mặc định của thiết kế) thay vì lỗi in.
            return new Font(FallbackFontFamily, sizePt, style, GraphicsUnit.Point);
        }
    }
}
