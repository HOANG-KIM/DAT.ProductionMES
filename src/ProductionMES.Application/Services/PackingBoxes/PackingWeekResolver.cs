using System.Globalization;
using System.Text.RegularExpressions;

namespace ProductionMES.Application.Services.PackingBoxes;

/// <summary>
/// Quy tắc DUY NHẤT tính "Week" của tem thùng (token <c>{{Week}}</c> và xem trước ở trang In lại tem thùng) — chốt 22/12/2026:
/// Week là tuần của KẾ HOẠCH, nằm sẵn trong mã Lot (<c>POSK2651-xxxx</c> = năm 26, tuần 51), không phải tuần đóng thùng, vì
/// Lot có thể chạy lấn sang hoặc dời hẳn sang tuần sau.
/// </summary>
public static class PackingWeekResolver
{
    // Chữ + 2 số năm + 2 số tuần (01-53) + "-". [0-9] thay vì \d để không nhận chữ số Unicode khác.
    private static readonly Regex LotWeekPattern =
        new("^[A-Za-z]+[0-9]{2}(?<week>0[1-9]|[1-4][0-9]|5[0-3])-", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Tuần theo mã Lot; Lot không đúng định dạng thì dùng tuần ISO 8601 của ngày đóng thùng.</summary>
    public static int Resolve(string? lot, DateTime packedAtLocal)
    {
        var match = LotWeekPattern.Match(lot?.Trim() ?? string.Empty);
        return match.Success
            ? int.Parse(match.Groups["week"].Value, CultureInfo.InvariantCulture)
            : ISOWeek.GetWeekOfYear(packedAtLocal);
    }
}
