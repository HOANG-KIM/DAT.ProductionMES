using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;
using ProductionMES.Shared.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Implementation <see cref="ITesterLogService"/> (US-34).</summary>
public class TesterLogService : ITesterLogService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 200;

    private readonly IUnitOfWork _unitOfWork;

    public TesterLogService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task SaveGoldenAsync(int workStationId, SaveTesterGoldenRequest request, CancellationToken cancellationToken = default)
    {
        var gm = request.GoldenCrc.Trim().ToUpperInvariant();

        // GM=0000 = máy chưa có mẫu — không có gì để lưu.
        if (gm == "0000")
        {
            return;
        }

        var nets = request.Nets.Trim();
        if (TesterNetlist.TryParse(nets) is null)
        {
            throw new BusinessRuleException($"NETS của mẫu chuẩn không đúng định dạng: '{request.Nets}'.");
        }

        _ = await GetWorkStationAsync(workStationId, cancellationToken);

        var existing = await TesterLogSupport.FindGoldenAsync(_unitOfWork, gm, cancellationToken);
        if (existing is not null)
        {
            return;
        }

        await _unitOfWork.Repository<TesterGoldenSample>().AddAsync(new TesterGoldenSample
        {
            GoldenCrc = gm,
            Pins = request.Pins,
            Nets = TesterNetlist.Normalize(nets) ?? nets,
            // Giờ local hệ thống, KHÔNG quy đổi UTC (API-Conventions.md mục 10).
            FirstSeenAtUtc = DateTime.Now,
            FirstSeenBootId = request.BootId,
            FirmwareVersion = request.FirmwareVersion,
            FirstSeenWorkStationId = workStationId,
        }, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public Task<TesterTestLogDto> RecordTestLogAsync(int workStationId, RecordTesterTestLogRequest request, CancellationToken cancellationToken = default)
    {
        if (request.NoTagReason == TesterNoTagReason.SkippedBySupervisor)
        {
            throw new BusinessRuleException("Lý do 'Bỏ qua quét tem' chỉ ghi được qua thao tác của Tổ trưởng đã đăng nhập.");
        }

        return RecordCoreAsync(workStationId, request, approvedByUserId: null, approvedByUserName: null, cancellationToken);
    }

    public async Task<TesterTestLogDto> RecordNgSkippedAsync(
        int workStationId, RecordTesterTestLogRequest request, int approvedByUserId, string approvedByUserName, CancellationToken cancellationToken = default)
    {
        if (approvedByUserId <= 0 || string.IsNullOrWhiteSpace(approvedByUserName))
        {
            throw new BusinessRuleException("Thiếu thông tin người duyệt 'Bỏ qua quét tem' (yêu cầu đăng nhập Tổ trưởng hợp lệ).");
        }

        request.Result = TesterTestResult.Ng;
        request.TagCode = null;
        request.NoTagReason = TesterNoTagReason.SkippedBySupervisor;
        return await RecordCoreAsync(workStationId, request, approvedByUserId, approvedByUserName.Trim(), cancellationToken);
    }

    public async Task<TesterTestLogLookupDto> LookupAsync(int workStationId, string bootId, int seq, CancellationToken cancellationToken = default)
    {
        var boot = (bootId ?? string.Empty).Trim().ToUpperInvariant();
        var log = (await _unitOfWork.Repository<TesterTestLog>().FindAsync(
                l => l.WorkStationId == workStationId && l.TesterBootId == boot && l.TesterSeq == seq, cancellationToken))
            .FirstOrDefault();

        if (log is not null)
        {
            return new TesterTestLogLookupDto { Exists = true, Result = log.Result, TagCode = log.TagCode, NoTagReason = log.NoTagReason };
        }

        // US-44 AC12: dòng đã bị xoá (có trong bảng lưu trữ) vẫn tính là "đã xử lý" để trạm không tạo lại.
        var archived = await FindArchivedAsync(workStationId, boot, seq, cancellationToken);
        return archived is null
            ? new TesterTestLogLookupDto { Exists = false }
            : new TesterTestLogLookupDto
            {
                Exists = true,
                Deleted = true,
                Result = archived.Result,
                TagCode = archived.TagCode,
                NoTagReason = TesterLogDeletionSupport.ReadLog(archived.LogSnapshotJson)?.NoTagReason,
            };
    }

    private async Task<TesterLogDeletion?> FindArchivedAsync(int workStationId, string bootId, int seq, CancellationToken cancellationToken)
        => (await _unitOfWork.Repository<TesterLogDeletion>().FindAsync(
                d => d.WorkStationId == workStationId && d.TesterBootId == bootId && d.TesterSeq == seq, cancellationToken))
            .OrderByDescending(d => d.Id)
            .FirstOrDefault();

    private async Task<TesterTestLogDto> RecordCoreAsync(
        int workStationId, RecordTesterTestLogRequest request, int? approvedByUserId, string? approvedByUserName, CancellationToken cancellationToken)
    {
        if (request.Result is not (TesterTestResult.Ng or TesterTestResult.Rejected))
        {
            throw new BusinessRuleException("Chỉ ghi qua endpoint này kết quả NG hoặc REJECTED (dòng OK do server tự ghi khi lưu Scan).");
        }

        if (request.Result == TesterTestResult.Rejected && string.IsNullOrWhiteSpace(request.RejectReason))
        {
            throw new BusinessRuleException("Dòng REJECTED phải có lý do.");
        }

        var workStation = await GetWorkStationAsync(workStationId, cancellationToken);
        if (!workStation.UseArduino)
        {
            throw new BusinessRuleException("Trạm này không có máy thông điện — không ghi log thông điện.");
        }

        if (!workStation.TesterEnabled)
        {
            throw new BusinessRuleException("Công tắc máy thông điện của trạm đang TẮT (Bypass) — lượt Bypass không ghi log thông điện.");
        }

        if (request.NoTagReason == TesterNoTagReason.SkippedBySupervisor && workStation.TesterRound != TesterRound.Second)
        {
            throw new BusinessRuleException("Chỉ trạm Thông điện lần 2 mới có 'Bỏ qua quét tem NG'.");
        }

        var logs = _unitOfWork.Repository<TesterTestLog>();
        var bootId = request.TesterBootId.Trim().ToUpperInvariant();

        // Retry cùng (trạm, BOOT, SEQ) -> trả dòng cũ, không ghi trùng.
        var existing = (await logs.FindAsync(
                l => l.WorkStationId == workStation.Id && l.TesterBootId == bootId && l.TesterSeq == request.TesterSeq,
                cancellationToken))
            .FirstOrDefault();
        if (existing is not null)
        {
            return ToDto(existing, workStation.Name);
        }

        // US-44 AC12: dòng này đã được ghi rồi bị xoá — trả lại bản lưu trữ, KHÔNG tạo lại (tem lỗi không sống lại trong Lot).
        var archived = await FindArchivedAsync(workStation.Id, bootId, request.TesterSeq, cancellationToken);
        var archivedLog = archived is null ? null : TesterLogDeletionSupport.ReadLog(archived.LogSnapshotJson);
        if (archivedLog is not null)
        {
            return ToDto(archivedLog, workStation.Name);
        }

        // AC5: không có kế hoạch Running -> không ghi log (lỗi cấu hình/vận hành, cùng cách ScanService).
        var runningPlanStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.LineId == workStation.LineId && x.StageId == workStation.StageId && x.PlanStatus == PlanStatus.Running,
                cancellationToken))
            .FirstOrDefault()
            ?? throw new BusinessRuleException(
                $"(Line Id = {workStation.LineId}, Công đoạn Id = {workStation.StageId}) hiện không có kế hoạch sản xuất nào đang Running — không ghi log thông điện.");

        var plan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(runningPlanStage.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {runningPlanStage.ProductionPlanId}.");

        string? defectText = null;
        if (request.Result == TesterTestResult.Ng)
        {
            var golden = await TesterLogSupport.FindGoldenAsync(_unitOfWork, request.GoldenCrc, cancellationToken);
            defectText = TesterLogSupport.ComputeDefectText(golden, request.Nets);
        }

        var tagCode = string.IsNullOrWhiteSpace(request.TagCode) ? null : request.TagCode.Trim();

        // US-37 AC10: NG không tem luôn có lý do — trạm Lần 1 (dây chưa có tem) tự suy ra, trạm Lần 2 do trạm báo (Tổ trưởng bỏ qua / mất link).
        TesterNoTagReason? noTagReason = null;
        if (request.Result == TesterTestResult.Ng && tagCode is null)
        {
            noTagReason = request.NoTagReason ?? (workStation.TesterRound == TesterRound.First ? TesterNoTagReason.FirstRoundNoLabel : null);
        }

        var log = TesterLogSupport.Build(
            workStation, plan, runningPlanStage.OperatorNames, request.Result, bootId, request.TesterSeq, request.GoldenCrc, request.Nets, request.FirmwareVersion,
            request.StartedAt, request.EndedAt, tagCode,
            request.Result == TesterTestResult.Rejected ? request.RejectReason!.Trim() : null, defectText,
            noTagReason, noTagReason == TesterNoTagReason.SkippedBySupervisor ? approvedByUserId : null,
            noTagReason == TesterNoTagReason.SkippedBySupervisor ? approvedByUserName : null);

        await logs.AddAsync(log, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(log, workStation.Name);
    }

    public async Task<PagedResult<TesterTestLogDto>> GetPagedAsync(TesterTestLogQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > MaxPageSize ? DefaultPageSize : query.PageSize;

        var lot = string.IsNullOrWhiteSpace(query.Lot) ? null : query.Lot.Trim();
        var model = string.IsNullOrWhiteSpace(query.Model) ? null : query.Model.Trim();
        var tagCode = string.IsNullOrWhiteSpace(query.TagCode) ? null : query.TagCode.Trim();

        var (items, total) = await _unitOfWork.Repository<TesterTestLog>().FindPagedAsync(
            l =>
                (lot == null || l.Lot == lot) &&
                (model == null || l.Model == model) &&
                (query.WorkStationId == null || l.WorkStationId == query.WorkStationId) &&
                (query.TestRound == null || l.TestRound == query.TestRound) &&
                (query.Result == null || l.Result == query.Result) &&
                (tagCode == null || l.TagCode == tagCode) &&
                (query.FromUtc == null || l.EndedAtUtc >= query.FromUtc) &&
                (query.ToUtc == null || l.EndedAtUtc <= query.ToUtc),
            q => q.OrderByDescending(l => l.EndedAtUtc).ThenByDescending(l => l.Id),
            page,
            pageSize,
            cancellationToken);

        var stationNames = await GetStationNamesAsync(items.Select(i => i.WorkStationId).Distinct().ToList(), cancellationToken);
        return new PagedResult<TesterTestLogDto>
        {
            Items = items.Select(l => ToDto(l, stationNames.GetValueOrDefault(l.WorkStationId, string.Empty))).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<TesterTestLogDetailDto> GetDetailAsync(int id, CancellationToken cancellationToken = default)
    {
        var log = await _unitOfWork.Repository<TesterTestLog>().GetByIdAsync(id, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy log thông điện với Id = {id}.");

        var stationNames = await GetStationNamesAsync(new List<int> { log.WorkStationId }, cancellationToken);
        var golden = await TesterLogSupport.FindGoldenAsync(_unitOfWork, log.GoldenCrc, cancellationToken);

        var dto = new TesterTestLogDetailDto { GoldenNets = golden?.Nets, GoldenPins = golden?.Pins };
        Fill(dto, log, stationNames.GetValueOrDefault(log.WorkStationId, string.Empty));
        if (log.IsSample)
        {
            var article = await FirstArticleSupport.FindAsync(_unitOfWork, log.ProductionPlanId, log.StageId, cancellationToken);
            dto.QcConfirmedByUserName = article?.QcConfirmedByUserName;
            dto.QcConfirmedAtUtc = article?.QcConfirmedAtUtc;
        }

        return dto;
    }

    private async Task<WorkStation> GetWorkStationAsync(int workStationId, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

    private async Task<Dictionary<int, string>> GetStationNamesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        var stations = await _unitOfWork.Repository<WorkStation>().FindAsync(w => ids.Contains(w.Id), cancellationToken);
        return stations.ToDictionary(w => w.Id, w => w.Name);
    }

    private static TesterTestLogDto ToDto(TesterTestLog log, string workStationName)
    {
        var dto = new TesterTestLogDto();
        Fill(dto, log, workStationName);
        return dto;
    }

    private static void Fill(TesterTestLogDto dto, TesterTestLog log, string workStationName)
    {
        dto.Id = log.Id;
        dto.WorkStationId = log.WorkStationId;
        dto.WorkStationName = workStationName;
        dto.StageId = log.StageId;
        dto.LineId = log.LineId;
        dto.TestRound = log.TestRound;
        dto.ProductionPlanId = log.ProductionPlanId;
        dto.Customer = log.Customer;
        dto.Model = log.Model;
        dto.Lot = log.Lot;
        dto.Revision = log.Revision;
        dto.OperatorNames = log.OperatorNames;
        dto.TagCode = log.TagCode;
        dto.Result = log.Result;
        dto.RejectReason = log.RejectReason;
        dto.NoTagReason = log.NoTagReason;
        dto.NoTagApprovedByUserName = log.NoTagApprovedByUserName;
        dto.GoldenCrc = log.GoldenCrc;
        dto.Nets = log.Nets;
        dto.DefectText = log.DefectText;
        dto.FirmwareVersion = log.FirmwareVersion;
        dto.TesterBootId = log.TesterBootId;
        dto.TesterSeq = log.TesterSeq;
        dto.StartedAtUtc = log.StartedAtUtc;
        dto.EndedAtUtc = log.EndedAtUtc;
        dto.ScanId = log.ScanId;
        dto.IsSample = log.IsSample;
    }
}
