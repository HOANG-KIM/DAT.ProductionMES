using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Realtime;
using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Scans;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.ProductionPlanStages;
using ProductionMES.Application.Services.ReworkUnlocks;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;
using ProductionMES.Shared.Testers;

namespace ProductionMES.Application.Services.Scans;

/// <summary>
/// Implementation IScanService (US-07/US-08, FR-07/FR-08; cập nhật 14/08/2026 theo US-05a/FR-05a).
/// </summary>
/// <remarks>
/// Tái sử dụng <see cref="IProductionPlanStageService.GetByProductionPlanAsync"/> để suy ra "công đoạn liền
/// trước" (<c>ProductionPlanStageDto.PreviousStageId</c> đã được <c>ProductionPlanStageService</c> tính sẵn từ
/// <c>SequenceNumber - 1</c> trong cùng kế hoạch — xem remarks tại entity <see cref="ProductionPlanStage"/>),
/// thay vì viết lại thuật toán suy luận trình tự ở đây.
///
/// Cả 2 bước kiểm tra của FR-08 (chống trùng tem, đã qua công đoạn liền trước) đều tra cứu bảng Scan theo
/// <c>StageId</c> (công đoạn master) trên TOÀN HỆ THỐNG — không lọc theo Line/kế hoạch — đúng quy tắc đã chốt
/// (CLAUDE.md, mục 6 SRS).
///
/// US-05a: "kế hoạch active của trạm" nay được xác định là cặp (Line, Công đoạn) của trạm đang có 1
/// <see cref="ProductionPlanStage"/> ở trạng thái <see cref="PlanStatus.Running"/> — KHÔNG còn dựa vào
/// <c>ProductionPlan.IsActive</c> (đã bỏ, xem remarks tại entity ProductionPlan). Vì ProductionPlanStage đại
/// diện đúng cặp (Kế hoạch, Công đoạn), việc tìm được 1 bản ghi Running cũng đồng thời xác nhận công đoạn của
/// trạm ĐÃ được cấu hình trong kế hoạch đó — không cần kiểm tra "chưa cấu hình" như 1 bước tách biệt nữa.
///
/// "Không có kế hoạch nào đang Running cho (Line, Công đoạn) của trạm" là lỗi cấu hình/vận hành (không phải 1
/// trong 3 giá trị <see cref="ScanResult"/> đã chốt cho FR-08) — xử lý bằng <see cref="BusinessRuleException"/>
/// (HTTP 409), KHÔNG lưu bản ghi Scan cho trường hợp này.
///
/// US-27 (25/08/2026, đảo ngược 1 phần FR-10 cũ "mọi lượt scan kể cả bị từ chối đều lưu"): DuplicateTag/
/// PreviousStageNotPassed/WaitingReworkUnlock nay CHỈ trả về <see cref="ScanResultDto"/> cho client, KHÔNG còn
/// được <see cref="CreateAsync"/> tự động lưu nữa — client (Station.Wpf) hiển thị banner Lưu/Thoát, lưu thật sự
/// chỉ xảy ra qua <see cref="ConfirmRejectedScanAsync"/> sau khi Tổ trưởng/Admin/Manager đăng nhập xác nhận (AC5/
/// AC6). Đã rà soát: cả 3 kết quả này chỉ xét bản ghi <c>Result = Ok</c> (hoặc <c>Ng</c> mới nhất cho khóa rework)
/// khi phát hiện, không phụ thuộc lịch sử các lần bị từ chối trước đó, nên việc không lưu ngay không phá vỡ logic
/// phát hiện hiện có.
///
/// US-05a AC5: sau khi lưu 1 lượt scan OK, tự động chuyển <see cref="ProductionPlanStage.PlanStatus"/> của đúng
/// cặp (Kế hoạch, Công đoạn) đó sang <see cref="PlanStatus.Completed"/> ngay khi số lượt scan OK (tính động,
/// gồm cả lượt vừa lưu) đạt đủ <c>ProductionPlan.PlannedQuantity</c>.
///
/// US-18 (<see cref="CreateNgAsync"/>): KHÁC <see cref="CreateAsync"/> — Scan NG là hành động XÁC NHẬN CHỦ ĐỘNG
/// của người vận hành (đã tự quyết định sản phẩm lỗi qua Chế độ Scan NG ở UI trạm), không phải kết quả suy luận
/// tự động của FR-08, nên KHÔNG chạy lại 2 bước kiểm tra chống trùng tem/công đoạn liền trước. Vẫn yêu cầu có 1
/// kế hoạch đang Running cho (Line, Công đoạn) của trạm (giống CreateAsync) để gắn đúng ProductionPlanId + snapshot
/// 6 field (US-10), phục vụ báo cáo PPM theo kế hoạch sau này (US-20). Cũng KHÔNG kiểm tra "đang khóa rework" (US-19)
/// — Tổ trưởng có thể chủ động xác nhận NG lần nữa cho 1 tem đang bị khóa/đã Ok, đây là đánh giá chất lượng chủ
/// động, độc lập với luồng tự động của <see cref="CreateAsync"/>.
///
/// US-19 (<see cref="ScanResult.WaitingReworkUnlock"/>): <see cref="CreateAsync"/> nay có thêm bước kiểm tra "tem
/// có đang bị khóa rework tại công đoạn này hay không" (<see cref="ReworkLockCalculator.IsLocked"/>) — chạy TRƯỚC
/// bước chống trùng tem (US-08 AC1), vì đây là mô tả trạng thái cụ thể hơn "trùng tem" khi cả 2 điều kiện cùng
/// đúng (tem có Ok VÀ đang khóa do 1 lần Ng sau đó — hiếm, nhưng ưu tiên thông báo rõ "đang chờ mở khóa rework").
/// Tái sử dụng CHUNG 1 truy vấn Scan theo (TagCode, StageId) cho cả 2 bước (khóa + trùng tem) để không tăng thêm
/// số lần gọi <c>IRepository&lt;Scan&gt;.FindAsync</c> so với trước khi có US-19.
/// </remarks>
public class ScanService : IScanService
{
    // US-10 AC2/AC3: chưa có FluentValidation validator riêng cho query GET (query string, không phải body) —
    // Service tự chỉnh Page/PageSize không hợp lệ về giá trị mặc định thay vì trả lỗi 400 (xem GetHistoryAsync).
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 200;

    /// <summary>US-18 AC4: giới hạn số lý do gợi ý trả về, tránh danh sách autocomplete quá dài khi công đoạn đã tích lũy nhiều lý do khác nhau theo thời gian.</summary>
    private const int MaxNgReasonSuggestions = 20;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IProductionPlanStageService _productionPlanStageService;
    private readonly IScanNotifier _scanNotifier;
    private readonly IPackingBoxService _packingBoxService;

