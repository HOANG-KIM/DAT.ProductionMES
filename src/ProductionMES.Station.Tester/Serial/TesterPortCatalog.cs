using System.Globalization;
using System.IO.Ports;

namespace ProductionMES.Station.Tester.Serial;

/// <summary>US-43: 1 cổng COM để chọn máy thông điện — <see cref="IsPresent"/> = cổng đang có trên máy tính.</summary>
public sealed record TesterPortEntry(string Port, string? Label, bool IsPresent)
{
    /// <summary>Chữ hiển thị trong danh sách, vd "COM10 — Máy thương mại 256 pin (không thấy)".</summary>
    public string Display
        => Port + (Label is null ? string.Empty : $" — {Label}") + (IsPresent ? string.Empty : " (không thấy)");
}

/// <summary>US-43: lập danh sách cổng COM cho trang Cấu hình trạm.</summary>
public static class TesterPortCatalog
{
    /// <summary>Các cổng COM Windows đang thấy. Lỗi đọc registry -> rỗng (không làm hỏng trang).</summary>
    public static IReadOnlyList<string> GetSystemPortNames()
    {
        try
        {
            return SerialPort.GetPortNames();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or System.ComponentModel.Win32Exception)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// Gộp cổng đang có (<paramref name="presentPorts"/>), cổng đã đặt tên trong <see cref="TesterOptions.Ports"/> và cổng đang dùng
    /// (<see cref="TesterOptions.PortName"/>) — không trùng (không phân biệt hoa thường), sắp theo số COM tăng dần.
    /// </summary>
    public static IReadOnlyList<TesterPortEntry> Build(IEnumerable<string> presentPorts, TesterOptions options)
    {
        var present = new HashSet<string>(
            presentPorts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var all = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? port)
        {
            if (string.IsNullOrWhiteSpace(port))
            {
                return;
            }

            var trimmed = port.Trim();
            if (seen.Add(trimmed))
            {
                all.Add(trimmed);
            }
        }

        foreach (var port in present)
        {
            Add(port);
        }

        foreach (var configured in options.Ports)
        {
            Add(configured.Port);
        }

        Add(options.PortName);

        return all
            .OrderBy(PortNumber)
            .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
            .Select(p => new TesterPortEntry(p.ToUpperInvariant(), options.FindPortLabel(p), present.Contains(p)))
            .ToList();
    }

    private static int PortNumber(string port)
        => port.Length > 3 && port.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
           && int.TryParse(port.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n
            : int.MaxValue;
}
