using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Services.AndonBoard;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.LineStageSequences;
using ProductionMES.Station.Wpf.Services.Lines;
using ProductionMES.Station.Wpf.Services.Navigation;
using ProductionMES.Station.Wpf.Services.PackingBoxes;
using ProductionMES.Station.Wpf.Services.PackingBoxes.Printing;
using ProductionMES.Station.Wpf.Services.PackingModelConfigs;
using ProductionMES.Station.Wpf.Services.ProductionPlans;
using ProductionMES.Station.Wpf.Services.ProductionPlanStages;
using ProductionMES.Station.Wpf.Services.Realtime;
using ProductionMES.Station.Wpf.Services.Reports;
using ProductionMES.Station.Wpf.Services.ReworkUnlocks;
using ProductionMES.Station.Wpf.Services.Scans;
using ProductionMES.Station.Tester;
using ProductionMES.Station.Tester.Serial;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Services.Stages;
using ProductionMES.Station.Wpf.Services.Tester;
using ProductionMES.Station.Wpf.Services.QrLabels;
using ProductionMES.Station.Wpf.Services.WorkStations;
using Serilog;
using ProductionMES.Station.Wpf.ViewModels;
using ProductionMES.Station.Wpf.Views;
using ProductionMES.Station.Wpf.Views.Pages;

namespace ProductionMES.Station.Wpf;

