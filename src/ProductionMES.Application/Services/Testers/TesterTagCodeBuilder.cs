using System.Globalization;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.Testers;

/// <summary>
/// Sinh chuỗi mã QR SELIM (US-29/AC1-AC4) theo <c>Documents/QR_template_SELIM_tieng_Viet.md</c>. Hàm thuần, không
/// phụ thuộc DB — số thứ tự do <c>ILotTagSequenceGenerator</c> cấp riêng.
/// </summary>
public static class TesterTagCodeBuilder
{
    private const string TimeFormat = "yyyyMMddHHmmss";

    /// <summary>
    /// Bảng mã năm: A = năm gốc (mặc định 2015), đếm liền đủ 26 chữ cái -> J = 2024, K = 2025, L = 2026, M = 2027, N = 2028,
    /// O = 2029. Khớp US-29/AC3 và ví dụ mẫu SELIM (03/03/2026 -> <c>L33</c>). Đổi 05/11/2026 từ "A = 2016, bỏ chữ I" cho dễ
    /// hiểu — kết quả giống hệt cho mọi năm từ 2024 (US-29 quyết định 17).
    /// </summary>
    private const string YearAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    /// <summary>
    /// Ghép: Ngành hàng + Mã sản phẩm + Mã NCC + Mã ngày + Số thứ tự + Phân loại + Nơi sản xuất + Mã Line + Số hiệu thiết
    /// bị + Số hạng mục + "/" + Bắt đầu + "/" + Kết thúc + "/" + Mã hạng mục-Giá trị đo-Giới hạn trên-Giới hạn dưới + "/" +
    /// Rework + "/".
    /// </summary>
    public static string Build(
        QrLabelSettings settings, string lineCode, string equipmentNo, string model,
        DateTime testStartedAt, DateTime testEndedAt, int sequenceNumber)
    {
        return string.Concat(
            settings.IndustryCode,
            ToProductCode(model),
            settings.SupplierCode,
            ToDateCode(testEndedAt, settings.YearCodeBaseYear),
            FormatSequence(sequenceNumber),
            settings.ClassificationCode,
            settings.ProductionPlaceCode,
            lineCode,
            equipmentNo,
            settings.ItemCount,
            "/",
            testStartedAt.ToString(TimeFormat, CultureInfo.InvariantCulture),
            "/",
            testEndedAt.ToString(TimeFormat, CultureInfo.InvariantCulture),
            "/",
            settings.InspectionItemCode, "-", settings.MeasuredValue, "-", settings.UpperLimit, "-", settings.LowerLimit,
            "/",
            settings.ReworkHistory,
            "/");
    }

    /// <summary>AC2: Mã sản phẩm = Model bỏ dấu <c>-</c> và khoảng trắng đầu/cuối. Vd <c>DA96-01506C</c> -> <c>DA9601506C</c>.</summary>
    public static string ToProductCode(string model) => model.Trim().Replace("-", string.Empty, StringComparison.Ordinal);

    /// <summary>
    /// US-32 AC5: chữ Model in trên tem = mã sản phẩm + Revision ghép LIỀN, không dấu phân cách. Vd <c>DA96-01506C</c> + <c>B</c>
    /// -> <c>DA9601506CB</c>. Revision trống (tem cấp trước US-32) -> chỉ mã sản phẩm như cũ. CHỈ dùng cho chữ in trên tem —
    /// nội dung QR (<see cref="Build"/>) KHÔNG chứa Revision.
    /// </summary>
    public static string ToLabelModelText(string model, string? revision) => ToProductCode(model) + (revision?.Trim() ?? string.Empty);

    /// <summary>AC4: tối thiểu 4 chữ số (<c>0001</c>); vượt 9999 in đúng số thật (<c>10000</c>).</summary>
    public static string FormatSequence(int sequenceNumber) => sequenceNumber.ToString("D4", CultureInfo.InvariantCulture);

    /// <summary>
    /// AC3: mã ngày theo NGÀY DƯƠNG LỊCH của thời điểm kết thúc. Năm: chữ thứ (năm − baseYear) của <see cref="YearAlphabet"/> (A = 2015 ... L = 2026);
    /// tháng 1-9, A = 10, B = 11, C = 12; ngày 1-9, A = 10 ... V = 31. Vd 03/03/2026 -> <c>L33</c>.
    /// </summary>
    public static string ToDateCode(DateTime endedAt, int baseYear)
    {
        var yearIndex = endedAt.Year - baseYear;
        if (yearIndex < 0 || yearIndex >= YearAlphabet.Length)
        {
            throw new BusinessRuleException(
                $"Năm {endedAt.Year} nằm ngoài bảng mã năm (bắt đầu từ năm {baseYear} = A, tối đa 26 năm) — kiểm tra lại cấu hình tem QR.");
        }

        return string.Concat(
            YearAlphabet[yearIndex],
            ToBase32Digit(endedAt.Month),
            ToBase32Digit(endedAt.Day));
    }

    private static char ToBase32Digit(int value) => value <= 9 ? (char)('0' + value) : (char)('A' + (value - 10));
}
