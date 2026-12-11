namespace ProductionMES.Domain.Entities;

/// <summary>
/// Hằng số chung của mã QR SELIM cho mọi Model (US-29/AC2, màn hình "Cấu hình tem QR"). Bảng chỉ có 1 dòng; chưa có
/// dòng nào thì Service dùng giá trị mặc định theo mẫu <c>QR_template_SELIM_tieng_Viet.md</c>.
/// </summary>
public class QrLabelSettings
{
    public int Id { get; set; }

    /// <summary>Mã ngành hàng (LQ: Harness).</summary>
    public string IndustryCode { get; set; } = "LQ";

    /// <summary>Mã nhà cung cấp.</summary>
    public string SupplierCode { get; set; } = "SK86";

    /// <summary>CODE phân loại.</summary>
    public string ClassificationCode { get; set; } = "QR";

    /// <summary>Nơi sản xuất (quốc gia).</summary>
    public string ProductionPlaceCode { get; set; } = "IN";

    /// <summary>Số hạng mục kiểm tra.</summary>
    public string ItemCount { get; set; } = "01";

    /// <summary>Mã hạng mục kiểm tra.</summary>
    public string InspectionItemCode { get; set; } = "A165";

    /// <summary>Giá trị đo cố định (không phải số đo thật).</summary>
    public string MeasuredValue { get; set; } = "00001";

    public string UpperLimit { get; set; } = "00005";

    public string LowerLimit { get; set; } = "00001";

    /// <summary>Lịch sử rework — luôn là hằng số (AC2).</summary>
    public string ReworkHistory { get; set; } = "0000000000";

    /// <summary>Năm ứng với ký tự <c>A</c> của mã năm, đếm liền đủ 26 chữ cái (AC3: A = 2015 -> L = 2026).</summary>
    public int YearCodeBaseYear { get; set; } = 2015;

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}
