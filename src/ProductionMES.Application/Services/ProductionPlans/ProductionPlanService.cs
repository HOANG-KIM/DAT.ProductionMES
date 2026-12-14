using Microsoft.Extensions.Logging;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.ProductionPlans;
using ProductionMES.Application.Services.Lots;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.ProductionPlans;

/// <summary>
/// Implementation IProductionPlanService (US-05/FR-05, cập nhật 13/08/2026; AC7-AC9 US-05, viết lại hoàn toàn
/// 19/08/2026 theo US-21a — "Tổng số lượng Lot" NHẬP TAY qua <see cref="ILotService"/>, KHÔNG phải SUM).
/// US-06/FR-06: StandardQuantityPerHour tính lúc map Entity → DTO (ToDtoAsync), không lưu cột riêng trong DB.
/// Vòng đời trạng thái (Draft/Running/Paused/Completed/Cancelled) KHÔNG xử lý ở service này — xem
/// <see cref="ProductionPlanStages.ProductionPlanStageService"/> (US-05a, đúng entity đang giữ trạng thái đó).
/// </summary>
public class ProductionPlanService : IProductionPlanService
{
    private const decimal SecondsPerHour = 3600m;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ILotService _lotService;
    private readonly ILogger<ProductionPlanService>? _logger;

    public ProductionPlanService(IUnitOfWork unitOfWork, ILotService lotService, ILogger<ProductionPlanService>? logger = null)
    {
        _unitOfWork = unitOfWork;
        _lotService = lotService;
        _logger = logger;
    }

