using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Application.Services.Testers;

/// <summary>QC xác nhận sợi đầu tiên của kế hoạch tại Thông điện 1 và lưu làm hàng mẫu (US-46).</summary>
public interface IFirstArticleService
{
    /// <summary>Trạng thái hàng mẫu của kế hoạch đang Running tại trạm.</summary>
    Task<FirstArticleStateDto> GetStateAsync(int workStationId, CancellationToken cancellationToken = default);

    /// <summary>QC (Tổ trưởng) xác nhận sợi đầu tiên OK — trạm vẫn khóa tới khi quét đúng tem. Gọi lại khi đã xác nhận: trả trạng thái hiện tại.</summary>
    Task<FirstArticleStateDto> ConfirmOkAsync(
        int workStationId, string tagCode, int userId, string userName, CancellationToken cancellationToken = default);

    /// <summary>QC kiểm tra NG — không cần đăng nhập/lý do; chỉ ghi thời điểm + số lần. Phải thông điện lại.</summary>
    Task<FirstArticleStateDto> MarkNgAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default);

    /// <summary>Quét đúng tem sau khi QC xác nhận: lưu hàng mẫu (không tạo <see cref="Scan"/>), ghi log thông điện đánh dấu hàng mẫu. Idempotent.</summary>
    Task<FirstArticleStateDto> SaveSampleAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default);

    /// <summary>Lý do từ chối nếu mã là tem hàng mẫu (đang chờ hoặc đã lưu); null nếu không phải.</summary>
    Task<string?> GetSampleRejectionAsync(string tagCode, CancellationToken cancellationToken = default);

    /// <summary>Chặn lưu sản xuất tại Thông điện 1 khi kế hoạch chưa lưu xong hàng mẫu.</summary>
    Task EnsureProductionAllowedAsync(WorkStation station, int productionPlanId, CancellationToken cancellationToken = default);
}
