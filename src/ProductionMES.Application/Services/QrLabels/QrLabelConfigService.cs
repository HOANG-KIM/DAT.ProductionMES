using ClosedXML.Excel;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Storage;
using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.QrLabels;

/// <inheritdoc cref="IQrLabelConfigService"/>
public class QrLabelConfigService : IQrLabelConfigService
{
    private const string XlsxExtension = ".xlsx";

    /// <summary>Token duy nhất tem thông điện hỗ trợ ngoài <c>{{Model}}</c> (AC8).</summary>
    private static readonly string[] SupportedTokens = { "{{Model}}", PackingLabelTokens.QrCodeToken };

    private readonly IUnitOfWork _unitOfWork;
    private readonly ITesterLabelTemplateStorage _templateStorage;

    public QrLabelConfigService(IUnitOfWork unitOfWork, ITesterLabelTemplateStorage templateStorage)
    {
        _unitOfWork = unitOfWork;
        _templateStorage = templateStorage;
    }

    public async Task<QrLabelSettings> GetEffectiveSettingsAsync(CancellationToken cancellationToken = default)
    {
        var saved = (await _unitOfWork.Repository<QrLabelSettings>().GetAllAsync(cancellationToken)).FirstOrDefault();
        return saved ?? new QrLabelSettings();
    }

    public async Task<QrLabelConfigDto> GetConfigAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetEffectiveSettingsAsync(cancellationToken);
        var lines = await _unitOfWork.Repository<Line>().GetAllAsync(cancellationToken);
        var stations = await _unitOfWork.Repository<WorkStation>().GetAllAsync(cancellationToken);
        var lineCodes = await _unitOfWork.Repository<QrLabelLineCode>().GetAllAsync(cancellationToken);
        var stationCodes = await _unitOfWork.Repository<QrLabelEquipmentCode>().GetAllAsync(cancellationToken);
        var calibrations = await _unitOfWork.Repository<TesterLabelStationCalibration>().GetAllAsync(cancellationToken);

