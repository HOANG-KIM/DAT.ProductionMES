namespace ProductionMES.Application.Services.Testers;

/// <summary>File Excel log thông điện gửi khách: nội dung + tên file gợi ý.</summary>
public sealed record TesterLogExportResult(byte[] Content, string FileName);

/// <summary>
/// US-36: xuất file Excel (tiếng Anh) log thông điện theo Lot gửi Phòng chất lượng khách hàng (SELIM) — chỉ dòng OK/NG, không gồm
/// REJECTED, không có lượt Bypass (không nằm trong log thông điện).
/// </summary>
public interface ITesterLogExportService
{
    /// <summary>
    /// Xuất file gồm 2 sheet: <c>Summary</c> (đếm theo lượt từng Model/Lot/Rev) và <c>Test Log</c> (mỗi lượt 1 dòng, sắp theo thời điểm bắt đầu).
    /// Không chọn Lot thì bắt buộc đủ khoảng ngày (<paramref name="from"/> và <paramref name="to"/>) — thiếu thì <c>BusinessRuleException</c>.
    /// </summary>
    Task<TesterLogExportResult> ExportAsync(IReadOnlyList<string> lots, DateTime? from, DateTime? to, CancellationToken cancellationToken = default);
}
