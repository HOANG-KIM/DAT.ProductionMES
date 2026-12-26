using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Implementation <see cref="IFirstArticleService"/> (US-46).</summary>
/// <remarks>Bản ghi <see cref="FirstArticle"/> được tạo ở <c>TesterLabelService</c> cùng giao dịch cấp tem cho sợi đầu tiên.</remarks>
public class FirstArticleService : IFirstArticleService
{
    public const string SampleRejection = "Tem hàng mẫu — không đưa vào sản xuất";

    private readonly IUnitOfWork _unitOfWork;

    public FirstArticleService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<FirstArticleStateDto> GetStateAsync(int workStationId, CancellationToken cancellationToken = default)
    {
        var station = await GetStationAsync(workStationId, cancellationToken);
        if (!FirstArticleSupport.AppliesTo(station))
        {
            return new FirstArticleStateDto { Phase = FirstArticlePhase.NotRequired };
        }

        var planStage = await FindRunningAsync(station, cancellationToken);
        if (planStage is null)
        {
            return new FirstArticleStateDto { Phase = FirstArticlePhase.NotRequired };
        }

        var article = await FirstArticleSupport.FindAsync(_unitOfWork, planStage.ProductionPlanId, station.StageId, cancellationToken);
        if (article is null)
        {
            var required = await FirstArticleSupport.IsRequiredAsync(_unitOfWork, planStage.ProductionPlanId, station.StageId, cancellationToken);
            return new FirstArticleStateDto
            {
                Phase = required ? FirstArticlePhase.Required : FirstArticlePhase.NotRequired,
                ProductionPlanId = planStage.ProductionPlanId,
            };
        }

        return await ToDtoAsync(article, station, cancellationToken);
    }

    public async Task<FirstArticleStateDto> ConfirmOkAsync(
        int workStationId, string tagCode, int userId, string userName, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(userName))
        {
            throw new BusinessRuleException("Thiếu thông tin người xác nhận (yêu cầu đăng nhập QC hợp lệ).");
        }

        var (station, article, tag) = await GetCurrentAsync(workStationId, tagCode, cancellationToken);
        switch (article.Status)
        {
            case FirstArticleStatus.QcOk:
                return await ToDtoAsync(article, station, cancellationToken);
            case FirstArticleStatus.WaitingQc:
                break;
            default:
                throw new BusinessRuleException("Sợi đầu tiên không ở bước chờ QC kiểm tra — thông điện lại trước khi xác nhận.");
        }

        article.Status = FirstArticleStatus.QcOk;
        article.QcConfirmedByUserId = userId;
        article.QcConfirmedByUserName = userName.Trim();
        article.QcConfirmedAtUtc = DateTime.Now; // giờ local (API-Conventions mục 10)
        _unitOfWork.Repository<FirstArticle>().Update(article);
        await AddEventAsync(TesterEventType.FirstArticleOk, station.Id, tag, "QC xác nhận sợi đầu tiên OK", article.QcConfirmedByUserName, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(article, station, cancellationToken);
    }

