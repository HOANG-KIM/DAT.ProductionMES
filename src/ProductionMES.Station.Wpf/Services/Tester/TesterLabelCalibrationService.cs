using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>Canh tem tại trạm (US-31/AC6): xem/lưu chỉnh lệch X/Y + xoay 180° và "In thử". Lỗi mạng/HTTP/in đổi thành exception có Message tiếng Việt.</summary>
public interface ITesterLabelCalibrationService
{
    Task<TesterLabelCalibrationDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Lưu lên server (Bearer Tổ trưởng + <c>TesterLabel.Calibrate</c>) — server ghi log người/thời điểm/giá trị cũ-mới.</summary>
    Task<TesterLabelCalibrationDto> SaveAsync(decimal offsetXMm, decimal offsetYMm, bool rotate180, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>In 1 tem dữ liệu mẫu theo template của kế hoạch đang chạy + chỉnh lệch lưu trên server. KHÔNG cấp số, KHÔNG tạo tem.</summary>
    Task PrintTestAsync(CancellationToken cancellationToken = default);

    /// <summary>In thử với chỉnh lệch tạm (chưa lưu) — để Tổ trưởng thử giá trị trước khi lưu.</summary>
    Task PrintTestAsync(decimal offsetXMm, decimal offsetYMm, bool rotate180, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ITesterLabelCalibrationService"/>
public class TesterLabelCalibrationService : ITesterLabelCalibrationService
{
    private readonly ITesterLabelApiClient _apiClient;
    private readonly IDesignedLabelPrinter _printer;

    public TesterLabelCalibrationService(ITesterLabelApiClient apiClient, IDesignedLabelPrinter printer)
    {
        _apiClient = apiClient;
        _printer = printer;
    }

    public Task<TesterLabelCalibrationDto> GetAsync(CancellationToken cancellationToken = default)
        => TesterServerApiAdapter.WrapAsync(() => _apiClient.GetCalibrationAsync(cancellationToken));

    public Task<TesterLabelCalibrationDto> SaveAsync(decimal offsetXMm, decimal offsetYMm, bool rotate180, string supervisorAccessToken, CancellationToken cancellationToken = default)
        => TesterServerApiAdapter.WrapAsync(() => _apiClient.UpdateCalibrationAsync(offsetXMm, offsetYMm, rotate180, supervisorAccessToken, cancellationToken));

    public async Task PrintTestAsync(CancellationToken cancellationToken = default)
    {
        var spec = await TesterServerApiAdapter.WrapAsync(() => _apiClient.GetTestPrintSpecAsync(cancellationToken));
        await _printer.PrintAsync(spec, cancellationToken);
    }

    public async Task PrintTestAsync(decimal offsetXMm, decimal offsetYMm, bool rotate180, CancellationToken cancellationToken = default)
    {
        var spec = await TesterServerApiAdapter.WrapAsync(() => _apiClient.GetTestPrintSpecAsync(cancellationToken));
        spec.OffsetXMm = offsetXMm;
        spec.OffsetYMm = offsetYMm;
        spec.Rotate180 = rotate180;
        await _printer.PrintAsync(spec, cancellationToken);
    }
}
