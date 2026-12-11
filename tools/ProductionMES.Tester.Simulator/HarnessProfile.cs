using System.Text.Json;

namespace ProductionMES.Tester.Simulator;

/// <summary>
/// Cấu hình mẫu dây cho simulator, nạp từ file JSON (tham số <c>--profile</c>). Giúp giả lập máy 32/48/64P với mẫu chuẩn có
/// nhiều mối dập chung (net 3+ pin) và các ca lỗi định sẵn, thay cho mẫu 16P cố định "1-2;3-4;5-6;7-8".
/// Ví dụ: <c>tools/ProductionMES.Tester.Simulator/profiles/harness-64p.json</c>.
/// </summary>
public sealed class HarnessProfile
{
    public string Name { get; set; } = string.Empty;

    public string FirmwareVersion { get; set; } = "1.5.0";

    public int Pins { get; set; } = 64;

    /// <summary>GM của mẫu chuẩn (4 ký tự hex). Trên máy thật là CRC-16 do firmware tính; ở đây chỉ là định danh.</summary>
    public string GoldenGm { get; set; } = string.Empty;

    public string GoldenNets { get; set; } = string.Empty;

    /// <summary>Mẫu mới dùng cho phím <c>l</c> (Learn + Lưu). null = giữ hành vi mặc định của simulator.</summary>
    public LearnSample? Learn { get; set; }

    /// <summary>Ca lỗi NG định sẵn, chọn bằng phím <c>1</c>..<c>9</c> (phím <c>f</c> = lần lượt từng ca).</summary>
    public List<FaultCase> Faults { get; set; } = new();

    public static HarnessProfile Load(string path)
    {
        var json = File.ReadAllText(path);
        var profile = JsonSerializer.Deserialize<HarnessProfile>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });
        if (profile is null || string.IsNullOrWhiteSpace(profile.GoldenGm) || string.IsNullOrWhiteSpace(profile.GoldenNets))
        {
            throw new InvalidDataException($"Profile {path} thiếu goldenGm/goldenNets.");
        }

        return profile;
    }

    public sealed class LearnSample
    {
        public string Gm { get; set; } = string.Empty;

        public string Nets { get; set; } = string.Empty;
    }

    public sealed class FaultCase
    {
        public string Id { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        /// <summary>NETS đo được (dạng chuẩn hóa spec 4.5) gửi trong <c>#RESULT,R=NG</c>.</summary>
        public string Nets { get; set; } = string.Empty;

        /// <summary>Lỗi App phải hiển thị (tham khảo, simulator không dùng).</summary>
        public string ExpectedDefect { get; set; } = string.Empty;
    }
}
