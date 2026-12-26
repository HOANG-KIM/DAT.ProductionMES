using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Storage;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.QrLabels;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.Testers;

/// <inheritdoc cref="ITesterLabelService"/>
public class TesterLabelService : ITesterLabelService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILotTagSequenceGenerator _sequenceGenerator;
    private readonly IQrLabelConfigService _configService;
    private readonly ITesterLabelTemplateStorage _templateStorage;
    private readonly IPackingLabelGenerator _labelGenerator;
    private readonly Func<DateTime> _now;

    public TesterLabelService(
        IUnitOfWork unitOfWork,
        ILotTagSequenceGenerator sequenceGenerator,
        IQrLabelConfigService configService,
        ITesterLabelTemplateStorage templateStorage,
        IPackingLabelGenerator labelGenerator)
        : this(unitOfWork, sequenceGenerator, configService, templateStorage, labelGenerator, () => DateTime.Now)
    {
    }

    /// <summary>Cho phép test cố định "giờ hiện tại" (giờ local — cùng quy ước <c>Scan.ScannedAtUtc</c>).</summary>
    public TesterLabelService(
        IUnitOfWork unitOfWork,
        ILotTagSequenceGenerator sequenceGenerator,
        IQrLabelConfigService configService,
        ITesterLabelTemplateStorage templateStorage,
        IPackingLabelGenerator labelGenerator,
        Func<DateTime> now)
    {
        _unitOfWork = unitOfWork;
        _sequenceGenerator = sequenceGenerator;
        _configService = configService;
        _templateStorage = templateStorage;
        _labelGenerator = labelGenerator;
        _now = now;
    }

    public async Task<TesterLabelDto> IssueAsync(int workStationId, IssueTesterLabelRequest request, CancellationToken cancellationToken = default)
    {
        var station = await GetTesterStationAsync(workStationId, cancellationToken);
        if (!station.TesterEnabled)
        {
            throw new BusinessRuleException("Công tắc máy thông điện của trạm đang TẮT (Bypass) — dùng chức năng in tay có Tổ trưởng duyệt.");
        }

        var tags = _unitOfWork.Repository<GeneratedTag>();

        // AC10: cùng (BootId, Seq) -> trả đúng tem cũ, không cấp số mới (retry an toàn).
        var sameKey = (await tags.FindAsync(
                t => t.WorkStationId == station.Id && t.TesterBootId == request.TesterBootId && t.TesterSeq == request.TesterSeq,
                cancellationToken))
            .FirstOrDefault(t => t.Status != GeneratedTagStatus.Cancelled);
        if (sameKey is not null)
        {
            return ToDto(sameKey, isReused: false);
        }

        // AC14: tối đa 1 tem Chờ dán / trạm — dùng lại cho kết quả OK mới, KHÔNG cấp số mới. Thời gian trong mã giữ nguyên.
        var pending = await FindPendingAsync(station.Id, cancellationToken);
        if (pending is not null)
        {
            pending.TesterBootId = request.TesterBootId;
            pending.TesterSeq = request.TesterSeq;
            tags.Update(pending);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return ToDto(pending, isReused: true);
        }

        var context = await ResolveContextAsync(station, cancellationToken);

        var end = request.TestEndedAt;
        var start = request.TestStartedAt;
        var estimated = start is null || start.Value > end;
        if (estimated)
        {
            start = end - TimeSpan.FromSeconds((double)context.Plan.TaktTimeSeconds);
        }

        var measured = new SampleMeasurement(request.GoldenCrc?.Trim().ToUpperInvariant(), request.Nets, request.FirmwareVersion);
        var tag = await TryIssueSampleAsync(
                station, context, start!.Value, end, estimated, request.TesterBootId, request.TesterSeq,
                isManual: false, approvedBy: null, measured, cancellationToken)
            ?? await CreateTagAsync(
                station, context, start.Value, end, estimated, request.TesterBootId, request.TesterSeq,
                isManual: false, approvedBy: null, sample: null, cancellationToken);
        return ToDto(tag, isReused: false);
    }

    public async Task<TesterLabelDto?> GetPendingAsync(int workStationId, CancellationToken cancellationToken = default)
    {
        var pending = await FindPendingAsync(workStationId, cancellationToken);
        return pending is null ? null : ToDto(pending, isReused: false);
    }

    public async Task<TesterLabelDto> IssueManualAsync(int workStationId, string approvedByUserName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(approvedByUserName))
        {
            throw new BusinessRuleException("Thiếu thông tin người duyệt (yêu cầu đăng nhập Tổ trưởng hợp lệ).");
        }

        var station = await GetTesterStationAsync(workStationId, cancellationToken);
        if (station.TesterEnabled)
        {
            throw new BusinessRuleException("In tay chỉ dùng khi công tắc máy thông điện TẮT (Bypass). Khi máy đang BẬT, tem được in tự động sau khi thông điện OK.");
        }

        // AC18: có tem chờ dán -> không cấp mã mới, phải dán/quét tem đó.
        var pending = await FindPendingAsync(station.Id, cancellationToken);
        if (pending is not null)
        {
            throw new BusinessRuleException(
                $"Còn tem chờ dán số {TesterTagCodeBuilder.FormatSequence(pending.SequenceNumber)} — dán và quét tem này (hoặc bấm In lại), không cấp tem mới.");
        }

        var context = await ResolveContextAsync(station, cancellationToken);
        var end = _now();
        var start = end - TimeSpan.FromSeconds((double)context.Plan.TaktTimeSeconds);

        var tag = await TryIssueSampleAsync(
                station, context, start, end, estimated: true, bootId: null, seq: null,
                isManual: true, approvedBy: approvedByUserName.Trim(), new SampleMeasurement(null, null, null), cancellationToken)
            ?? await CreateTagAsync(
                station, context, start, end, estimated: true, bootId: null, seq: null,
                isManual: true, approvedBy: approvedByUserName.Trim(), sample: null, cancellationToken);

        await AddEventAsync(TesterEventType.LabelManualPrint, station.Id, tag.TagCode, null, $"In tay tem số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)}", approvedByUserName.Trim());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(tag, isReused: false);
    }

    public async Task<TesterLabelDto> RegisterPrintedAsync(int workStationId, int labelId, CancellationToken cancellationToken = default)
    {
        var tag = await GetOwnTagAsync(workStationId, labelId, cancellationToken);
        if (tag.PrintCount == 0)
        {
            tag.PrintCount = 1;
            _unitOfWork.Repository<GeneratedTag>().Update(tag);
            await AddEventAsync(TesterEventType.LabelPrinted, workStationId, tag.TagCode, tag.TesterSeq, $"In tem số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)}", null);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return ToDto(tag, isReused: false);
    }

    public async Task<TesterLabelDto> ReprintAsync(int workStationId, int labelId, string? approvedByUserName, CancellationToken cancellationToken = default)
    {
        var tag = await GetOwnTagAsync(workStationId, labelId, cancellationToken);
        if (tag.Status != GeneratedTagStatus.Pending && !IsUnsavedSample(tag))
        {
            throw new BusinessRuleException("Chỉ in lại được tem đang Chờ dán.");
        }

        // PrintCount = 0: lần in đầu bị lỗi -> lần này vẫn là lần in đầu, không tính lượt in lại (AC11).
        if (tag.PrintCount == 0)
        {
            return await RegisterPrintedAsync(workStationId, labelId, cancellationToken);
        }

        // AC13 (đổi 06/11/2026): MỌI lần in lại đều cần Tổ trưởng duyệt.
        if (string.IsNullOrWhiteSpace(approvedByUserName))
        {
            throw new BusinessRuleException("In lại tem cần Tổ trưởng duyệt.");
        }

        tag.PrintCount++;
        _unitOfWork.Repository<GeneratedTag>().Update(tag);
        await AddEventAsync(
            TesterEventType.LabelReprinted, workStationId, tag.TagCode, tag.TesterSeq,
            $"In lại tem số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)} lần thứ {tag.PrintCount - 1}",
            approvedByUserName.Trim());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(tag, isReused: false);
    }

    public async Task<TesterLabelDto> CancelAsync(int workStationId, int labelId, string reason, string cancelledByUserName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new BusinessRuleException("Phải nhập lý do hủy tem.");
        }

        if (string.IsNullOrWhiteSpace(cancelledByUserName))
        {
            throw new BusinessRuleException("Thiếu thông tin người duyệt (yêu cầu đăng nhập Tổ trưởng hợp lệ).");
        }

        var tag = await GetOwnTagAsync(workStationId, labelId, cancellationToken);
        if (tag.Status != GeneratedTagStatus.Pending)
        {
            throw new BusinessRuleException("Chỉ hủy được tem đang Chờ dán.");
        }

        tag.Status = GeneratedTagStatus.Cancelled;
        tag.CancelledAt = _now();
        tag.CancelledBy = cancelledByUserName.Trim();
        tag.CancelReason = reason.Trim();
        _unitOfWork.Repository<GeneratedTag>().Update(tag);
        await AddEventAsync(TesterEventType.LabelCancelled, workStationId, tag.TagCode, tag.TesterSeq, $"Hủy tem số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)}: {tag.CancelReason}", tag.CancelledBy);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(tag, isReused: false);
    }

    public async Task<(byte[] Content, string FileName)> RenderAsync(int workStationId, int labelId, CancellationToken cancellationToken = default)
        => await RenderTagAsync(await GetOwnTagAsync(workStationId, labelId, cancellationToken), cancellationToken);

    private async Task<(byte[] Content, string FileName)> RenderTagAsync(GeneratedTag tag, CancellationToken cancellationToken)
    {
        var template = await _unitOfWork.Repository<TesterLabelTemplate>().GetByIdAsync(tag.TemplateId, cancellationToken);
        if (template is { TemplateType: TesterLabelTemplateType.Designed })
        {
            throw new BusinessRuleException("Template tem loại Thiết kế do trạm tự vẽ và in — không có file .xlsx để tải.");
        }

        await using var stream = await _templateStorage.OpenReadAsync(tag.TemplateId, cancellationToken)
            ?? throw new BusinessRuleException("Template tem đã chọn không còn file trên server — vào cấu hình tem QR để tải lại template.");
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);

        var content = _labelGenerator.GenerateFromTokens(
            buffer.ToArray(),
            new[] { ("{{Model}}", TesterTagCodeBuilder.ToLabelModelText(tag.Model, tag.Revision)) },
            tag.TagCode,
            QrImageOptions.Tester);
        return (content, $"tem-thong-dien-{tag.Id}.xlsx");
    }

    public async Task<TesterLabelPrintSpecDto> GetPrintSpecAsync(int workStationId, int labelId, CancellationToken cancellationToken = default)
        => await BuildTagPrintSpecAsync(workStationId, await GetOwnTagAsync(workStationId, labelId, cancellationToken), cancellationToken);

    private async Task<TesterLabelPrintSpecDto> BuildTagPrintSpecAsync(int workStationId, GeneratedTag tag, CancellationToken cancellationToken)
    {
        var template = await _unitOfWork.Repository<TesterLabelTemplate>().GetByIdAsync(tag.TemplateId, cancellationToken)
            ?? throw new BusinessRuleException("Template tem đã chọn không còn tồn tại — vào cấu hình tem QR để kiểm tra.");
        return await BuildPrintSpecAsync(workStationId, template, TesterTagCodeBuilder.ToLabelModelText(tag.Model, tag.Revision), tag.TagCode, isTest: false, cancellationToken);
    }

    public async Task<TesterLabelPrintSpecDto> GetTestPrintSpecAsync(int workStationId, CancellationToken cancellationToken = default)
    {
        var station = await GetTesterStationAsync(workStationId, cancellationToken);
        var planStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.LineId == station.LineId && x.StageId == station.StageId && x.PlanStatus == PlanStatus.Running, cancellationToken))
            .FirstOrDefault();
        if (planStage?.TesterLabelTemplateId is not { } templateId)
        {
            throw new BusinessRuleException("Trạm chưa có kế hoạch đang chạy kèm template tem QR — chọn kế hoạch và template trước khi In thử.");
        }

        var template = await _unitOfWork.Repository<TesterLabelTemplate>().GetByIdAsync(templateId, cancellationToken)
            ?? throw new BusinessRuleException("Template tem QR đã chọn không còn tồn tại.");
        if (template.TemplateType != TesterLabelTemplateType.Designed)
        {
            throw new BusinessRuleException("In thử chỉ dùng cho template loại Thiết kế (template Excel in bằng file .xlsx).");
        }

        return await BuildPrintSpecAsync(workStationId, template, TesterLabelSamples.ModelText, TesterLabelSamples.QrCode, isTest: true, cancellationToken);
    }

    private async Task<TesterLabelPrintSpecDto> BuildPrintSpecAsync(
        int workStationId, TesterLabelTemplate template, string modelText, string tagCode, bool isTest, CancellationToken cancellationToken)
    {
        if (template.TemplateType != TesterLabelTemplateType.Designed)
        {
            return new TesterLabelPrintSpecDto { TemplateType = TesterLabelTemplateType.Excel, TagCode = tagCode, ModelText = modelText, IsTest = isTest };
        }

        var calibration = await _configService.GetStationCalibrationAsync(workStationId, cancellationToken);
        return new TesterLabelPrintSpecDto
        {
            TemplateType = TesterLabelTemplateType.Designed,
            IsTest = isTest,
            TagCode = tagCode,
            ModelText = modelText,
            LabelWidthMm = template.LabelWidthMm,
            LabelHeightMm = template.LabelHeightMm,
            Layout = TesterLabelLayoutHelper.Deserialize(template.LayoutJson),
            OffsetXMm = calibration?.OffsetXMm ?? 0m,
            OffsetYMm = calibration?.OffsetYMm ?? 0m,
            Rotate180 = calibration?.Rotate180 ?? false,
        };
    }

    public async Task ConfirmByTagCodeAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default)
    {
        var matches = await _unitOfWork.Repository<GeneratedTag>().FindAsync(
            t => t.WorkStationId == workStationId && t.TagCode == tagCode && t.Status == GeneratedTagStatus.Pending,
            cancellationToken);

        if (matches.Count == 0)
        {
            return;
        }

        foreach (var tag in matches)
        {
            tag.Status = GeneratedTagStatus.Confirmed;
            tag.ConfirmedAt = _now();
            _unitOfWork.Repository<GeneratedTag>().Update(tag);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    // ---------------------------------------------------------------------------------------------------------
    // US-45: in lại tem Đã xác nhận (tem đã dán bị mất chữ) ở trạm bất kỳ
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>Lý do in lại nằm trong <see cref="TesterEventLog.Detail"/> (500) cùng phần mô tả.</summary>
    private const int MaxReprintReasonLength = 200;

    public async Task<ConfirmedLabelDto> FindConfirmedAsync(int printWorkStationId, string tagCode, CancellationToken cancellationToken = default)
    {
        await EnsureStationExistsAsync(printWorkStationId, cancellationToken);

        var code = (tagCode ?? string.Empty).Trim();
        if (code.Length == 0)
        {
            throw new BusinessRuleException("Chưa quét mã tem.");
        }

        // Collation MySQL không phân biệt hoa/thường -> so lại nguyên văn. Mã trùng (hiếm) thì ưu tiên tem còn hiệu lực.
        var tag = (await _unitOfWork.Repository<GeneratedTag>().FindAsync(t => t.TagCode == code, cancellationToken))
            .Where(t => string.Equals(t.TagCode, code, StringComparison.Ordinal))
            .OrderByDescending(t => t.Status == GeneratedTagStatus.Confirmed)
            .ThenByDescending(t => t.Id)
            .FirstOrDefault()
            ?? throw new EntityNotFoundException("Không tìm thấy tem này trong hệ thống.");
        EnsureConfirmed(tag);

        var issuedStation = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(tag.WorkStationId, cancellationToken);
        return new ConfirmedLabelDto
        {
            Id = tag.Id,
            TagCode = tag.TagCode,
            SequenceDisplay = TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber),
            Model = tag.Model,
            Revision = tag.Revision,
            Lot = tag.Lot,
            CreatedAt = tag.CreatedAt,
            IssuedWorkStationName = issuedStation?.Name ?? $"#{tag.WorkStationId}",
            PrintCount = tag.PrintCount,
            PrintSpec = await BuildTagPrintSpecAsync(printWorkStationId, tag, cancellationToken),
        };
    }

    public async Task<(byte[] Content, string FileName)> RenderConfirmedAsync(int labelId, CancellationToken cancellationToken = default)
        => await RenderTagAsync(await GetConfirmedTagAsync(labelId, cancellationToken), cancellationToken);

    public async Task<TesterLabelDto> RecordConfirmedReprintAsync(
        int printWorkStationId, int labelId, string reason, string printedByUserName, CancellationToken cancellationToken = default)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (trimmedReason.Length is 0 or > MaxReprintReasonLength)
        {
            throw new BusinessRuleException($"Phải nhập lý do in lại (tối đa {MaxReprintReasonLength} ký tự).");
        }

        EnsureUser(printedByUserName);
        await EnsureStationExistsAsync(printWorkStationId, cancellationToken);
        var tag = await GetConfirmedTagAsync(labelId, cancellationToken);

        tag.PrintCount++;
        _unitOfWork.Repository<GeneratedTag>().Update(tag);
        await AddEventAsync(
            TesterEventType.LabelReprinted, printWorkStationId, tag.TagCode, tag.TesterSeq,
            $"In lại tem đã xác nhận số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)}, lần in thứ {tag.PrintCount}. Lý do: {trimmedReason}",
            printedByUserName.Trim());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(tag, isReused: false);
    }

    public async Task VerifyConfirmedReprintAsync(
        int printWorkStationId, int labelId, string scannedTagCode, bool textConfirmed, string verifiedByUserName, CancellationToken cancellationToken = default)
    {
        EnsureUser(verifiedByUserName);
        await EnsureStationExistsAsync(printWorkStationId, cancellationToken);
        var tag = await GetConfirmedTagAsync(labelId, cancellationToken);

        if (!string.Equals(tag.TagCode, (scannedTagCode ?? string.Empty).Trim(), StringComparison.Ordinal))
        {
            throw new BusinessRuleException("SAI TEM — mã quét từ tem mới không khớp tem cần in lại.");
        }

        if (!textConfirmed)
        {
            throw new BusinessRuleException("Chưa xác nhận chữ trên tem mới rõ và đúng.");
        }

        await AddEventAsync(
            TesterEventType.LabelReprintVerified, printWorkStationId, tag.TagCode, tag.TesterSeq,
            $"Đã kiểm tra tem in lại số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)}, lần in thứ {tag.PrintCount}: mã khớp, chữ rõ",
            verifiedByUserName.Trim());
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<GeneratedTag> GetConfirmedTagAsync(int labelId, CancellationToken cancellationToken)
    {
        var tag = await _unitOfWork.Repository<GeneratedTag>().GetByIdAsync(labelId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy tem với Id = {labelId}.");
        EnsureConfirmed(tag);
        return tag;
    }

    /// <summary>US-46: tem hàng mẫu chưa quét để lưu — vẫn in lại ở Andon như tem Chờ dán.</summary>
    private static bool IsUnsavedSample(GeneratedTag tag) => tag is { Status: GeneratedTagStatus.Sample, ConfirmedAt: null };

    private static void EnsureConfirmed(GeneratedTag tag)
    {
        switch (tag.Status)
        {
            case GeneratedTagStatus.Sample when IsUnsavedSample(tag):
            case GeneratedTagStatus.Pending:
                throw new BusinessRuleException("Tem này đang Chờ dán — dùng nút \"IN LẠI\" trên Andon của trạm thông điện đã cấp tem.");
            case GeneratedTagStatus.Cancelled:
                throw new BusinessRuleException("Tem này đã bị hủy — không in lại được.");
        }
    }

    private static void EnsureUser(string userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new BusinessRuleException("Thiếu thông tin người in (yêu cầu đăng nhập Tổ trưởng hợp lệ).");
        }
    }

    private async Task EnsureStationExistsAsync(int workStationId, CancellationToken cancellationToken)
        => _ = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

    // ---------------------------------------------------------------------------------------------------------

    private sealed record IssueContext(ProductionPlan Plan, ProductionPlanStage PlanStage, int TemplateId, QrLabelSettings Settings, string LineCode, string EquipmentCode);

    private async Task<IssueContext> ResolveContextAsync(WorkStation station, CancellationToken cancellationToken)
    {
        var planStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.LineId == station.LineId && x.StageId == station.StageId && x.PlanStatus == PlanStatus.Running,
                cancellationToken))
            .FirstOrDefault()
            ?? throw new BusinessRuleException(
                $"(Line Id = {station.LineId}, Công đoạn Id = {station.StageId}) hiện không có kế hoạch sản xuất nào đang Running — không thể cấp tem.");

        var plan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(planStage.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {planStage.ProductionPlanId}.");

        // US-32 AC3: kế hoạch cũ (đã Running từ trước khi Revision bắt buộc) còn trống Revision -> không cấp tem mới
        // (chữ Model trên tem cần Revision), Tổ trưởng phải bổ sung Revision trước.
        if (string.IsNullOrWhiteSpace(plan.Revision))
        {
            throw new BusinessRuleException(
                $"Kế hoạch Lot {plan.Lot} chưa có Revision — Tổ trưởng vào Cài đặt kế hoạch bổ sung Revision trước khi in tem.");
        }

        // AC9: bắt buộc đã chọn template khi áp dụng kế hoạch.
        if (planStage.TesterLabelTemplateId is not { } templateId)
        {
            throw new BusinessRuleException("Kế hoạch đang chạy chưa chọn template tem QR — Tổ trưởng chọn lại kế hoạch và chọn template.");
        }

        // AC7: thiếu Mã Line / Số hiệu thiết bị -> không sinh được mã.
        var lineCode = (await _unitOfWork.Repository<QrLabelLineCode>().FindAsync(c => c.LineId == station.LineId, cancellationToken)).FirstOrDefault()?.Code;
        var equipmentCode = (await _unitOfWork.Repository<QrLabelEquipmentCode>().FindAsync(c => c.WorkStationId == station.Id, cancellationToken)).FirstOrDefault()?.Code;
        if (string.IsNullOrWhiteSpace(lineCode) || string.IsNullOrWhiteSpace(equipmentCode))
        {
            throw new BusinessRuleException($"Chưa cấu hình Mã Line / Số hiệu thiết bị cho trạm {station.Name} — liên hệ Admin (màn hình Cấu hình tem QR).");
        }

        var settings = await _configService.GetEffectiveSettingsAsync(cancellationToken);
        return new IssueContext(plan, planStage, templateId, settings, lineCode, equipmentCode);
    }

    /// <summary>Dữ liệu đo của sợi mẫu, giữ lại để ghi log lúc lưu mẫu (US-46).</summary>
    private sealed record SampleMeasurement(string? GoldenCrc, string? Nets, string? FirmwareVersion);

    /// <summary>
    /// US-46: nếu kế hoạch chưa lưu xong hàng mẫu thì tem này là tem hàng mẫu — sợi đầu tiên cấp số mới; sau khi QC báo NG thì giữ số thứ
    /// tự, đổi mã QR theo giờ thông điện mới để tem cũ không quét được. Đang chờ QC/chờ quét -> từ chối. Trả null: cấp tem sản xuất.
    /// </summary>
    private async Task<GeneratedTag?> TryIssueSampleAsync(
        WorkStation station, IssueContext context, DateTime start, DateTime end, bool estimated,
        string? bootId, int? seq, bool isManual, string? approvedBy, SampleMeasurement measured, CancellationToken cancellationToken)
    {
        var article = await FirstArticleSupport.FindAsync(_unitOfWork, context.Plan.Id, station.StageId, cancellationToken);
        if (article is null)
        {
            return await FirstArticleSupport.IsRequiredAsync(_unitOfWork, context.Plan.Id, station.StageId, cancellationToken)
                ? await CreateTagAsync(station, context, start, end, estimated, bootId, seq, isManual, approvedBy, measured, cancellationToken)
                : null;
        }

        switch (article.Status)
        {
            case FirstArticleStatus.Saved:
                return null;
            case FirstArticleStatus.WaitingQc:
                throw new BusinessRuleException("Sợi đầu tiên của kế hoạch đang chờ QC kiểm tra — chưa được thông điện tiếp.");
            case FirstArticleStatus.QcOk:
                throw new BusinessRuleException("QC đã xác nhận sợi đầu tiên — dán và quét tem hàng mẫu trước khi thông điện tiếp.");
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var tag = await _unitOfWork.Repository<GeneratedTag>().GetByIdAsync(article.GeneratedTagId, cancellationToken)
                ?? throw new EntityNotFoundException($"Không tìm thấy tem hàng mẫu với Id = {article.GeneratedTagId}.");

            // Số thứ tự đếm theo Lot: kế hoạch bị sửa Lot giữa chừng thì lấy số của Lot mới.
            if (!string.Equals(tag.Lot, context.Plan.Lot, StringComparison.Ordinal))
            {
                tag.SequenceNumber = await _sequenceGenerator.NextAsync(context.Plan.Lot, cancellationToken);
            }

            tag.TagCode = TesterTagCodeBuilder.Build(
                context.Settings, context.LineCode, context.EquipmentCode, context.Plan.Model, start, end, tag.SequenceNumber);
            tag.Lot = context.Plan.Lot;
            tag.Model = context.Plan.Model;
            tag.Revision = context.Plan.Revision?.Trim();
            tag.WorkStationId = station.Id;
            tag.TemplateId = context.TemplateId;
            tag.IsManualPrint = isManual;
            tag.ManualPrintApprovedBy = approvedBy;
            tag.TesterBootId = bootId;
            tag.TesterSeq = seq;
            tag.TestStartedAt = start;
            tag.TestEndedAt = end;
            tag.TestStartEstimated = estimated;
            tag.PrintCount = 0; // tem mới: trạm tự in, không cần duyệt
            _unitOfWork.Repository<GeneratedTag>().Update(tag);

            article.Status = FirstArticleStatus.WaitingQc;
            article.WorkStationId = station.Id;
            article.GoldenCrc = measured.GoldenCrc;
            article.Nets = measured.Nets;
            article.FirmwareVersion = measured.FirmwareVersion;
            _unitOfWork.Repository<FirstArticle>().Update(article);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return tag;
        }, cancellationToken);
    }

    private async Task<GeneratedTag> CreateTagAsync(
        WorkStation station, IssueContext context, DateTime start, DateTime end, bool estimated,
        string? bootId, int? seq, bool isManual, string? approvedBy, SampleMeasurement? sample, CancellationToken cancellationToken)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            // AC4: số thứ tự theo Lot toàn hệ thống, cấp nguyên tử cùng transaction với việc lưu tem.
            var sequenceNumber = await _sequenceGenerator.NextAsync(context.Plan.Lot, cancellationToken);
            var tagCode = TesterTagCodeBuilder.Build(
                context.Settings, context.LineCode, context.EquipmentCode, context.Plan.Model, start, end, sequenceNumber);

            var tag = new GeneratedTag
            {
                TagCode = tagCode,
                Lot = context.Plan.Lot,
                Model = context.Plan.Model,
                Revision = context.Plan.Revision?.Trim(),
                SequenceNumber = sequenceNumber,
                ProductionPlanId = context.Plan.Id,
                LineId = station.LineId,
                WorkStationId = station.Id,
                TemplateId = context.TemplateId,
                Status = sample is null ? GeneratedTagStatus.Pending : GeneratedTagStatus.Sample,
                IsManualPrint = isManual,
                ManualPrintApprovedBy = approvedBy,
                TesterBootId = bootId,
                TesterSeq = seq,
                TestStartedAt = start,
                TestEndedAt = end,
                TestStartEstimated = estimated,
                PrintCount = 0,
                CreatedAt = _now(),
            };

            await _unitOfWork.Repository<GeneratedTag>().AddAsync(tag, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            if (sample is not null)
            {
                await _unitOfWork.Repository<FirstArticle>().AddAsync(new FirstArticle
                {
                    ProductionPlanId = context.Plan.Id,
                    StageId = station.StageId,
                    WorkStationId = station.Id,
                    GeneratedTagId = tag.Id,
                    Status = FirstArticleStatus.WaitingQc,
                    GoldenCrc = sample.GoldenCrc,
                    Nets = sample.Nets,
                    FirmwareVersion = sample.FirmwareVersion,
                    CreatedAtUtc = _now(),
                }, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return tag;
        }, cancellationToken);
    }

    private async Task<GeneratedTag?> FindPendingAsync(int workStationId, CancellationToken cancellationToken)
        => (await _unitOfWork.Repository<GeneratedTag>().FindAsync(
                t => t.WorkStationId == workStationId && t.Status == GeneratedTagStatus.Pending, cancellationToken))
            .OrderByDescending(t => t.Id)
            .FirstOrDefault();

    private async Task<GeneratedTag> GetOwnTagAsync(int workStationId, int labelId, CancellationToken cancellationToken)
    {
        var tag = await _unitOfWork.Repository<GeneratedTag>().GetByIdAsync(labelId, cancellationToken);
        if (tag is null || tag.WorkStationId != workStationId)
        {
            throw new EntityNotFoundException($"Không tìm thấy tem với Id = {labelId} của trạm này.");
        }

        return tag;
    }

    private async Task<WorkStation> GetTesterStationAsync(int workStationId, CancellationToken cancellationToken)
    {
        var station = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

        if (!station.UseArduino)
        {
            throw new BusinessRuleException("Trạm này không có máy thông điện — không dùng chức năng tem QR thông điện.");
        }

        if (station.TesterRound == TesterRound.Second)
        {
            throw new BusinessRuleException("Trạm thông điện Lần 2 không in tem — quét lại tem đã in ở Thông điện 1.");
        }

        return station;
    }

    private async Task AddEventAsync(TesterEventType type, int workStationId, string? tagCode, int? seq, string detail, string? approvedBy)
    {
        // Thêm vào UoW, lưu cùng lần SaveChanges kế tiếp của thao tác gọi.
        await _unitOfWork.Repository<TesterEventLog>().AddAsync(new TesterEventLog
        {
            WorkStationId = workStationId,
            OccurredAtUtc = _now(),
            EventType = type,
            TagCode = tagCode,
            TesterSeq = seq,
            Detail = detail.Length > 500 ? detail[..500] : detail,
            ApprovedByUserName = approvedBy,
        });
    }

    internal static TesterLabelDto ToDto(GeneratedTag tag, bool isReused) => new()
    {
        Id = tag.Id,
        TagCode = tag.TagCode,
        SequenceNumber = tag.SequenceNumber,
        SequenceDisplay = TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber),
        Model = tag.Model,
        Lot = tag.Lot,
        ProductionPlanId = tag.ProductionPlanId,
        TemplateId = tag.TemplateId,
        Status = tag.Status,
        IsManualPrint = tag.IsManualPrint,
        PrintCount = tag.PrintCount,
        TestStartedAt = tag.TestStartedAt,
        TestEndedAt = tag.TestEndedAt,
        TestStartEstimated = tag.TestStartEstimated,
        IsReused = isReused,
        IsSample = tag.Status == GeneratedTagStatus.Sample,
    };
}
