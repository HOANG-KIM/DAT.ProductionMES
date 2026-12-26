using ProductionMES.Station.Tester.Station;

namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror JSON của <c>FirstArticleStateDto</c> phía backend (US-46) — <c>GET api/v1/tester/first-article</c>.</summary>
public class FirstArticleStateDto
{
    public FirstArticlePhase Phase { get; set; }

    public bool IsOwnStation { get; set; }

    public string? StationName { get; set; }

    public TesterLabelDto? Label { get; set; }

    public string? QcConfirmedByUserName { get; set; }

    public DateTime? QcConfirmedAtUtc { get; set; }
}

/// <summary>Mirror JSON của <c>FirstArticleActionRequest</c> phía backend (US-46).</summary>
public class FirstArticleActionRequest
{
    public int WorkStationId { get; set; }

    public string TagCode { get; set; } = string.Empty;
}
