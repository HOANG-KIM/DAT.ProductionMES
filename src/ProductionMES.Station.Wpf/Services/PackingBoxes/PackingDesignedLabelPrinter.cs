using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using ProductionMES.Station.Tester.Labels;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using QRCoder;

namespace ProductionMES.Station.Wpf.Services.PackingBoxes;

/// <summary>In tem đóng thùng mẫu Thiết kế (US-38/AC6): trạm tự vẽ theo bố cục (chữ đã thay token ở server) rồi in thẳng ra máy in mặc định, không Excel/LibreOffice.</summary>
public interface IPackingDesignedLabelPrinter
{
    /// <summary>Ném <see cref="PackingLabelPrintException"/> (tiếng Việt) khi không in được: không có máy in mặc định, driver thiếu khổ, lỗi driver, quá thời gian.</summary>
    Task PrintAsync(PackingLabelPrintSpecDto spec, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IPackingDesignedLabelPrinter"/>
/// <remarks>
/// Cùng cơ chế tem thông điện Thiết kế (US-31): GDI+ <see cref="PrintDocument"/> ở đúng DPI máy in, chọn khổ có sẵn trong driver khớp khổ tem
/// (<see cref="DesignedLabelGeometry.FindPaperSizeIndex"/>, lệch ≤ 0,03 inch — driver khai báo khổ bằng inch hay mm đều được), QR vẽ từ ma trận
/// ô thành hình chữ nhật đặc với số nguyên chấm/ô. Đường kẻ/khung vẽ bằng hình chữ nhật đặc toạ độ nguyên chấm để nét sắc, không mờ.
/// Xoay cả tem 180° bằng phép biến đổi toàn trang (ánh xạ chấm -> chấm chính xác).
/// </remarks>
public class PackingDesignedLabelPrinter : IPackingDesignedLabelPrinter
{
    private const string FallbackFontFamily = "Tahoma";

    /// <summary>QRCoder trả ma trận kèm viền 4 ô mỗi phía; chỉ vẽ phần ô dữ liệu (viền trắng là phần giấy trống quanh QR).</summary>
    private const int QrCoderQuietZone = 4;

    private readonly LabelPrintOptions _options;
    private readonly SemaphoreSlim _printLock = new(1, 1);

    public PackingDesignedLabelPrinter(StationOptions stationOptions)
    {
        _options = stationOptions.LabelPrint;
    }

    public async Task PrintAsync(PackingLabelPrintSpecDto spec, CancellationToken cancellationToken = default)
    {
        if (spec.Layout is null || spec.Layout.Elements.Count == 0)
        {
            throw new PackingLabelPrintException("Mẫu tem thùng chưa có bố cục — mở lại mẫu tem trên web-admin để thiết kế.");
        }

        var timeout = TimeSpan.FromSeconds(Math.Max(10, _options.TimeoutSeconds));
        await _printLock.WaitAsync(cancellationToken);
        try
        {
            var printTask = Task.Run(() => PrintCore(spec), CancellationToken.None);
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

    private static void PrintCore(PackingLabelPrintSpecDto spec)
    {
        using var document = new PrintDocument();
        if (!document.PrinterSettings.IsValid || string.IsNullOrWhiteSpace(document.PrinterSettings.PrinterName))
        {
            throw new PackingLabelPrintException("Không tìm thấy máy in mặc định của Windows — đặt máy in nhãn làm máy in mặc định rồi bấm \"In lại\".");
        }

        document.DocumentName = spec.IsTest ? "Tem thung - in thu" : $"Tem thung {spec.BoxNo}";
        document.PrintController = new StandardPrintController();
        document.OriginAtMargins = false;
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        document.DefaultPageSettings.PaperSize = SelectPaperSize(document.PrinterSettings, spec);
        document.PrintPage += (_, e) =>
        {
            Draw(e.Graphics!, spec);
            e.HasMorePages = false;
        };
        document.Print();
    }

    /// <summary>Khổ có sẵn trong driver khớp khổ tem — không tự tạo <see cref="PaperSize"/> (driver BIXOLON bỏ qua khổ tự tạo, xem US-31).</summary>
    private static PaperSize SelectPaperSize(PrinterSettings settings, PackingLabelPrintSpecDto spec)
    {
        var paperSizes = settings.PaperSizes.Cast<PaperSize>().ToList();
        var index = DesignedLabelGeometry.FindPaperSizeIndex(
            paperSizes.Select(p => (p.RawKind, p.Width, p.Height)).ToList(), (double)spec.LabelWidthMm, (double)spec.LabelHeightMm);
        if (index is null)
        {
            var widthInch = (double)spec.LabelWidthMm / 25.4;
            var heightInch = (double)spec.LabelHeightMm / 25.4;
            throw new PackingLabelPrintException(
                $"Driver máy in \"{settings.PrinterName}\" chưa có khổ giấy {spec.LabelWidthMm:0.##} × {spec.LabelHeightMm:0.##} mm " +
                $"(≈ {widthInch:0.00} × {heightInch:0.00} inch) — vào Printing Preferences của máy in, tạo khổ giấy đúng kích thước tem rồi bấm \"In lại\".");
        }

        return paperSizes[index.Value];
    }

    /// <summary>Vẽ toàn bộ tem lên <paramref name="g"/> (đơn vị chấm in), theo thứ tự phần tử (phần tử sau nằm trên).</summary>
    internal static void Draw(Graphics g, PackingLabelPrintSpecDto spec)
    {
        g.PageUnit = GraphicsUnit.Pixel;
        g.SmoothingMode = SmoothingMode.None;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var dpi = g.DpiX;
        int Dots(decimal mm) => DesignedLabelGeometry.MmToDots((double)mm, dpi);

        var pageWidth = Dots(spec.LabelWidthMm);
        var pageHeight = Dots(spec.LabelHeightMm);
        var offsetX = Dots(spec.OffsetXMm);
        var offsetY = Dots(spec.OffsetYMm);

        // Xoay cả tem 180°: biến đổi toàn trang 1 lần, mọi phần tử vẽ theo toạ độ nhìn đúng chiều.
        var baseTransform = new Matrix();
        if (spec.Rotate180)
        {
            baseTransform.Translate(pageWidth, pageHeight);
            baseTransform.Rotate(180);
        }

        foreach (var element in spec.Layout!.Elements)
        {
            g.Transform = baseTransform;
            var x = Dots(element.XMm) + offsetX;
            var y = Dots(element.YMm) + offsetY;

            switch (element.Kind)
            {
                case PackingLabelElementKind.Line:
                {
                    var (rx, ry, rw, rh) = PackingLabelGeometry.LineRect(
                        x, y, Dots(element.LengthMm ?? 0m), Dots(element.ThicknessMm ?? 0.3m), element.Orientation == PackingLabelLineOrientation.Vertical);
                    g.FillRectangle(Brushes.Black, rx, ry, rw, rh);
                    break;
                }

                case PackingLabelElementKind.Rectangle:
                    foreach (var (rx, ry, rw, rh) in PackingLabelGeometry.FrameRects(
                                 x, y, Dots(element.WidthMm ?? 0m), Dots(element.HeightMm ?? 0m), Dots(element.ThicknessMm ?? 0.3m)))
                    {
                        g.FillRectangle(Brushes.Black, rx, ry, rw, rh);
                    }

                    break;

                case PackingLabelElementKind.QrCode:
                    DrawQr(g, spec.QrContent, x, y, Dots(element.SizeMm ?? 0m));
                    break;

                default:
                    DrawText(g, element, x, y, Dots(element.WidthMm ?? 0m), Dots(element.HeightMm ?? 0m));
                    break;
            }
        }

        g.ResetTransform();
        baseTransform.Dispose();
    }

    /// <summary>QR theo US-28 (ECC M, UTF-8 — tên nhân viên có dấu), mỗi ô = số nguyên chấm (làm tròn xuống, không vượt cạnh đã đặt).</summary>
    private static void DrawQr(Graphics g, string content, int x, int y, int sizeDots)
    {
        if (string.IsNullOrEmpty(content))
        {
            return;
        }

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M, forceUtf8: true);
        var matrix = data.ModuleMatrix;
        var count = matrix.Count - 2 * QrCoderQuietZone;
        if (count <= 0)
        {
            return;
        }

        var moduleDots = Math.Max(1, sizeDots / count);
        var rects = new List<Rectangle>(count * count / 2);
        for (var row = 0; row < count; row++)
        {
            for (var col = 0; col < count; col++)
            {
                if (matrix[row + QrCoderQuietZone][col + QrCoderQuietZone])
                {
                    rects.Add(new Rectangle(x + col * moduleDots, y + row * moduleDots, moduleDots, moduleDots));
                }
            }
        }

        if (rects.Count > 0)
        {
            g.FillRectangles(Brushes.Black, rects.ToArray());
        }
    }

    /// <summary>Chữ trong hộp: căn ngang/dọc, xoay quanh tâm hộp, tự co cỡ chữ cho vừa chiều rộng hộp (AC3), không xuống dòng.</summary>
    private static void DrawText(Graphics g, PackingLabelElementDto element, int x, int y, int boxWidth, int boxHeight)
    {
        var text = element.Text;
        if (string.IsNullOrEmpty(text) || boxWidth <= 0 || boxHeight <= 0)
        {
            return;
        }

        var (localWidth, localHeight) = PackingLabelGeometry.LocalBoxSize(boxWidth, boxHeight, element.Rotation);
        using var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces };

        var sizePt = (float)(element.FontSizePt ?? 9m);
        var font = CreateFont(element.FontFamily, sizePt, element.Bold);
        var textWidth = g.MeasureString(text, font, PointF.Empty, format).Width;
        var scale = PackingLabelGeometry.FitScale(textWidth, localWidth);
        if (scale < 1d)
        {
            font.Dispose();
            font = CreateFont(element.FontFamily, Math.Max(1f, (float)(sizePt * scale * 0.98)), element.Bold);
            textWidth = g.MeasureString(text, font, PointF.Empty, format).Width;
        }

        using (font)
        {
            var textHeight = font.GetHeight(g);
            var offsetX = PackingLabelGeometry.AlignOffset(localWidth, textWidth, (int)(element.HorizontalAlign ?? PackingLabelHorizontalAlign.Left));
            var offsetY = PackingLabelGeometry.AlignOffset(localHeight, textHeight, (int)(element.VerticalAlign ?? PackingLabelVerticalAlign.Middle));

            var state = g.Save();
            g.TranslateTransform(x + boxWidth / 2f, y + boxHeight / 2f);
            g.RotateTransform(element.Rotation);
            g.DrawString(text, font, Brushes.Black, (float)(-localWidth / 2d + offsetX), (float)(-localHeight / 2d + offsetY), format);
            g.Restore(state);
        }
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
            // Font không có trên máy trạm -> Tahoma thay vì lỗi in.
            return new Font(FallbackFontFamily, sizePt, style, GraphicsUnit.Point);
        }
    }
}
