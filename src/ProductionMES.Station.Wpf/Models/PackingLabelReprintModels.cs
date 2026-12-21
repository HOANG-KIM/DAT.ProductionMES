namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror <c>PackingReprintLotSuggestionDto</c> (US-42 — gợi ý ô Lot).</summary>
public class PackingReprintLotSuggestionDto
{
    public string Lot { get; set; } = string.Empty;

    public int MinBoxNo { get; set; }

    public int MaxBoxNo { get; set; }

    public int CompletedBoxCount { get; set; }

    public DateTime? LastPackedAt { get; set; }

    /// <summary>Dòng hiển thị trong danh sách gợi ý.</summary>
    public string Display => $"{Lot}   ·   thùng {MinBoxNo} → {MaxBoxNo} ({CompletedBoxCount} thùng)"
        + (LastPackedAt is { } at ? $"   ·   đóng gần nhất {at:dd/MM HH:mm}" : string.Empty);
}

/// <summary>Mirror <c>PackingReprintBoxDto</c> (US-42 AC4 — xem trước).</summary>
public class PackingReprintBoxDto
{
    public int BoxId { get; set; }

    public string Model { get; set; } = string.Empty;

    public string PartName { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public int BoxNo { get; set; }

    public int Quantity { get; set; }

    public DateTime? PackedAt { get; set; }

    public int? Week { get; set; }

    public string LineName { get; set; } = string.Empty;

    public string WorkStationName { get; set; } = string.Empty;

    public int ProductionPlanId { get; set; }

    public PlanStatus? PlanStatus { get; set; }

    public int ReprintCount { get; set; }
}

/// <summary>Mirror <c>CreatePackingLabelReprintRequest</c> (US-42 AC10).</summary>
public class CreatePackingLabelReprintRequest
{
    public int PackingBoxId { get; set; }

    public int WorkStationId { get; set; }

    public int Copies { get; set; } = 1;

    public string? Reason { get; set; }
}

/// <summary>Mirror <c>PackingLabelReprintResultDto</c>.</summary>
public class PackingLabelReprintResultDto
{
    public int PackingBoxId { get; set; }

    public int ReprintCount { get; set; }
}
