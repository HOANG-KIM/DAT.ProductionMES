using System.IO;
using System.Text.Json;
using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>
/// US-45/AC8: nhớ cục bộ lệch in đã dùng ở trang "In lại tem QR" theo (máy in, khổ giấy) — tách khỏi "Canh tem QR" trên server để in lại ở
/// trạm khác không ảnh hưởng tem in tự động. Lỗi đọc/ghi file chỉ làm mất giá trị nhớ, không chặn in.
/// </summary>
public interface IReprintCalibrationStore
{
    TesterLabelCalibrationDto? Get(string printerName, string paperName);

    void Save(string printerName, string paperName, decimal offsetXMm, decimal offsetYMm, bool rotate180);
}

/// <inheritdoc cref="IReprintCalibrationStore"/>
public class ReprintCalibrationStore : IReprintCalibrationStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProductionMES", "reprint-qr-calibration.json");

    public TesterLabelCalibrationDto? Get(string printerName, string paperName)
        => Load().TryGetValue(Key(printerName, paperName), out var value) ? value : null;

    public void Save(string printerName, string paperName, decimal offsetXMm, decimal offsetYMm, bool rotate180)
    {
        var all = Load();
        all[Key(printerName, paperName)] = new TesterLabelCalibrationDto { OffsetXMm = offsetXMm, OffsetYMm = offsetYMm, Rotate180 = rotate180 };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(all));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string Key(string printerName, string paperName) => $"{printerName}|{paperName}";

    private static Dictionary<string, TesterLabelCalibrationDto> Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, TesterLabelCalibrationDto>>(File.ReadAllText(FilePath)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }
}
