namespace ProductionMES.Application.Abstractions.Persistence;

/// <summary>
/// Cấp số thứ tự tem theo Lot trên toàn hệ thống, NGUYÊN TỬ (US-29/AC4) — nhiều trạm in cùng lúc không bao giờ trùng
/// số. Phải gọi bên trong <see cref="IUnitOfWork.ExecuteInTransactionAsync{T}"/> cùng lúc với việc lưu bản ghi tem để
/// số không bị bỏ trống khi lưu lỗi (số chỉ được bỏ trống khi Tổ trưởng hủy tem — AC16).
/// </summary>
public interface ILotTagSequenceGenerator
{
    /// <summary>Tăng và trả về số thứ tự kế tiếp (bắt đầu từ 1) của <paramref name="lot"/> (trim, không phân biệt hoa/thường).</summary>
    Task<int> NextAsync(string lot, CancellationToken cancellationToken = default);
}
