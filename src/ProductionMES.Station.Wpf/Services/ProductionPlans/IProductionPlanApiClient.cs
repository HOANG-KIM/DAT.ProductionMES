using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.ProductionPlans;

/// <summary>Gọi <c>api/v1/production-plans</c> (US-05) — yêu cầu đã đăng nhập Supervisor (ADR-005).</summary>
public interface IProductionPlanApiClient
{
    /// <summary>US-39: <paramref name="stageId"/> = công đoạn của trạm, để server kèm người vận hành của đúng công đoạn đó.</summary>
    Task<IReadOnlyList<ProductionPlanDto>> GetAllAsync(int? stageId = null, CancellationToken cancellationToken = default);

    Task<ProductionPlanDto> CreateAsync(CreateProductionPlanRequest request, CancellationToken cancellationToken = default);

    /// <summary>US-30/AC2-AC3: takt time đã ghi nhớ theo Model; null nếu Model chưa có (server trả 404).</summary>
    Task<ModelTaktTimeDto?> GetModelTaktTimeAsync(string model, CancellationToken cancellationToken = default);

    Task<ProductionPlanDto> UpdateAsync(int id, UpdateProductionPlanRequest request, CancellationToken cancellationToken = default);
}
