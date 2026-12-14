namespace ProductionMES.Application.DTOs.ProductionPlanStages;

/// <summary>Body (tuỳ chọn) của <c>POST .../apply</c> — US-29/AC9.</summary>
public class ApplyProductionPlanStageRequest
{
    /// <summary>
    /// Template tem QR (thư viện chung) chọn cho công đoạn có trạm thông điện. Bắt buộc lần áp dụng đầu nếu công đoạn có
    /// trạm <c>UseArduino</c>; các lần sau (Tạm dừng -> Áp dụng lại) để trống thì giữ lựa chọn đã lưu trên server.
    /// </summary>
    public int? TesterLabelTemplateId { get; set; }

    /// <summary>
    /// US-05b AC6 (14/12/2026): true = nếu (Line, Công đoạn) đang có kế hoạch KHÁC Running thì tự chuyển kế hoạch đó sang
    /// Paused và chạy kế hoạch này, lưu cùng 1 lần. Client chỉ gửi true sau khi Tổ trưởng đã xác nhận. Tài khoản phải có cả
    /// quyền Tạm dừng (kiểm ở Controller). false/không gửi (client cũ) = giữ hành vi cũ: từ chối, phải Tạm dừng trước.
    /// </summary>
    public bool PauseCurrentRunning { get; set; }
}
