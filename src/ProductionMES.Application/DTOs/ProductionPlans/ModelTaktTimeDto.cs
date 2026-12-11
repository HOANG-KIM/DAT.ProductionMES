namespace ProductionMES.Application.DTOs.ProductionPlans;

/// <summary>Takt time đã ghi nhớ theo Model (US-30/AC2).</summary>
public class ModelTaktTimeDto
{
    public string Model { get; set; } = string.Empty;

    public decimal TaktTimeSeconds { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}