        return new QrLabelConfigDto
        {
            Settings = ToDto(settings),
            LineCodes = lines.OrderBy(l => l.Name).Select(l => new QrLabelLineCodeDto
            {
                LineId = l.Id,
                LineName = l.Name,
                Code = lineCodes.FirstOrDefault(c => c.LineId == l.Id)?.Code,
            }).ToList(),
            StationCodes = stations.OrderBy(s => s.Name).Select(s => new QrLabelStationCodeDto
            {
                WorkStationId = s.Id,
                WorkStationName = s.Name,
                LineId = s.LineId,
                UseArduino = s.UseArduino,
                Code = stationCodes.FirstOrDefault(c => c.WorkStationId == s.Id)?.Code,
                OffsetXMm = calibrations.FirstOrDefault(c => c.WorkStationId == s.Id)?.OffsetXMm ?? 0m,
                OffsetYMm = calibrations.FirstOrDefault(c => c.WorkStationId == s.Id)?.OffsetYMm ?? 0m,
                Rotate180 = calibrations.FirstOrDefault(c => c.WorkStationId == s.Id)?.Rotate180 ?? false,
            }).ToList(),
        };
    }

    public async Task<QrLabelConfigDto> UpdateConfigAsync(
        UpdateQrLabelConfigRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var settingsRepository = _unitOfWork.Repository<QrLabelSettings>();
        var existing = (await settingsRepository.GetAllAsync(cancellationToken)).FirstOrDefault();
        var settings = existing ?? new QrLabelSettings();

        var s = request.Settings;
        settings.IndustryCode = s.IndustryCode.Trim();
        settings.SupplierCode = s.SupplierCode.Trim();
        settings.ClassificationCode = s.ClassificationCode.Trim();
        settings.ProductionPlaceCode = s.ProductionPlaceCode.Trim();
        settings.ItemCount = s.ItemCount.Trim();
        settings.InspectionItemCode = s.InspectionItemCode.Trim();
        settings.MeasuredValue = s.MeasuredValue.Trim();
        settings.UpperLimit = s.UpperLimit.Trim();
        settings.LowerLimit = s.LowerLimit.Trim();
        settings.ReworkHistory = s.ReworkHistory.Trim();
        settings.YearCodeBaseYear = s.YearCodeBaseYear;
        settings.UpdatedAtUtc = DateTime.UtcNow;
        settings.UpdatedByUserName = updatedByUserName;

        if (existing is null)
        {
            await settingsRepository.AddAsync(settings, cancellationToken);
        }
        else
        {
            settingsRepository.Update(settings);
        }

        await UpsertCodesAsync(
            request.LineCodes,
            _unitOfWork.Repository<QrLabelLineCode>(),
            (c, id) => c.LineId == id,
            (id, code) => new QrLabelLineCode { LineId = id, Code = code },
            (c, code) => c.Code = code,
            cancellationToken);

        await UpsertCodesAsync(
            request.StationCodes,
            _unitOfWork.Repository<QrLabelEquipmentCode>(),
            (c, id) => c.WorkStationId == id,
            (id, code) => new QrLabelEquipmentCode { WorkStationId = id, Code = code },
            (c, code) => c.Code = code,
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetConfigAsync(cancellationToken);
    }

    private static async Task UpsertCodesAsync<TEntity>(
        IReadOnlyList<QrLabelCodeEntryRequest> entries,
        IRepository<TEntity> repository,
        Func<TEntity, int, bool> match,
        Func<int, string, TEntity> create,
        Action<TEntity, string> setCode,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var existing = await repository.GetAllAsync(cancellationToken);
        foreach (var entry in entries)
        {
            var code = entry.Code?.Trim();
            var current = existing.FirstOrDefault(e => match(e, entry.Id));

            if (string.IsNullOrEmpty(code))
            {
                if (current is not null)
                {
                    repository.Remove(current);
                }

                continue;
            }

            if (current is null)
            {
                await repository.AddAsync(create(entry.Id, code), cancellationToken);
            }
            else
            {
                setCode(current, code);
                repository.Update(current);
            }
        }
    }

    public async Task<IReadOnlyList<TesterLabelTemplateDto>> GetTemplatesAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        var templates = await _unitOfWork.Repository<TesterLabelTemplate>().GetAllAsync(cancellationToken);
        var inUse = await CountInUseStationsAsync(cancellationToken);
        return templates
            .Where(t => includeInactive || t.IsActive)
            .OrderBy(t => t.Name)
            .Select(t =>
            {
                var dto = ToDto(t);
                dto.InUseStationCount = inUse.GetValueOrDefault(t.Id);
                return dto;
            })
            .ToList();
    }

    /// <summary>Số trạm thông điện đang chạy kế hoạch (Running) dùng từng template (US-31/AC3). Key = TemplateId.</summary>
    private async Task<Dictionary<int, int>> CountInUseStationsAsync(CancellationToken cancellationToken)
    {
        var running = await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
            x => x.PlanStatus == PlanStatus.Running && x.TesterLabelTemplateId != null, cancellationToken);
        if (running.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        var testerStations = await _unitOfWork.Repository<WorkStation>().FindAsync(w => w.UseArduino, cancellationToken);
        return running
            .GroupBy(x => x.TesterLabelTemplateId!.Value)
            .ToDictionary(
                g => g.Key,
                g => testerStations.Count(w => g.Any(x => x.LineId == w.LineId && x.StageId == w.StageId)));
    }

    private static void RequireType(TesterLabelTemplate template, TesterLabelTemplateType expected, string message)
    {
        if (template.TemplateType != expected)
        {
            throw new BusinessRuleException(message);
        }
    }

    public async Task<TesterLabelTemplateDto> CreateDesignedTemplateAsync(
        SaveDesignedTesterLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        TesterLabelLayoutHelper.Validate(request.Name, request.LabelWidthMm, request.LabelHeightMm, request.Layout);
        var layout = TesterLabelLayoutHelper.Normalize(request.Layout);
        var now = DateTime.UtcNow;
        var template = new TesterLabelTemplate
        {
            Name = request.Name.Trim(),
            FileName = string.Empty,
            TemplateType = TesterLabelTemplateType.Designed,
            LabelWidthMm = request.LabelWidthMm,
            LabelHeightMm = request.LabelHeightMm,
            LayoutJson = TesterLabelLayoutHelper.Serialize(layout),
            IsActive = request.IsActive,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            UpdatedByUserName = updatedByUserName,
        };

        await _unitOfWork.Repository<TesterLabelTemplate>().AddAsync(template, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await AddRevisionAsync(template, "Create", null, updatedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(template);
    }

    public async Task<TesterLabelTemplateDto> UpdateDesignedTemplateAsync(
        int id, SaveDesignedTesterLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(id, cancellationToken);
        RequireType(template, TesterLabelTemplateType.Designed, "Chỉ sửa được template loại Thiết kế ở màn hình này.");
        TesterLabelLayoutHelper.Validate(request.Name, request.LabelWidthMm, request.LabelHeightMm, request.Layout);

        var before = SnapshotOf(template);
        template.Name = request.Name.Trim();
        template.IsActive = request.IsActive;
        template.LabelWidthMm = request.LabelWidthMm;
        template.LabelHeightMm = request.LabelHeightMm;
        template.LayoutJson = TesterLabelLayoutHelper.Serialize(TesterLabelLayoutHelper.Normalize(request.Layout));
        template.UpdatedAtUtc = DateTime.UtcNow;
        template.UpdatedByUserName = updatedByUserName;

        _unitOfWork.Repository<TesterLabelTemplate>().Update(template);
        await AddRevisionAsync(template, "Update", before, updatedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(template);
    }

    public async Task<TesterLabelTemplateDto> DuplicateDesignedTemplateAsync(
        int id, string newName, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var source = await GetTemplateAsync(id, cancellationToken);
        RequireType(source, TesterLabelTemplateType.Designed, "Chỉ nhân bản được template loại Thiết kế.");
        var layout = TesterLabelLayoutHelper.Deserialize(source.LayoutJson) ?? TesterLabelLayoutHelper.CreateDefault();
        return await CreateDesignedTemplateAsync(
            new SaveDesignedTesterLabelTemplateRequest
            {
                Name = newName,
                IsActive = true,
                LabelWidthMm = source.LabelWidthMm,
                LabelHeightMm = source.LabelHeightMm,
                Layout = layout,
            },
            updatedByUserName,
            cancellationToken);
    }

    public async Task<IReadOnlyList<TesterLabelTemplateRevisionDto>> GetTemplateRevisionsAsync(int id, CancellationToken cancellationToken = default)
    {
        await GetTemplateAsync(id, cancellationToken);
        var revisions = await _unitOfWork.Repository<TesterLabelTemplateRevision>().FindAsync(r => r.TemplateId == id, cancellationToken);
        return revisions
            .OrderByDescending(r => r.ChangedAtUtc).ThenByDescending(r => r.Id)
            .Select(r => new TesterLabelTemplateRevisionDto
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

    private static string SnapshotOf(TesterLabelTemplate t)
        => TesterLabelLayoutHelper.SerializeSnapshot(
            t.Name, t.IsActive, t.LabelWidthMm, t.LabelHeightMm,
            TesterLabelLayoutHelper.Deserialize(t.LayoutJson) ?? new TesterLabelLayoutDto());

    private async Task AddRevisionAsync(TesterLabelTemplate template, string action, string? beforeJson, string? changedBy, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<TesterLabelTemplateRevision>().AddAsync(
            new TesterLabelTemplateRevision
            {
                TemplateId = template.Id,
                ChangedAtUtc = DateTime.UtcNow,
                ChangedByUserName = changedBy,
                Action = action,
                BeforeJson = beforeJson,
                AfterJson = SnapshotOf(template),
            },
            cancellationToken);

    public async Task<TesterLabelCalibrationDto> GetStationCalibrationAsync(int workStationId, CancellationToken cancellationToken = default)
    {
        var current = (await _unitOfWork.Repository<TesterLabelStationCalibration>()
            .FindAsync(c => c.WorkStationId == workStationId, cancellationToken)).FirstOrDefault();
        return new TesterLabelCalibrationDto
        {
            WorkStationId = workStationId,
            OffsetXMm = current?.OffsetXMm ?? 0m,
            OffsetYMm = current?.OffsetYMm ?? 0m,
            Rotate180 = current?.Rotate180 ?? false,
        };
    }

    public async Task<TesterLabelCalibrationDto> UpdateStationCalibrationAsync(
        int workStationId, UpdateTesterLabelCalibrationRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        const decimal maxOffsetMm = 20m;
        if (request.OffsetXMm < -maxOffsetMm || request.OffsetXMm > maxOffsetMm || request.OffsetYMm < -maxOffsetMm || request.OffsetYMm > maxOffsetMm)
        {
            throw new BusinessRuleException($"Lệch X/Y phải trong khoảng -{maxOffsetMm:0} đến {maxOffsetMm:0} mm.");
        }

        var station = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");
        if (!station.UseArduino)
        {
            throw new BusinessRuleException("Trạm này không có máy thông điện — không có tem QR để chỉnh lệch.");
        }

        var offsetX = Math.Round(request.OffsetXMm, 1, MidpointRounding.AwayFromZero);
        var offsetY = Math.Round(request.OffsetYMm, 1, MidpointRounding.AwayFromZero);
        var repository = _unitOfWork.Repository<TesterLabelStationCalibration>();
        var current = (await repository.FindAsync(c => c.WorkStationId == workStationId, cancellationToken)).FirstOrDefault();
        var oldX = current?.OffsetXMm ?? 0m;
        var oldY = current?.OffsetYMm ?? 0m;
        var oldRotate = current?.Rotate180 ?? false;

        if (oldX != offsetX || oldY != offsetY || oldRotate != request.Rotate180)
        {
            var now = DateTime.UtcNow;
            if (current is null)
            {
                current = new TesterLabelStationCalibration { WorkStationId = workStationId };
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

            await _unitOfWork.Repository<TesterLabelCalibrationLog>().AddAsync(
                new TesterLabelCalibrationLog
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

        return new TesterLabelCalibrationDto { WorkStationId = workStationId, OffsetXMm = offsetX, OffsetYMm = offsetY, Rotate180 = request.Rotate180 };
    }

    public async Task<UploadTesterLabelTemplateResultDto> CreateTemplateAsync(
        string name, Stream content, string fileName, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BusinessRuleException("Phải nhập tên template tem.");
        }

        var bytes = await ReadXlsxAsync(content, fileName, cancellationToken);
        var now = DateTime.UtcNow;
        var template = new TesterLabelTemplate
        {
            Name = name.Trim(),
            FileName = Path.GetFileName(fileName),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            UpdatedByUserName = updatedByUserName,
        };

        await _unitOfWork.Repository<TesterLabelTemplate>().AddAsync(template, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        using (var saveStream = new MemoryStream(bytes))
        {
            await _templateStorage.SaveAsync(template.Id, saveStream, cancellationToken);
        }

        return new UploadTesterLabelTemplateResultDto { Template = ToDto(template), Warnings = ScanWarnings(bytes) };
    }

    public async Task<TesterLabelTemplateDto> UpdateTemplateAsync(
        int id, UpdateTesterLabelTemplateRequest request, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(id, cancellationToken);
        RequireType(template, TesterLabelTemplateType.Excel, "Template loại Thiết kế sửa ở màn hình thiết kế tem.");
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new BusinessRuleException("Phải nhập tên template tem.");
        }

        template.Name = request.Name.Trim();
        template.IsActive = request.IsActive;
        template.UpdatedAtUtc = DateTime.UtcNow;
        template.UpdatedByUserName = updatedByUserName;

        _unitOfWork.Repository<TesterLabelTemplate>().Update(template);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(template);
    }

    public async Task<UploadTesterLabelTemplateResultDto> ReplaceTemplateFileAsync(
        int id, Stream content, string fileName, string? updatedByUserName, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(id, cancellationToken);
        RequireType(template, TesterLabelTemplateType.Excel, "Template loại Thiết kế không có file .xlsx.");
        var bytes = await ReadXlsxAsync(content, fileName, cancellationToken);

        using (var saveStream = new MemoryStream(bytes))
        {
            await _templateStorage.SaveAsync(id, saveStream, cancellationToken);
        }

        template.FileName = Path.GetFileName(fileName);
        template.UpdatedAtUtc = DateTime.UtcNow;
        template.UpdatedByUserName = updatedByUserName;
        _unitOfWork.Repository<TesterLabelTemplate>().Update(template);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new UploadTesterLabelTemplateResultDto { Template = ToDto(template), Warnings = ScanWarnings(bytes) };
    }

    public async Task<(Stream Content, string FileName)> DownloadTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(id, cancellationToken);
        RequireType(template, TesterLabelTemplateType.Excel, "Template loại Thiết kế không có file .xlsx.");
        var stream = await _templateStorage.OpenReadAsync(id, cancellationToken)
            ?? throw new EntityNotFoundException($"Template \"{template.Name}\" chưa có file nào được tải lên.");
        return (stream, template.FileName);
    }

    private async Task<TesterLabelTemplate> GetTemplateAsync(int id, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<TesterLabelTemplate>().GetByIdAsync(id, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy template tem với Id = {id}.");

    private static async Task<byte[]> ReadXlsxAsync(Stream content, string fileName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(fileName) || !Path.GetExtension(fileName).Equals(XlsxExtension, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException("Chỉ chấp nhận file template tem định dạng .xlsx.");
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
        {
            throw new BusinessRuleException("File template đang tải lên rỗng, vui lòng chọn lại file.");
        }

        return buffer.ToArray();
    }

    /// <summary>Cảnh báo (không chặn lưu): thiếu <c>{{QrCode}}</c>, hoặc có token <c>{{...}}</c> ngoài <c>{{Model}}</c>/<c>{{QrCode}}</c>.</summary>
    private static IReadOnlyList<string> ScanWarnings(byte[] bytes)
    {
        var warnings = new List<string>();
        try
        {
            using var stream = new MemoryStream(bytes);
            using var workbook = new XLWorkbook(stream);
            var texts = workbook.Worksheets
                .SelectMany(w => w.CellsUsed(c => c.DataType == XLDataType.Text))
                .Select(c => c.GetString())
                .ToList();

            if (!texts.Any(t => t.Contains(PackingLabelTokens.QrCodeToken, StringComparison.Ordinal)))
            {
                warnings.Add("Template chưa có token {{QrCode}} — tem in ra sẽ không có ảnh QR.");
            }

            foreach (var text in texts)
            {
                var start = 0;
                while ((start = text.IndexOf("{{", start, StringComparison.Ordinal)) >= 0)
                {
                    var end = text.IndexOf("}}", start, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        break;
                    }

                    var token = text.Substring(start, end + 2 - start);
                    if (!SupportedTokens.Contains(token, StringComparer.Ordinal))
                    {
                        warnings.Add($"Token {token} không được hỗ trợ cho tem thông điện (chỉ {{{{Model}}}} và {{{{QrCode}}}}).");
                    }

                    start = end + 2;
                }
            }
        }
        catch (Exception)
        {
            warnings.Insert(0, "Không đọc được file như .xlsx hợp lệ — kiểm tra lại file template.");
        }

        return warnings.Distinct().ToList();
    }

    private static QrLabelSettingsDto ToDto(QrLabelSettings s) => new()
    {
        IndustryCode = s.IndustryCode,
        SupplierCode = s.SupplierCode,
        ClassificationCode = s.ClassificationCode,
        ProductionPlaceCode = s.ProductionPlaceCode,
        ItemCount = s.ItemCount,
        InspectionItemCode = s.InspectionItemCode,
        MeasuredValue = s.MeasuredValue,
        UpperLimit = s.UpperLimit,
        LowerLimit = s.LowerLimit,
        ReworkHistory = s.ReworkHistory,
        YearCodeBaseYear = s.YearCodeBaseYear,
    };

    private static TesterLabelTemplateDto ToDto(TesterLabelTemplate t) => new()
    {
        Id = t.Id,
        Name = t.Name,
        FileName = t.FileName,
        IsActive = t.IsActive,
        UpdatedAtUtc = t.UpdatedAtUtc,
        UpdatedByUserName = t.UpdatedByUserName,
        TemplateType = t.TemplateType,
        LabelWidthMm = t.LabelWidthMm,
        LabelHeightMm = t.LabelHeightMm,
        Layout = t.TemplateType == TesterLabelTemplateType.Designed ? TesterLabelLayoutHelper.Deserialize(t.LayoutJson) : null,
    };
}
