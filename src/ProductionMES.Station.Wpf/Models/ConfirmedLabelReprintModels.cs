namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror <c>ConfirmedLabelDto</c> (US-45).</summary>
public class ConfirmedLabelDto
{
    public int Id { get; set; }

    public string TagCode { get; set; } = string.Empty;

    public string SequenceDisplay { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string? Revision { get; set; }

    public string Lot { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public string IssuedWorkStationName { get; set; } = string.Empty;

    public int PrintCount { get; set; }

    public TesterLabelPrintSpecDto PrintSpec { get; set; } = new();
}

/// <summary>Mirror <c>RecordConfirmedReprintRequest</c> (US-45/AC13).</summary>
public class RecordConfirmedReprintRequest
{
    public int WorkStationId { get; set; }

    public string Reason { get; set; } = string.Empty;
}

/// <summary>Mirror <c>VerifyConfirmedReprintRequest</c> (US-45/AC12).</summary>
public class VerifyConfirmedReprintRequest
{
    public int WorkStationId { get; set; }

    public string ScannedTagCode { get; set; } = string.Empty;

    public bool TextConfirmed { get; set; }
}

/// <summary>1 khổ giấy của driver máy in (US-45/AC7). Rộng/cao theo 1/100 inch như <c>System.Drawing.Printing.PaperSize</c>.</summary>
public record LabelPaperOption(string Name, int RawKind, int Width, int Height, bool IsMatch)
{
    public string Display => $"{Name}  ({Width * 0.254:0.#} × {Height * 0.254:0.#} mm)" + (IsMatch ? "  ✓ đúng khổ tem" : string.Empty);
}

/// <summary>Máy in mặc định của Windows + các khổ giấy trong driver (US-45/AC6-AC7).</summary>
public record LabelPrinterInfo(string PrinterName, IReadOnlyList<LabelPaperOption> Papers);