    /// <summary>US-29: xác nhận tem QR đã cấp (Chờ dán -> Đã xác nhận) khi lưu Scan OK tại trạm thông điện. Tuỳ chọn để không phá các nơi tạo ScanService thủ công.</summary>
    private readonly ITesterLabelService? _testerLabelService;

    /// <summary>US-46: chặn tem hàng mẫu và chặn chạy khi sợi đầu tiên chưa được QC xác nhận. Tuỳ chọn, cùng lý do trên.</summary>
    private readonly IFirstArticleService? _firstArticleService;

    public ScanService(
        IUnitOfWork unitOfWork,
        IProductionPlanStageService productionPlanStageService,
        IScanNotifier scanNotifier,
        IPackingBoxService packingBoxService,
        ITesterLabelService? testerLabelService = null,
        IFirstArticleService? firstArticleService = null)
    {
        _unitOfWork = unitOfWork;
        _productionPlanStageService = productionPlanStageService;
        _scanNotifier = scanNotifier;
        _packingBoxService = packingBoxService;
        _testerLabelService = testerLabelService;
        _firstArticleService = firstArticleService;
    }

    public async Task<ScanResultDto> CreateAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default)
    {
        var workStation = await GetWorkStationAsync(workStationId, cancellationToken);

        // US-11 AC2/AC6: trạm có máy thông điện (UseArduino) + công tắc BẬT phải đi luồng "thông điện trước, quét QR
        // sau" (US-12, endpoint scans/tester) — chặn luồng scan thường để không ai lưu OK bỏ qua máy mà không để lại
        // dấu vết Bypass. Công tắc TẮT -> scan thường vẫn chạy nhưng bản ghi OK mang TesterMode = Bypass.
        if (workStation.UseArduino && workStation.TesterEnabled)
        {
            throw new BusinessRuleException(
                "Trạm đang dùng máy thông điện (công tắc BẬT): phải thông điện dây trước rồi mới quét QR — không thể scan thường.");
        }

        var plainScanTesterMode = workStation.UseArduino ? TesterMode.Bypass : TesterMode.None;
        return await EvaluateAndMaybeSaveAsync(workStation, tagCode, plainScanTesterMode, tester: null, commit: true, cancellationToken);
    }

    /// <summary>
    /// US-12 AC3/AC4: kiểm tra tem theo ĐÚNG logic FR-08/US-19/US-25 của <see cref="CreateAsync"/> (dùng chung
    /// <see cref="EvaluateAndMaybeSaveAsync"/>, KHÔNG nhân bản rule) nhưng KHÔNG ghi bất kỳ dữ liệu nào và không bắn
    /// sự kiện real-time — <c>Scan</c> chỉ được ghi sau <c>BIND_OK</c> (<see cref="CreateTesterScanAsync"/>).
    /// </summary>
    public async Task<ScanResultDto> CheckAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default)
    {
        var workStation = await GetWorkStationAsync(workStationId, cancellationToken);
        return await EvaluateAndMaybeSaveAsync(workStation, tagCode, TesterMode.Tester, tester: null, commit: false, cancellationToken);
    }

    /// <summary>
    /// US-12 AC2/AC15: lưu Scan OK gắn với kết quả của máy thông điện (sau BIND_OK). Idempotent theo bộ khóa
    /// (WorkStationId, TesterBootId, TesterSeq): gửi lại cùng bộ khóa (retry sau mất mạng) trả về bản ghi cũ như thành
    /// công, không tạo bản ghi thứ hai và không cộng ACTUAL hai lần. Vẫn chạy lại kiểm tra FR-08 vì đã có khoảng thời gian
    /// giữa bước kiểm tra và bước lưu.
    /// </summary>
    public async Task<ScanResultDto> CreateTesterScanAsync(
        int workStationId, CreateTesterScanRequest request, CancellationToken cancellationToken = default)
    {
        var workStation = await GetWorkStationAsync(workStationId, cancellationToken);

        if (!workStation.UseArduino)
        {
            throw new BusinessRuleException("Trạm này không có máy thông điện — không thể lưu kết quả theo máy.");
        }

        if (!workStation.TesterEnabled)
        {
            throw new BusinessRuleException(
                "Công tắc máy thông điện của trạm đang TẮT (Bypass) — không lưu kết quả theo máy. Hãy đồng bộ lại chế độ tại trạm.");
        }

        // AC15: cùng bộ khóa -> trả bản ghi cũ như thành công. Tra cứu TRƯỚC khi chạy kiểm tra FR-08 (nếu không, retry sẽ bị
        // từ chối "trùng tem" vì chính bản ghi đã lưu ở lần gọi trước).
        var existing = (await _unitOfWork.Repository<Scan>().FindAsync(
                s => s.WorkStationId == workStation.Id && s.TesterBootId == request.TesterBootId && s.TesterSeq == request.TesterSeq,
                cancellationToken))
            .FirstOrDefault();

        if (existing is not null)
        {
            if (!string.Equals(existing.TagCode, request.TagCode, StringComparison.Ordinal))
            {
                throw new BusinessRuleException(
                    $"Kết quả máy (BOOT {request.TesterBootId}, SEQ {request.TesterSeq}) đã được lưu cho tem khác ('{existing.TagCode}') — không thể gắn cho tem '{request.TagCode}'.");
            }

            var stage = await _unitOfWork.Repository<Stage>().GetByIdAsync(workStation.StageId, cancellationToken);
            var duplicateResult = ToDto(existing);
            duplicateResult.IsPackingStage = stage?.IsPackingStage ?? false;
            return duplicateResult;
        }

        return await EvaluateAndMaybeSaveAsync(workStation, request.TagCode, TesterMode.Tester, request, commit: true, cancellationToken);
    }

    public async Task<ScanResultDto> CreateTesterNgScanAsync(
        int workStationId, CreateTesterScanRequest request, CancellationToken cancellationToken = default)
    {
        var workStation = await GetWorkStationAsync(workStationId, cancellationToken);

        if (!workStation.UseArduino)
        {
            throw new BusinessRuleException("Trạm này không có máy thông điện — không thể lưu kết quả NG theo máy.");
        }

        if (!workStation.TesterEnabled)
        {
            throw new BusinessRuleException(
                "Công tắc máy thông điện của trạm đang TẮT (Bypass) — không lưu kết quả NG theo máy. Hãy đồng bộ lại chế độ tại trạm.");
        }

        if (workStation.TesterRound != TesterRound.Second)
        {
            throw new BusinessRuleException("Chỉ trạm Thông điện lần 2 mới lưu NG kèm mã tem (lần 1: dây chưa có tem).");
        }

        var bootId = request.TesterBootId.Trim().ToUpperInvariant();

        // AC8: cùng (trạm, BOOT, SEQ) đã có Scan NG -> trả bản ghi cũ như thành công (cùng tem); đã có dòng log KHÔNG tem (bỏ qua/mất link)
        // thì KHÔNG bổ sung tem sau, không ghi đè.
        var existingScan = (await _unitOfWork.Repository<Scan>().FindAsync(
                s => s.WorkStationId == workStation.Id && s.TesterBootId == bootId && s.TesterSeq == request.TesterSeq, cancellationToken))
            .FirstOrDefault();
        if (existingScan is not null)
        {
            if (!string.Equals(existingScan.TagCode, request.TagCode, StringComparison.Ordinal))
            {
                throw new BusinessRuleException(
                    $"Kết quả máy (BOOT {bootId}, SEQ {request.TesterSeq}) đã được lưu cho tem khác ('{existingScan.TagCode}') — không thể gắn cho tem '{request.TagCode}'.");
            }

            var existingResult = ToDto(existingScan);
            existingResult.IsPackingStage = false;
            return existingResult;
        }

        var existingLog = (await _unitOfWork.Repository<TesterTestLog>().FindAsync(
                l => l.WorkStationId == workStation.Id && l.TesterBootId == bootId && l.TesterSeq == request.TesterSeq, cancellationToken))
            .FirstOrDefault();
        if (existingLog is not null)
        {
            throw new BusinessRuleException(
                $"Kết quả NG của máy (BOOT {bootId}, SEQ {request.TesterSeq}) đã được ghi nhận không kèm mã tem — không bổ sung tem sau.");
        }

        // AC4/AC5: kiểm tra tem đúng logic FR-08/US-19 (dùng chung lõi, không nhân bản rule), KHÔNG lưu.
        var check = await EvaluateAndMaybeSaveAsync(workStation, request.TagCode, TesterMode.Tester, tester: null, commit: false, cancellationToken);
        if (check.Result != ScanResult.Ok)
        {
            return check;
        }

        var runningPlanStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.LineId == workStation.LineId && x.StageId == workStation.StageId && x.PlanStatus == PlanStatus.Running, cancellationToken))
            .First();
        var plan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(runningPlanStage.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {runningPlanStage.ProductionPlanId}.");

        var golden = await TesterLogSupport.FindGoldenAsync(_unitOfWork, request.GoldenCrc, cancellationToken);
        var defectText = TesterLogSupport.ComputeDefectText(golden, request.Nets);

        var ngScan = BuildScan(
            request.TagCode, workStation, plan, runningPlanStage, ScanResult.Ng, defectText ?? "Thông điện lần 2 NG", DateTime.Now);
        ngScan.TesterMode = TesterMode.Tester;
        ngScan.TesterBootId = bootId;
        ngScan.TesterSeq = request.TesterSeq;
        ngScan.GoldenCrc = request.GoldenCrc;
        ngScan.FirmwareVersion = request.FirmwareVersion;
        ngScan.TestedAtUtc = request.TestedAt;

        // AC4: lịch sử scan NG + dòng log NG kèm tem trong CÙNG giao dịch (cần Scan.Id nên lưu 2 lần trong 1 transaction).
        return await _unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var saved = await SaveAndReturnAsync(ngScan, cancellationToken);

            var log = TesterLogSupport.Build(
                workStation, plan, ngScan.OperatorNames, TesterTestResult.Ng, bootId, request.TesterSeq, request.GoldenCrc, request.Nets, request.FirmwareVersion,
                request.StartedAt, request.TestedAt, ngScan.TagCode, rejectReason: null, defectText);
            log.ScanId = ngScan.Id;
            await _unitOfWork.Repository<TesterTestLog>().AddAsync(log, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return saved;
        }, cancellationToken);
    }

    private async Task<WorkStation> GetWorkStationAsync(int workStationId, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

    /// <summary>
    /// Lõi dùng chung của scan thường (<see cref="CreateAsync"/>), kiểm tra không lưu (<see cref="CheckAsync"/>) và lưu
    /// theo máy thông điện (<see cref="CreateTesterScanAsync"/>). <paramref name="commit"/> = false: chạy đủ mọi bước
    /// kiểm tra nhưng KHÔNG lưu, không bắn real-time, không đổi trạng thái kế hoạch/thùng; kết quả hợp lệ trả về DTO
    /// Result = Ok.
    /// </summary>
    private async Task<ScanResultDto> EvaluateAndMaybeSaveAsync(
        WorkStation workStation, string tagCode, TesterMode testerMode, CreateTesterScanRequest? tester, bool commit,
        CancellationToken cancellationToken)
    {
        var workStationId = workStation.Id;

        // US-05a/mục 6 quy tắc 12: tại 1 thời điểm, 1 cặp (Line, Công đoạn) chỉ có tối đa 1 kế hoạch Running.
        var productionPlanStageRepository = _unitOfWork.Repository<ProductionPlanStage>();
        var runningPlanStages = await productionPlanStageRepository.FindAsync(
            x => x.LineId == workStation.LineId && x.StageId == workStation.StageId && x.PlanStatus == PlanStatus.Running,
            cancellationToken);
        var runningPlanStage = runningPlanStages.FirstOrDefault();

        if (runningPlanStage is null)
        {
            throw new BusinessRuleException(
                $"(Line Id = {workStation.LineId}, Công đoạn Id = {workStation.StageId}) hiện không có kế hoạch sản xuất " +
                "nào đang Running — không thể ghi nhận lượt scan.");
        }

        var activeProductionPlan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(runningPlanStage.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {runningPlanStage.ProductionPlanId}.");

        // Suy ra trình tự + PreviousStageId của đúng công đoạn trạm này đang thực hiện, trong kế hoạch đang Running.
        var planStages = await _productionPlanStageService.GetByProductionPlanAsync(activeProductionPlan.Id, cancellationToken);
        var currentPlanStage = planStages.FirstOrDefault(x => x.StageId == workStation.StageId);

        if (currentPlanStage is null)
        {
            // Phòng vệ: runningPlanStage vừa tìm thấy ở trên đã xác nhận công đoạn này được cấu hình trong kế
            // hoạch, nên nhánh này chỉ xảy ra khi dữ liệu bất nhất (vd race condition xóa cấu hình đồng thời).
            throw new BusinessRuleException(
                $"Công đoạn của trạm Id = {workStationId} chưa được cấu hình trong kế hoạch sản xuất Id = {activeProductionPlan.Id}.");
        }

        // US-25 AC1/AC11/AC5/AC14: xác định đây có phải công đoạn "Đóng thùng" hay không (Stage.IsPackingStage,
        // KHÔNG suy luận từ tên) — CHỈ Stage này mới chạy thêm bước kiểm tra/đếm đặc thù bên dưới; mọi Stage khác
        // giữ nguyên 100% luồng FR-08 tiêu chuẩn (AC14), không đổi hành vi.
        var stage = await _unitOfWork.Repository<Stage>().GetByIdAsync(workStation.StageId, cancellationToken);
        var isPackingStage = stage?.IsPackingStage ?? false;
        PackingBox? currentPackingBox = null;
        if (isPackingStage)
        {
            // AC11 (Model chưa cấu hình Quy cách đóng gói) / AC5 (chưa nhập số thùng bắt đầu) -> chặn NGAY bằng
            // BusinessRuleException, TRƯỚC 2 bước kiểm tra FR-08 bên dưới — KHÔNG lưu bản ghi Scan nào cho 2
            // trường hợp lỗi cấu hình/vận hành này (cùng nguyên tắc "không có kế hoạch Running" ở trên).
            currentPackingBox = await _packingBoxService.EnsureReadyForScanAsync(workStation, activeProductionPlan, cancellationToken);
        }

        var scanRepository = _unitOfWork.Repository<Scan>();
        // Đổi ý 19/08/2026: KHÔNG dùng UtcNow — lưu đúng giờ local hệ thống lúc scan, không quy đổi (xem
        // API-Conventions.md mục 10).
        var now = DateTime.Now;

        if (_firstArticleService is not null)
        {
            // US-46: tem hàng mẫu không đi vào sản xuất ở bất kỳ công đoạn nào. Dùng Result có sẵn (mẫu không có lượt OK nào ở công
            // đoạn trước) để App trạm cũ vẫn đọc được, chỉ khác lý do.
            if (await _firstArticleService.GetSampleRejectionAsync(tagCode, cancellationToken) is { } sampleRejection)
            {
                var sampleResult = ToDto(BuildScan(
                    tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.PreviousStageNotPassed, sampleRejection, now));
                sampleResult.IsPackingStage = isPackingStage;
                return sampleResult;
            }

            await _firstArticleService.EnsureProductionAllowedAsync(workStation, activeProductionPlan.Id, cancellationToken);
        }

        // US-47: tem SELIM của Model khác -> từ chối ở MỌI công đoạn. Dùng Result có sẵn (như US-46) để App trạm cũ vẫn đọc
        // được, chỉ khác lý do; KHÔNG lưu ngay (US-27) nên không tính vào thùng/sản lượng.
        if (TagModelChecker.GetMismatchReason(tagCode, activeProductionPlan.Model) is { } modelMismatch)
        {
            var mismatchResult = ToDto(BuildScan(
                tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.PreviousStageNotPassed, modelMismatch, now));
            mismatchResult.IsPackingStage = isPackingStage;
            return mismatchResult;
        }

        // US-08 AC1 + US-19 AC1 — Bước 1: tra cứu TOÀN BỘ lượt scan tại (TagCode, StageId) TOÀN HỆ THỐNG (không
        // phân biệt Line) 1 LẦN DUY NHẤT, dùng chung cho cả 2 kiểm tra bên dưới (khóa rework + trùng tem) — tránh
        // tăng thêm số lần gọi FindAsync so với trước khi có US-19.
        var scansAtCurrentStage = await scanRepository.FindAsync(
            s => s.TagCode == tagCode && s.StageId == workStation.StageId, cancellationToken);

        // US-19 AC1: tem đang bị khóa rework (lượt Ng gần nhất tại công đoạn này chưa được Tổ trưởng mở khóa) ->
        // từ chối ngay, không scan lại tự động được (FR-19). Kiểm tra TRƯỚC bước chống trùng tem — mô tả trạng
        // thái cụ thể hơn khi cả 2 điều kiện cùng đúng.
        var reworkUnlocksAtCurrentStage = await _unitOfWork.Repository<ReworkUnlock>().FindAsync(
            u => u.TagCode == tagCode && u.StageId == workStation.StageId, cancellationToken);

        if (ReworkLockCalculator.IsLocked(scansAtCurrentStage, reworkUnlocksAtCurrentStage))
        {
            var lockedScan = BuildScan(tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.WaitingReworkUnlock,
                "Sản phẩm đang chờ mở khóa rework.", now);
            // US-27 AC3/AC10: kết quả bị từ chối TỰ ĐỘNG -> KHÔNG lưu ngay (đảo ngược FR-10 cũ) — chỉ trả DTO để
            // client hiển thị banner Lưu/Thoát, lưu thật sự chỉ xảy ra qua ConfirmRejectedScanAsync (AC5/AC6).
            var lockedResult = ToDto(lockedScan);
            lockedResult.IsPackingStage = isPackingStage;
            return lockedResult;
        }

        // US-08 AC1 — Bước 2: chống trùng tem theo (TagCode, StageId) TOÀN HỆ THỐNG, không phân biệt Line.
        var duplicateAtCurrentStage = scansAtCurrentStage.Where(s => s.Result == ScanResult.Ok).ToList();

        if (duplicateAtCurrentStage.Count > 0)
        {
            var rejectedScan = BuildScan(tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.DuplicateTag,
                "Trùng tem tại công đoạn này.", now);
            // US-27 AC3/AC10/AC12: KHÔNG lưu ngay (áp dụng đồng nhất kể cả tại "Đóng thùng" — AC12 thay thế hoàn
            // toàn cơ chế PackingDuplicateScanConfirmation cũ của US-25 AC8) — chỉ trả DTO để client hiển thị
            // banner Lưu/Thoát. IsPackingStage vẫn gán để Station.Wpf biết ngữ cảnh hiển thị (không đổi hành vi này).
            var duplicateResult = ToDto(rejectedScan);
            duplicateResult.IsPackingStage = isPackingStage;
            return duplicateResult;
        }

        // US-08 AC3 — Bước 2: đã qua công đoạn liền trước hay chưa, cũng tra cứu TOÀN HỆ THỐNG.
        // currentPlanStage.PreviousStageId = null khi đây là công đoạn đầu tiên (SequenceNumber = 1) -> bỏ qua bước này.
        if (currentPlanStage.PreviousStageId is not null)
        {
            var previousStageId = currentPlanStage.PreviousStageId.Value;
            var passedPreviousStage = await scanRepository.FindAsync(
                s => s.TagCode == tagCode && s.StageId == previousStageId && s.Result == ScanResult.Ok,
                cancellationToken);

            if (passedPreviousStage.Count == 0)
            {
                var previousStage = await _unitOfWork.Repository<Stage>().GetByIdAsync(previousStageId, cancellationToken);
                var previousStageName = previousStage?.Name ?? $"#{previousStageId}";

                // US-33 AC6: công đoạn liền trước do trạm thông điện phục vụ -> "CHƯA THÔNG ĐIỆN LẦN n" (n theo cấu hình trạm), công
                // đoạn thường giữ câu cũ.
                var previousTesterStations = await _unitOfWork.Repository<WorkStation>().FindAsync(
                    w => w.StageId == previousStageId && w.UseArduino, cancellationToken);
                var rejectionReason = previousTesterStations is { Count: > 0 }
                    ? $"CHƯA THÔNG ĐIỆN LẦN {(int)previousTesterStations.Min(w => w.TesterRound)}"
                    : $"Chưa qua công đoạn: {previousStageName}";

                var rejectedScan = BuildScan(tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.PreviousStageNotPassed,
                    rejectionReason, now);
                // US-27 AC3/AC10: KHÔNG lưu ngay — xem ghi chú ở 2 nhánh từ chối phía trên.
                var previousStageResult = ToDto(rejectedScan);
                previousStageResult.IsPackingStage = isPackingStage;
                return previousStageResult;
            }
        }

        // US-08 AC4: qua đủ 2 bước kiểm tra -> ghi nhận OK.
        var okScan = BuildScan(tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.Ok, rejectionReason: null, now);
        // US-26 AC7/AC8: gắn liên kết thùng NGAY tại đây (currentPackingBox đã xác định trước khi lưu Scan, ở
        // trên) — null khi không phải công đoạn Đóng thùng, đúng bất biến đã ghi ở remarks entity Scan.
        okScan.PackingBoxId = currentPackingBox?.Id;
        okScan.TesterMode = testerMode;
        if (tester is not null)
        {
            okScan.TesterBootId = tester.TesterBootId;
            okScan.TesterSeq = tester.TesterSeq;
            okScan.GoldenCrc = tester.GoldenCrc;
            okScan.FirmwareVersion = tester.FirmwareVersion;
            okScan.TestedAtUtc = tester.TestedAt;
        }

        if (!commit)
        {
            // US-12 AC4: chỉ kiểm tra — KHÔNG lưu, không đếm thùng, không đổi trạng thái kế hoạch, không bắn real-time.
            var checkedResult = ToDto(okScan);
            checkedResult.IsPackingStage = isPackingStage;
            return checkedResult;
        }

        ScanResultDto result;
        if (tester is not null)
        {
            // US-34 AC2: dòng log thông điện OK ghi TRONG CÙNG giao dịch với Scan (cần Scan.Id nên lưu 2 lần trong 1 transaction).
            result = await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                var saved = await SaveAndReturnAsync(okScan, cancellationToken);
                await WriteOkTesterLogAsync(workStation, activeProductionPlan, okScan, tester, cancellationToken);
                return saved;
            }, cancellationToken);
        }
        else
        {
            result = await SaveAndReturnAsync(okScan, cancellationToken);
        }

        // US-29 AC12/AC18: quét đúng mã tem vừa in và đã lưu Scan OK -> tem Chờ dán chuyển Đã xác nhận.
        if (_testerLabelService is not null && workStation.UseArduino && workStation.TesterRound == TesterRound.First)
        {
            await _testerLabelService.ConfirmByTagCodeAsync(workStation.Id, tagCode, cancellationToken);
        }
        result.IsPackingStage = isPackingStage;

        // US-25 AC2/AC4/AC12: tại "Đóng thùng", tăng đếm thùng hiện tại ngay sau khi lưu Ok — tự động hoàn tất +
        // mở thùng kế tiếp khi đạt đủ số lượng (AC4), snapshot Quy cách đóng gói mới nhất cho thùng kế tiếp (AC12).
        if (isPackingStage && currentPackingBox is not null)
        {
            var packingOutcome = await _packingBoxService.RegisterOkScanAsync(currentPackingBox, cancellationToken);
            result.PackingBoxNo = packingOutcome.BoxNo;
            result.PackingScannedQuantity = packingOutcome.ScannedQuantity;
            result.PackingTargetQuantity = packingOutcome.TargetQuantity;
            result.PackingBoxCompleted = packingOutcome.BoxCompleted;
            result.PackingCompletedBoxId = packingOutcome.CompletedBoxId;
            result.PackingLotPackedQuantity = packingOutcome.LotPackedQuantity;
            result.PackingLotFullyPacked = packingOutcome.LotFullyPacked;
        }

        // US-05a AC5: tự động Completed khi số lượt scan OK (tính động, gồm cả lượt vừa lưu) đạt đủ số lượng kế hoạch.
        var runCount = (await scanRepository.FindAsync(
            s => s.ProductionPlanId == activeProductionPlan.Id && s.StageId == workStation.StageId && s.Result == ScanResult.Ok,
            cancellationToken)).Count;

        if (runCount >= activeProductionPlan.PlannedQuantity)
        {
            runningPlanStage.PlanStatus = PlanStatus.Completed;
            productionPlanStageRepository.Update(runningPlanStage);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // US-07 AC2/AC3: bắn sự kiện real-time cho trạm CHỈ khi lượt scan OK — hạ tầng để Station.Wpf tương lai
        // subscribe (UI thật hiển thị tại trạm chưa triển khai ở đợt US-07/US-08 này, xem báo cáo bàn giao).
        await _scanNotifier.NotifyScanRecordedAsync(workStationId, result, cancellationToken);

        return result;
    }

    public async Task<ScanResultDto> CreateNgAsync(
        int workStationId, string tagCode, string rejectionReason, int confirmedByUserId, string confirmedByUserName, CancellationToken cancellationToken = default)
    {
        // FluentValidationActionFilter đã validate NotEmpty ở tầng request (CreateNgScanRequestValidator) — kiểm
        // tra lại ở đây phòng Service được gọi trực tiếp từ nơi khác không qua Controller (vd unit test/tái sử dụng).
        if (string.IsNullOrWhiteSpace(rejectionReason))
        {
            throw new BusinessRuleException("Phải nhập lý do lỗi trước khi ghi nhận Scan NG.");
        }

        // US-18 (thay đổi 18/08/2026): người xác nhận LUÔN phải có (Controller chỉ gọi tới đây sau khi xác thực
        // Bearer token Tổ trưởng thành công) — kiểm tra lại phòng Service được gọi trực tiếp không qua Controller.
        if (confirmedByUserId <= 0 || string.IsNullOrWhiteSpace(confirmedByUserName))
        {
            throw new BusinessRuleException("Thiếu thông tin người xác nhận Scan NG (yêu cầu đăng nhập Tổ trưởng hợp lệ).");
        }

        var workStation = await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

        // Giống CreateAsync: cần đúng 1 kế hoạch đang Running cho (Line, Công đoạn) của trạm để gắn ProductionPlanId
        // + snapshot 6 field (US-10) — Scan NG vẫn thuộc về 1 kế hoạch cụ thể để phục vụ báo cáo PPM sau này (US-20).
        var productionPlanStageRepository = _unitOfWork.Repository<ProductionPlanStage>();
        var runningPlanStages = await productionPlanStageRepository.FindAsync(
            x => x.LineId == workStation.LineId && x.StageId == workStation.StageId && x.PlanStatus == PlanStatus.Running,
            cancellationToken);
        var runningPlanStage = runningPlanStages.FirstOrDefault();

        if (runningPlanStage is null)
        {
            throw new BusinessRuleException(
                $"(Line Id = {workStation.LineId}, Công đoạn Id = {workStation.StageId}) hiện không có kế hoạch sản xuất " +
                "nào đang Running — không thể ghi nhận lượt scan.");
        }

        var activeProductionPlan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(runningPlanStage.ProductionPlanId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy kế hoạch sản xuất với Id = {runningPlanStage.ProductionPlanId}.");

        // AC3: KHÔNG chạy 2 bước kiểm tra (chống trùng tem/công đoạn liền trước) như CreateAsync — người vận
        // hành CHỦ ĐỘNG xác nhận đây là sản phẩm lỗi, không phải luồng tự động phát hiện của FR-08. Tem bị khóa ở
        // công đoạn kế tiếp tự động xảy ra vì công đoạn này không có bản ghi Ok (xem IScanService.CreateNgAsync).
        var ngScan = BuildScan(
            tagCode, workStation, activeProductionPlan, runningPlanStage, ScanResult.Ng, rejectionReason.Trim(), DateTime.Now,
            confirmedByUserId, confirmedByUserName);
        return await SaveAndReturnAsync(ngScan, cancellationToken);
    }

    /// <summary>
    /// US-27 AC5/AC6: xác nhận LƯU 1 lượt scan bị hệ thống tự động từ chối (<see cref="CreateAsync"/> đã trả DTO
    /// nhưng KHÔNG lưu) — dựng lại đúng bản ghi <see cref="Scan"/> từ snapshot client gửi lại (KHÔNG tra cứu lại
    /// WorkStation/ProductionPlan, KHÔNG chạy lại 3 bước kiểm tra FR-08/US-19 — xem remarks <see cref="IScanService.ConfirmRejectedScanAsync"/>).
    /// </summary>
    public async Task<ScanResultDto> ConfirmRejectedScanAsync(
        ConfirmRejectedScanRequest request, int confirmedByUserId, string confirmedByUserName, CancellationToken cancellationToken = default)
    {
        // FluentValidationActionFilter đã validate Result != Ok/Ng ở tầng request — kiểm tra lại đây phòng Service
        // được gọi trực tiếp không qua Controller (cùng idiom CreateNgAsync).
        if (request.Result == ScanResult.Ok || request.Result == ScanResult.Ng)
        {
            throw new BusinessRuleException(
                "Chỉ xác nhận lưu được các lượt scan bị hệ thống tự động từ chối (khác Ok/Ng).");
        }

        if (confirmedByUserId <= 0 || string.IsNullOrWhiteSpace(confirmedByUserName))
        {
            throw new BusinessRuleException("Thiếu thông tin người xác nhận (yêu cầu đăng nhập Tổ trưởng/Admin/Manager hợp lệ).");
        }

        var scan = new Scan
        {
            TagCode = request.TagCode,
            StageId = request.StageId,
            LineId = request.LineId,
            WorkStationId = request.WorkStationId,
            ProductionPlanId = request.ProductionPlanId,
            Customer = request.Customer,
            Model = request.Model,
            Lot = request.Lot,
            Revision = request.Revision,
            PlannedQuantity = request.PlannedQuantity,
            TaktTimeSeconds = request.TaktTimeSeconds,
            OperatorNames = request.OperatorNames,
            // AC6: giữ ĐÚNG thời điểm scan GỐC — KHÔNG dùng DateTime.Now (lúc Tổ trưởng xác nhận xong).
            ScannedAtUtc = request.ScannedAtUtc,
            Result = request.Result,
            RejectionReason = request.RejectionReason,
            ConfirmedByUserId = confirmedByUserId,
            ConfirmedByUserName = confirmedByUserName,
        };

        return await SaveAndReturnAsync(scan, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetNgReasonSuggestionsAsync(int stageId, CancellationToken cancellationToken = default)
    {
        var ngScans = await _unitOfWork.Repository<Scan>().FindAsync(
            s => s.StageId == stageId && s.Result == ScanResult.Ng, cancellationToken);

        // AC4: không trùng lặp, sắp theo lần dùng gần nhất trước (lý do mới nhập gần đây lên trước).
        return ngScans
            .Where(s => !string.IsNullOrWhiteSpace(s.RejectionReason))
            .GroupBy(s => s.RejectionReason!)
            .Select(g => new { Reason = g.Key, LastUsedUtc = g.Max(s => s.ScannedAtUtc) })
            .OrderByDescending(x => x.LastUsedUtc)
            .Select(x => x.Reason)
            .Take(MaxNgReasonSuggestions)
            .ToList();
    }

    public async Task<PagedResult<ScanHistoryItemDto>> GetHistoryAsync(ScanHistoryQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > MaxPageSize ? DefaultPageSize : query.PageSize;

        // US-10 AC3: kết hợp AND toàn bộ filter tùy chọn trong 1 Expression duy nhất — EF Core dịch thẳng thành
        // WHERE khi chạy trên DB thật; unit test mock IRepository<Scan>.FindAsync bằng cách compile + lọc trên
        // list in-memory (đúng cách ScanServiceTests hiện có đang mô phỏng repository thật).
        var matched = await _unitOfWork.Repository<Scan>().FindAsync(
            s =>
                (query.TagCode == null || s.TagCode == query.TagCode) &&
                (query.WorkStationId == null || s.WorkStationId == query.WorkStationId) &&
                (query.LineId == null || s.LineId == query.LineId) &&
                (query.StageId == null || s.StageId == query.StageId) &&
                (query.Lot == null || s.Lot == query.Lot) &&
                (query.Model == null || s.Model == query.Model) &&
                (query.Customer == null || s.Customer == query.Customer) &&
                (query.Revision == null || s.Revision == query.Revision) &&
                (query.Result == null || s.Result == query.Result) &&
                (query.TesterMode == null || s.TesterMode == query.TesterMode) &&
                (query.FromUtc == null || s.ScannedAtUtc >= query.FromUtc) &&
                (query.ToUtc == null || s.ScannedAtUtc <= query.ToUtc),
            cancellationToken);

        // AC2: "sắp xếp theo thời gian" -> tăng dần (thứ tự xảy ra trước-sau của các lượt scan cùng 1 tem).
        var ordered = matched.OrderBy(s => s.ScannedAtUtc).ThenBy(s => s.Id).ToList();

        var pageScans = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var pageItems = await BuildHistoryItemsAsync(pageScans, cancellationToken);

        return new PagedResult<ScanHistoryItemDto>
        {
            Items = pageItems,
            TotalCount = ordered.Count,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<IReadOnlyList<ScanHistoryItemDto>> GetAllHistoryForLotAsync(
        string lot, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default)
    {
        // US-23: cùng bộ lọc (Lot + khoảng thời gian) đang truyền cho ILotReportService.GetLotSummaryAsync, nhưng
        // KHÔNG giới hạn theo Line/Công đoạn (khác ScanHistoryQuery.LineId/StageId của drill-down UI) và KHÔNG
        // giới hạn Result (khác GetLotSummaryAsync chỉ đếm Ok/Ng) — export phải có TOÀN BỘ lượt scan của Lot.
        var matched = await _unitOfWork.Repository<Scan>().FindAsync(
            s => s.Lot == lot &&
                 (fromUtc == null || s.ScannedAtUtc >= fromUtc) &&
                 (toUtc == null || s.ScannedAtUtc <= toUtc),
            cancellationToken);

        var ordered = matched.OrderBy(s => s.ScannedAtUtc).ThenBy(s => s.Id).ToList();

        return await BuildHistoryItemsAsync(ordered, cancellationToken);
    }

    /// <summary>
    /// Dùng chung cho <see cref="GetHistoryAsync"/> (trang hiện tại) và <see cref="GetAllHistoryForLotAsync"/>
    /// (toàn bộ, không phân trang) — tra tên trạm (US-21 AC8) + trạng thái rework (US-21 AC10/AC11) cho đúng tập
    /// <paramref name="scans"/> truyền vào rồi map sang <see cref="ScanHistoryItemDto"/>.
    /// </summary>
    private async Task<List<ScanHistoryItemDto>> BuildHistoryItemsAsync(IReadOnlyList<Scan> scans, CancellationToken cancellationToken)
    {
        // US-21 AC8: tên trạm làm việc thực hiện — chỉ tra cứu cho đúng các trạm xuất hiện trong tập `scans`
        // (không phải toàn bộ dữ liệu), tránh phình truy vấn không cần thiết.
        var workStationIds = scans.Select(s => s.WorkStationId).Distinct().ToList();
        var workStationNamesById = workStationIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _unitOfWork.Repository<WorkStation>().FindAsync(w => workStationIds.Contains(w.Id), cancellationToken))
                .ToDictionary(w => w.Id, w => w.Name);

        // US-21 AC10/AC11: trạng thái rework phải suy luận trên TOÀN BỘ lịch sử Scan/ReworkUnlock tại
        // (TagCode, StageId) — KHÔNG dùng lại tập `scans` đã bị lọc theo From/To, vì 1 lượt NG nằm trong khoảng
        // đang xem có thể được mở khóa/scan lại ở 1 thời điểm NẰM NGOÀI khoảng đó.
        var reworkByScanId = await BuildReworkStatusByScanIdAsync(scans, cancellationToken);

        return scans
            .Select(s => ToHistoryItemDto(s, workStationNamesById, reworkByScanId))
            .ToList();
    }

    /// <summary>
    /// US-21 AC10/AC11: tính <see cref="ReworkStatusCalculator.ReworkStatusResult"/> cho từng lượt scan NG trong
    /// <paramref name="pageScans"/> — trả về rỗng ngay nếu trang không có lượt NG nào (tránh 2 truy vấn thừa).
    /// </summary>
    private async Task<Dictionary<int, ReworkStatusCalculator.ReworkStatusResult>> BuildReworkStatusByScanIdAsync(
        IReadOnlyList<Scan> pageScans, CancellationToken cancellationToken)
    {
        var ngScans = pageScans.Where(s => s.Result == ScanResult.Ng).ToList();
        var result = new Dictionary<int, ReworkStatusCalculator.ReworkStatusResult>();
        if (ngScans.Count == 0)
        {
            return result;
        }

        var ngPairs = ngScans.Select(s => (s.TagCode, s.StageId)).Distinct().ToList();
        var tagCodes = ngPairs.Select(p => p.TagCode).Distinct().ToList();
        var stageIdsForRework = ngPairs.Select(p => p.StageId).Distinct().ToList();

        // Truy vấn theo tập hợp TagCode/StageId (EF Core dịch được thành WHERE ... IN (...)) rồi lọc đúng cặp
        // (TagCode, StageId) ở tầng in-memory ngay sau đó — cùng idiom ProductionReportService đang dùng cho
        // (LineId, StageId).
        var scansAtPairs = (await _unitOfWork.Repository<Scan>().FindAsync(
            s => tagCodes.Contains(s.TagCode) && stageIdsForRework.Contains(s.StageId), cancellationToken))
            .Where(s => ngPairs.Contains((s.TagCode, s.StageId)))
            .ToList();

        var unlocksAtPairs = (await _unitOfWork.Repository<ReworkUnlock>().FindAsync(
            u => tagCodes.Contains(u.TagCode) && stageIdsForRework.Contains(u.StageId), cancellationToken))
            .Where(u => ngPairs.Contains((u.TagCode, u.StageId)))
            .ToList();

        foreach (var ngScan in ngScans)
        {
            var scansAtPair = scansAtPairs.Where(s => s.TagCode == ngScan.TagCode && s.StageId == ngScan.StageId).ToList();
            var unlocksAtPair = unlocksAtPairs.Where(u => u.TagCode == ngScan.TagCode && u.StageId == ngScan.StageId).ToList();
            result[ngScan.Id] = ReworkStatusCalculator.Compute(ngScan, scansAtPair, unlocksAtPair);
        }

        return result;
    }

    private static ScanHistoryItemDto ToHistoryItemDto(
        Scan scan,
        IReadOnlyDictionary<int, string> workStationNamesById,
        IReadOnlyDictionary<int, ReworkStatusCalculator.ReworkStatusResult> reworkByScanId)
    {
        var dto = new ScanHistoryItemDto
        {
            Id = scan.Id,
            TagCode = scan.TagCode,
            StageId = scan.StageId,
            LineId = scan.LineId,
            WorkStationId = scan.WorkStationId,
            WorkStationName = workStationNamesById.TryGetValue(scan.WorkStationId, out var workStationName) ? workStationName : string.Empty,
            ProductionPlanId = scan.ProductionPlanId,
            Customer = scan.Customer,
            Model = scan.Model,
            Lot = scan.Lot,
            Revision = scan.Revision,
            PlannedQuantity = scan.PlannedQuantity,
            TaktTimeSeconds = scan.TaktTimeSeconds,
            OperatorNames = scan.OperatorNames,
            ScannedAtUtc = scan.ScannedAtUtc,
            Result = scan.Result,
            TesterMode = scan.TesterMode,
            RejectionReason = scan.RejectionReason,
            ConfirmedByUserId = scan.ConfirmedByUserId,
            ConfirmedByUserName = scan.ConfirmedByUserName,
        };

        if (reworkByScanId.TryGetValue(scan.Id, out var reworkResult))
        {
            dto.ReworkStatus = reworkResult.Status;
            dto.ReworkStillNgOccurrence = reworkResult.StillNgOccurrence;
            dto.ReworkUnlockedByUserName = reworkResult.Unlock?.UnlockedByUserName;
            dto.ReworkUnlockedAtUtc = reworkResult.Unlock?.UnlockedAtUtc;
            dto.ReworkUnlockNote = reworkResult.Unlock?.Note;
        }

        return dto;
    }

    /// <summary>
    /// US-34 AC2/AC4: ghi dòng log thông điện <c>OK</c> (gắn <c>ScanId</c> + <c>TagCode</c>). Nếu trạm đã ghi trước 1 dòng cùng
    /// (BOOT, SEQ) (vd REJECTED rồi sau đó vẫn lưu được) thì nâng dòng đó lên OK thay vì ghi trùng. NETS khác mẫu chuẩn dù máy
    /// báo OK -> chỉ ghi event <c>NetsMismatch</c> để kiểm tra firmware, KHÔNG chặn.
    /// </summary>
    private async Task WriteOkTesterLogAsync(
        WorkStation workStation, ProductionPlan plan, Scan okScan, CreateTesterScanRequest tester, CancellationToken cancellationToken)
    {
        var logs = _unitOfWork.Repository<TesterTestLog>();
        var bootId = tester.TesterBootId.Trim().ToUpperInvariant();

        var fresh = TesterLogSupport.Build(
            workStation, plan, okScan.OperatorNames, TesterTestResult.Ok, bootId, tester.TesterSeq, tester.GoldenCrc, tester.Nets, tester.FirmwareVersion,
            tester.StartedAt, tester.TestedAt, okScan.TagCode, rejectReason: null, defectText: null);
        fresh.ScanId = okScan.Id;

        var existing = (await logs.FindAsync(
                l => l.WorkStationId == workStation.Id && l.TesterBootId == bootId && l.TesterSeq == tester.TesterSeq, cancellationToken))
            .FirstOrDefault();

        if (existing is null)
        {
            await logs.AddAsync(fresh, cancellationToken);
        }
        else
        {
            existing.Result = TesterTestResult.Ok;
            existing.TagCode = fresh.TagCode;
            existing.ScanId = fresh.ScanId;
            existing.RejectReason = null;
            existing.DefectText = null;
            existing.Nets = fresh.Nets;
            existing.StartedAtUtc = fresh.StartedAtUtc;
            existing.EndedAtUtc = fresh.EndedAtUtc;
            logs.Update(existing);
        }

        var golden = await TesterLogSupport.FindGoldenAsync(_unitOfWork, tester.GoldenCrc, cancellationToken);
        if (golden is not null && tester.Nets is not null && !TesterNetlist.AreEquivalent(golden.Nets, tester.Nets))
        {
            var detail = $"GM={golden.GoldenCrc} mẫu=[{golden.Nets}] đo=[{tester.Nets}] tem={okScan.TagCode}";
            await _unitOfWork.Repository<TesterEventLog>().AddAsync(new TesterEventLog
            {
                WorkStationId = workStation.Id,
                OccurredAtUtc = DateTime.Now,
                EventType = TesterEventType.NetsMismatch,
                TagCode = okScan.TagCode,
                TesterSeq = tester.TesterSeq,
                Detail = detail.Length > 500 ? detail[..500] : detail,
            }, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static Scan BuildScan(
        string tagCode, WorkStation workStation, ProductionPlan productionPlan, ProductionPlanStage planStage, ScanResult result, string? rejectionReason, DateTime scannedAtUtc,
        int? confirmedByUserId = null, string? confirmedByUserName = null)
        => new()
        {
            TagCode = tagCode,
            StageId = workStation.StageId,
            LineId = workStation.LineId,
            WorkStationId = workStation.Id,
            ProductionPlanId = productionPlan.Id,
            // US-10: snapshot bất biến tại thời điểm scan (xem remarks tại entity Scan) — không tra cứu động qua ProductionPlanId.
            Customer = productionPlan.Customer,
            Model = productionPlan.Model,
            Lot = productionPlan.Lot,
            Revision = productionPlan.Revision,
            PlannedQuantity = productionPlan.PlannedQuantity,
            TaktTimeSeconds = productionPlan.TaktTimeSeconds,
            OperatorNames = planStage.OperatorNames, // US-39: người vận hành của cặp (Kế hoạch, Công đoạn) của lượt scan
            ScannedAtUtc = scannedAtUtc,
            Result = result,
            RejectionReason = rejectionReason,
            // US-18 (thay đổi 18/08/2026): chỉ CreateNgAsync truyền 2 tham số này — mọi nhánh khác (CreateAsync) giữ null (xem remarks tại entity Scan).
            ConfirmedByUserId = confirmedByUserId,
            ConfirmedByUserName = confirmedByUserName,
        };

    private async Task<ScanResultDto> SaveAndReturnAsync(Scan scan, CancellationToken cancellationToken)
    {
        // FR-10: mọi lượt scan (kể cả bị từ chối) đều được lưu lại — không có khái niệm "return lỗi mà không lưu DB".
        await _unitOfWork.Repository<Scan>().AddAsync(scan, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToDto(scan);
    }

    private static ScanResultDto ToDto(Scan scan) => new()
    {
        TagCode = scan.TagCode,
        StageId = scan.StageId,
        LineId = scan.LineId,
        WorkStationId = scan.WorkStationId,
        ProductionPlanId = scan.ProductionPlanId,
        Customer = scan.Customer,
        Model = scan.Model,
        Lot = scan.Lot,
        Revision = scan.Revision,
        PlannedQuantity = scan.PlannedQuantity,
        TaktTimeSeconds = scan.TaktTimeSeconds,
        OperatorNames = scan.OperatorNames,
        ScannedAtUtc = scan.ScannedAtUtc,
        Result = scan.Result,
        TesterMode = scan.TesterMode,
        RejectionReason = scan.RejectionReason,
        ConfirmedByUserId = scan.ConfirmedByUserId,
        ConfirmedByUserName = scan.ConfirmedByUserName,
    };
}