    public async Task<ProductionPlanDto> CreateAsync(CreateProductionPlanRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        // AC1: Line phải tồn tại và đang hoạt động mới được tạo kế hoạch
        var line = await _unitOfWork.Repository<Line>().GetByIdAsync(request.LineId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy Line với Id = {request.LineId}.");

        if (!line.IsActive)
        {
            throw new BusinessRuleException($"Line \"{line.Name}\" đang ngưng hoạt động, không thể tạo kế hoạch sản xuất mới.");
        }

        // US-39 AC3/AC12/AC14: kiểm tra người vận hành theo công đoạn của trạm TRƯỚC khi lưu bất cứ thứ gì.
        var operatorUpdate = await ValidateOperatorNamesAsync(
            line.Id, existingPlanId: null, request.StageId, request.OperatorNames, request.Confirm, updatedByUserName, cancellationToken);

        // US-05 AC7 (=US-21a AC1): bắt buộc "Tổng số lượng Lot" khi Lot hoàn toàn mới — kiểm tra TRƯỚC khi tạo
        // kế hoạch (chính kế hoạch đang tạo chưa persist nên chưa tính vào "đã có ProductionPlan").
        await EnsureLotTotalQuantityAsync(request.Lot, request.LotTotalQuantity, request.Confirm, updatedByUserName, cancellationToken);

        var productionPlan = new ProductionPlan
        {
            LineId = request.LineId,
            Customer = request.Customer,
            Model = request.Model,
            Lot = request.Lot,
            Revision = request.Revision?.Trim(),
            PlannedQuantity = request.PlannedQuantity,
            TaktTimeSeconds = request.TaktTimeSeconds,
            StartTime = request.StartTime,
        };

        var repository = _unitOfWork.Repository<ProductionPlan>();
        await repository.AddAsync(productionPlan, cancellationToken);
        await RememberModelTaktTimeAsync(request.Model, request.TaktTimeSeconds, updatedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // US-39 AC3: ghi người vận hành cho ĐÚNG cặp (kế hoạch mới, công đoạn của trạm) — sau khi kế hoạch có Id.
        await ApplyOperatorNamesAsync(productionPlan, operatorUpdate, updatedByUserName, cancellationToken);

        return await ToDtoAsync(productionPlan, operatorUpdate.StageId, cancellationToken);
    }

    public async Task<ProductionPlanDto> UpdateAsync(int id, UpdateProductionPlanRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var repository = _unitOfWork.Repository<ProductionPlan>();
        var productionPlan = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {id}.");

        // US-39 AC9/AC12/AC14: kiểm tra/xác nhận đổi người vận hành của công đoạn trạm TRƯỚC khi sửa bất cứ thứ gì.
        var operatorUpdate = await ValidateOperatorNamesAsync(
            productionPlan.LineId, id, request.StageId, request.OperatorNames, request.Confirm, updatedByUserName, cancellationToken);

        // AC5: sửa Số lượng kế hoạch/Takt time trong khi kế hoạch đã có công đoạn Running/Paused là tình huống
        // "chạy dở" — cần Tổ trưởng xác nhận rõ ràng trước khi lưu, tránh sửa nhầm làm sai lệch cách tính "còn
        // lại" (US-05a AC4) hoặc chỉ số +/- đang hiển thị tại trạm.
        var quantityOrTaktTimeChanged =
            request.PlannedQuantity != productionPlan.PlannedQuantity ||
            request.TaktTimeSeconds != productionPlan.TaktTimeSeconds;

        if (quantityOrTaktTimeChanged && !request.Confirm)
        {
            var runningOrPausedStages = await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.ProductionPlanId == id && (x.PlanStatus == PlanStatus.Running || x.PlanStatus == PlanStatus.Paused),
                cancellationToken);

            if (runningOrPausedStages.Count > 0)
            {
                throw new BusinessRuleException(
                    "Kế hoạch này đang chạy dở (có công đoạn Running/Paused) — sửa Số lượng kế hoạch/Takt time có " +
                    "thể làm sai lệch cách tính 'còn lại' hoặc chỉ số +/- đang hiển thị tại trạm. Xác nhận thay đổi " +
                    "bằng cách gửi lại yêu cầu với Confirm = true.");
            }
        }

        // AC6 (US-05): khóa TUYỆT ĐỐI sửa Customer/Model/Lot/Revision nếu kế hoạch đã có ít nhất 1 bản ghi Scan
        // — khác hẳn cơ chế Confirm=true ở trên (Quantity/TaktTime), rule này KHÔNG có đường Confirm để bỏ qua,
        // không lọc theo PlanStatus/Result, vì lịch sử scan cũ đã gắn snapshot (US-10) với đúng giá trị hiện tại,
        // sửa sẽ làm traceability sai lệch giữa "kế hoạch hiện tại" và "kế hoạch tại thời điểm đã scan".
        // US-32 AC3 (05/12/2026): ngoại lệ DUY NHẤT — kế hoạch cũ (tạo trước khi Revision bắt buộc) còn trống
        // Revision thì được BỔ SUNG dù đã có scan (scan cũ giữ snapshot Revision trống như lúc scan), nếu không kế
        // hoạch đó không thể chạy tiếp. Đã có Revision rồi thì vẫn khóa tuyệt đối như cũ.
        var requestRevision = request.Revision?.Trim();
        var revisionFilledIn = string.IsNullOrWhiteSpace(productionPlan.Revision) && !string.IsNullOrWhiteSpace(requestRevision);
        var identityFieldsChanged =
            request.Customer != productionPlan.Customer ||
            request.Model != productionPlan.Model ||
            request.Lot != productionPlan.Lot ||
            (requestRevision != productionPlan.Revision && !revisionFilledIn);

        if (identityFieldsChanged)
        {
            var existingScans = await _unitOfWork.Repository<Scan>().FindAsync(
                s => s.ProductionPlanId == id, cancellationToken);

            if (existingScans.Count > 0)
            {
                throw new BusinessRuleException(
                    "Kế hoạch này đã có lịch sử scan gắn với Khách hàng/Model/Lot/Revision hiện tại — không thể " +
                    "sửa các thông tin này để tránh sai lệch dữ liệu lịch sử. Nếu nhập sai, hãy tạo kế hoạch mới.");
            }
        }

        // US-05 AC7 (=US-21a AC1): bắt buộc "Tổng số lượng Lot" khi Lot (sau khi sửa) hoàn toàn mới — dùng CHUNG
        // cơ chế với CreateAsync, tính theo request.Lot (có thể đã đổi so với Lot cũ nếu chưa có scan — AC6 ở trên).
        await EnsureLotTotalQuantityAsync(request.Lot, request.LotTotalQuantity, request.Confirm, updatedByUserName, cancellationToken);

        // AC4: kế hoạch chưa từng Running ở công đoạn nào (hoặc không đổi Số lượng/Takt time) -> cập nhật tự do.
        productionPlan.Customer = request.Customer;
        productionPlan.Model = request.Model;
        productionPlan.Lot = request.Lot;
        productionPlan.Revision = requestRevision;
        productionPlan.PlannedQuantity = request.PlannedQuantity;
        productionPlan.TaktTimeSeconds = request.TaktTimeSeconds;
        productionPlan.StartTime = request.StartTime;

        repository.Update(productionPlan);
        await RememberModelTaktTimeAsync(request.Model, request.TaktTimeSeconds, updatedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await ApplyOperatorNamesAsync(productionPlan, operatorUpdate, updatedByUserName, cancellationToken);

        return await ToDtoAsync(productionPlan, operatorUpdate.StageId, cancellationToken);
    }

    /// <summary>Kết quả kiểm tra người vận hành (US-39): <see cref="StageId"/> null = không ghi gì (không có công đoạn áp dụng).</summary>
    private readonly record struct OperatorUpdate(int? StageId, string Names);

    /// <summary>
    /// US-39 AC3/AC9/AC12/AC14: kiểm tra yêu cầu ghi người vận hành. Trả <see cref="OperatorUpdate"/> với StageId = null nếu
    /// KHÔNG phải ghi gì (không gửi công đoạn, hoặc công đoạn không thuộc trình tự Line mà tên rỗng). Từ chối (409):
    /// (a) có tên mà thiếu StageId — trạm chưa cập nhật phần mềm (AC14); (b) có tên mà công đoạn không thuộc trình tự
    /// Line (AC3/AC12); (c) công đoạn thuộc Line mà tên rỗng (bắt buộc, AC3); (d) AC9: cặp đang Running/Paused, đã có
    /// scan, tên cũ khác rỗng và đổi sang giá trị khác mà chưa <paramref name="confirm"/>.
    /// </summary>
    private async Task<OperatorUpdate> ValidateOperatorNamesAsync(
        int lineId, int? existingPlanId, int? stageId, string? operatorNames, bool confirm, string? userName, CancellationToken cancellationToken)
    {
        var names = (operatorNames ?? string.Empty).Trim();

        if (stageId is null)
        {
            if (names.Length > 0)
            {
                throw new BusinessRuleException(
                    "Cập nhật phần mềm trạm: yêu cầu có Người vận hành nhưng thiếu Công đoạn của trạm — " +
                    "phiên bản Station.Wpf này đã cũ, không thể lưu để tránh ghi nhầm công đoạn (US-39).");
            }

            return new OperatorUpdate(null, string.Empty);
        }

        var lineSequence = await _unitOfWork.Repository<LineStageSequence>().FindAsync(x => x.LineId == lineId, cancellationToken);
        var inSequence = lineSequence.Any(x => x.StageId == stageId.Value);

        if (!inSequence)
        {
            if (names.Length > 0)
            {
                throw new EntityNotFoundException("Công đoạn này không thuộc trình tự cấu hình của Line.");
            }

            return new OperatorUpdate(null, string.Empty);
        }

        if (names.Length == 0)
        {
            throw new BusinessRuleException("Tên nhân viên vận hành không được để trống.");
        }

        if (existingPlanId is not null && !confirm)
        {
            var current = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                    x => x.ProductionPlanId == existingPlanId.Value && x.StageId == stageId.Value, cancellationToken))
                .FirstOrDefault();

            var oldNames = (current?.OperatorNames ?? string.Empty).Trim();
            if (current is not null
                && oldNames.Length > 0
                && oldNames != names
                && current.PlanStatus is PlanStatus.Running or PlanStatus.Paused)
            {
                var hasScans = (await _unitOfWork.Repository<Scan>().FindAsync(
                        s => s.ProductionPlanId == existingPlanId.Value && s.StageId == stageId.Value, cancellationToken))
                    .Count > 0;

                if (hasScans)
                {
                    var stage = await _unitOfWork.Repository<Stage>().GetByIdAsync(stageId.Value, cancellationToken);
                    throw new BusinessRuleException(
                        $"Đổi người vận hành công đoạn {stage?.Name ?? $"#{stageId.Value}"} từ '{oldNames}' sang '{names}'. " +
                        "Các lượt scan đã lưu giữ nguyên tên cũ.");
                }
            }
        }

        return new OperatorUpdate(stageId, names);
    }

