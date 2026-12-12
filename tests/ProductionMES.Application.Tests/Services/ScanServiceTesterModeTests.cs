using System.Linq.Expressions;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Realtime;
using ProductionMES.Application.DTOs.ProductionPlanStages;
using ProductionMES.Application.DTOs.Scans;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.ProductionPlanStages;
using ProductionMES.Application.Services.Scans;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>
/// Unit test cho ScanService phần máy thông điện (US-11 AC1/AC6, US-12): scan thường tại trạm không có máy / có máy +
/// công tắc TẮT (Bypass) / có máy + công tắc BẬT (bị chặn), endpoint kiểm tra không lưu, lưu theo kết quả máy + idempotent.
/// </summary>
public class ScanServiceTesterModeTests
{
    private const int StageId = 200;
    private const int WorkStationId = 2;

    private readonly Mock<IRepository<WorkStation>> _workStationRepositoryMock = new();
    private readonly Mock<IRepository<ProductionPlan>> _productionPlanRepositoryMock = new();
    private readonly Mock<IRepository<ProductionPlanStage>> _productionPlanStageRepositoryMock = new();
    private readonly Mock<IRepository<Scan>> _scanRepositoryMock = new();
    private readonly Mock<IRepository<Stage>> _stageRepositoryMock = new();
    private readonly Mock<IRepository<ReworkUnlock>> _reworkUnlockRepositoryMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly Mock<IProductionPlanStageService> _productionPlanStageServiceMock = new();
    private readonly Mock<IScanNotifier> _scanNotifierMock = new();
    private readonly ScanService _sut;

    private readonly List<Scan> _existingScans = new();
    private readonly List<TesterTestLog> _testLogs = new();
    private readonly List<TesterGoldenSample> _goldens = new();
    private readonly List<TesterEventLog> _events = new();
    private int _transactionCalls;

