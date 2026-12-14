using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.Services.ProductionPlans;

/// <summary>
/// US-40: thứ tự hiển thị danh sách kế hoạch dùng chung cho tab "Cài đặt kế hoạch" (US-05) và "Chọn kế hoạch"
/// (US-05b) — kế hoạch đang Running rồi Paused (tại công đoạn đang xét) ghim lên đầu, còn lại theo Thời gian bắt
/// đầu mới nhất trước, cùng thời điểm thì Id lớn (tạo sau) trước để thứ tự luôn ổn định giữa các lần tải.
/// </summary>
internal static class PlanListOrdering
{
    /// <summary>Hạng ghim: Running = 0, Paused = 1, mọi trạng thái khác (kể cả không xác định) = 2.</summary>
    public static int ActiveRank(PlanStatus? status) => status switch
    {
        PlanStatus.Running => 0,
        PlanStatus.Paused => 1,
        _ => 2,
    };

    public static IEnumerable<T> Order<T>(
        IEnumerable<T> items, Func<T, PlanStatus?> status, Func<T, DateTime> startTime, Func<T, int> id) =>
        items
            .OrderBy(x => ActiveRank(status(x)))
            .ThenByDescending(startTime)
            .ThenByDescending(id);
}