    /// <summary>US-39 AC1/AC11: ghi người vận hành vào cặp (kế hoạch, công đoạn) — get-or-create bản ghi Draft nếu chưa có, không đổi PlanStatus.</summary>
    private async Task ApplyOperatorNamesAsync(
        ProductionPlan productionPlan, OperatorUpdate update, string? userName, CancellationToken cancellationToken)
    {
        if (update.StageId is not { } stageId)
        {
            return;
        }

        var repository = _unitOfWork.Repository<ProductionPlanStage>();
        var item = (await repository.FindAsync(
                x => x.ProductionPlanId == productionPlan.Id && x.StageId == stageId, cancellationToken))
            .FirstOrDefault();

        if (item is null)
        {
            await repository.AddAsync(new ProductionPlanStage
            {
                ProductionPlanId = productionPlan.Id,
                StageId = stageId,
                LineId = productionPlan.LineId,
                PlanStatus = PlanStatus.Draft,
                OperatorNames = update.Names,
            }, cancellationToken);
            _logger?.LogInformation(
                "US-39: {User} khai báo người vận hành Kế hoạch {PlanId} Công đoạn {StageId}: '' -> '{New}'",
                userName, productionPlan.Id, stageId, update.Names);
        }
        else
        {
            if (item.OperatorNames == update.Names)
            {
                return;
            }

            _logger?.LogInformation(
                "US-39: {User} đổi người vận hành Kế hoạch {PlanId} Công đoạn {StageId}: '{Old}' -> '{New}'",
                userName, productionPlan.Id, stageId, item.OperatorNames, update.Names);
            item.OperatorNames = update.Names;
            repository.Update(item);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ModelTaktTimeDto?> GetModelTaktTimeAsync(string model, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return null;
        }

        var normalized = NormalizeModel(model);
        var entity = (await _unitOfWork.Repository<ModelTaktTime>()
            .FindAsync(x => x.ModelNormalized == normalized, cancellationToken)).FirstOrDefault();

        return entity is null ? null : new ModelTaktTimeDto
        {
            Model = entity.Model,
            TaktTimeSeconds = entity.TaktTimeSeconds,
            UpdatedAtUtc = entity.UpdatedAtUtc,
            UpdatedByUserName = entity.UpdatedByUserName,
        };
    }

    /// <summary>
    /// US-30/AC1: lưu/ghi đè takt time theo Model — chỉ Add/Update vào UnitOfWork, KHÔNG SaveChanges riêng để cùng
    /// 1 lần lưu (cùng transaction) với kế hoạch. Không đụng kế hoạch/scan cũ (AC4).
    /// </summary>
    private async Task RememberModelTaktTimeAsync(string model, decimal taktTimeSeconds, string? updatedByUserName, CancellationToken cancellationToken)
    {
        var trimmed = model.Trim();
        var normalized = NormalizeModel(model);
        var repository = _unitOfWork.Repository<ModelTaktTime>();
        var existing = (await repository.FindAsync(x => x.ModelNormalized == normalized, cancellationToken)).FirstOrDefault();

        if (existing is null)
        {
            await repository.AddAsync(new ModelTaktTime
            {
                Model = trimmed,
                ModelNormalized = normalized,
                TaktTimeSeconds = taktTimeSeconds,
                UpdatedAtUtc = DateTime.UtcNow,
                UpdatedByUserName = updatedByUserName,
            }, cancellationToken);
            return;
        }

        existing.Model = trimmed;
        existing.TaktTimeSeconds = taktTimeSeconds;
        existing.UpdatedAtUtc = DateTime.UtcNow;
        existing.UpdatedByUserName = updatedByUserName;
        repository.Update(existing);
    }

    private static string NormalizeModel(string model) => model.Trim().ToUpperInvariant();

    public async Task<ProductionPlanDto?> GetByIdAsync(int id, int? stageId = null, CancellationToken cancellationToken = default)
    {
        var productionPlan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(id, cancellationToken);
        return productionPlan is null ? null : await ToDtoAsync(productionPlan, stageId, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductionPlanDto>> GetAllAsync(
        int? stageId = null, bool includeClosed = false, CancellationToken cancellationToken = default)
    {
        IEnumerable<ProductionPlan> productionPlans = await _unitOfWork.Repository<ProductionPlan>().GetAllAsync(cancellationToken);

        // US-39: người vận hành của công đoạn được hỏi (nếu có) — 1 truy vấn cho toàn bộ danh sách.
        // US-40: cùng truy vấn đó cho trạng thái vòng đời tại công đoạn này (chưa có bản ghi = Draft, giống US-05b).
        var planStageByPlanId = new Dictionary<int, ProductionPlanStage>();
        if (stageId is { } sid)
        {
            var planStages = await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(x => x.StageId == sid, cancellationToken);
            planStageByPlanId = planStages.ToDictionary(x => x.ProductionPlanId);
        }

        PlanStatus? StatusOf(ProductionPlan plan) => stageId is null
            ? null
            : planStageByPlanId.TryGetValue(plan.Id, out var planStage) ? planStage.PlanStatus : PlanStatus.Draft;

        // US-40 AC1: mặc định ẩn kế hoạch đã kết thúc vòng đời (Completed/Cancelled) tại công đoạn của trạm. Không
        // gửi stageId thì không có trạng thái để xét -> không lọc (giữ hành vi cũ cho client khác).
        if (stageId is not null && !includeClosed)
        {
            productionPlans = productionPlans.Where(p => StatusOf(p) is not (PlanStatus.Completed or PlanStatus.Cancelled));
        }

        var visiblePlans = PlanListOrdering.Order(productionPlans, StatusOf, p => p.StartTime, p => p.Id).ToList();
        if (visiblePlans.Count == 0)
        {
            return Array.Empty<ProductionPlanDto>();
        }

        // AC9/US-21a: tra "Tổng số lượng Lot" theo tập hợp Code, tránh N+1 khi liệt kê nhiều kế hoạch cùng lúc.
        var codes = visiblePlans.Select(p => p.Lot).Distinct().ToList();
        var lotByCode = await _lotService.GetByCodesAsync(codes, cancellationToken);

        return visiblePlans.Select(p => ToDto(
            p,
            lotByCode.TryGetValue(p.Lot, out var lotDto) ? lotDto.TotalQuantity : null,
            stageId,
            planStageByPlanId.TryGetValue(p.Id, out var planStage) ? planStage.OperatorNames : string.Empty,
            StatusOf(p))).ToList();
    }

    /// <summary>
    /// US-05 AC7 (=US-21a AC1): xác định "Lot hoàn toàn mới" (chưa từng có <see cref="ProductionPlan"/> nào khác
    /// dùng Code này) TRƯỚC khi validate bắt buộc — nếu mới mà <paramref name="lotTotalQuantity"/> = null, từ
    /// chối. Nếu có giá trị (Lot mới hoặc đã tồn tại), upsert qua <see cref="ILotService"/> (AC8: soft-confirm nếu
    /// giảm dưới thực tế, dùng chung <paramref name="confirm"/>).
    /// </summary>
    private async Task EnsureLotTotalQuantityAsync(
        string lot, int? lotTotalQuantity, bool confirm, string? updatedByUserName, CancellationToken cancellationToken)
    {
        var isNewLot = !await _lotService.HasAnyProductionPlanAsync(lot, cancellationToken);
        if (isNewLot && lotTotalQuantity is null)
        {
            throw new BusinessRuleException(
                $"Lot \"{lot}\" hoàn toàn mới (chưa từng có kế hoạch sản xuất nào trước đó) — bắt buộc nhập " +
                "\"Tổng số lượng Lot\" trước khi lưu kế hoạch.");
        }

        if (lotTotalQuantity.HasValue)
        {
            await _lotService.UpsertTotalQuantityAsync(lot, lotTotalQuantity.Value, confirm, updatedByUserName, cancellationToken);
        }
    }

    /// <summary>US-06/FR-06/AC-04: Sản lượng chuẩn/giờ = 3600 / Takt time (vd takt = 30s -> 120 sản phẩm/giờ). AC7/AC9: nạp kèm "Tổng số lượng Lot" hiện có.</summary>
    private async Task<ProductionPlanDto> ToDtoAsync(ProductionPlan productionPlan, int? stageId, CancellationToken cancellationToken)
    {
        var lotDto = await _lotService.GetByCodeAsync(productionPlan.Lot, cancellationToken);
        var operatorNames = string.Empty;
        PlanStatus? planStatus = null;
        if (stageId is { } sid)
        {
            var planStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                    x => x.ProductionPlanId == productionPlan.Id && x.StageId == sid, cancellationToken))
                .FirstOrDefault();
            operatorNames = planStage?.OperatorNames ?? string.Empty;
            planStatus = planStage?.PlanStatus ?? PlanStatus.Draft; // US-40
        }

        return ToDto(productionPlan, lotDto?.TotalQuantity, stageId, operatorNames, planStatus);
    }

    private static ProductionPlanDto ToDto(
        ProductionPlan productionPlan, int? lotTotalQuantity, int? stageId, string operatorNames, PlanStatus? planStatus) => new()
    {
        Id = productionPlan.Id,
        LineId = productionPlan.LineId,
        Customer = productionPlan.Customer,
        Model = productionPlan.Model,
        Lot = productionPlan.Lot,
        Revision = productionPlan.Revision,
        PlannedQuantity = productionPlan.PlannedQuantity,
        TaktTimeSeconds = productionPlan.TaktTimeSeconds,
        StartTime = productionPlan.StartTime,
        OperatorNames = operatorNames,
        StageId = stageId,
        PlanStatus = planStatus,
        StandardQuantityPerHour = productionPlan.TaktTimeSeconds > 0 ? Math.Round(SecondsPerHour / productionPlan.TaktTimeSeconds, 2) : 0,
        LotTotalQuantity = lotTotalQuantity,
    };
}
