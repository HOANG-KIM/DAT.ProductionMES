using System.Net.Http;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.Scans;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>
/// Cầu nối <see cref="ITesterServerApi"/> (thư viện Station.Tester, không biết HTTP) với các API client của Station.Wpf.
/// Mọi lỗi mạng/HTTP được đổi thành exception với <see cref="Exception.Message"/> là thông báo tiếng Việt sẵn để hiển thị
/// (không có hàng đợi offline — US-12 AC14).
/// </summary>
public class TesterServerApiAdapter : ITesterServerApi
{
    private readonly IScanApiClient _scanApiClient;
    private readonly ITesterApiClient _testerApiClient;
    private readonly StationOptions _options;

    public TesterServerApiAdapter(IScanApiClient scanApiClient, ITesterApiClient testerApiClient, StationOptions options)
    {
        _scanApiClient = scanApiClient;
        _testerApiClient = testerApiClient;
        _options = options;
    }

    public async Task<TagCheckResult> CheckTagAsync(string tagCode, CancellationToken cancellationToken)
    {
        var dto = await WrapAsync(() => _scanApiClient.CheckAsync(tagCode, _options.WorkStationId, cancellationToken));
        return dto.Result == ScanResult.Ok
            ? new TagCheckResult(true, Payload: dto)
            : new TagCheckResult(false, dto.RejectionReason ?? "Scan bị từ chối.", dto);
    }

    public async Task<TesterSaveResult> SaveTesterScanAsync(TesterScanSave save, CancellationToken cancellationToken)
    {
        var request = new CreateTesterScanRequest
        {
            TagCode = save.TagCode,
            WorkStationId = _options.WorkStationId,
            TesterBootId = save.BootId,
            TesterSeq = save.Seq,
            GoldenCrc = save.GoldenCrc,
            FirmwareVersion = save.FirmwareVersion,
            TestedAt = save.TestedAt,
            Nets = save.Nets,
            StartedAt = save.StartedAt,
        };

        var dto = await WrapAsync(() => _scanApiClient.CreateTesterScanAsync(request, cancellationToken));
        return dto.Result == ScanResult.Ok
            ? new TesterSaveResult(true, Payload: dto)
            : new TesterSaveResult(false, dto.RejectionReason ?? "Server từ chối lưu lượt scan.", dto);
    }

    public Task RecordEventAsync(TesterEvent testerEvent, CancellationToken cancellationToken)
    {
        var request = new RecordTesterEventRequest
        {
            EventType = testerEvent.Type,
            TagCode = testerEvent.TagCode,
            TesterSeq = testerEvent.Seq,
            Detail = testerEvent.Detail,
            ApprovedByUserName = testerEvent.ApprovedBy,
        };

        return _testerApiClient.RecordEventAsync(request, cancellationToken);
    }

    public Task SaveGoldenAsync(TesterGoldenSave golden, CancellationToken cancellationToken)
    {
        var request = new SaveTesterGoldenRequest
        {
            WorkStationId = _options.WorkStationId,
            GoldenCrc = golden.GoldenCrc,
            Pins = golden.Pins,
            Nets = golden.Nets,
            FirmwareVersion = golden.FirmwareVersion,
            BootId = golden.BootId,
        };

        return WrapAsync(async () =>
        {
            await _testerApiClient.SaveGoldenAsync(request, cancellationToken);
            return true;
        });
    }

    public Task RecordTestLogAsync(TesterTestLogEntry entry, CancellationToken cancellationToken)
    {
        var request = new RecordTesterTestLogRequest
        {
            WorkStationId = _options.WorkStationId,
            Result = entry.Result,
            TesterBootId = entry.BootId,
            TesterSeq = entry.Seq,
            GoldenCrc = entry.GoldenCrc,
            Nets = entry.Nets,
            FirmwareVersion = entry.FirmwareVersion,
            StartedAt = entry.StartedAt,
            EndedAt = entry.EndedAt,
            TagCode = entry.TagCode,
            RejectReason = entry.RejectReason,
            NoTagReason = entry.NoTagReason,
        };

        return WrapAsync(async () =>
        {
            await _testerApiClient.RecordTestLogAsync(request, cancellationToken);
            return true;
        });
    }

