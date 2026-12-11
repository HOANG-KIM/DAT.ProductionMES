using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>
/// Log thông điện + mẫu chuẩn của máy thông điện (US-34): trạm gửi mẫu chuẩn và log NG/REJECTED; Admin/Tổ trưởng/Ban quản lý
/// tra cứu. Dòng log OK do <c>ScanService</c> ghi cùng giao dịch với <c>Scan</c>, không qua service này.
/// </summary>
public interface ITesterLogService
{
    /// <summary>US-34 AC3: lưu mẫu chuẩn nếu GM chưa có (mỗi GM đúng 1 lần, dùng chung mọi trạm). GM đã có thì giữ bản cũ, không lỗi.</summary>
    Task SaveGoldenAsync(int workStationId, SaveTesterGoldenRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-34 AC1/AC2/AC4/AC5: ghi 1 dòng log NG/REJECTED — snapshot kế hoạch đang Running + nhân viên, tự tính lỗi HỞ/CHẬP (NG)
    /// từ mẫu trong DB. Idempotent theo (trạm, BootId, Seq). Không có kế hoạch Running -> <c>BusinessRuleException</c>, không ghi.
    /// </summary>
    Task<TesterTestLogDto> RecordTestLogAsync(int workStationId, RecordTesterTestLogRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-37 AC6: Tổ trưởng "Bỏ qua quét tem NG" ở trạm Lần 2 — ghi dòng NG KHÔNG tem, lý do <c>SkippedBySupervisor</c>, kèm người duyệt
    /// (lấy từ claim, không tin body). Idempotent theo (trạm, BootId, Seq): đã có dòng thì giữ nguyên (AC8).
    /// </summary>
    Task<TesterTestLogDto> RecordNgSkippedAsync(
        int workStationId, RecordTesterTestLogRequest request, int approvedByUserId, string approvedByUserName, CancellationToken cancellationToken = default);

    /// <summary>US-37 AC8: đã có dòng log cho (trạm, BootId, Seq) chưa — trạm dùng để không mở lại popup cho NG đã xử lý.</summary>
    Task<TesterTestLogLookupDto> LookupAsync(int workStationId, string bootId, int seq, CancellationToken cancellationToken = default);

    /// <summary>US-34 AC6: danh sách log (lọc + phân trang), mới nhất trước.</summary>
    Task<PagedResult<TesterTestLogDto>> GetPagedAsync(TesterTestLogQuery query, CancellationToken cancellationToken = default);

    /// <summary>US-34 AC6: chi tiết 1 dòng, kèm NETS mẫu chuẩn để đặt cạnh NETS đo được.</summary>
    Task<TesterTestLogDetailDto> GetDetailAsync(int id, CancellationToken cancellationToken = default);
}
