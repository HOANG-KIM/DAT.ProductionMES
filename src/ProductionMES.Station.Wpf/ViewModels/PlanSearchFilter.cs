using System.Globalization;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// US-40: lọc nhanh danh sách kế hoạch theo ô tìm kiếm (Khách hàng / Model / Lot) — dùng chung cho tab "Cài đặt
/// kế hoạch" và "Chọn kế hoạch". Lọc ngay trên client vì danh sách đã nạp đủ; không phân biệt hoa/thường và
/// bỏ qua dấu thanh tiếng Việt (gõ "samsung" khớp "SAMSUNG", gõ "hai" khớp "Hải"). Lưu ý: "Đ/đ" là chữ cái
/// riêng, không phải "D" có dấu, nên gõ "d" KHÔNG khớp "Đ".
/// </summary>
public static class PlanSearchFilter
{
    private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;

    /// <summary>Ô trống = khớp tất cả; ngược lại khớp khi chuỗi tìm (đã trim) nằm trong ít nhất 1 trường.</summary>
    public static bool Matches(string? searchText, params string?[] fields)
    {
        var term = searchText?.Trim();
        if (string.IsNullOrEmpty(term))
        {
            return true;
        }

        return fields.Any(f => !string.IsNullOrEmpty(f)
            && Compare.IndexOf(f, term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }
}