    public async Task<TesterSaveResult> SaveTesterNgScanAsync(TesterScanSave save, CancellationToken cancellationToken)
    {
        var request = new CreateTesterScanRequest
        {
            TagCode = save.TagCode,
            WorkStationId = _options.WorkStationId,
            TesterBootId = save.BootId,
            TesterSeq = save.Seq,
            GoldenCrc = save.GoldenCrc,
            FirmwareVersion = save.FirmwareVersion,
            TestedAt = save.TestedAt,
            Nets = save.Nets,
            StartedAt = save.StartedAt,
        };

        var dto = await WrapAsync(() => _scanApiClient.CreateTesterNgScanAsync(request, cancellationToken));
        return dto.Result == ScanResult.Ng
            ? new TesterSaveResult(true, Payload: dto)
            : new TesterSaveResult(false, dto.RejectionReason ?? "Server từ chối lưu NG kèm tem.", dto);
    }

    public Task SkipNgTagAsync(string supervisorAccessToken, TesterTestLogEntry entry, CancellationToken cancellationToken)
    {
        var request = new RecordTesterTestLogRequest
        {
            WorkStationId = _options.WorkStationId,
            Result = TesterLogResult.Ng,
            TesterBootId = entry.BootId,
            TesterSeq = entry.Seq,
            GoldenCrc = entry.GoldenCrc,
            Nets = entry.Nets,
            FirmwareVersion = entry.FirmwareVersion,
            StartedAt = entry.StartedAt,
            EndedAt = entry.EndedAt,
            NoTagReason = TesterNoTagReason.SkippedBySupervisor,
        };

        return WrapAsync(async () =>
        {
            await _testerApiClient.SkipNgTagAsync(request, supervisorAccessToken, cancellationToken);
            return true;
        });
    }

    public async Task<TesterLogLookup> LookupTestLogAsync(string bootId, int seq, CancellationToken cancellationToken)
    {
        var dto = await WrapAsync(() => _testerApiClient.LookupTestLogAsync(bootId, seq, cancellationToken));
        return new TesterLogLookup(dto.Exists, dto.TagCode, dto.NoTagReason);
    }

    public async Task<TesterGoldenConfirmationState> GetGoldenConfirmationAsync(CancellationToken cancellationToken)
    {
        var dto = await WrapAsync(() => _testerApiClient.GetGoldenConfirmationAsync(cancellationToken));
        return new TesterGoldenConfirmationState(
            dto.HasRunningPlan, dto.ProductionPlanId, dto.Model, dto.Revision, dto.ConfirmedGoldenCrc, dto.ConfirmedByUserName);
    }

    public Task ConfirmGoldenAsync(string supervisorAccessToken, string goldenCrc, CancellationToken cancellationToken)
        => WrapAsync(async () =>
        {
            await _testerApiClient.ConfirmGoldenAsync(goldenCrc, supervisorAccessToken, cancellationToken);
            return true;
        });

    public Task<FirstArticleState> GetFirstArticleAsync(CancellationToken cancellationToken)
        => WrapAsync(async () => ToState(await _testerApiClient.GetFirstArticleAsync(cancellationToken)));

    public Task<FirstArticleState> ConfirmFirstArticleAsync(string qcAccessToken, string tagCode, CancellationToken cancellationToken)
        => WrapAsync(async () => ToState(await _testerApiClient.ConfirmFirstArticleAsync(tagCode, qcAccessToken, cancellationToken)));

    public Task<FirstArticleState> MarkFirstArticleNgAsync(string tagCode, CancellationToken cancellationToken)
        => WrapAsync(async () => ToState(await _testerApiClient.MarkFirstArticleNgAsync(tagCode, cancellationToken)));

    public Task<FirstArticleState> SaveFirstArticleAsync(string tagCode, CancellationToken cancellationToken)
        => WrapAsync(async () => ToState(await _testerApiClient.SaveFirstArticleAsync(tagCode, cancellationToken)));

    private static FirstArticleState ToState(FirstArticleStateDto dto)
        => new(
            dto.Phase, dto.IsOwnStation, dto.StationName, dto.Label is null ? null : TesterLabelGateway.ToLabel(dto.Label),
            dto.QcConfirmedByUserName, dto.QcConfirmedAtUtc);

    internal static async Task<T> WrapAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (ApiException ex)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(NetworkErrorMessage.ForConnectionFailure(ex), ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new InvalidOperationException(NetworkErrorMessage.ForTimeout(), ex);
        }
    }
}
