using System.Globalization;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.PackingBoxes;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.PackingBoxes;

/// <summary>Implementation <see cref="IPackingLabelReprintService"/> (US-42).</summary>
public class PackingLabelReprintService : IPackingLabelReprintService
{
    /// <summary>AC8: số bản in lại tối đa mỗi lần.</summary>
    public const int MaxCopies = 5;

    public const int MaxReasonLength = 200;

    private const int MaxModelSuggestions = 30;
    private const int MaxLotSuggestions = 30;

    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public PackingLabelReprintService(IUnitOfWork unitOfWork, TimeProvider? timeProvider = null)
    {
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<string>> GetModelSuggestionsAsync(string? keyword, CancellationToken cancellationToken = default)
    {
        var keywordKey = Normalize(keyword);
        var plans = string.IsNullOrEmpty(keywordKey)
            ? await _unitOfWork.Repository<ProductionPlan>().GetAllAsync(cancellationToken)
            : await _unitOfWork.Repository<ProductionPlan>().FindAsync(p => p.Model.Trim().ToUpper().Contains(keywordKey), cancellationToken);

        return plans
            .Where(p => !string.IsNullOrWhiteSpace(p.Model))
            .GroupBy(p => Normalize(p.Model))
            .Select(g => (Model: g.OrderByDescending(p => p.StartTime).First().Model.Trim(), Latest: g.Max(p => p.StartTime)))
            .OrderByDescending(x => x.Latest)
            .Take(MaxModelSuggestions)
            .Select(x => x.Model)
            .ToList();
    }

    public async Task<IReadOnlyList<PackingReprintLotSuggestionDto>> GetLotSuggestionsAsync(string model, CancellationToken cancellationToken = default)
    {
        var modelKey = Normalize(model);
        if (string.IsNullOrEmpty(modelKey))
        {
            return Array.Empty<PackingReprintLotSuggestionDto>();
        }

        var plans = await _unitOfWork.Repository<ProductionPlan>().FindAsync(p => p.Model.Trim().ToUpper() == modelKey, cancellationToken);
        if (plans.Count == 0)
        {
            return Array.Empty<PackingReprintLotSuggestionDto>();
        }

        var planIds = plans.Select(p => p.Id).ToList();
        var boxes = await _unitOfWork.Repository<PackingBox>().FindAsync(
            b => planIds.Contains(b.ProductionPlanId) && b.Status == PackingBoxStatus.Completed, cancellationToken);
        var lotByPlanId = plans.ToDictionary(p => p.Id, p => p.Lot.Trim());

        return boxes
            .GroupBy(b => Normalize(lotByPlanId[b.ProductionPlanId]))
            .Select(g => new PackingReprintLotSuggestionDto
            {
                Lot = lotByPlanId[g.OrderByDescending(b => b.CompletedAtUtc).First().ProductionPlanId],
                MinBoxNo = g.Min(b => b.BoxNo),
                MaxBoxNo = g.Max(b => b.BoxNo),
                CompletedBoxCount = g.Count(),
                LastPackedAt = g.Max(b => b.CompletedAtUtc),
            })
            .OrderByDescending(x => x.LastPackedAt)
            .Take(MaxLotSuggestions)
            .ToList();
    }

    public async Task<PackingReprintBoxDto> FindBoxAsync(string model, string lot, int boxNo, CancellationToken cancellationToken = default)
    {
        var modelKey = Normalize(model);
        var lotKey = Normalize(lot);
        if (string.IsNullOrEmpty(modelKey) || string.IsNullOrEmpty(lotKey))
        {
            throw new BusinessRuleException("Vui lòng nhập đủ Model và Lot.");
        }

        if (boxNo <= 0)
        {
            throw new BusinessRuleException("Số thùng phải là số nguyên lớn hơn 0.");
        }

        var plans = await _unitOfWork.Repository<ProductionPlan>().FindAsync(
            p => p.Model.Trim().ToUpper() == modelKey && p.Lot.Trim().ToUpper() == lotKey, cancellationToken);
        var planIds = plans.Select(p => p.Id).ToList();
        var boxes = planIds.Count == 0
            ? Array.Empty<PackingBox>()
            : await _unitOfWork.Repository<PackingBox>().FindAsync(b => planIds.Contains(b.ProductionPlanId) && b.BoxNo == boxNo, cancellationToken);

        // Bình thường (Model, Lot, Số thùng) chỉ có 1 thùng (EnsureBoxNoNotUsed); dữ liệu cũ trùng số -> ưu tiên thùng đã đóng xong mới nhất.
        var box = boxes
            .OrderBy(b => b.Status == PackingBoxStatus.Completed ? 0 : 1)
            .ThenByDescending(b => b.CompletedAtUtc)
            .ThenByDescending(b => b.Id)
            .FirstOrDefault()
            ?? throw new EntityNotFoundException($"Không tìm thấy thùng số {boxNo} của Model \"{model.Trim()}\" / Lot \"{lot.Trim()}\".");

        EnsureCompleted(box);

        var plan = plans.First(p => p.Id == box.ProductionPlanId);
        var line = await _unitOfWork.Repository<Line>().GetByIdAsync(box.LineId, cancellationToken);
        var workStation = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(box.WorkStationId, cancellationToken);
        var planStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
            s => s.ProductionPlanId == box.ProductionPlanId && s.StageId == box.StageId, cancellationToken)).FirstOrDefault();

