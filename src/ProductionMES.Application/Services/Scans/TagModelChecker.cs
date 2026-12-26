using ProductionMES.Application.Services.Testers;

namespace ProductionMES.Application.Services.Scans;

/// <summary>
/// US-47: đối chiếu Model nằm trong mã tem SELIM với Model của kế hoạch đang chạy. Hàm thuần, không phụ thuộc DB.
/// </summary>
/// <remarks>
/// Mã tem SELIM = <c>LQ</c> + mã sản phẩm (Model bỏ dấu <c>-</c>) + <c>SK86</c> + ... (xem <see cref="TesterTagCodeBuilder"/>).
/// Tem không bắt đầu bằng <c>LQ</c> (khách khác) không mang Model theo quy ước này nên được bỏ qua, không chặn.
/// </remarks>
public static class TagModelChecker
{
    private const string SelimPrefix = "LQ";
    private const string SelimSupplierCode = "SK86";

    /// <summary>Lý do từ chối nếu tem thuộc Model khác; <c>null</c> nếu đúng Model hoặc không thuộc phạm vi kiểm tra.</summary>
    public static string? GetMismatchReason(string tagCode, string planModel)
    {
        var tag = tagCode.Trim();
        var expected = TesterTagCodeBuilder.ToProductCode(planModel);
        if (expected.Length == 0 || !tag.StartsWith(SelimPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var body = tag[SelimPrefix.Length..].Split('/')[0];
        var supplierIndex = body.IndexOf(SelimSupplierCode, StringComparison.OrdinalIgnoreCase);

        // Có mã NCC -> tách được đúng mã sản phẩm, so khớp tuyệt đối (DA96-01489 không được nhận tem của DA96-01489A).
        // Không có (mã NCC trong cấu hình tem đã đổi) -> chỉ so phần đầu, tránh từ chối nhầm cả Lot.
        var isMatch = supplierIndex > 0
            ? body[..supplierIndex].Equals(expected, StringComparison.OrdinalIgnoreCase)
            : body.StartsWith(expected, StringComparison.OrdinalIgnoreCase);
        if (isMatch)
        {
            return null;
        }

        var tagModel = supplierIndex > 0 ? body[..supplierIndex] : body[..Math.Min(body.Length, expected.Length)];
        return $"SAI MODEL: tem của {(tagModel.Length == 0 ? "Model không xác định" : tagModel)}, đang chạy {planModel.Trim()}";
    }
}
