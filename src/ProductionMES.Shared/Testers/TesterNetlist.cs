using System.Globalization;
using System.Text;

namespace ProductionMES.Shared.Testers;

/// <summary>Ngôn ngữ hiển thị chuỗi lỗi HỞ/CHẬP.</summary>
public enum NetlistDefectLanguage
{
    /// <summary><c>HỞ: 5-6</c>, <c>CHẬP: (1-2)↔(3-4)</c> — hiển thị trên Andon/web-admin.</summary>
    Vietnamese,

    /// <summary><c>OPEN: 5-6</c>, <c>SHORT: (1-2)&lt;-&gt;(3-4)</c> — file Excel gửi khách (US-36).</summary>
    English,
}

/// <summary>
/// Kết quả so sánh mạng đo được (<c>NETS</c> trong <c>#RESULT</c>) với mẫu chuẩn (<c>NETS</c> trong <c>#GOLDEN</c>).
/// </summary>
/// <param name="Opens">Các net của MẪU bị đứt (2 pin cùng net mẫu nhưng khác net khi đo) — mỗi phần tử là danh sách pin của net mẫu.</param>
/// <param name="Shorts">Các net ĐO được dính nhiều net mẫu vào nhau — mỗi phần tử là danh sách các nhóm pin (mỗi nhóm = phần của 1 net mẫu nằm trong net đo đó).</param>
public sealed record NetlistDiff(
    IReadOnlyList<IReadOnlyList<int>> Opens,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<int>>> Shorts)
{
    /// <summary>true khi khớp mẫu hoàn toàn (không HỞ, không CHẬP).</summary>
    public bool IsMatch => Opens.Count == 0 && Shorts.Count == 0;

    /// <summary>Chuỗi lỗi hiển thị — rỗng khi <see cref="IsMatch"/>.</summary>
    public string ToText(NetlistDefectLanguage language = NetlistDefectLanguage.Vietnamese)
    {
        var vi = language == NetlistDefectLanguage.Vietnamese;
        var parts = new List<string>();

        if (Opens.Count > 0)
        {
            parts.Add((vi ? "HỞ: " : "OPEN: ") + string.Join(", ", Opens.Select(FormatPins)));
        }

        if (Shorts.Count > 0)
        {
            var arrow = vi ? "↔" : "<->";
            parts.Add((vi ? "CHẬP: " : "SHORT: ") + string.Join(", ", Shorts.Select(groups => string.Join(arrow, groups.Select(FormatGroup)))));
        }

        return string.Join(" · ", parts);
    }

    private static string FormatPins(IReadOnlyList<int> pins) => string.Join("-", pins);

    // Nhóm 1 pin hiển thị trần ("7"), nhóm nhiều pin đặt trong ngoặc ("(5-6)").
    private static string FormatGroup(IReadOnlyList<int> pins) => pins.Count == 1 ? pins[0].ToString(CultureInfo.InvariantCulture) : $"({FormatPins(pins)})";
}

/// <summary>
/// Xử lý chuỗi <c>NETS</c> của máy thông điện (spec-firmware-app-link.md mục 4.5): parse, chuẩn hóa, so mẫu ra lỗi HỞ/CHẬP.
/// Đặt ở <c>ProductionMES.Shared</c> để cả trạm (<c>Station.Tester</c>, hiển thị banner DÂY NG) lẫn server (tính cột Lỗi
/// của log, cảnh báo NETS_MISMATCH, xuất Excel) dùng CHUNG 1 bản cài đặt — không nhân bản thuật toán.
/// </summary>
public static class TesterNetlist
{
    /// <summary>
    /// Parse <c>NETS</c> ("1-2;3-4"). Chuỗi rỗng/null = không có net nào. Trả null khi sai cú pháp (ký tự lạ, pin &lt; 1).
    /// Net trùng pin được gộp lại (lenient — firmware chuẩn không bao giờ sinh ra), net 1 pin bị bỏ.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>>? TryParse(string? nets)
    {
        var raw = new List<List<int>>();
        if (!string.IsNullOrWhiteSpace(nets))
        {
            foreach (var netText in nets.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var pins = new List<int>();
                foreach (var pinText in netText.Split('-'))
                {
                    if (!int.TryParse(pinText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var pin) || pin < 1)
                    {
                        return null;
                    }

                    pins.Add(pin);
                }

                raw.Add(pins);
            }
        }

        return Canonicalize(raw);
    }

    /// <summary>Chuẩn hóa về dạng spec 4.5: pin tăng dần trong net, net xếp theo pin nhỏ nhất, bỏ net &lt; 2 pin. Chuỗi sai cú pháp -> null.</summary>
    public static string? Normalize(string? nets)
    {
        var parsed = TryParse(nets);
        return parsed is null ? null : Format(parsed);
    }

