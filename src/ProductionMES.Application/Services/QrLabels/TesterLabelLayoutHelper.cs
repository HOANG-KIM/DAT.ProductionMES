using System.Text.Json;
using System.Text.Json.Serialization;
using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.QrLabels;

/// <summary>Dữ liệu mẫu dùng cho xem trước / "In thử" tem thiết kế (US-31/AC2, AC6).</summary>
public static class TesterLabelSamples
{
    public const string Model = "DA9601506C";

    /// <summary>US-32 AC7: Revision mẫu cho "In thử" — chữ Model in thử = <see cref="Model"/> + Revision ghép liền.</summary>
    public const string Revision = "B";

    /// <summary>Chữ Model in trên tem thử (Model + Revision ghép liền, cùng quy tắc tem thật). QR mẫu KHÔNG đổi.</summary>
    public const string ModelText = Model + Revision;

    public const string QrCode = "LQDA9601506CSK86L330131QRINLPF113001/20260303013345/20260303013423/A165-00001-00005-00001/0000000000/";
}

/// <summary>
/// Kiểm tra, (de)serialize và tạo bố cục mặc định cho template tem loại Thiết kế (US-31/AC2). Bố cục lưu dạng danh sách phần tử
/// để sau này thêm phần tử/kéo-thả mà không đổi cấu trúc; bản này bắt buộc đúng 3 phần tử (chữ cố định, Model, QR).
/// </summary>
public static class TesterLabelLayoutHelper
{
    public const string DefaultStaticText = "SELIM ELEC.";

    public const string DefaultFontFamily = "Tahoma";

    private static readonly int[] AllowedRotations = { 0, 90, 180, 270 };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static TesterLabelLayoutDto CreateDefault() => new()
    {
        Elements = new List<TesterLabelElementDto>
        {
            new() { Kind = TesterLabelElementKind.StaticText, XMm = 1m, YMm = 1m, Rotation = 0, FontFamily = DefaultFontFamily, FontSizePt = 6m, Bold = true, Text = DefaultStaticText },
            new() { Kind = TesterLabelElementKind.Model, XMm = 1m, YMm = 6m, Rotation = 0, FontFamily = DefaultFontFamily, FontSizePt = 7m, Bold = false },
            new() { Kind = TesterLabelElementKind.QrCode, XMm = 44m, YMm = 1.5m, Rotation = 0, SizeMm = 12m },
        },
    };

    public static string Serialize(TesterLabelLayoutDto layout) => JsonSerializer.Serialize(layout, JsonOptions);

    public static TesterLabelLayoutDto? Deserialize(string? json)
        => string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<TesterLabelLayoutDto>(json, JsonOptions);

    /// <summary>Kiểm tra khổ tem + bố cục; ném <see cref="BusinessRuleException"/> (tiếng Việt) khi sai. Cảnh báo tràn/chồng/QR nhỏ KHÔNG chặn (làm ở màn hình thiết kế).</summary>
    public static void Validate(string name, decimal widthMm, decimal heightMm, TesterLabelLayoutDto? layout)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BusinessRuleException("Phải nhập tên template tem.");
        }

        if (name.Trim().Length > 200)
        {
            throw new BusinessRuleException("Tên template tối đa 200 ký tự.");
        }

        if (widthMm < 10m || widthMm > 200m || heightMm < 5m || heightMm > 200m)
        {
            throw new BusinessRuleException("Khổ tem không hợp lệ: rộng 10–200 mm, cao 5–200 mm.");
        }

        var elements = layout?.Elements ?? Array.Empty<TesterLabelElementDto>();
        foreach (var kind in Enum.GetValues<TesterLabelElementKind>())
        {
            var count = elements.Count(e => e.Kind == kind);
            if (count != 1)
            {
                throw new BusinessRuleException($"Bố cục phải có đúng 1 thông số {KindLabel(kind)} (hiện có {count}).");
            }
        }

        if (elements.Count != 3)
        {
            throw new BusinessRuleException("Bố cục chỉ gồm đúng 3 thông số: chữ cố định, Model, QR.");
        }

        foreach (var e in elements)
        {
            var label = KindLabel(e.Kind);
            if (!AllowedRotations.Contains(e.Rotation))
            {
                throw new BusinessRuleException($"Góc xoay của {label} chỉ được 0, 90, 180 hoặc 270.");
            }

            if (e.XMm < 0m || e.XMm > 500m || e.YMm < 0m || e.YMm > 500m)
            {
                throw new BusinessRuleException($"Vị trí X/Y của {label} phải trong khoảng 0–500 mm.");
            }

            if (e.Kind == TesterLabelElementKind.QrCode)
            {
                if (e.SizeMm is not { } size || size < 3m || size > 100m)
                {
                    throw new BusinessRuleException("Cạnh QR phải trong khoảng 3–100 mm.");
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(e.FontFamily) || e.FontFamily.Trim().Length > 100)
            {
                throw new BusinessRuleException($"Phải chọn font cho {label}.");
            }

            if (e.FontSizePt is not { } pt || pt < 1m || pt > 100m)
            {
                throw new BusinessRuleException($"Cỡ chữ của {label} phải trong khoảng 1–100 pt.");
            }

            if (e.Kind == TesterLabelElementKind.StaticText && (string.IsNullOrWhiteSpace(e.Text) || e.Text.Length > 100))
            {
                throw new BusinessRuleException("Chữ cố định không được để trống và tối đa 100 ký tự.");
            }
        }
    }

    /// <summary>Chuẩn hoá (trim) và bỏ thuộc tính không áp dụng cho từng loại phần tử trước khi lưu.</summary>
    public static TesterLabelLayoutDto Normalize(TesterLabelLayoutDto layout) => new()
    {
        Elements = layout.Elements
            .OrderBy(e => e.Kind)
            .Select(e => e.Kind == TesterLabelElementKind.QrCode
                ? new TesterLabelElementDto { Kind = e.Kind, XMm = e.XMm, YMm = e.YMm, Rotation = e.Rotation, SizeMm = e.SizeMm }
                : new TesterLabelElementDto
                {
                    Kind = e.Kind, XMm = e.XMm, YMm = e.YMm, Rotation = e.Rotation,
                    FontFamily = e.FontFamily!.Trim(), FontSizePt = e.FontSizePt, Bold = e.Bold,
                    Text = e.Kind == TesterLabelElementKind.StaticText ? e.Text!.Trim() : null,
                })
            .ToList(),
    };

    /// <summary>Snapshot (tên, trạng thái, khổ, bố cục) lưu vào lịch sử sửa (US-31/AC3).</summary>
    public static string SerializeSnapshot(string name, bool isActive, decimal widthMm, decimal heightMm, TesterLabelLayoutDto layout)
        => JsonSerializer.Serialize(new { name, isActive, labelWidthMm = widthMm, labelHeightMm = heightMm, layout }, JsonOptions);

    public static string KindLabel(TesterLabelElementKind kind) => kind switch
    {
        TesterLabelElementKind.StaticText => "chữ cố định",
        TesterLabelElementKind.Model => "Model",
        _ => "QR",
    };
}
