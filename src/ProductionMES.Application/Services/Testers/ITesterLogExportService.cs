namespace ProductionMES.Application.Services.Testers;

/// <summary>File Excel log thông điện: nội dung + tên file gợi ý.</summary>
public sealed record TesterLogExportResult(byte[] Content, string FileName);

/// <summary>Loại file xuất log thông điện (18/12/2026).</summary>
public enum TesterLogExportVariant
{
    /// <summary>File nội bộ — đủ cột, kể cả Measured Nets / Defect / Reference Nets / First Seen (bố cục file US-36 ban đầu).</summary>
    Internal,

    /// <summary>File gửi khách — bỏ 4 cột Measured Nets / Defect / Reference Nets / First Seen và phần giải thích liên quan ở sheet Legend.</summary>
    Customer,
}

/// <summary>
/// US-36: xuất file Excel (tiếng Anh) log thông điện theo Lot — bản nội bộ hoặc bản gửi Phòng chất lượng khách hàng (SELIM); chỉ dòng
/// OK/NG, không gồm REJECTED, không có lượt Bypass (không nằm trong log thông điện).
/// </summary>
public interface ITesterLogExportService
{
    /// <summary>
    /// Xuất file gồm 3 sheet: <c>Summary</c> (đếm theo lượt từng Model/Lot/Rev), <c>Test Log</c> (mỗi lượt 1 dòng, sắp theo thời điểm bắt đầu)
    /// và <c>Legend</c>. Không chọn Lot thì bắt buộc đủ khoảng ngày (<paramref name="from"/> và <paramref name="to"/>) — thiếu thì <c>BusinessRuleException</c>.
    /// </summary>
    Task<TesterLogExportResult> ExportAsync(
        IReadOnlyList<string> lots, DateTime? from, DateTime? to,
        TesterLogExportVariant variant = TesterLogExportVariant.Internal, CancellationToken cancellationToken = default);
}
