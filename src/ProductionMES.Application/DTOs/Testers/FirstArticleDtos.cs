namespace ProductionMES.Application.DTOs.Testers;

/// <summary>Bước hiện tại của việc xác nhận sợi đầu tiên tại trạm (US-46).</summary>
public enum FirstArticlePhase
{
    /// <summary>Không cần (không phải trạm Thông điện 1 / chưa có kế hoạch / đã lưu mẫu / kế hoạch đã chạy từ trước).</summary>
    NotRequired = 0,

    /// <summary>Kế hoạch chưa có hàng mẫu — sợi OK kế tiếp là hàng mẫu.</summary>
    Required = 1,

    WaitingQc = 2,

    QcNg = 3,

    QcOk = 4,
}

/// <summary>Trạng thái hàng mẫu của kế hoạch đang chạy tại trạm — <c>GET api/v1/tester/first-article</c>, StationApiKey (US-46).</summary>
public class FirstArticleStateDto
{
    public FirstArticlePhase Phase { get; set; }

    public int? ProductionPlanId { get; set; }

    /// <summary>true khi chính trạm này đang giữ sợi mẫu; false = mẫu đang được kiểm ở trạm Thông điện 1 khác của cùng kế hoạch.</summary>
    public bool IsOwnStation { get; set; }

    /// <summary>Tên trạm đang giữ sợi mẫu.</summary>
    public string? StationName { get; set; }

    /// <summary>Tem của hàng mẫu — null khi <see cref="FirstArticlePhase.NotRequired"/>/<see cref="FirstArticlePhase.Required"/>.</summary>
    public TesterLabelDto? Label { get; set; }

    public int NgCount { get; set; }

    public string? QcConfirmedByUserName { get; set; }

    public DateTime? QcConfirmedAtUtc { get; set; }
}

/// <summary>
/// Thao tác trên hàng mẫu đang chờ (US-46): QC xác nhận OK (Bearer + <c>FirstArticle.Confirm</c>), báo NG và lưu mẫu (StationApiKey).
/// <see cref="TagCode"/> phải đúng tem hiện tại — chống thao tác nhầm trên màn hình cũ / quét sai tem.
/// </summary>
public class FirstArticleActionRequest
{
    public int WorkStationId { get; set; }

    public string TagCode { get; set; } = string.Empty;
}