    public ScanServiceTesterModeTests()
    {
        _unitOfWorkMock.Setup(u => u.Repository<WorkStation>()).Returns(_workStationRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<ProductionPlan>()).Returns(_productionPlanRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<ProductionPlanStage>()).Returns(_productionPlanStageRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<Scan>()).Returns(_scanRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<Stage>()).Returns(_stageRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<ReworkUnlock>()).Returns(_reworkUnlockRepositoryMock.Object);

        // US-34: log thông điện OK ghi cùng giao dịch với Scan — repo giả lưu vào list, giao dịch giả chạy thẳng hàm bên trong.
        _unitOfWorkMock.Setup(u => u.Repository<TesterTestLog>()).Returns(ListRepositoryMock.Create(_testLogs).Object);
        _unitOfWorkMock.Setup(u => u.Repository<TesterGoldenSample>()).Returns(ListRepositoryMock.Create(_goldens).Object);
        _unitOfWorkMock.Setup(u => u.Repository<TesterEventLog>()).Returns(ListRepositoryMock.Create(_events).Object);
        _unitOfWorkMock
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<ScanResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ScanResultDto>> action, CancellationToken _) =>
            {
                _transactionCalls++;
                return action();
            });

        _sut = new ScanService(_unitOfWorkMock.Object, _productionPlanStageServiceMock.Object, _scanNotifierMock.Object, Mock.Of<IPackingBoxService>());

        _stageRepositoryMock.Setup(r => r.GetByIdAsync(StageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Stage { Id = StageId, Name = "Thông điện", IsActive = true });

        _scanRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<Scan, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<Scan, bool>> predicate, CancellationToken _) => _existingScans.Where(predicate.Compile()).ToList());
        _scanRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Scan>(), It.IsAny<CancellationToken>()))
            .Callback((Scan scan, CancellationToken _) =>
            {
                scan.Id = _existingScans.Count + 1;
                _existingScans.Add(scan);
            })
            .Returns(Task.CompletedTask);

        _reworkUnlockRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<ReworkUnlock, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReworkUnlock>());

        var runningPlanStage = new ProductionPlanStage { Id = 1, ProductionPlanId = 2, StageId = StageId, LineId = 2, PlanStatus = PlanStatus.Running };
        _productionPlanStageRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<ProductionPlanStage, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<ProductionPlanStage, bool>> predicate, CancellationToken _) =>
                new List<ProductionPlanStage> { runningPlanStage }.Where(predicate.Compile()).ToList());
        _productionPlanRepositoryMock.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionPlan { Id = 2, LineId = 2, PlannedQuantity = 1_000_000, Model = "M1", Lot = "L1", Customer = "C" });

        // Công đoạn đầu tiên (không có công đoạn liền trước) để các test tập trung vào chế độ máy thông điện.
        _productionPlanStageServiceMock.Setup(s => s.GetByProductionPlanAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ProductionPlanStageDto>
            {
                new() { Id = 1, ProductionPlanId = 2, StageId = StageId, SequenceNumber = 1, PreviousStageId = null },
            });
    }

    private void SetupWorkStation(bool useArduino, bool testerEnabled = true)
        => _workStationRepositoryMock.Setup(r => r.GetByIdAsync(WorkStationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkStation { Id = WorkStationId, LineId = 2, StageId = StageId, Name = "Trạm TĐ", UseArduino = useArduino, TesterEnabled = testerEnabled });

    // US-11 AC1 — trạm không có máy: luồng thường, TesterMode = None.
    [Fact]
    public async Task CreateAsync_TramKhongCoMay_LuuOkVoiTesterModeNone()
    {
        SetupWorkStation(useArduino: false);

        var result = await _sut.CreateAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.Ok, result.Result);
        Assert.Equal(TesterMode.None, result.TesterMode);
        Assert.Equal(TesterMode.None, Assert.Single(_existingScans).TesterMode);
    }

    // US-11 AC6 — có máy + công tắc TẮT: vẫn lưu Result = Ok, đánh dấu Bypass, tính là đã qua công đoạn.
    [Fact]
    public async Task CreateAsync_TramCoMayCongTacTat_LuuOkVoiTesterModeBypass()
    {
        SetupWorkStation(useArduino: true, testerEnabled: false);

        var result = await _sut.CreateAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.Ok, result.Result);
        Assert.Equal(TesterMode.Bypass, result.TesterMode);
        var saved = Assert.Single(_existingScans);
        Assert.Equal(ScanResult.Ok, saved.Result);
        Assert.Equal(TesterMode.Bypass, saved.TesterMode);
        _scanNotifierMock.Verify(n => n.NotifyScanRecordedAsync(WorkStationId, It.Is<ScanResultDto>(d => d.Result == ScanResult.Ok), It.IsAny<CancellationToken>()), Times.Once);
    }

    // US-11 AC6 — Bypass vẫn qua kiểm tra FR-08: tem đã OK ở công đoạn này bị từ chối, không lưu.
    [Fact]
    public async Task CreateAsync_BypassTemDaOkTaiCongDoan_TuChoiDuplicateKhongLuu()
    {
        SetupWorkStation(useArduino: true, testerEnabled: false);
        _existingScans.Add(new Scan { TagCode = "TAG1", StageId = StageId, Result = ScanResult.Ok });

        var result = await _sut.CreateAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.DuplicateTag, result.Result);
        Assert.Single(_existingScans);
    }

    // US-11 AC2 — có máy + công tắc BẬT: scan thường bị chặn (phải đi luồng máy), không lưu gì.
    [Fact]
    public async Task CreateAsync_TramCoMayCongTacBat_ChanScanThuong()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateAsync(WorkStationId, "TAG1"));

        Assert.Empty(_existingScans);
    }

    private static CreateTesterScanRequest TesterRequest(string tag = "TAG1", string boot = "8F21C04D", int seq = 105) => new()
    {
        TagCode = tag,
        WorkStationId = WorkStationId,
        TesterBootId = boot,
        TesterSeq = seq,
        GoldenCrc = "3A7F",
        FirmwareVersion = "1.0.0",
        TestedAt = new DateTime(2026, 10, 12, 8, 30, 0),
    };

    // US-12 AC3/AC4 — kiểm tra tem hợp lệ: trả Ok nhưng KHÔNG ghi gì, không bắn real-time.
    [Fact]
    public async Task CheckAsync_TemHopLe_TraOkKhongLuuKhongBanRealtime()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);

        var result = await _sut.CheckAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.Ok, result.Result);
        Assert.Empty(_existingScans);
        _scanRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Scan>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _scanNotifierMock.Verify(n => n.NotifyScanRecordedAsync(It.IsAny<int>(), It.IsAny<ScanResultDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // US-12 AC3 — dùng đúng logic FR-08: tem đã OK tại công đoạn -> DuplicateTag, vẫn không ghi gì.
    [Fact]
    public async Task CheckAsync_TemTrungTaiCongDoan_TraDuplicateTagKhongLuu()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _existingScans.Add(new Scan { TagCode = "TAG1", StageId = StageId, Result = ScanResult.Ok });

        var result = await _sut.CheckAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.DuplicateTag, result.Result);
        Assert.Single(_existingScans);
        _scanRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Scan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // US-12 AC3 — chưa qua công đoạn liền trước -> PreviousStageNotPassed.
    [Fact]
    public async Task CheckAsync_ChuaQuaCongDoanLienTruoc_TraPreviousStageNotPassed()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _productionPlanStageServiceMock.Setup(s => s.GetByProductionPlanAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ProductionPlanStageDto>
            {
                new() { Id = 1, ProductionPlanId = 2, StageId = 100, SequenceNumber = 1, PreviousStageId = null },
                new() { Id = 2, ProductionPlanId = 2, StageId = StageId, SequenceNumber = 2, PreviousStageId = 100 },
            });
        _stageRepositoryMock.Setup(r => r.GetByIdAsync(100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Stage { Id = 100, Name = "Lắp ráp", IsActive = true });

        var result = await _sut.CheckAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.PreviousStageNotPassed, result.Result);
        Assert.Equal("Chưa qua công đoạn: Lắp ráp", result.RejectionReason);
    }

    // US-12 AC2 — lưu OK kèm đủ trường máy; bắn real-time (tính vào ACTUAL).
    [Fact]
    public async Task CreateTesterScanAsync_LuuOkKemDayDuTruongMay()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);

        var result = await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        Assert.Equal(ScanResult.Ok, result.Result);
        Assert.Equal(TesterMode.Tester, result.TesterMode);
        var saved = Assert.Single(_existingScans);
        Assert.Equal("TAG1", saved.TagCode);
        Assert.Equal(ScanResult.Ok, saved.Result);
        Assert.Equal(TesterMode.Tester, saved.TesterMode);
        Assert.Equal("8F21C04D", saved.TesterBootId);
        Assert.Equal(105, saved.TesterSeq);
        Assert.Equal("3A7F", saved.GoldenCrc);
        Assert.Equal("1.0.0", saved.FirmwareVersion);
        Assert.Equal(new DateTime(2026, 10, 12, 8, 30, 0), saved.TestedAtUtc);
        _scanNotifierMock.Verify(n => n.NotifyScanRecordedAsync(WorkStationId, It.Is<ScanResultDto>(d => d.Result == ScanResult.Ok), It.IsAny<CancellationToken>()), Times.Once);
    }

    // US-12 AC15 — cùng bộ khóa (retry): trả bản ghi cũ như thành công, không tạo thêm, không cộng ACTUAL lần 2.
    [Fact]
    public async Task CreateTesterScanAsync_RetryCungBoKhoa_TraBanGhiCuKhongTaoMoi()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        var retry = await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        Assert.Equal(ScanResult.Ok, retry.Result);
        Assert.Equal("TAG1", retry.TagCode);
        Assert.Single(_existingScans);
        _scanRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Scan>(), It.IsAny<CancellationToken>()), Times.Once);
        _scanNotifierMock.Verify(n => n.NotifyScanRecordedAsync(It.IsAny<int>(), It.IsAny<ScanResultDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // US-12 AC15 — cùng bộ khóa nhưng tem khác: không thể gắn 1 kết quả máy cho 2 tem.
    [Fact]
    public async Task CreateTesterScanAsync_CungBoKhoaKhacTem_NemBusinessRuleException()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest(tag: "TAG1"));

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterScanAsync(WorkStationId, TesterRequest(tag: "TAG2")));

        Assert.Single(_existingScans);
    }

    // BOOT khác (máy đã reset) -> SEQ trùng số nhưng là kết quả khác, được lưu bình thường.
    [Fact]
    public async Task CreateTesterScanAsync_CungSeqKhacBoot_LuuBanGhiMoi()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest(tag: "TAG1", boot: "AAAAAAAA", seq: 1));

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest(tag: "TAG2", boot: "BBBBBBBB", seq: 1));

        Assert.Equal(2, _existingScans.Count);
    }

    // Tem đã bị chiếm giữa lúc kiểm tra và lúc lưu -> từ chối, không lưu.
    [Fact]
    public async Task CreateTesterScanAsync_TemDaOkTaiCongDoan_TuChoiKhongLuu()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _existingScans.Add(new Scan { TagCode = "TAG1", StageId = StageId, WorkStationId = 9, Result = ScanResult.Ok });

        var result = await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        Assert.Equal(ScanResult.DuplicateTag, result.Result);
        Assert.Single(_existingScans);
        _scanNotifierMock.Verify(n => n.NotifyScanRecordedAsync(It.IsAny<int>(), It.IsAny<ScanResultDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTesterScanAsync_TramKhongCoMay_NemBusinessRuleException()
    {
        SetupWorkStation(useArduino: false);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterScanAsync(WorkStationId, TesterRequest()));
    }

    [Fact]
    public async Task CreateTesterScanAsync_CongTacTat_NemBusinessRuleException()
    {
        SetupWorkStation(useArduino: true, testerEnabled: false);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterScanAsync(WorkStationId, TesterRequest()));
        Assert.Empty(_existingScans);
    }

    // ---------------------------------------------------------------------------------------------------
    // US-34 — dòng log thông điện OK ghi cùng giao dịch với Scan
    // ---------------------------------------------------------------------------------------------------

    private CreateTesterScanRequest TesterRequestWithNets(string nets, DateTime? startedAt = null, string gm = "3A7F")
    {
        var request = TesterRequest();
        request.GoldenCrc = gm;
        request.Nets = nets;
        request.StartedAt = startedAt;
        return request;
    }

    [Fact]
    public async Task CreateTesterScanAsync_GhiDongLogOkTrongCungGiaoDichVoiScan()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("4-3;2-1", new DateTime(2026, 10, 12, 8, 29, 0)));

        var scan = Assert.Single(_existingScans);
        var log = Assert.Single(_testLogs);
        Assert.Equal(1, _transactionCalls);
        Assert.Equal(TesterTestResult.Ok, log.Result);
        Assert.Equal(scan.Id, log.ScanId);
        Assert.Equal("TAG1", log.TagCode);
        Assert.Equal("1-2;3-4", log.Nets); // chuẩn hóa "4-3;2-1" -> "1-2;3-4"
        Assert.Equal(WorkStationId, log.WorkStationId);
        Assert.Equal(StageId, log.StageId);
        Assert.Equal(2, log.LineId);
        Assert.Equal(2, log.ProductionPlanId);
        Assert.Equal(1, log.TestRound);
        Assert.Equal("M1", log.Model);
        Assert.Equal("L1", log.Lot);
        Assert.Equal("C", log.Customer);
        Assert.Equal("8F21C04D", log.TesterBootId);
        Assert.Equal(105, log.TesterSeq);
        Assert.Equal("3A7F", log.GoldenCrc);
        Assert.Equal("1.0.0", log.FirmwareVersion);
        Assert.Equal(new DateTime(2026, 10, 12, 8, 29, 0), log.StartedAtUtc);
        Assert.Equal(new DateTime(2026, 10, 12, 8, 30, 0), log.EndedAtUtc);
        Assert.Null(log.RejectReason);
        Assert.Null(log.DefectText);
    }

    [Fact]
    public async Task CreateTesterScanAsync_KhongCoStartedAt_BatDauBangKetThucTruTakt()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _productionPlanRepositoryMock.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionPlan { Id = 2, LineId = 2, PlannedQuantity = 1_000_000, Model = "M1", Lot = "L1", Customer = "C", TaktTimeSeconds = 90m, OperatorNames = "Nguyễn A, Trần B" });

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("1-2"));

        var log = Assert.Single(_testLogs);
        Assert.Equal(new DateTime(2026, 10, 12, 8, 28, 30), log.StartedAtUtc);
        Assert.Equal("Nguyễn A, Trần B", log.OperatorNames);
    }

    [Fact]
    public async Task CreateTesterScanAsync_FirmwareCuKhongNets_LogNetsNullVaKhongCanhBao()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _goldens.Add(new TesterGoldenSample { GoldenCrc = "3A7F", Nets = "1-2;3-4" });

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        Assert.Null(Assert.Single(_testLogs).Nets);
        Assert.Empty(_events);
    }

    [Fact]
    public async Task CreateTesterScanAsync_NetsKhopMau_KhongCoEventNetsMismatch()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _goldens.Add(new TesterGoldenSample { GoldenCrc = "3A7F", Nets = "1-2;3-4" });

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("3-4;1-2"));

        Assert.Empty(_events);
    }

    [Fact]
    public async Task CreateTesterScanAsync_NetsKhacMauDuMayBaoOk_VanLuuOkVaGhiEventNetsMismatch()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _goldens.Add(new TesterGoldenSample { GoldenCrc = "3A7F", Nets = "1-2;3-4" });

        var result = await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("1-2"));

        Assert.Equal(ScanResult.Ok, result.Result);
        Assert.Single(_existingScans);
        Assert.Equal(TesterTestResult.Ok, Assert.Single(_testLogs).Result);
        var evt = Assert.Single(_events);
        Assert.Equal(TesterEventType.NetsMismatch, evt.EventType);
        Assert.Equal("TAG1", evt.TagCode);
        Assert.Equal(105, evt.TesterSeq);
        Assert.Equal(WorkStationId, evt.WorkStationId);
    }

    [Fact]
    public async Task CreateTesterScanAsync_RetryCungBoKhoa_KhongGhiThemDongLog()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("1-2"));

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("1-2"));

        Assert.Single(_testLogs);
        Assert.Equal(1, _transactionCalls);
    }

    [Fact]
    public async Task CreateTesterScanAsync_DaCoDongRejectedCungKhoa_NangLenOkKhongGhiTrung()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _testLogs.Add(new TesterTestLog
        {
            Id = 7, WorkStationId = WorkStationId, TesterBootId = "8F21C04D", TesterSeq = 105,
            Result = TesterTestResult.Rejected, RejectReason = "Lưu lên server thất bại: mất mạng", GoldenCrc = "3A7F",
        });

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("1-2"));

        var log = Assert.Single(_testLogs);
        Assert.Equal(7, log.Id);
        Assert.Equal(TesterTestResult.Ok, log.Result);
        Assert.Null(log.RejectReason);
        Assert.Equal("TAG1", log.TagCode);
        Assert.NotNull(log.ScanId);
    }

    [Fact]
    public async Task CreateTesterScanAsync_TemBiTuChoi_KhongGhiDongLog()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        _existingScans.Add(new Scan { TagCode = "TAG1", StageId = StageId, WorkStationId = 9, Result = ScanResult.Ok });

        await _sut.CreateTesterScanAsync(WorkStationId, TesterRequestWithNets("1-2"));

        Assert.Empty(_testLogs);
        Assert.Equal(0, _transactionCalls);
    }

    [Fact]
    public async Task CreateAsync_Bypass_KhongGhiDongLogThongDien()
    {
        SetupWorkStation(useArduino: true, testerEnabled: false);

        await _sut.CreateAsync(WorkStationId, "TAG1");

        Assert.Empty(_testLogs);
    }

    // ---------------------------------------------------------------------------------------------------
    // US-33 — Lần thông điện của trạm
    // ---------------------------------------------------------------------------------------------------

    private void SetupPreviousStage(params WorkStation[] stationsOfPreviousStage)
    {
        _productionPlanStageServiceMock.Setup(s => s.GetByProductionPlanAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ProductionPlanStageDto>
            {
                new() { Id = 1, ProductionPlanId = 2, StageId = 100, SequenceNumber = 1, PreviousStageId = null },
                new() { Id = 2, ProductionPlanId = 2, StageId = StageId, SequenceNumber = 2, PreviousStageId = 100 },
            });
        _stageRepositoryMock.Setup(r => r.GetByIdAsync(100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Stage { Id = 100, Name = "Thông điện 1", IsActive = true });
        _workStationRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<WorkStation, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<WorkStation, bool>> predicate, CancellationToken _) =>
                (IReadOnlyList<WorkStation>)stationsOfPreviousStage.Where(predicate.Compile()).ToList());
    }

    // AC6 — công đoạn liền trước là trạm thông điện Lần 1.
    [Fact]
    public async Task CheckAsync_LienTruocLaTramThongDienLan1_ThongBaoChuaThongDienLan1()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        SetupPreviousStage(new WorkStation { Id = 50, StageId = 100, UseArduino = true, TesterRound = TesterRound.First });

        var result = await _sut.CheckAsync(WorkStationId, "TAG1");

        Assert.Equal(ScanResult.PreviousStageNotPassed, result.Result);
        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 1", result.RejectionReason);
    }

    // AC6 — công đoạn liền trước là trạm thông điện Lần 2 (vd quét tại Ngoại quan).
    [Fact]
    public async Task CheckAsync_LienTruocLaTramThongDienLan2_ThongBaoChuaThongDienLan2()
    {
        SetupWorkStation(useArduino: false);
        SetupPreviousStage(new WorkStation { Id = 51, StageId = 100, UseArduino = true, TesterRound = TesterRound.Second });

        var result = await _sut.CheckAsync(WorkStationId, "TAG1");

        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 2", result.RejectionReason);
    }

    // AC6 — công đoạn liền trước là công đoạn thường: giữ câu cũ.
    [Fact]
    public async Task CheckAsync_LienTruocLaCongDoanThuong_GiuCauCu()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        SetupPreviousStage(new WorkStation { Id = 52, StageId = 100, UseArduino = false });

        var result = await _sut.CheckAsync(WorkStationId, "TAG1");

        Assert.Equal("Chưa qua công đoạn: Thông điện 1", result.RejectionReason);
    }

    // AC1/AC3 — log OK ở trạm Lần 2 mang TestRound = 2, và KHÔNG xác nhận tem in (không có tem ở Lần 2).
    [Fact]
    public async Task CreateTesterScanAsync_TramLan2_LogTestRound2VaKhongXacNhanTemIn()
    {
        _workStationRepositoryMock.Setup(r => r.GetByIdAsync(WorkStationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkStation { Id = WorkStationId, LineId = 2, StageId = StageId, Name = "TĐ2", UseArduino = true, TesterEnabled = true, TesterRound = TesterRound.Second });
        var labelService = new Mock<ProductionMES.Application.Services.Testers.ITesterLabelService>();
        var sut = new ScanService(_unitOfWorkMock.Object, _productionPlanStageServiceMock.Object, _scanNotifierMock.Object, Mock.Of<IPackingBoxService>(), labelService.Object);

        await sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        Assert.Equal(2, Assert.Single(_testLogs).TestRound);
        labelService.Verify(l => l.ConfirmByTagCodeAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTesterScanAsync_TramLan1_LogTestRound1VaXacNhanTemIn()
    {
        SetupWorkStation(useArduino: true, testerEnabled: true);
        var labelService = new Mock<ProductionMES.Application.Services.Testers.ITesterLabelService>();
        var sut = new ScanService(_unitOfWorkMock.Object, _productionPlanStageServiceMock.Object, _scanNotifierMock.Object, Mock.Of<IPackingBoxService>(), labelService.Object);

        await sut.CreateTesterScanAsync(WorkStationId, TesterRequest());

        Assert.Equal(1, Assert.Single(_testLogs).TestRound);
        labelService.Verify(l => l.ConfirmByTagCodeAsync(WorkStationId, "TAG1", It.IsAny<CancellationToken>()), Times.Once);
    }
}
