namespace ProductionMES.Domain.Entities;

/// <summary>
/// Mẫu chuẩn (golden) của máy thông điện, lưu 1 lần cho mỗi mã GM, dùng chung mọi trạm (US-34 AC3). Dùng để tính lỗi
/// HỞ/CHẬP của dòng log (<see cref="TesterTestLog.DefectText"/>) và cảnh báo NETS_MISMATCH.
/// </summary>
/// <remarks>Không dùng khoá ngoại ở DB (CLAUDE.md). <see cref="GoldenCrc"/> unique.</remarks>
public class TesterGoldenSample
{
    public int Id { get; set; }

    /// <summary>GM — CRC-16 của ma trận mẫu trên máy, 4 ký tự hex (viết hoa). Unique.</summary>
    public string GoldenCrc { get; set; } = string.Empty;

    /// <summary>Số pin của mẫu (<c>PINS</c> trong <c>#GOLDEN</c>).</summary>
    public int Pins { get; set; }

    /// <summary><c>NETS</c> của mẫu, dạng chuẩn hóa (spec-firmware-app-link.md mục 4.5); rỗng nếu không pin nào thông nhau.</summary>
    public string Nets { get; set; } = string.Empty;

    /// <summary>Lần đầu thấy mẫu này — giờ local server (API-Conventions.md mục 10), tên giữ "...AtUtc" theo quy ước đã chốt.</summary>
    public DateTime FirstSeenAtUtc { get; set; }

    /// <summary>BOOT của máy lúc lần đầu thấy mẫu (nếu trạm gửi).</summary>
    public string? FirstSeenBootId { get; set; }

    /// <summary>Firmware (<c>FW</c> trong HELLO) lúc lần đầu thấy mẫu.</summary>
    public string? FirmwareVersion { get; set; }

    /// <summary>Trạm đầu tiên gửi mẫu lên.</summary>
    public int? FirstSeenWorkStationId { get; set; }
}