    /// <summary>Ghép danh sách net đã chuẩn hóa thành chuỗi <c>NETS</c>.</summary>
    public static string Format(IEnumerable<IReadOnlyList<int>> nets)
    {
        var builder = new StringBuilder();
        foreach (var net in nets)
        {
            if (builder.Length > 0)
            {
                builder.Append(';');
            }

            builder.Append(string.Join("-", net));
        }

        return builder.ToString();
    }

    /// <summary>true khi cả 2 chuỗi parse được và biểu diễn cùng 1 mạng (bỏ qua khác biệt thứ tự/định dạng).</summary>
    public static bool AreEquivalent(string? a, string? b)
    {
        var normalizedA = Normalize(a);
        var normalizedB = Normalize(b);
        return normalizedA is not null && normalizedB is not null && string.Equals(normalizedA, normalizedB, StringComparison.Ordinal);
    }

    /// <summary>
    /// So mạng đo được với mẫu chuẩn. Trả null khi 1 trong 2 chuỗi sai cú pháp (không so được).
    /// </summary>
    /// <remarks>
    /// HỞ: net mẫu mà các pin của nó rơi vào &gt;= 2 net đo khác nhau (pin đứng riêng tính là 1 net đo riêng) — hiển thị TOÀN BỘ
    /// net mẫu (vd mẫu 5-6 đo ra 5 và 6 riêng -> "5-6"). CHẬP: net đo chứa pin của &gt;= 2 net mẫu khác nhau — chia pin của net
    /// đo thành các nhóm theo net mẫu (pin không thuộc net mẫu nào = nhóm 1 pin), xếp nhóm ít pin trước rồi theo pin nhỏ nhất
    /// (khớp ví dụ spec: <c>(1-2)↔(3-4)</c> và <c>7↔(5-6)</c>).
    /// </remarks>
    public static NetlistDiff? Compare(string? goldenNets, string? measuredNets)
    {
        var golden = TryParse(goldenNets);
        var measured = TryParse(measuredNets);
        if (golden is null || measured is null)
        {
            return null;
        }

        var goldenNetOfPin = IndexByPin(golden);
        var measuredNetOfPin = IndexByPin(measured);

        // Pin nào không nằm trong net đo nào = đứng riêng => id duy nhất theo pin (âm để không đụng chỉ số net).
        int MeasuredId(int pin) => measuredNetOfPin.TryGetValue(pin, out var id) ? id : -pin;
        int GoldenId(int pin) => goldenNetOfPin.TryGetValue(pin, out var id) ? id : -pin;

        var opens = new List<IReadOnlyList<int>>();
        foreach (var goldenNet in golden)
        {
            if (goldenNet.Select(MeasuredId).Distinct().Count() > 1)
            {
                opens.Add(goldenNet);
            }
        }

        var shorts = new List<IReadOnlyList<IReadOnlyList<int>>>();
        foreach (var measuredNet in measured)
        {
            var groups = measuredNet
                .GroupBy(GoldenId)
                .Select(g => (IReadOnlyList<int>)g.OrderBy(p => p).ToList())
                .OrderBy(g => g.Count)
                .ThenBy(g => g[0])
                .ToList();

            if (groups.Count > 1)
            {
                shorts.Add(groups);
            }
        }

        return new NetlistDiff(opens, shorts);
    }

    private static Dictionary<int, int> IndexByPin(IReadOnlyList<IReadOnlyList<int>> nets)
    {
        var map = new Dictionary<int, int>();
        for (var i = 0; i < nets.Count; i++)
        {
            foreach (var pin in nets[i])
            {
                map[pin] = i;
            }
        }

        return map;
    }

    // Gộp các net chung pin (union-find đơn giản), sắp xếp, bỏ net < 2 pin.
    private static IReadOnlyList<IReadOnlyList<int>> Canonicalize(List<List<int>> raw)
    {
        var parent = new Dictionary<int, int>();

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        foreach (var net in raw)
        {
            foreach (var pin in net)
            {
                parent.TryAdd(pin, pin);
            }

            for (var i = 1; i < net.Count; i++)
            {
                var rootA = Find(net[0]);
                var rootB = Find(net[i]);
                if (rootA != rootB)
                {
                    parent[rootB] = rootA;
                }
            }
        }

        return parent.Keys
            .GroupBy(Find)
            .Select(g => (IReadOnlyList<int>)g.OrderBy(p => p).ToList())
            .Where(g => g.Count >= 2)
            .OrderBy(g => g[0])
            .ToList();
    }
}
