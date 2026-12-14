namespace ProductionMES.Station.Tester.Labels;

/// <summary>
/// Hình học thuần để vẽ tem đóng thùng Thiết kế (US-38/AC3/AC6) — không phụ thuộc GDI+/WPF để test được không cần máy in. Đơn vị: chấm in
/// (hoặc bất kỳ đơn vị nào thống nhất). Quy ước khớp màn hình thiết kế web-admin:
/// <list type="bullet">
/// <item>Hộp chữ: (X, Y, Rộng, Cao) là hình chữ nhật trên tem khi nhìn đúng chiều; chữ xoay 90/270 thì chạy dọc theo chiều Cao của hộp.</item>
/// <item>Đường kẻ: toạ độ là TÂM nét (nét dày đều 2 bên đường kẻ).</item>
/// <item>Khung: viền vẽ vào PHÍA TRONG hình chữ nhật.</item>
/// </list>
/// </summary>
public static class PackingLabelGeometry
{
    /// <summary>Hệ số co chữ để vừa chiều rộng hộp (AC3: chữ dài tự giảm cỡ, không xuống dòng). 1 = không co.</summary>
    public static double FitScale(double textWidth, double boxWidth)
        => textWidth <= 0 || boxWidth <= 0 || textWidth <= boxWidth ? 1d : boxWidth / textWidth;

    /// <summary>Kích thước hộp theo hệ trục của chữ (đã xoay): 90/270 đổi rộng-cao.</summary>
    public static (double Width, double Height) LocalBoxSize(double width, double height, int rotation)
        => rotation is 90 or 270 ? (height, width) : (width, height);

    /// <summary>Khoảng lùi từ mép đầu hộp để căn nội dung: 0 = đầu (trái/trên), 1 = giữa, 2 = cuối (phải/dưới).</summary>
    public static double AlignOffset(double boxSize, double contentSize, int align) => align switch
    {
        1 => (boxSize - contentSize) / 2d,
        2 => boxSize - contentSize,
        _ => 0d,
    };

    /// <summary>Hình chữ nhật đặc của 1 đường kẻ (tâm nét tại toạ độ đặt) — nét tối thiểu 1 chấm.</summary>
    public static (int X, int Y, int Width, int Height) LineRect(int x, int y, int length, int thickness, bool vertical)
    {
        var t = Math.Max(1, thickness);
        var half = t / 2;
        return vertical ? (x - half, y, t, Math.Max(1, length)) : (x, y - half, Math.Max(1, length), t);
    }

    /// <summary>4 dải đặc tạo viền khung (vẽ phía trong hình chữ nhật), không chồng nhau ở góc. Viền dày quá nửa cạnh -> tô kín.</summary>
    public static IReadOnlyList<(int X, int Y, int Width, int Height)> FrameRects(int x, int y, int width, int height, int thickness)
    {
        var t = Math.Max(1, thickness);
        if (t * 2 >= width || t * 2 >= height)
        {
            return new[] { (x, y, width, height) };
        }

        return new[]
        {
            (x, y, width, t),
            (x, y + height - t, width, t),
            (x, y + t, t, height - 2 * t),
            (x + width - t, y + t, t, height - 2 * t),
        };
    }
}
