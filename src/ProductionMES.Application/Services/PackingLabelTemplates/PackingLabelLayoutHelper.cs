using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ProductionMES.Application.DTOs.PackingLabelTemplates;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.PackingLabelTemplates;

/// <summary>
/// Kiểm tra, chuẩn hoá, (de)serialize bố cục mẫu tem đóng thùng Thiết kế (US-38/AC3) và thay token khi in. Cảnh báo tràn khổ / QR nhỏ
/// KHÔNG chặn lưu (làm ở màn hình thiết kế); chỉ chặn giá trị vô nghĩa (âm, quá lớn, thiếu font...).
/// </summary>
public static partial class PackingLabelLayoutHelper
{
    public const string DefaultFontFamily = "Tahoma";

    public const decimal DefaultWidthMm = 80m;

    public const decimal DefaultHeightMm = 45m;

    public const int MaxElements = 100;

    private const decimal MaxCoordinateMm = 500m;

    private static readonly int[] AllowedRotations = { 0, 90, 180, 270 };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [GeneratedRegex(@"\{\{[^{}]*\}\}")]
    private static partial Regex TokenRegex();

    public static string Serialize(PackingLabelLayoutDto layout) => JsonSerializer.Serialize(layout, JsonOptions);

    public static PackingLabelLayoutDto Deserialize(string? json)
        => string.IsNullOrWhiteSpace(json) ? new PackingLabelLayoutDto() : JsonSerializer.Deserialize<PackingLabelLayoutDto>(json, JsonOptions) ?? new PackingLabelLayoutDto();

    /// <summary>Snapshot (tên, trạng thái, khổ, bố cục) lưu vào lịch sử sửa (AC5).</summary>
    public static string SerializeSnapshot(string name, bool isActive, decimal widthMm, decimal heightMm, PackingLabelLayoutDto layout)
        => JsonSerializer.Serialize(new { name, isActive, labelWidthMm = widthMm, labelHeightMm = heightMm, layout }, JsonOptions);

