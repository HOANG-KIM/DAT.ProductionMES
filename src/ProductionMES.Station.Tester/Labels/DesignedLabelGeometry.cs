namespace ProductionMES.Station.Tester.Labels;

/// <summary>
/// Tính hình học thuần (không phụ thuộc WPF/GDI+/QR) để vẽ tem thiết kế ở đúng độ phân giải máy in (US-31/AC4/AC5): đổi mm sang chấm in,
/// cỡ ô QR là SỐ NGUYÊN chấm (làm tròn xuống), xoay ô QR theo góc phần tử, xoay cả tem 180°. Tách riêng để test được không cần máy in.
/// </summary>
public static class DesignedLabelGeometry
{
    private const double MmPerInch = 25.4;

    /// <summary>Số chấm in nhỏ nhất của 1 ô QR để máy quét đọc ổn định (4 chấm ở 300 dpi ~ 0,33 mm — AC5).</summary>
    public const int MinModuleDots = 4;

    /// <summary>Viền trắng tối thiểu quanh QR, tính theo số ô (AC5).</summary>
    public const int QuietZoneModules = 2;

    /// <summary>Sai lệch cho phép khi so khổ giấy của driver với khổ tem (đơn vị 1/100 inch, 3 ~ 0,76 mm).</summary>
    public const int PaperSizeToleranceHundredthsInch = 3;

    /// <summary><c>DMPAPER_USER</c> — mục "User defined" của driver, chỉ dùng khi không có khổ đặt tên nào khớp.</summary>
    private const int UserDefinedPaperRawKind = 256;

    /// <summary>
    /// Chọn khổ giấy CÓ SẴN trong driver khớp khổ tem (cùng chiều, sai lệch ≤ <see cref="PaperSizeToleranceHundredthsInch"/>), ưu tiên
    /// khổ đặt tên (vd "BIXOLON 20x15 mm") hơn mục "User defined". Driver máy in nhãn thường bỏ qua khổ do phần mềm tự tạo và in theo
    /// khổ mặc định của driver -> tem khác khổ mặc định bị in trắng. Trả null nếu driver không có khổ nào khớp.
    /// </summary>
    /// <param name="paperSizes">Danh sách khổ của driver: RawKind, rộng, cao (1/100 inch, như <c>System.Drawing.Printing.PaperSize</c>).</param>
    public static int? FindPaperSizeIndex(IReadOnlyList<(int RawKind, int Width, int Height)> paperSizes, double labelWidthMm, double labelHeightMm)
    {
        var width = labelWidthMm / MmPerInch * 100;
        var height = labelHeightMm / MmPerInch * 100;
        int? userDefined = null;
        for (var i = 0; i < paperSizes.Count; i++)
        {
            var size = paperSizes[i];
            if (Math.Abs(size.Width - width) > PaperSizeToleranceHundredthsInch || Math.Abs(size.Height - height) > PaperSizeToleranceHundredthsInch)
            {
                continue;
            }

            if (size.RawKind != UserDefinedPaperRawKind)
            {
                return i;
            }

            userDefined ??= i;
        }

        return userDefined;
    }

    public static int MmToDots(double mm, double dpi)
        => (int)Math.Round(mm / MmPerInch * dpi, MidpointRounding.AwayFromZero);

    /// <summary>Cỡ 1 ô QR (chấm in) = floor(cạnh QR đã đặt / số ô) — làm tròn XUỐNG để không vượt cạnh đã đặt. 0 nếu cạnh quá nhỏ.</summary>
    public static int ModuleDots(double qrSizeMm, int moduleCount, double dpi)
    {
        if (moduleCount <= 0)
        {
            return 0;
        }

        var totalDots = qrSizeMm / MmPerInch * dpi;
        return (int)Math.Floor(totalDots / moduleCount + 1e-9);
    }

    /// <summary>Kích thước hình chữ nhật bao sau khi xoay (90/270 đổi chỗ rộng-cao).</summary>
    public static (int Width, int Height) RotatedSize(int width, int height, int rotation)
        => rotation is 90 or 270 ? (height, width) : (width, height);

    /// <summary>Vị trí (hàng, cột) của một ô sau khi xoay ma trận <paramref name="size"/> x <paramref name="size"/> theo chiều kim đồng hồ.</summary>
    public static (int Row, int Col) RotateModule(int row, int col, int size, int rotation) => rotation switch
    {
        90 => (col, size - 1 - row),
        180 => (size - 1 - row, size - 1 - col),
        270 => (size - 1 - col, row),
        _ => (row, col),
    };

    /// <summary>Lấy ảnh phản chiếu qua tâm trang của hình chữ nhật (xoay cả tem 180° — chính xác theo từng chấm).</summary>
    public static (int X, int Y, int Width, int Height) RotateRect180(int x, int y, int width, int height, int pageWidth, int pageHeight)
        => (pageWidth - x - width, pageHeight - y - height, width, height);

    /// <summary>Viền trắng quanh QR (theo ô) có đủ <see cref="QuietZoneModules"/> ô tới mép tem không — dùng cho log/cảnh báo.</summary>
    public static bool HasQuietZone(int xDots, int yDots, int qrDots, int moduleDots, int pageWidth, int pageHeight)
    {
        var margin = QuietZoneModules * moduleDots;
        return xDots >= margin && yDots >= margin && xDots + qrDots + margin <= pageWidth && yDots + qrDots + margin <= pageHeight;
    }
}
