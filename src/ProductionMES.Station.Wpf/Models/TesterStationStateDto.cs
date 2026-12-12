namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror JSON của <c>TesterStationStateDto</c> phía backend (US-11) — <c>GET api/v1/tester/station-state</c>.</summary>
public class TesterStationStateDto
{
    public int WorkStationId { get; set; }

    /// <summary>"Trạm có máy thông điện" (Admin đặt).</summary>
    public bool UseArduino { get; set; }

    /// <summary>Công tắc runtime "Đang sử dụng máy thông điện" — mặc định BẬT.</summary>
    public bool TesterEnabled { get; set; }

    /// <summary>US-33: lần thông điện của trạm — "First" (in tem) hoặc "Second" (quét tem có sẵn). JSON dạng chuỗi.</summary>
    public string TesterRound { get; set; } = "First";
}
