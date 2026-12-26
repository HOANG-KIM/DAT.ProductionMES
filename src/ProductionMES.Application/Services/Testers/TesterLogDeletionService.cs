using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Implementation <see cref="ITesterLogDeletionService"/> (US-44).</summary>
/// <remarks>
/// Không xoá mềm: chép snapshot <see cref="TesterTestLog"/> + <see cref="Scan"/> sang <see cref="TesterLogDeletion"/> rồi xoá khỏi bảng gốc trong
/// CÙNG 1 giao dịch, nên mọi nơi đọc từ bảng gốc (Excel, Andon, báo cáo, đếm) tự không tính dòng đã xoá. <see cref="LotTagCounter"/> KHÔNG đổi (AC7).
/// <see cref="GeneratedTag"/> chỉ chuyển <c>Cancelled</c> khi sau lần xoá tem đó không còn dòng log nào khác mang mã tem đó (vd xoá dòng TĐ2 mà TĐ1 của
/// tem còn nguyên thì tem vẫn hợp lệ).
/// Thứ tự công đoạn lấy từ <see cref="LineStageSequence"/> (so sánh giữa công đoạn của dòng log và công đoạn của Scan khác cùng mã tem, tra toàn hệ thống);
/// công đoạn không xác định được thứ tự được coi là đứng sau (chặn, an toàn hơn).
/// </remarks>
public class TesterLogDeletionService : ITesterLogDeletionService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 200;
    private const int MaxReportedViolations = 10;

    private readonly IUnitOfWork _unitOfWork;

    public TesterLogDeletionService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<DeleteTesterLogsResultDto> DeleteAsync(
        DeleteTesterLogsRequest request, int deletedByUserId, string deletedByUserName, CancellationToken cancellationToken = default)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length == 0)
        {
            throw new BusinessRuleException("Lý do xoá là bắt buộc.");
        }

        if (reason.Length > 200)
        {
            throw new BusinessRuleException("Lý do xoá tối đa 200 ký tự.");
        }

        if (deletedByUserId <= 0 || string.IsNullOrWhiteSpace(deletedByUserName))
        {
            throw new BusinessRuleException("Thiếu thông tin người xoá.");
        }

        var ids = (request.Ids ?? new List<int>()).Distinct().ToList();
        if (ids.Count == 0)
        {
            throw new BusinessRuleException("Chưa chọn dòng log nào để xoá.");
        }

        var logs = (await _unitOfWork.Repository<TesterTestLog>().FindAsync(l => ids.Contains(l.Id), cancellationToken)).ToList();
        if (logs.Count != ids.Count)
        {
            throw new EntityNotFoundException("Dòng log không còn tồn tại, hãy tải lại danh sách.");
        }

        var scanIds = logs.Where(l => l.ScanId != null).Select(l => l.ScanId!.Value).Distinct().ToList();
        var scans = scanIds.Count == 0
            ? new List<Scan>()
            : (await _unitOfWork.Repository<Scan>().FindAsync(s => scanIds.Contains(s.Id), cancellationToken)).ToList();

        var violations = logs.Where(l => l.IsSample)
            .Select(l => $"Tem {l.TagCode} là hàng mẫu — không xoá được.").ToList(); // US-46 AC12
        await CheckPackedAsync(scans, violations, cancellationToken);
        await CheckLaterStagesAsync(logs, scans, scanIds, ids, violations, cancellationToken);

        if (violations.Count > 0)
        {
            var shown = violations.Take(MaxReportedViolations).ToList();
            if (violations.Count > shown.Count)
            {
                shown.Add($"... và {violations.Count - shown.Count} dòng/tem khác bị chặn.");
            }

            throw new BusinessRuleException("Không xoá được: " + string.Join(" | ", shown));
        }

        var tagCodes = logs.Where(l => !string.IsNullOrEmpty(l.TagCode)).Select(l => l.TagCode!).Distinct().ToList();

        // Tem còn dòng log khác (ngoài các dòng đang xoá) thì vẫn còn hiệu lực -> không Cancel GeneratedTag.
        var tagsStillLogged = tagCodes.Count == 0
            ? new HashSet<string>()
            : (await _unitOfWork.Repository<TesterTestLog>().FindAsync(l => l.TagCode != null && tagCodes.Contains(l.TagCode) && !ids.Contains(l.Id), cancellationToken))
                .Select(l => l.TagCode!)
                .ToHashSet();
        var tagsToCancel = tagCodes.Where(t => !tagsStillLogged.Contains(t)).ToList();
        var generatedTags = tagsToCancel.Count == 0
            ? new List<GeneratedTag>()
            : (await _unitOfWork.Repository<GeneratedTag>().FindAsync(
                t => tagsToCancel.Contains(t.TagCode) && t.Status != GeneratedTagStatus.Cancelled, cancellationToken)).ToList();

        var batchId = Guid.NewGuid().ToString();
        var now = DateTime.Now;
        var userName = deletedByUserName.Trim();
        var cancelledTagCodes = generatedTags.Select(t => t.TagCode).ToHashSet();
        var scanById = scans.ToDictionary(s => s.Id);

        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var archive = _unitOfWork.Repository<TesterLogDeletion>();
            var logRepo = _unitOfWork.Repository<TesterTestLog>();
            var scanRepo = _unitOfWork.Repository<Scan>();

            foreach (var log in logs.OrderBy(l => l.Id))
            {
                Scan? scan = log.ScanId is { } sid && scanById.TryGetValue(sid, out var found) ? found : null;
                await archive.AddAsync(new TesterLogDeletion
                {
                    BatchId = batchId,
                    TesterTestLogId = log.Id,
                    WorkStationId = log.WorkStationId,
                    StageId = log.StageId,
                    LineId = log.LineId,
                    TestRound = log.TestRound,
                    ProductionPlanId = log.ProductionPlanId,
                    Model = log.Model,
                    Lot = log.Lot,
                    TagCode = log.TagCode,
                    Result = log.Result,
                    TesterBootId = log.TesterBootId,
                    TesterSeq = log.TesterSeq,
                    ScanId = log.ScanId,
                    LogSnapshotJson = TesterLogDeletionSupport.Serialize(log),
                    ScanSnapshotJson = scan is null ? null : TesterLogDeletionSupport.Serialize(scan),
                    GeneratedTagCancelled = log.TagCode != null && cancelledTagCodes.Contains(log.TagCode),
                    Reason = reason,
                    DeletedByUserId = deletedByUserId,
                    DeletedByUserName = userName,
                    DeletedAtUtc = now,
                }, cancellationToken);
                logRepo.Remove(log);
            }

            foreach (var scan in scans)
            {
                scanRepo.Remove(scan);
            }

            var tagRepo = _unitOfWork.Repository<GeneratedTag>();
            foreach (var tag in generatedTags)
            {
                tag.Status = GeneratedTagStatus.Cancelled;
                tag.CancelledAt = now;
                tag.CancelledBy = userName;
                tag.CancelReason = reason;
                tagRepo.Update(tag);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new DeleteTesterLogsResultDto
            {
                BatchId = batchId,
                DeletedLogCount = logs.Count,
                DeletedTagCount = tagCodes.Count,
                DeletedScanCount = scans.Count,
                CancelledGeneratedTagCount = generatedTags.Count,
            };
        }, cancellationToken);
    }

    /// <summary>AC9: Scan liên kết đã vào thùng -> chặn.</summary>
    private async Task CheckPackedAsync(List<Scan> scans, List<string> violations, CancellationToken cancellationToken)
    {
        var packed = scans.Where(s => s.PackingBoxId != null).ToList();
        if (packed.Count == 0)
        {
            return;
        }

        var boxIds = packed.Select(s => s.PackingBoxId!.Value).Distinct().ToList();
        var boxes = (await _unitOfWork.Repository<PackingBox>().FindAsync(b => boxIds.Contains(b.Id), cancellationToken)).ToDictionary(b => b.Id);
        foreach (var scan in packed)
        {
            var boxText = boxes.TryGetValue(scan.PackingBoxId!.Value, out var box) ? $"{box.BoxNo} ({box.ModelSnapshot}/{scan.Lot})" : $"Id {scan.PackingBoxId}";
            violations.Add($"Tem {scan.TagCode} đã vào thùng số {boxText} — không xoá được.");
        }
    }

    /// <summary>AC8: tem đã có Scan ở công đoạn đứng sau (ngoài lần xoá này) -> chặn.</summary>
    private async Task CheckLaterStagesAsync(
        List<TesterTestLog> logs, List<Scan> scans, List<int> deletingScanIds, List<int> deletingLogIds, List<string> violations, CancellationToken cancellationToken)
    {
        var tagCodes = logs.Where(l => !string.IsNullOrEmpty(l.TagCode)).Select(l => l.TagCode!)
            .Concat(scans.Select(s => s.TagCode)).Distinct().ToList();
        if (tagCodes.Count == 0)
        {
            return;
        }

        var others = (await _unitOfWork.Repository<Scan>().FindAsync(
                s => tagCodes.Contains(s.TagCode) && (s.Result == ScanResult.Ok || s.Result == ScanResult.Ng) && !deletingScanIds.Contains(s.Id),
                cancellationToken))
            .ToList();
        if (others.Count == 0)
        {
            return;
        }

        var lineIds = logs.Select(l => l.LineId).Concat(others.Select(o => o.LineId)).Distinct().ToList();
        var sequences = (await _unitOfWork.Repository<LineStageSequence>().FindAsync(q => lineIds.Contains(q.LineId), cancellationToken))
            .GroupBy(q => (q.LineId, q.StageId))
            .ToDictionary(g => g.Key, g => g.First().SequenceNumber);

        var otherScanIds = others.Select(o => o.Id).ToList();
        var testerLogByScanId = (await _unitOfWork.Repository<TesterTestLog>().FindAsync(l => l.ScanId != null && otherScanIds.Contains(l.ScanId.Value), cancellationToken))
            .Where(l => !deletingLogIds.Contains(l.Id))
            .GroupBy(l => l.ScanId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var stageIds = others.Select(o => o.StageId).Distinct().ToList();
        var stageNames = (await _unitOfWork.Repository<Stage>().FindAsync(s => stageIds.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id, s => s.Name);
        var stationIds = others.Select(o => o.WorkStationId).Distinct().ToList();
        var stationNames = (await _unitOfWork.Repository<WorkStation>().FindAsync(w => stationIds.Contains(w.Id), cancellationToken)).ToDictionary(w => w.Id, w => w.Name);

        // Tem -> các dòng đang xoá (kèm tem của Scan liên kết) để lấy công đoạn tham chiếu.
        var scanTag = scans.ToDictionary(s => s.Id, s => s.TagCode);
        var reported = new HashSet<int>();
        foreach (var log in logs)
        {
            var tag = !string.IsNullOrEmpty(log.TagCode) ? log.TagCode : (log.ScanId is { } sid && scanTag.TryGetValue(sid, out var t) ? t : null);
            if (tag is null)
            {
                continue;
            }

            sequences.TryGetValue((log.LineId, log.StageId), out var refSeq);
            var refKnown = sequences.ContainsKey((log.LineId, log.StageId));

            foreach (var other in others.Where(o => o.TagCode == tag && o.StageId != log.StageId))
            {
                if (refKnown && sequences.TryGetValue((other.LineId, other.StageId), out var otherSeq) && otherSeq < refSeq)
                {
                    continue; // công đoạn đứng trước — không chặn
                }

                if (!reported.Add(other.Id))
                {
                    continue;
                }

                var stage = stageNames.GetValueOrDefault(other.StageId, $"#{other.StageId}");
                var station = stationNames.GetValueOrDefault(other.WorkStationId, $"#{other.WorkStationId}");
                var where = $"Tem {tag} đã được quét ở công đoạn {stage} ({station}, Line {other.LineId}, {other.ScannedAtUtc:dd/MM/yyyy HH:mm:ss})";
                violations.Add(testerLogByScanId.ContainsKey(other.Id)
                    ? $"{where} — hãy xoá ở công đoạn đó trước."
                    : $"{where} — chưa hỗ trợ xoá tem đã qua công đoạn này.");
            }
        }
    }

    public async Task<PagedResult<TesterLogDeletionDto>> GetPagedAsync(TesterLogDeletionQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > MaxPageSize ? DefaultPageSize : query.PageSize;

        var lot = string.IsNullOrWhiteSpace(query.Lot) ? null : query.Lot.Trim();
        var model = string.IsNullOrWhiteSpace(query.Model) ? null : query.Model.Trim();
        var tagCode = string.IsNullOrWhiteSpace(query.TagCode) ? null : query.TagCode.Trim();
        var deletedBy = string.IsNullOrWhiteSpace(query.DeletedBy) ? null : query.DeletedBy.Trim();

        var (items, total) = await _unitOfWork.Repository<TesterLogDeletion>().FindPagedAsync(
            d =>
                (lot == null || d.Lot == lot) &&
                (model == null || d.Model == model) &&
                (tagCode == null || d.TagCode == tagCode) &&
                (deletedBy == null || d.DeletedByUserName.Contains(deletedBy)) &&
                (query.FromUtc == null || d.DeletedAtUtc >= query.FromUtc) &&
                (query.ToUtc == null || d.DeletedAtUtc <= query.ToUtc),
            q => q.OrderByDescending(d => d.DeletedAtUtc).ThenByDescending(d => d.Id),
            page,
            pageSize,
            cancellationToken);

        var (stageNames, stationNames) = await GetNamesAsync(items, cancellationToken);
        return new PagedResult<TesterLogDeletionDto>
        {
            Items = items.Select(d => ToDto(d, stageNames, stationNames)).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<TesterLogDeletionDetailDto> GetDetailAsync(int id, CancellationToken cancellationToken = default)
    {
        var item = await _unitOfWork.Repository<TesterLogDeletion>().GetByIdAsync(id, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy bản lưu trữ xoá log thông điện với Id = {id}.");

        var (stageNames, stationNames) = await GetNamesAsync(new[] { item }, cancellationToken);
        var dto = new TesterLogDeletionDetailDto
        {
            LogSnapshotJson = item.LogSnapshotJson,
            ScanSnapshotJson = item.ScanSnapshotJson,
        };
        Fill(dto, item, stageNames, stationNames);
        return dto;
    }

    private async Task<(Dictionary<int, string> Stages, Dictionary<int, string> Stations)> GetNamesAsync(
        IEnumerable<TesterLogDeletion> items, CancellationToken cancellationToken)
    {
        var list = items.ToList();
        var stageIds = list.Select(i => i.StageId).Distinct().ToList();
        var stationIds = list.Select(i => i.WorkStationId).Distinct().ToList();
        var stages = stageIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _unitOfWork.Repository<Stage>().FindAsync(s => stageIds.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id, s => s.Name);
        var stations = stationIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _unitOfWork.Repository<WorkStation>().FindAsync(w => stationIds.Contains(w.Id), cancellationToken)).ToDictionary(w => w.Id, w => w.Name);
        return (stages, stations);
    }

    private static TesterLogDeletionDto ToDto(TesterLogDeletion d, Dictionary<int, string> stages, Dictionary<int, string> stations)
    {
        var dto = new TesterLogDeletionDto();
        Fill(dto, d, stages, stations);
        return dto;
    }

    private static void Fill(TesterLogDeletionDto dto, TesterLogDeletion d, Dictionary<int, string> stages, Dictionary<int, string> stations)
    {
        dto.Id = d.Id;
        dto.BatchId = d.BatchId;
        dto.TesterTestLogId = d.TesterTestLogId;
        dto.DeletedAtUtc = d.DeletedAtUtc;
        dto.DeletedByUserId = d.DeletedByUserId;
        dto.DeletedByUserName = d.DeletedByUserName;
        dto.Reason = d.Reason;
        dto.Result = d.Result;
        dto.StageId = d.StageId;
        dto.StageName = stages.GetValueOrDefault(d.StageId, string.Empty);
        dto.LineId = d.LineId;
        dto.WorkStationId = d.WorkStationId;
        dto.WorkStationName = stations.GetValueOrDefault(d.WorkStationId, string.Empty);
        dto.TestRound = d.TestRound;
        dto.TagCode = d.TagCode;
        dto.Model = d.Model;
        dto.Lot = d.Lot;
        dto.ScanId = d.ScanId;
        dto.GeneratedTagCancelled = d.GeneratedTagCancelled;
    }
}
