namespace ProductionMES.Application.DTOs.WorkStations;

/// <summary>Request cập nhật 1 trạm làm việc đã tồn tại. Đổi trạng thái hoạt động dùng endpoint riêng.</summary>
public class UpdateWorkStationRequest
{
    public string Name { get; set; } = string.Empty;

    public int LineId { get; set; }

    public int StageId { get; set; }

    public bool UseArduino { get; set; }

    /// <summary>US-33 AC1: lần thông điện (chỉ lưu khi <see cref="UseArduino"/> = true, ngược lại luôn Lần 1). Mặc định Lần 1.</summary>
    public ProductionMES.Domain.Enums.TesterRound TesterRound { get; set; } = ProductionMES.Domain.Enums.TesterRound.First;

    public string? ComPort { get; set; }

    public int? BaudRate { get; set; }

    public string? CommandProtocol { get; set; }
}
