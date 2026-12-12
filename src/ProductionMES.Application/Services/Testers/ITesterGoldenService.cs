using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Xác nhận mẫu chuẩn trên máy thông điện khi áp dụng kế hoạch (US-35).</summary>
public interface ITesterGoldenService
{
    /// <summary>
    /// AC1/AC4: lưu 1 lần xác nhận cho (trạm, kế hoạch Running) — chỉ trạm có máy, phải có kế hoạch Running, GM khác <c>0000</c>
    /// (máy chưa có mẫu thì không cho lưu). Người xác nhận lấy từ phiên đăng nhập Tổ trưởng của lần này.
    /// </summary>
    Task<TesterGoldenConfirmationStateDto> ConfirmAsync(
        int workStationId, string goldenCrc, int userId, string userName, CancellationToken cancellationToken = default);

    /// <summary>AC2-AC4: xác nhận còn hiệu lực của trạm cho kế hoạch đang Running (lưu sau lần Áp dụng gần nhất).</summary>
    Task<TesterGoldenConfirmationStateDto> GetStateAsync(int workStationId, CancellationToken cancellationToken = default);
}