        return new PackingReprintBoxDto
        {
            BoxId = box.Id,
            Model = box.ModelSnapshot,
            PartName = box.PartNameSnapshot,
            Lot = plan.Lot,
            BoxNo = box.BoxNo,
            Quantity = box.ScannedQuantity,
            PackedAt = box.CompletedAtUtc,
            Week = box.CompletedAtUtc is { } packedAt ? ISOWeek.GetWeekOfYear(packedAt) : null,
            LineName = line?.Name ?? $"#{box.LineId}",
            WorkStationName = workStation?.Name ?? $"#{box.WorkStationId}",
            ProductionPlanId = box.ProductionPlanId,
            PlanStatus = planStage?.PlanStatus,
            ReprintCount = await CountReprintsAsync(box.Id, cancellationToken),
        };
    }

    public async Task<PackingLabelReprintResultDto> RecordLookupReprintAsync(
        CreatePackingLabelReprintRequest request, int userId, string userName, CancellationToken cancellationToken = default)
    {
        if (request.Copies is < 1 or > MaxCopies)
        {
            throw new BusinessRuleException($"Số bản in lại phải từ 1 đến {MaxCopies}.");
        }

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason is { Length: > MaxReasonLength })
        {
            throw new BusinessRuleException($"Lý do in lại tối đa {MaxReasonLength} ký tự.");
        }

        return await RecordAsync(
            request.PackingBoxId, request.WorkStationId, PackingLabelReprintSource.Lookup, request.Copies, reason, userId, userName, cancellationToken);
    }

    public Task<PackingLabelReprintResultDto> RecordQuickReprintAsync(int packingBoxId, int workStationId, CancellationToken cancellationToken = default)
        => RecordAsync(packingBoxId, workStationId, PackingLabelReprintSource.QuickReprint, copies: 1, reason: null, userId: null, userName: null, cancellationToken);

    private async Task<PackingLabelReprintResultDto> RecordAsync(
        int packingBoxId, int workStationId, PackingLabelReprintSource source, int copies, string? reason, int? userId, string? userName,
        CancellationToken cancellationToken)
    {
        var box = await _unitOfWork.Repository<PackingBox>().GetByIdAsync(packingBoxId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy thùng với Id = {packingBoxId}.");
        EnsureCompleted(box);

        _ = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

        await _unitOfWork.Repository<PackingLabelReprintLog>().AddAsync(new PackingLabelReprintLog
        {
            PackingBoxId = box.Id,
            WorkStationId = workStationId,
            Source = source,
            Copies = copies,
            Reason = reason,
            ReprintedByUserId = userId,
            ReprintedByUserName = userName,
            // Giờ local hệ thống (cùng quy ước PackingBox.OpenedAtUtc, API-Conventions mục 10).
            ReprintedAtUtc = _timeProvider.GetLocalNow().DateTime,
        }, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new PackingLabelReprintResultDto { PackingBoxId = box.Id, ReprintCount = await CountReprintsAsync(box.Id, cancellationToken) };
    }

    private static void EnsureCompleted(PackingBox box)
    {
        if (box.Status != PackingBoxStatus.Completed)
        {
            throw new BusinessRuleException(
                $"Thùng số {box.BoxNo} đang đóng dở ({box.ScannedQuantity}/{box.TargetQuantity}), chưa có tem để in lại.");
        }
    }

    private async Task<int> CountReprintsAsync(int boxId, CancellationToken cancellationToken)
        => (await _unitOfWork.Repository<PackingLabelReprintLog>().FindAsync(l => l.PackingBoxId == boxId, cancellationToken)).Count;

    private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToUpper();
}
