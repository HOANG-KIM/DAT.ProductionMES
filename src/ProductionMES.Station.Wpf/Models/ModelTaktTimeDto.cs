namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror JSON của <c>ModelTaktTimeDto</c> phía backend (US-30).</summary>
public class ModelTaktTimeDto
{
    public string Model { get; set; } = string.Empty;

    public decimal TaktTimeSeconds { get; set; }
}
