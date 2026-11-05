using QRCoder;

namespace ProductionMES.Application.Services.PackingBoxes;

/// <summary>
/// Tham số sinh ảnh QR cho template Excel. <see cref="Packing"/> (US-28, mặc định, KHÔNG đổi): ECC M, ép UTF-8, có viền trắng 4 ô.
/// <see cref="Tester"/> (US-31/AC5): ECC L, KHÔNG ép UTF-8 (QRCoder tự chọn chế độ chữ-số cho chuỗi SELIM, chuỗi có ký tự
/// ngoài bộ thì rơi về byte), KHÔNG vẽ viền trắng trong ảnh — tổ hợp đã quét được trên BIXOLON SLP-TX403.
/// </summary>
public sealed record QrImageOptions(QRCodeGenerator.ECCLevel Ecc, bool ForceUtf8, bool DrawQuietZones)
{
    public static QrImageOptions Packing { get; } = new(QRCodeGenerator.ECCLevel.M, true, true);

    public static QrImageOptions Tester { get; } = new(QRCodeGenerator.ECCLevel.L, false, false);
}