    public async Task<FirstArticleStateDto> MarkNgAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default)
    {
        var (station, article, tag) = await GetCurrentAsync(workStationId, tagCode, cancellationToken);
        switch (article.Status)
        {
            case FirstArticleStatus.QcNg:
                return await ToDtoAsync(article, station, cancellationToken);
            case FirstArticleStatus.WaitingQc:
                break;
            default:
                throw new BusinessRuleException("Sợi đầu tiên đã được QC xác nhận OK — không báo NG được nữa.");
        }

        article.Status = FirstArticleStatus.QcNg;
        article.NgCount++;
        article.LastNgAtUtc = DateTime.Now;
        _unitOfWork.Repository<FirstArticle>().Update(article);
        await AddEventAsync(TesterEventType.FirstArticleNg, station.Id, tag, $"Sợi đầu tiên NG lần {article.NgCount} — thông điện lại", null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(article, station, cancellationToken);
    }

    public async Task<FirstArticleStateDto> SaveSampleAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default)
    {
        var (station, article, tag) = await GetCurrentAsync(workStationId, tagCode, cancellationToken);
        switch (article.Status)
        {
            case FirstArticleStatus.Saved:
                return await ToDtoAsync(article, station, cancellationToken);
            case FirstArticleStatus.QcOk:
                break;
            default:
                throw new BusinessRuleException("QC chưa xác nhận sợi đầu tiên OK — chưa được quét tem.");
        }

        var now = DateTime.Now;
        article.Status = FirstArticleStatus.Saved;
        article.SavedAtUtc = now;
        _unitOfWork.Repository<FirstArticle>().Update(article);

        tag.ConfirmedAt = now;
        _unitOfWork.Repository<GeneratedTag>().Update(tag);

        await AddSampleLogAsync(station, article, tag, cancellationToken);
        await AddEventAsync(
            TesterEventType.FirstArticleSaved, station.Id, tag, "Lưu hàng mẫu — không tính vào số lượng", article.QcConfirmedByUserName, cancellationToken);

        // 1 lần SaveChanges = 1 giao dịch: mẫu, tem, log cùng thành công hoặc cùng không.
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(article, station, cancellationToken);
    }

    public async Task<string?> GetSampleRejectionAsync(string tagCode, CancellationToken cancellationToken = default)
    {
        var tags = await _unitOfWork.Repository<GeneratedTag>().FindAsync(
            t => t.TagCode == tagCode && t.Status == GeneratedTagStatus.Sample, cancellationToken);
        return tags.Count > 0 ? SampleRejection : null;
    }

    public async Task EnsureProductionAllowedAsync(WorkStation station, int productionPlanId, CancellationToken cancellationToken = default)
    {
        if (!FirstArticleSupport.AppliesTo(station))
        {
            return;
        }

        var article = await FirstArticleSupport.FindAsync(_unitOfWork, productionPlanId, station.StageId, cancellationToken);
        var blocked = article is null
            ? await FirstArticleSupport.IsRequiredAsync(_unitOfWork, productionPlanId, station.StageId, cancellationToken)
            : article.Status != FirstArticleStatus.Saved;
        if (blocked)
        {
            throw new BusinessRuleException("Sợi đầu tiên của kế hoạch chưa được QC xác nhận và lưu làm hàng mẫu — chưa được chạy tiếp.");
        }
    }

    /// <summary>Dòng log OK đánh dấu hàng mẫu (không có <c>ScanId</c>). In tay ở Bypass không có kết quả máy nên không ghi (US-34).</summary>
    private async Task AddSampleLogAsync(WorkStation station, FirstArticle article, GeneratedTag tag, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(tag.TesterBootId) || tag.TesterSeq is not { } seq || string.IsNullOrEmpty(article.GoldenCrc))
        {
            return;
        }

        var logs = _unitOfWork.Repository<TesterTestLog>();
        var bootId = tag.TesterBootId.Trim().ToUpperInvariant();
        var existing = await logs.FindAsync(
            l => l.WorkStationId == station.Id && l.TesterBootId == bootId && l.TesterSeq == seq, cancellationToken);
        if (existing.Count > 0)
        {
            return;
        }

        var plan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(article.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {article.ProductionPlanId}.");
        var planStage = await FindRunningAsync(station, cancellationToken);

        var log = TesterLogSupport.Build(
            station, plan, planStage?.OperatorNames ?? string.Empty, TesterTestResult.Ok, bootId, seq, article.GoldenCrc, article.Nets,
            article.FirmwareVersion, tag.TestStartedAt, tag.TestEndedAt, tag.TagCode, rejectReason: null, defectText: null);
        log.IsSample = true;
        await logs.AddAsync(log, cancellationToken);
    }

    private async Task<(WorkStation Station, FirstArticle Article, GeneratedTag Tag)> GetCurrentAsync(
        int workStationId, string tagCode, CancellationToken cancellationToken)
    {
        var station = await GetStationAsync(workStationId, cancellationToken);
        var planStage = FirstArticleSupport.AppliesTo(station) ? await FindRunningAsync(station, cancellationToken) : null;
        var article = planStage is null
            ? null
            : await FirstArticleSupport.FindAsync(_unitOfWork, planStage.ProductionPlanId, station.StageId, cancellationToken);
        if (article is null)
        {
            throw new BusinessRuleException("Trạm không có sợi đầu tiên nào đang chờ QC xác nhận.");
        }

        if (article.WorkStationId != station.Id)
        {
            throw new BusinessRuleException("Sợi đầu tiên của kế hoạch đang được kiểm tra ở trạm thông điện khác — thao tác tại trạm đó.");
        }

        var tag = await GetTagAsync(article, cancellationToken);
        if (!string.Equals(tag.TagCode, (tagCode ?? string.Empty).Trim(), StringComparison.Ordinal))
        {
            throw new BusinessRuleException($"SAI TEM — tem hàng mẫu hiện tại là số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)}.");
        }

        return (station, article, tag);
    }

    private async Task<GeneratedTag> GetTagAsync(FirstArticle article, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<GeneratedTag>().GetByIdAsync(article.GeneratedTagId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy tem hàng mẫu với Id = {article.GeneratedTagId}.");

    private async Task<WorkStation> GetStationAsync(int workStationId, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

    private async Task<ProductionPlanStage?> FindRunningAsync(WorkStation station, CancellationToken cancellationToken)
        => (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.LineId == station.LineId && x.StageId == station.StageId && x.PlanStatus == PlanStatus.Running, cancellationToken))
            .FirstOrDefault();

    private Task AddEventAsync(
        TesterEventType type, int workStationId, GeneratedTag tag, string detail, string? approvedBy, CancellationToken cancellationToken)
        => _unitOfWork.Repository<TesterEventLog>().AddAsync(new TesterEventLog
        {
            WorkStationId = workStationId,
            OccurredAtUtc = DateTime.Now,
            EventType = type,
            TagCode = tag.TagCode,
            TesterSeq = tag.TesterSeq,
            Detail = $"{detail} (tem số {TesterTagCodeBuilder.FormatSequence(tag.SequenceNumber)})",
            ApprovedByUserName = approvedBy,
        }, cancellationToken);

    private async Task<FirstArticleStateDto> ToDtoAsync(FirstArticle article, WorkStation station, CancellationToken cancellationToken)
    {
        if (article.Status == FirstArticleStatus.Saved)
        {
            return new FirstArticleStateDto { Phase = FirstArticlePhase.NotRequired, ProductionPlanId = article.ProductionPlanId };
        }

        var isOwn = article.WorkStationId == station.Id;
        var owner = isOwn ? station : await _unitOfWork.Repository<WorkStation>().GetByIdAsync(article.WorkStationId, cancellationToken);
        return new FirstArticleStateDto
        {
            Phase = article.Status switch
            {
                FirstArticleStatus.WaitingQc => FirstArticlePhase.WaitingQc,
                FirstArticleStatus.QcNg => FirstArticlePhase.QcNg,
                _ => FirstArticlePhase.QcOk,
            },
            ProductionPlanId = article.ProductionPlanId,
            IsOwnStation = isOwn,
            StationName = owner?.Name ?? $"#{article.WorkStationId}",
            Label = TesterLabelService.ToDto(await GetTagAsync(article, cancellationToken), isReused: false),
            NgCount = article.NgCount,
            QcConfirmedByUserName = article.QcConfirmedByUserName,
            QcConfirmedAtUtc = article.QcConfirmedAtUtc,
        };
    }
}
