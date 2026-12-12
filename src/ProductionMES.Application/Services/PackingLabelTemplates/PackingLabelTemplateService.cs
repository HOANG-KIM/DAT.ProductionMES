using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.PackingLabelTemplates;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.PackingLabelTemplates;

/// <inheritdoc cref="IPackingLabelTemplateService"/>
public class PackingLabelTemplateService : IPackingLabelTemplateService
{
    /// <summary>Lệch in tối đa mỗi chiều (mm) — cùng giới hạn với tem thông điện (US-31).</summary>
    public const decimal MaxOffsetMm = 20m;

    private readonly IUnitOfWork _unitOfWork;

    public PackingLabelTemplateService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<PackingLabelTemplateDto>> GetAllAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        var templates = await _unitOfWork.Repository<PackingLabelTemplate>().GetAllAsync(cancellationToken);
        var usage = await GetUsageAsync(cancellationToken);
        return templates
            .Where(t => includeInactive || t.IsActive)
            .OrderBy(t => t.Name)
            .Select(t => ToDto(t, usage))
            .ToList();
    }

    public async Task<PackingLabelTemplateDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => ToDto(await GetTemplateAsync(id, cancellationToken), await GetUsageAsync(cancellationToken));

    public async Task<PackingLabelTemplateDto> CreateAsync(SavePackingLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
        => await CreateCoreAsync(request, "Create", updatedByUserName, cancellationToken);

    private async Task<PackingLabelTemplateDto> CreateCoreAsync(
        SavePackingLabelTemplateRequest request, string action, string? updatedByUserName, CancellationToken cancellationToken)
    {
        PackingLabelLayoutHelper.Validate(request.Name, request.LabelWidthMm, request.LabelHeightMm, request.Layout);
        await EnsureNameUniqueAsync(request.Name, null, cancellationToken);

        var now = DateTime.UtcNow;
        var template = new PackingLabelTemplate
        {
            Name = request.Name.Trim(),
            IsActive = request.IsActive,
            LabelWidthMm = request.LabelWidthMm,
            LabelHeightMm = request.LabelHeightMm,
            LayoutJson = PackingLabelLayoutHelper.Serialize(PackingLabelLayoutHelper.Normalize(request.Layout)),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            UpdatedByUserName = updatedByUserName,
        };

        await _unitOfWork.Repository<PackingLabelTemplate>().AddAsync(template, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await AddRevisionAsync(template, action, null, updatedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(template, new Dictionary<int, List<string>>());
    }

    public async Task<PackingLabelTemplateDto> UpdateAsync(
        int id, SavePackingLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(id, cancellationToken);
        PackingLabelLayoutHelper.Validate(request.Name, request.LabelWidthMm, request.LabelHeightMm, request.Layout);
        await EnsureNameUniqueAsync(request.Name, id, cancellationToken);

        var usage = await GetUsageAsync(cancellationToken);
        if (template.IsActive && !request.IsActive && usage.TryGetValue(id, out var models) && models.Count > 0)
        {
            throw new BusinessRuleException(
                $"Mẫu đang dùng cho {models.Count} Model — dùng chức năng \"Ngừng dùng\" để chọn mẫu thay thế cho các Model này.");
        }

        var before = SnapshotOf(template);
        template.Name = request.Name.Trim();
        template.IsActive = request.IsActive;
        template.LabelWidthMm = request.LabelWidthMm;
        template.LabelHeightMm = request.LabelHeightMm;
        template.LayoutJson = PackingLabelLayoutHelper.Serialize(PackingLabelLayoutHelper.Normalize(request.Layout));
        template.UpdatedAtUtc = DateTime.UtcNow;
        template.UpdatedByUserName = updatedByUserName;

        _unitOfWork.Repository<PackingLabelTemplate>().Update(template);
        await AddRevisionAsync(template, "Update", before, updatedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(template, usage);
    }

    public async Task<PackingLabelTemplateDto> DuplicateAsync(int id, string newName, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var source = await GetTemplateAsync(id, cancellationToken);
        return await CreateCoreAsync(
            new SavePackingLabelTemplateRequest
            {
                Name = newName,
                IsActive = true,
                LabelWidthMm = source.LabelWidthMm,
                LabelHeightMm = source.LabelHeightMm,
                Layout = PackingLabelLayoutHelper.Deserialize(source.LayoutJson),
            },
            "Duplicate",
            updatedByUserName,
            cancellationToken);
    }

    public async Task<PackingLabelTemplateDto> DeactivateAsync(
        int id, int? replacementTemplateId, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(id, cancellationToken);
        var configRepository = _unitOfWork.Repository<PackingModelConfig>();
        var affected = await configRepository.FindAsync(
            c => c.LabelTemplateType == PackingLabelTemplateType.Designed && c.PackingLabelTemplateId == id, cancellationToken);

        if (affected.Count > 0)
        {
            if (replacementTemplateId is not { } replacementId)
            {
                throw new BusinessRuleException(
                    $"Mẫu đang dùng cho {affected.Count} Model ({string.Join(", ", affected.Select(c => c.Model).OrderBy(m => m))}) — phải chọn mẫu thay thế.");
            }

            if (replacementId == id)
            {
                throw new BusinessRuleException("Mẫu thay thế phải khác mẫu đang ngừng dùng.");
            }

            var replacement = await _unitOfWork.Repository<PackingLabelTemplate>().GetByIdAsync(replacementId, cancellationToken);
            if (replacement is null || !replacement.IsActive)
            {
                throw new BusinessRuleException("Mẫu thay thế không tồn tại hoặc đã ngừng dùng — chọn mẫu khác.");
            }

            var now = DateTime.UtcNow;
            foreach (var config in affected)
            {
                config.PackingLabelTemplateId = replacementId;
                config.UpdatedAtUtc = now;
                config.UpdatedByUserName = updatedByUserName;
                configRepository.Update(config);
            }
        }

        if (template.IsActive)
        {
            var before = SnapshotOf(template);
            template.IsActive = false;
            template.UpdatedAtUtc = DateTime.UtcNow;
            template.UpdatedByUserName = updatedByUserName;
            _unitOfWork.Repository<PackingLabelTemplate>().Update(template);
            await AddRevisionAsync(template, "Deactivate", before, updatedByUserName, cancellationToken);
        }

        // 1 lần SaveChanges: chuyển Model + ngừng dùng mẫu cùng 1 transaction, không có lúc Model trỏ vào mẫu đã ngừng.
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(template, await GetUsageAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<PackingLabelTemplateRevisionDto>> GetRevisionsAsync(int id, CancellationToken cancellationToken = default)
    {
        await GetTemplateAsync(id, cancellationToken);
        var revisions = await _unitOfWork.Repository<PackingLabelTemplateRevision>().FindAsync(r => r.TemplateId == id, cancellationToken);
        return revisions
            .OrderByDescending(r => r.ChangedAtUtc).ThenByDescending(r => r.Id)
            .Select(r => new PackingLabelTemplateRevisionDto
            {
                Id = r.Id,
                TemplateId = r.TemplateId,
                ChangedAtUtc = r.ChangedAtUtc,
                ChangedByUserName = r.ChangedByUserName,
                Action = r.Action,
                BeforeJson = r.BeforeJson,
                AfterJson = r.AfterJson,
            })
            .ToList();
    }

    public async Task<IReadOnlyList<PackingLabelCalibrationDto>> GetCalibrationsAsync(CancellationToken cancellationToken = default)
    {
        var packingStageIds = (await _unitOfWork.Repository<Stage>().FindAsync(s => s.IsPackingStage, cancellationToken)).Select(s => s.Id).ToList();
        var stations = await _unitOfWork.Repository<WorkStation>().FindAsync(w => packingStageIds.Contains(w.StageId), cancellationToken);
        var calibrations = await _unitOfWork.Repository<PackingLabelStationCalibration>().GetAllAsync(cancellationToken);
        return stations
            .OrderBy(s => s.Name)
            .Select(s => ToCalibrationDto(s, calibrations.FirstOrDefault(c => c.WorkStationId == s.Id)))
            .ToList();
    }

    public async Task<PackingLabelCalibrationDto> GetStationCalibrationAsync(int workStationId, CancellationToken cancellationToken = default)
    {
        var station = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");
        var current = (await _unitOfWork.Repository<PackingLabelStationCalibration>()
            .FindAsync(c => c.WorkStationId == workStationId, cancellationToken)).FirstOrDefault();
        return ToCalibrationDto(station, current);
    }

    public async Task<PackingLabelCalibrationDto> UpdateStationCalibrationAsync(
        int workStationId, UpdatePackingLabelCalibrationRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        if (Math.Abs(request.OffsetXMm) > MaxOffsetMm || Math.Abs(request.OffsetYMm) > MaxOffsetMm)
        {
            throw new BusinessRuleException($"Lệch X/Y phải trong khoảng -{MaxOffsetMm:0} đến {MaxOffsetMm:0} mm.");
        }

        var station = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");
        var stage = await _unitOfWork.Repository<Stage>().GetByIdAsync(station.StageId, cancellationToken);
        if (stage is null || !stage.IsPackingStage)
        {
            throw new BusinessRuleException("Trạm này không thuộc công đoạn Đóng thùng — không có tem thùng để chỉnh lệch.");
        }

        var offsetX = Math.Round(request.OffsetXMm, 1, MidpointRounding.AwayFromZero);
        var offsetY = Math.Round(request.OffsetYMm, 1, MidpointRounding.AwayFromZero);
        var repository = _unitOfWork.Repository<PackingLabelStationCalibration>();
        var current = (await repository.FindAsync(c => c.WorkStationId == workStationId, cancellationToken)).FirstOrDefault();
        var oldX = current?.OffsetXMm ?? 0m;
        var oldY = current?.OffsetYMm ?? 0m;
        var oldRotate = current?.Rotate180 ?? false;

        if (oldX != offsetX || oldY != offsetY || oldRotate != request.Rotate180)
        {
            var now = DateTime.UtcNow;
            if (current is null)
            {
                current = new PackingLabelStationCalibration { WorkStationId = workStationId };
                await repository.AddAsync(current, cancellationToken);
            }
            else
            {
                repository.Update(current);
            }

            current.OffsetXMm = offsetX;
            current.OffsetYMm = offsetY;
            current.Rotate180 = request.Rotate180;
            current.UpdatedAtUtc = now;
            current.UpdatedByUserName = updatedByUserName;

            await _unitOfWork.Repository<PackingLabelCalibrationLog>().AddAsync(
                new PackingLabelCalibrationLog
                {
                    WorkStationId = workStationId,
                    ChangedAtUtc = now,
                    ChangedByUserName = updatedByUserName,
                    OldOffsetXMm = oldX,
                    OldOffsetYMm = oldY,
                    OldRotate180 = oldRotate,
                    NewOffsetXMm = offsetX,
                    NewOffsetYMm = offsetY,
                    NewRotate180 = request.Rotate180,
                },
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return ToCalibrationDto(station, current);
    }

    public async Task<PackingLabelPrintSpecDto> GetTestPrintSpecAsync(int workStationId, int? templateId, CancellationToken cancellationToken = default)
    {
        var station = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

        var resolvedTemplateId = templateId ?? await ResolveRunningTemplateIdAsync(station, cancellationToken);
        var data = PackingLabelLayoutHelper.SampleData(DateTime.Now);
        data.LineName = (await _unitOfWork.Repository<Line>().GetByIdAsync(station.LineId, cancellationToken))?.Name ?? data.LineName;
        data.WorkStationName = station.Name;
        return await BuildPrintSpecAsync(resolvedTemplateId, data, workStationId, isTest: true, cancellationToken);
    }

    /// <summary>Mẫu Thiết kế của Model thuộc kế hoạch Running tại trạm — In thử không chỉ định mẫu.</summary>
    private async Task<int> ResolveRunningTemplateIdAsync(WorkStation station, CancellationToken cancellationToken)
    {
        var running = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
            x => x.LineId == station.LineId && x.StageId == station.StageId && x.PlanStatus == PlanStatus.Running, cancellationToken)).FirstOrDefault()
            ?? throw new BusinessRuleException("Trạm chưa có kế hoạch đang chạy — chọn mẫu tem để in thử.");
        var plan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(running.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {running.ProductionPlanId}.");

        var normalized = plan.Model.Trim().ToUpperInvariant();
        var config = (await _unitOfWork.Repository<PackingModelConfig>().FindAsync(c => c.ModelNormalized == normalized, cancellationToken)).FirstOrDefault()
            ?? throw new BusinessRuleException($"Model \"{plan.Model}\" chưa có Quy cách đóng gói — chọn mẫu tem để in thử.");
        if (config.LabelTemplateType != PackingLabelTemplateType.Designed || config.PackingLabelTemplateId is not { } id)
        {
            throw new BusinessRuleException($"Model \"{plan.Model}\" đang dùng mẫu tem Excel — In thử chỉ áp dụng cho mẫu Thiết kế, chọn mẫu để in thử.");
        }

        return id;
    }

    public async Task<PackingLabelPrintSpecDto> BuildPrintSpecAsync(
        int templateId, PackingLabelData data, int workStationId, bool isTest, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(templateId, cancellationToken);
        var calibration = (await _unitOfWork.Repository<PackingLabelStationCalibration>()
            .FindAsync(c => c.WorkStationId == workStationId, cancellationToken)).FirstOrDefault();

        return new PackingLabelPrintSpecDto
        {
            TemplateType = PackingLabelTemplateType.Designed,
            IsTest = isTest,
            BoxNo = data.BoxNo,
            TemplateName = template.Name,
            LabelWidthMm = template.LabelWidthMm,
            LabelHeightMm = template.LabelHeightMm,
            Layout = PackingLabelLayoutHelper.MergeTokens(
                PackingLabelLayoutHelper.Deserialize(template.LayoutJson), PackingLabelGenerator.BuildReplacements(data)),
            QrContent = PackingLabelGenerator.BuildQrContent(data),
            OffsetXMm = calibration?.OffsetXMm ?? 0m,
            OffsetYMm = calibration?.OffsetYMm ?? 0m,
            Rotate180 = calibration?.Rotate180 ?? false,
        };
    }

    private async Task<PackingLabelTemplate> GetTemplateAsync(int id, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<PackingLabelTemplate>().GetByIdAsync(id, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy mẫu tem đóng thùng với Id = {id}.");

    private async Task EnsureNameUniqueAsync(string name, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim().ToUpperInvariant();
        var all = await _unitOfWork.Repository<PackingLabelTemplate>().GetAllAsync(cancellationToken);
        if (all.Any(t => t.Id != excludeId && t.Name.Trim().ToUpperInvariant() == normalized))
        {
            throw new BusinessRuleException($"Đã có mẫu tem tên \"{name.Trim()}\" — chọn tên khác.");
        }
    }

    /// <summary>TemplateId -> các Model đang chọn mẫu (chỉ Model loại Designed).</summary>
    private async Task<Dictionary<int, List<string>>> GetUsageAsync(CancellationToken cancellationToken)
    {
        var configs = await _unitOfWork.Repository<PackingModelConfig>().FindAsync(
            c => c.LabelTemplateType == PackingLabelTemplateType.Designed && c.PackingLabelTemplateId != null, cancellationToken);
        return configs
            .GroupBy(c => c.PackingLabelTemplateId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(c => c.Model).OrderBy(m => m).ToList());
    }

    private static string SnapshotOf(PackingLabelTemplate t)
        => PackingLabelLayoutHelper.SerializeSnapshot(t.Name, t.IsActive, t.LabelWidthMm, t.LabelHeightMm, PackingLabelLayoutHelper.Deserialize(t.LayoutJson));

    private async Task AddRevisionAsync(PackingLabelTemplate template, string action, string? beforeJson, string? changedBy, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<PackingLabelTemplateRevision>().AddAsync(
            new PackingLabelTemplateRevision
            {
                TemplateId = template.Id,
                ChangedAtUtc = DateTime.UtcNow,
                ChangedByUserName = changedBy,
                Action = action,
                BeforeJson = beforeJson,
                AfterJson = SnapshotOf(template),
            },
            cancellationToken);

    private static PackingLabelTemplateDto ToDto(PackingLabelTemplate t, IReadOnlyDictionary<int, List<string>> usage) => new()
    {
        Id = t.Id,
        Name = t.Name,
        IsActive = t.IsActive,
        LabelWidthMm = t.LabelWidthMm,
        LabelHeightMm = t.LabelHeightMm,
        Layout = PackingLabelLayoutHelper.Deserialize(t.LayoutJson),
        UpdatedAtUtc = t.UpdatedAtUtc,
        UpdatedByUserName = t.UpdatedByUserName,
        InUseModels = usage.TryGetValue(t.Id, out var models) ? models : Array.Empty<string>(),
    };

    private static PackingLabelCalibrationDto ToCalibrationDto(WorkStation station, PackingLabelStationCalibration? c) => new()
    {
        WorkStationId = station.Id,
        WorkStationName = station.Name,
        OffsetXMm = c?.OffsetXMm ?? 0m,
        OffsetYMm = c?.OffsetYMm ?? 0m,
        Rotate180 = c?.Rotate180 ?? false,
        UpdatedAtUtc = c?.UpdatedAtUtc,
        UpdatedByUserName = c?.UpdatedByUserName,
    };
}