/// <summary>
/// Khởi tạo DI container (Generic Host) và 2 cửa sổ theo ADR-006 (AndonBoardWindow luôn hiển thị mặc định,
/// MainWindow chỉ hiện khi Tổ trưởng chuyển sang). Không dùng <c>StartupUri</c> trong App.xaml vì cần tự kiểm
/// soát thứ tự khởi tạo DI trước khi tạo Window.
/// </summary>
public partial class App : Application
{
    private IHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // US-14 AC11: log serial vào/ra + sự kiện máy thông điện ghi FILE Serilog mức Debug, tách theo ngày (KHÔNG ghi DB —
        // PING mỗi giây sinh quá nhiều dòng). Thư mục logs cạnh file exe.
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                System.IO.Path.Combine(AppContext.BaseDirectory, "logs", "station-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                shared: true)
            .CreateLogger();

        // Lưới an toàn: nếu 1 exception nào đó lọt qua hết mọi try/catch trong ViewModel (vd lỗi ngoài dự kiến,
        // không phải ApiException/HttpRequestException/TaskCanceledException đã xử lý riêng), WPF mặc định sẽ
        // im lặng đóng ứng dụng — Tổ trưởng thấy y hệt triệu chứng "bấm không có phản hồi gì". Hiện rõ lỗi thay
        // vì để crash âm thầm.
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                $"Đã xảy ra lỗi ngoài dự kiến:\n\n{args.Exception.Message}",
                "Lỗi",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        _host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((_, config) =>
            {
                config.SetBasePath(AppContext.BaseDirectory);
                config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);
                // Cấu hình riêng của máy trạm (API Key thật...) — KHÔNG commit (.gitignore), đè lên appsettings.json.
                config.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false);
            })
            .ConfigureServices((context, services) => ConfigureServices(context.Configuration, services))
            .Build();

        _host.Start();

        var coordinator = _host.Services.GetRequiredService<IWindowCoordinator>();
        var andonBoardWindow = _host.Services.GetRequiredService<AndonBoardWindow>();
        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        coordinator.Register(andonBoardWindow, mainWindow);

        andonBoardWindow.Show();

        // US-07 AC2: mở kết nối SignalR ngay khi app khởi động, không chờ scan đầu tiên — lỗi kết nối (mạng/
        // server chưa chạy) không throw ra ngoài (xem ScanHubClient.StartAsync), luồng scan qua HTTP vẫn hoạt
        // động độc lập nếu hub tạm thời không tới được.
        _ = _host.Services.GetRequiredService<IScanHubClient>().StartAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        var scanHubClient = _host?.Services.GetService<IScanHubClient>();
        if (scanHubClient is not null)
        {
            // Không chờ vô thời hạn: HubConnection dùng WithAutomaticReconnect() (ScanHubClient.cs) có thể khiến
            // StopAsync() treo lâu nếu đang kẹt giữa chu kỳ reconnect (mất mạng/server không phản hồi) — việc
            // thoát ứng dụng không được phép phụ thuộc vào trạng thái mạng lúc đó.
            Task.WhenAny(scanHubClient.StopAsync(), Task.Delay(TimeSpan.FromSeconds(2))).GetAwaiter().GetResult();
        }

        _host?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static void ConfigureServices(IConfiguration configuration, IServiceCollection services)
    {
        var stationOptions = new StationOptions();
        configuration.Bind(stationOptions);
        services.AddSingleton(stationOptions);

        services.AddSingleton<ISupervisorSessionService, SupervisorSessionService>();
        services.AddSingleton<IWindowCoordinator, WindowCoordinator>();
        services.AddSingleton<IScanHubClient, ScanHubClient>();
        services.AddTransient<SupervisorAuthHandler>();
        services.AddTransient<StationApiKeyHandler>();

        services.AddHttpClient<ISupervisorAuthService, SupervisorAuthService>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        });

        services.AddHttpClient<IProductionPlanApiClient, ProductionPlanApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        services.AddHttpClient<IProductionPlanStageApiClient, ProductionPlanStageApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        services.AddHttpClient<IStageApiClient, StageApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        services.AddHttpClient<ILineStageSequenceApiClient, LineStageSequenceApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        services.AddHttpClient<ILineApiClient, LineApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        // Màn "Cấu hình trạm": chọn WorkStation từ danh mục thay vì gõ tay Id (US-04, WorkStation.View).
        services.AddHttpClient<IWorkStationApiClient, WorkStationApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        // US-05 AC9 (=US-21a AC9): gợi ý "Tổng SL Lot" + breakdown OK khi Tổ trưởng gõ/chọn Lot đã tồn tại tại
        // màn "Cài đặt kế hoạch" — tái dùng permission Report.View, cùng scheme Bearer Supervisor.
        services.AddHttpClient<ILotReportApiClient, LotReportApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        // US-24: cấu hình Quy cách đóng gói theo Model — Bearer Tổ trưởng, cùng phiên dùng chung
        // ISupervisorSessionService (SupervisorAuthHandler) với PlanSettings/PlanSelection/LineStageSequence
        // (KHÔNG re-auth-mỗi-lần như US-18/US-19, vì đây là cấu hình danh mục thuần túy, không gắn danh tính audit
        // đặc biệt như "người xác nhận NG"/"người mở khóa rework").
        services.AddHttpClient<IPackingModelConfigApiClient, PackingModelConfigApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        // US-19: "Mở khóa rework" — Bearer Tổ trưởng (Scan.ReworkUnlock). 18/08/2026 (AC7 — re-auth mỗi lần):
        // KHÔNG gắn SupervisorAuthHandler (khác các client MainWindow khác ở trên) — token ephemeral (không phải
        // phiên dùng chung ISupervisorSessionService) được ReworkUnlockViewModel gắn thủ công vào từng request
        // (xem ReworkUnlockApiClient), tránh bị handler ghi đè nhầm bằng token phiên Tổ trưởng dùng chung.
        services.AddHttpClient<IReworkUnlockApiClient, ReworkUnlockApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        });

        // US-07: xác thực bằng API Key theo trạm (ADR-005, scheme StationApiKey) — KHÔNG dùng SupervisorAuthHandler
        // (Bearer, luồng Tổ trưởng nâng quyền).
        services.AddHttpClient<IScanApiClient, ScanApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<StationApiKeyHandler>();

        // US-09: cùng scheme StationApiKey với IScanApiClient (không cần đăng nhập Supervisor).
        services.AddHttpClient<IAndonBoardApiClient, AndonBoardApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<StationApiKeyHandler>();

        // US-25: GetState/SetStartingBoxNo/DownloadLabel dùng StationApiKey (không cần đăng nhập Supervisor,
        // cùng IScanApiClient/IAndonBoardApiClient); UpdateCurrentBoxNo (AC7) tự gắn Bearer tường minh vào từng
        // request (xem PackingBoxApiClient), KHÔNG dùng SupervisorAuthHandler.
        services.AddHttpClient<IPackingBoxApiClient, PackingBoxApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<StationApiKeyHandler>();
        // US-28: in tem qua Excel COM hoặc LibreOffice theo StationOptions.LabelPrint.Engine.
        services.AddSingleton<ExcelComLabelPrinter>();
        services.AddSingleton<LibreOfficeLabelPrinter>();
        services.AddSingleton<ILabelFilePrinter, LabelFilePrinter>();
        // US-31: tem thiết kế trạm tự vẽ + in (GDI+), canh tem tại trạm.
        services.AddSingleton<IDesignedLabelPrinter, DesignedLabelPrinter>();
        services.AddSingleton<IReprintCalibrationStore, ReprintCalibrationStore>();
        services.AddSingleton<ITesterLabelCalibrationService, TesterLabelCalibrationService>();
        // US-38/AC6: tem thùng mẫu Thiết kế in trực tiếp (GDI+), dùng chung semaphore in tuần tự trong 1 instance.
        services.AddSingleton<IPackingDesignedLabelPrinter, PackingDesignedLabelPrinter>();
        services.AddSingleton<IPackingLabelPrintService, PackingLabelPrintService>();

        // US-11/US-12/US-14: máy thông điện ESP32. Cấu hình COM cục bộ ở section "Tester" của appsettings.json (Options
        // pattern). Cổng chỉ được MỞ khi trạm có máy + công tắc BẬT (AndonBoardViewModel gọi TesterStationController.Start).
        var testerOptions = new TesterOptions();
        configuration.GetSection(TesterOptions.SectionName).Bind(testerOptions);
        services.AddSingleton(testerOptions);
        services.AddSingleton<ITesterLog, SerilogTesterLog>();
        services.AddSingleton<ISerialPortFactory, SystemSerialPortFactory>();
        services.AddSingleton<ITesterLink, TesterLink>();
        services.AddSingleton<ITesterDispatcher, WpfTesterDispatcher>();
        services.AddSingleton<ITesterScheduler, WpfTesterScheduler>();
        services.AddSingleton<ITesterServerApi, TesterServerApiAdapter>();
        // US-29: xin mã + in tem QR sau khi thông điện OK (dùng chung cơ chế in Excel/LibreOffice của US-28).
        services.AddSingleton<ITesterLabelGateway, TesterLabelGateway>();
        // US-46: QC xác nhận sợi đầu tiên — dùng chung cho máy BẬT và Bypass.
        services.AddSingleton<FirstArticleGate>();
        services.AddSingleton<TesterStationController>();

        // Đọc trạng thái + ghi event log bằng StationApiKey; đổi công tắc tự gắn Bearer tường minh (xem TesterApiClient).
        services.AddHttpClient<ITesterApiClient, TesterApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<StationApiKeyHandler>();

        // US-29: tem QR trạm thông điện — thao tác của trạm dùng StationApiKey; thao tác cần Tổ trưởng tự gắn Bearer tường minh.
        services.AddHttpClient<ITesterLabelApiClient, TesterLabelApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<StationApiKeyHandler>();

        // US-29 AC9: danh sách template tem khi chọn kế hoạch (MainWindow, Bearer Tổ trưởng dùng chung phiên).
        services.AddHttpClient<IQrLabelTemplateApiClient, QrLabelTemplateApiClient>((sp, client) =>
        {
            client.BaseAddress = new Uri(sp.GetRequiredService<StationOptions>().ApiBaseUrl);
        }).AddHttpMessageHandler<SupervisorAuthHandler>();

        services.AddSingleton<AndonBoardWindow>();
        services.AddSingleton<AndonBoardViewModel>();
        services.AddSingleton<MainWindow>();

        services.AddTransient<HomePage>();
        services.AddTransient<HomeViewModel>();
        // US-43: chọn cổng COM máy thông điện trên Trang chủ.
        services.AddTransient<TesterPortPickerViewModel>();
        services.AddTransient<PlanSettingsPage>();
        services.AddTransient<PlanSettingsViewModel>();
        services.AddTransient<PlanSelectionPage>();
        services.AddTransient<PlanSelectionViewModel>();
        services.AddTransient<LineStageSequencePage>();
        services.AddTransient<LineStageSequenceViewModel>();
        services.AddTransient<ReworkUnlockPage>();
        services.AddTransient<ReworkUnlockViewModel>();
        services.AddTransient<PackingModelConfigPage>();
        services.AddTransient<PackingModelConfigViewModel>();
        services.AddTransient<TesterLabelCalibrationPage>();
        services.AddTransient<TesterLabelCalibrationViewModel>();
        services.AddTransient<PackingLabelCalibrationPage>();
        services.AddTransient<PackingLabelCalibrationViewModel>();
        services.AddTransient<PackingLabelReprintPage>();
        services.AddTransient<PackingLabelReprintViewModel>();
        services.AddTransient<TesterLabelReprintPage>();
        services.AddTransient<TesterLabelReprintViewModel>();
        services.AddTransient<StationConfigPage>();
        services.AddTransient<StationConfigViewModel>();
        services.AddTransient<LoginDialog>();
        services.AddTransient<LoginDialogViewModel>();
    }
}
