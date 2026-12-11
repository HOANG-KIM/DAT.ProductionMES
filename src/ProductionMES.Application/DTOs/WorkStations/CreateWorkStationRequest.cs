namespace ProductionMES.Application.DTOs.WorkStations;

/// <summary>Request tạo mới 1 trạm làm việc, gắn đúng 1 Line và 1 công đoạn (AC1).</summary>
public class CreateWorkStationRequest
{
    public string Name { get; set; } = string.Empty;

    public int LineId { get; set; }

    public int StageId { get; set; }

    /// <summary>"Trạm có máy thông điện" (US-11). Cấu hình COM nay ở appsettings.json cục bộ tại trạm — không còn bắt buộc ComPort/BaudRate/CommandProtocol (AC12).</summary>
    public bool UseArduino { get; set; }

    /// <summary>US-33 AC1: lần thông điện (chỉ lưu khi <see cref="UseArduino"/> = true, ngược lại luôn Lần 1). Mặc định Lần 1.</summary>
    public ProductionMES.Domain.Enums.TesterRound TesterRound { get; set; } = ProductionMES.Domain.Enums.TesterRound.First;

    /// <summary>Không còn dùng để kết nối (US-11 AC12) — giữ để tương thích.</summary>
    public string? ComPort { get; set; }

    public int? BaudRate { get; set; }

    public string? CommandProtocol { get; set; }
}
