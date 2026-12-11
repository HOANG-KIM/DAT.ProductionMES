namespace ProductionMES.Application.DTOs.ProductionPlanStages;

/// <summary>Body (tuỳ chọn) của <c>POST .../apply</c> — US-29/AC9.</summary>
public class ApplyProductionPlanStageRequest
{
    /// <summary>
    /// Template tem QR (thư viện chung) chọn cho công đoạn có trạm thông điện. Bắt buộc lần áp dụng đầu nếu công đoạn có
    /// trạm <c>UseArduino</c>; các lần sau (Tạm dừng -> Áp dụng lại) để trống thì giữ lựa chọn đã lưu trên server.
    /// </summary>
    public int? TesterLabelTemplateId { get; set; }
}
