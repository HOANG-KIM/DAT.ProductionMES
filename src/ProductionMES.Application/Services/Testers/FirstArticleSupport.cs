using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Quy tắc hàng mẫu dùng chung giữa <c>FirstArticleService</c> và <c>TesterLabelService</c> (US-46).</summary>
internal static class FirstArticleSupport
{
    public static bool AppliesTo(WorkStation station) => station.UseArduino && station.TesterRound == TesterRound.First;

    public static async Task<FirstArticle?> FindAsync(IUnitOfWork unitOfWork, int planId, int stageId, CancellationToken cancellationToken)
        => (await unitOfWork.Repository<FirstArticle>().FindAsync(
                f => f.ProductionPlanId == planId && f.StageId == stageId, cancellationToken))
            .FirstOrDefault();

    /// <summary>
    /// Kế hoạch chưa có bản ghi hàng mẫu thì có phải làm mẫu không: KHÔNG nếu đã chạy từ trước khi có tính năng (đã có lượt OK tại công
    /// đoạn, hoặc còn tem sản xuất Chờ dán).
    /// </summary>
    public static async Task<bool> IsRequiredAsync(IUnitOfWork unitOfWork, int planId, int stageId, CancellationToken cancellationToken)
    {
        var pendingTags = await unitOfWork.Repository<GeneratedTag>().FindAsync(
            t => t.ProductionPlanId == planId && t.Status == GeneratedTagStatus.Pending, cancellationToken);
        if (pendingTags.Count > 0)
        {
            return false;
        }

        var okScans = await unitOfWork.Repository<Scan>().FindAsync(
            s => s.ProductionPlanId == planId && s.StageId == stageId && s.Result == ScanResult.Ok, cancellationToken);
        return okScans.Count == 0;
    }
}
