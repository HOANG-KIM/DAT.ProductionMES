using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>
/// US-44: xoá dòng log thông điện (kèm Scan liên kết) có quyền + lý do, chép snapshot sang bảng lưu trữ; xem lịch sử xoá.
/// </summary>
public interface ITesterLogDeletionService
{
    /// <summary>
    /// AC3-AC9, AC11: xoá các dòng log (+ <c>Scan</c> liên kết) trong 1 giao dịch, all-or-nothing. Dòng không tồn tại -> <c>EntityNotFoundException</c>;
    /// vi phạm thứ tự công đoạn / đã vào thùng / lý do trống -> <c>BusinessRuleException</c>. Người xoá lấy từ claim, không tin body.
    /// </summary>
    Task<DeleteTesterLogsResultDto> DeleteAsync(DeleteTesterLogsRequest request, int deletedByUserId, string deletedByUserName, CancellationToken cancellationToken = default);

    /// <summary>AC15: lịch sử xoá (lọc + phân trang), mới nhất trước.</summary>
    Task<PagedResult<TesterLogDeletionDto>> GetPagedAsync(TesterLogDeletionQuery query, CancellationToken cancellationToken = default);

    /// <summary>AC15: chi tiết 1 bản lưu trữ, kèm snapshot JSON.</summary>
    Task<TesterLogDeletionDetailDto> GetDetailAsync(int id, CancellationToken cancellationToken = default);
}
