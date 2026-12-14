using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Shared.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Phần dùng chung giữa <c>TesterLogService</c> (NG/REJECTED) và <c>ScanService</c> (OK) khi dựng dòng log thông điện (US-34).</summary>
internal static class TesterLogSupport
{
    public static async Task<TesterGoldenSample?> FindGoldenAsync(IUnitOfWork unitOfWork, string goldenCrc, CancellationToken cancellationToken)
    {
        var normalized = goldenCrc.Trim().ToUpperInvariant();
        return (await unitOfWork.Repository<TesterGoldenSample>().FindAsync(g => g.GoldenCrc == normalized, cancellationToken)).FirstOrDefault();
    }

    /// <summary>Chuỗi lỗi HỞ/CHẬP (tiếng Việt) khi so NETS đo với mẫu; null nếu khớp, thiếu mẫu hoặc NETS không phải dạng hợp lệ.</summary>
    public static string? ComputeDefectText(TesterGoldenSample? golden, string? nets)
    {
        if (golden is null || nets is null)
        {
            return null;
        }

        var diff = TesterNetlist.Compare(golden.Nets, nets);
        return diff is null || diff.IsMatch ? null : diff.ToText(NetlistDefectLanguage.Vietnamese);
    }

    public static TesterTestLog Build(
        WorkStation workStation, ProductionPlan plan, string operatorNames, TesterTestResult result, string bootId, int seq, string goldenCrc, string? nets,
        string? firmware, DateTime? startedAt, DateTime endedAt, string? tagCode, string? rejectReason, string? defectText,
        TesterNoTagReason? noTagReason = null, int? noTagApprovedByUserId = null, string? noTagApprovedByUserName = null)
    {
        // Cùng quy tắc US-29: không có/không hợp lý thì bắt đầu = kết thúc - takt time của kế hoạch.
        var started = startedAt is { } s && s <= endedAt ? s : endedAt - TimeSpan.FromSeconds((double)plan.TaktTimeSeconds);
        return new TesterTestLog
        {
            WorkStationId = workStation.Id,
            StageId = workStation.StageId,
            LineId = workStation.LineId,
            TestRound = (int)workStation.TesterRound, // US-33: lần thông điện của trạm (Lần 1 mặc định)
            ProductionPlanId = plan.Id,
            Customer = plan.Customer,
            Model = plan.Model,
            Lot = plan.Lot,
            Revision = plan.Revision,
            OperatorNames = operatorNames, // US-39: người vận hành của cặp (Kế hoạch, Công đoạn của trạm)
            TagCode = tagCode,
            Result = result,
            RejectReason = rejectReason,
            GoldenCrc = goldenCrc.Trim().ToUpperInvariant(),
            Nets = NormalizeNets(nets),
            DefectText = defectText,
            NoTagReason = noTagReason,
            NoTagApprovedByUserId = noTagApprovedByUserId,
            NoTagApprovedByUserName = noTagApprovedByUserName,
            FirmwareVersion = firmware,
            TesterBootId = bootId,
            TesterSeq = seq,
            StartedAtUtc = started,
            EndedAtUtc = endedAt,
        };
    }

    /// <summary>Chuẩn hóa NETS (spec 4.5); giữ nguyên chuỗi gốc nếu không parse được (vẫn lưu làm bằng chứng); null giữ null (firmware cũ).</summary>
    public static string? NormalizeNets(string? nets) => nets is null ? null : TesterNetlist.Normalize(nets) ?? nets.Trim();
}