    /// <summary>Ném <see cref="BusinessRuleException"/> (tiếng Việt) khi tên/khổ/bố cục sai.</summary>
    public static void Validate(string name, decimal widthMm, decimal heightMm, PackingLabelLayoutDto? layout)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BusinessRuleException("Phải nhập tên mẫu tem.");
        }

        if (name.Trim().Length > 200)
        {
            throw new BusinessRuleException("Tên mẫu tem tối đa 200 ký tự.");
        }

        if (widthMm < 10m || widthMm > 200m || heightMm < 10m || heightMm > 200m)
        {
            throw new BusinessRuleException("Khổ tem không hợp lệ: rộng và cao trong khoảng 10–200 mm.");
        }

        var elements = layout?.Elements ?? new List<PackingLabelElementDto>();
        if (elements.Count == 0)
        {
            throw new BusinessRuleException("Mẫu tem phải có ít nhất 1 phần tử.");
        }

        if (elements.Count > MaxElements)
        {
            throw new BusinessRuleException($"Mẫu tem tối đa {MaxElements} phần tử.");
        }

        for (var i = 0; i < elements.Count; i++)
        {
            ValidateElement(elements[i], $"Phần tử thứ {i + 1} ({KindLabel(elements[i].Kind)})");
        }
    }

    private static void ValidateElement(PackingLabelElementDto e, string label)
    {
        if (!Enum.IsDefined(e.Kind))
        {
            throw new BusinessRuleException($"{label}: loại phần tử không hợp lệ.");
        }

        if (e.XMm < -MaxCoordinateMm || e.XMm > MaxCoordinateMm || e.YMm < -MaxCoordinateMm || e.YMm > MaxCoordinateMm)
        {
            throw new BusinessRuleException($"{label}: vị trí X/Y phải trong khoảng -500 đến 500 mm.");
        }

        switch (e.Kind)
        {
            case PackingLabelElementKind.Text:
                RequireSize(e.WidthMm, 0.5m, label, "chiều rộng hộp chữ");
                RequireSize(e.HeightMm, 0.5m, label, "chiều cao hộp chữ");
                if (string.IsNullOrEmpty(e.Text) || e.Text.Length > 500)
                {
                    throw new BusinessRuleException($"{label}: nội dung chữ không được để trống và tối đa 500 ký tự.");
                }

                if (string.IsNullOrWhiteSpace(e.FontFamily) || e.FontFamily.Trim().Length > 100)
                {
                    throw new BusinessRuleException($"{label}: phải chọn font.");
                }

                if (e.FontSizePt is not { } pt || pt < 1m || pt > 200m)
                {
                    throw new BusinessRuleException($"{label}: cỡ chữ phải trong khoảng 1–200 pt.");
                }

                if (!AllowedRotations.Contains(e.Rotation))
                {
                    throw new BusinessRuleException($"{label}: góc xoay chỉ được 0, 90, 180 hoặc 270.");
                }

                break;

            case PackingLabelElementKind.Line:
                RequireSize(e.LengthMm, 0.1m, label, "chiều dài");
                RequireThickness(e.ThicknessMm, label);
                break;

            case PackingLabelElementKind.Rectangle:
                RequireSize(e.WidthMm, 0.1m, label, "chiều rộng");
                RequireSize(e.HeightMm, 0.1m, label, "chiều cao");
                RequireThickness(e.ThicknessMm, label);
                break;

            case PackingLabelElementKind.QrCode:
                if (e.SizeMm is not { } size || size < 3m || size > 150m)
                {
                    throw new BusinessRuleException($"{label}: cạnh QR phải trong khoảng 3–150 mm.");
                }

                break;
        }
    }

    private static void RequireSize(decimal? value, decimal min, string label, string what)
    {
        if (value is not { } v || v < min || v > MaxCoordinateMm)
        {
            throw new BusinessRuleException($"{label}: {what} phải trong khoảng {min:0.#}–500 mm.");
        }
    }

    private static void RequireThickness(decimal? value, string label)
    {
        if (value is not { } v || v < 0.1m || v > 10m)
        {
            throw new BusinessRuleException($"{label}: độ dày nét phải trong khoảng 0,1–10 mm.");
        }
    }

    /// <summary>Làm tròn mm về 0,1, bỏ thuộc tính không áp dụng cho từng loại, điền giá trị mặc định (căn lề, hướng kẻ).</summary>
    public static PackingLabelLayoutDto Normalize(PackingLabelLayoutDto layout) => new()
    {
        Elements = layout.Elements.Select(NormalizeElement).ToList(),
    };

    private static PackingLabelElementDto NormalizeElement(PackingLabelElementDto e)
    {
        var result = new PackingLabelElementDto { Kind = e.Kind, XMm = R(e.XMm), YMm = R(e.YMm) };
        switch (e.Kind)
        {
            case PackingLabelElementKind.Text:
                result.WidthMm = R(e.WidthMm);
                result.HeightMm = R(e.HeightMm);
                result.Text = e.Text;
                result.FontFamily = e.FontFamily!.Trim();
                result.FontSizePt = Math.Round(e.FontSizePt!.Value, 1, MidpointRounding.AwayFromZero);
                result.Bold = e.Bold;
                result.HorizontalAlign = e.HorizontalAlign ?? PackingLabelHorizontalAlign.Left;
                result.VerticalAlign = e.VerticalAlign ?? PackingLabelVerticalAlign.Middle;
                result.Rotation = e.Rotation;
                break;
            case PackingLabelElementKind.Line:
                result.LengthMm = R(e.LengthMm);
                result.Orientation = e.Orientation ?? PackingLabelLineOrientation.Horizontal;
                result.ThicknessMm = R(e.ThicknessMm);
                break;
            case PackingLabelElementKind.Rectangle:
                result.WidthMm = R(e.WidthMm);
                result.HeightMm = R(e.HeightMm);
                result.ThicknessMm = R(e.ThicknessMm);
                break;
            case PackingLabelElementKind.QrCode:
                result.SizeMm = R(e.SizeMm);
                break;
        }

        return result;
    }

    private static decimal R(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static decimal? R(decimal? value) => value is { } v ? R(v) : null;

    /// <summary>Token <c>{{...}}</c> trong các hộp chữ KHÔNG thuộc danh sách hợp lệ (AC3, giống US-24/AC10) — dùng để cảnh báo.</summary>
    public static IReadOnlyList<string> FindInvalidTokens(PackingLabelLayoutDto layout)
        => layout.Elements
            .Where(e => e.Kind == PackingLabelElementKind.Text && !string.IsNullOrEmpty(e.Text))
            .SelectMany(e => TokenRegex().Matches(e.Text!).Select(m => m.Value))
            .Where(t => !PackingLabelTokens.ValidTokens.Contains(t) || t == PackingLabelTokens.QrCodeToken)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>Bản sao bố cục với chữ đã thay token bằng dữ liệu thật của thùng (AC6) — token sai giữ nguyên để thấy được khi in.</summary>
    public static PackingLabelLayoutDto MergeTokens(PackingLabelLayoutDto layout, IReadOnlyList<(string Token, string Value)> replacements) => new()
    {
        Elements = layout.Elements.Select(e =>
        {
            var copy = e.Clone();
            if (copy.Kind == PackingLabelElementKind.Text && copy.Text is not null)
            {
                foreach (var (token, value) in replacements)
                {
                    copy.Text = copy.Text.Replace(token, value, StringComparison.Ordinal);
                }
            }

            return copy;
        }).ToList(),
    };

    public static string KindLabel(PackingLabelElementKind kind) => kind switch
    {
        PackingLabelElementKind.Text => "chữ",
        PackingLabelElementKind.Line => "đường kẻ",
        PackingLabelElementKind.Rectangle => "khung",
        _ => "QR",
    };

    /// <summary>Dữ liệu mẫu cho xem trước / In thử (AC4/AC7).</summary>
    public static PackingLabelData SampleData(DateTime nowLocal) => new()
    {
        Model = "DA9601506C",
        PartName = "ASSY WIRE HARNESS",
        Manufacturer = "DAT",
        PackingQuantity = 100,
        GrossWeight = 5.2m,
        BoxNo = 1,
        PackedAtLocal = nowLocal,
        LineName = "SELIM1",
        WorkStationName = "PACKING",
        Customer = "SELIM",
        Lot = "POSK2651-0001",
        OperatorNames = "Nguyen Van A",
    };

    /// <summary>
    /// Mẫu "SELIM HQ 80×45" dựng sẵn (AC2) theo bố cục <c>templates/Template_selims_hq.xlsx</c>: cột trái (khoảng trống + số thùng),
    /// tiêu đề PARTS SPECIFICATION, 6 dòng nhãn/giá trị, dòng "Made In Viet Nam".
    /// </summary>
    public static PackingLabelLayoutDto CreateSelimHq()
    {
        const decimal left = 1m, top = 1m, width = 78m, height = 43m;
        const decimal colB = 18m, colC = 37m, right = left + width;
        const decimal headerBottom = 6.2m, rowHeight = 5.4m;
        decimal RowTop(int row) => headerBottom + rowHeight * row; // row 0 = Week ... row 6 = dòng cuối

        var elements = new List<PackingLabelElementDto>
        {
            Rect(left, top, width, height, 0.4m),
            VLine(colB, top, height),
            VLine(colC, headerBottom, RowTop(6) - headerBottom),
            HLine(colB, headerBottom, right - colB),
        };

        for (var row = 1; row <= 4; row++)
        {
            elements.Add(HLine(row < 4 ? colB : left, RowTop(row), row < 4 ? right - colB : width));
        }

        elements.Add(HLine(left, RowTop(5), width));
        elements.Add(HLine(left, RowTop(6), width));

        elements.Add(Text("PARTS SPECIFICATION", colB, top, right - colB, headerBottom - top, 11m, PackingLabelHorizontalAlign.Center));

        var rows = new (string Label, string Value)[]
        {
            ("Week", "{{Week}}"),
            ("Model", "{{Model}}"),
            ("Customer", "SELIM"),
            ("Quantity", "{{PackingQuantity}} EA"),
            ("Weight", "{{GrossWeight}} kg"),
            ("Date production", "{{PackedDate}}"),
        };
        for (var i = 0; i < rows.Length; i++)
        {
            elements.Add(Text(rows[i].Label, colB + 0.8m, RowTop(i), colC - colB - 1.6m, rowHeight, 8m, PackingLabelHorizontalAlign.Left));
            elements.Add(Text(rows[i].Value, colC + 0.8m, RowTop(i), right - colC - 1.6m, rowHeight, 10m, PackingLabelHorizontalAlign.Center));
        }

        elements.Add(Text("{{BoxNo}}", left + 0.5m, RowTop(6), colB - left - 1m, top + height - RowTop(6), 12m, PackingLabelHorizontalAlign.Center));
        elements.Add(Text("Made In Viet Nam", colB + 0.8m, RowTop(6), right - colB - 1.6m, top + height - RowTop(6), 10m, PackingLabelHorizontalAlign.Center));

        return new PackingLabelLayoutDto { Elements = elements };
    }

    private static PackingLabelElementDto Rect(decimal x, decimal y, decimal w, decimal h, decimal thickness) => new()
    {
        Kind = PackingLabelElementKind.Rectangle, XMm = x, YMm = y, WidthMm = w, HeightMm = h, ThicknessMm = thickness,
    };

    private static PackingLabelElementDto HLine(decimal x, decimal y, decimal length) => new()
    {
        Kind = PackingLabelElementKind.Line, XMm = x, YMm = y, LengthMm = length, Orientation = PackingLabelLineOrientation.Horizontal, ThicknessMm = 0.3m,
    };

    private static PackingLabelElementDto VLine(decimal x, decimal y, decimal length) => new()
    {
        Kind = PackingLabelElementKind.Line, XMm = x, YMm = y, LengthMm = length, Orientation = PackingLabelLineOrientation.Vertical, ThicknessMm = 0.3m,
    };

    private static PackingLabelElementDto Text(string text, decimal x, decimal y, decimal w, decimal h, decimal sizePt, PackingLabelHorizontalAlign align) => new()
    {
        Kind = PackingLabelElementKind.Text,
        XMm = x,
        YMm = y,
        WidthMm = w,
        HeightMm = h,
        Text = text,
        FontFamily = DefaultFontFamily,
        FontSizePt = sizePt,
        Bold = true,
        HorizontalAlign = align,
        VerticalAlign = PackingLabelVerticalAlign.Middle,
    };
}
