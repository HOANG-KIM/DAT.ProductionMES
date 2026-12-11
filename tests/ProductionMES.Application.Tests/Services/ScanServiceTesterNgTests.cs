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

/// <summary>US-37 AC4/AC5/AC8/AC9 — lưu NG kèm mã tem ở trạm Thông điện lần 2 (1 giao dịch Scan NG + log NG có tem).</summary>
public class ScanServiceTesterNgTests
{
    private const int Td1StageId = 100;
    private const int Td2StageId = 200;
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

    private readonly List<Scan> _scans = new();
    private readonly List<TesterTestLog> _logs = new();
    private readonly List<TesterGoldenSample> _goldens = new();
    private readonly List<WorkStation> _stations = new();
    private int _transactionCalls;

    public ScanServiceTesterNgTests()
    {
        _unitOfWorkMock.Setup(u => u.Repository<WorkStation>()).Returns(_workStationRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<ProductionPlan>()).Returns(_productionPlanRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<ProductionPlanStage>()).Returns(_productionPlanStageRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<Scan>()).Returns(_scanRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<Stage>()).Returns(_stageRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<ReworkUnlock>()).Returns(_reworkUnlockRepositoryMock.Object);
        _unitOfWorkMock.Setup(u => u.Repository<TesterTestLog>()).Returns(ListRepositoryMock.Create(_logs).Object);
        _unitOfWorkMock.Setup(u => u.Repository<TesterGoldenSample>()).Returns(ListRepositoryMock.Create(_goldens).Object);
        _unitOfWorkMock
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<ScanResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ScanResultDto>> action, CancellationToken _) =>
            {
                _transactionCalls++;
                return action();
            });

        _sut = new ScanService(_unitOfWorkMock.Object, _productionPlanStageServiceMock.Object, _scanNotifierMock.Object, Mock.Of<IPackingBoxService>());

        _stageRepositoryMock.Setup(r => r.GetByIdAsync(Td2StageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Stage { Id = Td2StageId, Name = "Thông điện 2", IsActive = true });
        _stageRepositoryMock.Setup(r => r.GetByIdAsync(Td1StageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Stage { Id = Td1StageId, Name = "Thông điện 1", IsActive = true });

        _scanRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<Scan, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<Scan, bool>> predicate, CancellationToken _) => _scans.Where(predicate.Compile()).ToList());
        _scanRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Scan>(), It.IsAny<CancellationToken>()))
            .Callback((Scan scan, CancellationToken _) =>
            {
                scan.Id = _scans.Count + 1;
                _scans.Add(scan);
            })
            .Returns(Task.CompletedTask);

        _reworkUnlockRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<ReworkUnlock, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ReworkUnlock>());

        var runningPlanStage = new ProductionPlanStage { Id = 1, ProductionPlanId = 2, StageId = Td2StageId, LineId = 2, PlanStatus = PlanStatus.Running };
        _productionPlanStageRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<ProductionPlanStage, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<ProductionPlanStage, bool>> predicate, CancellationToken _) =>
                new List<ProductionPlanStage> { runningPlanStage }.Where(predicate.Compile()).ToList());
        _productionPlanRepositoryMock.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionPlan { Id = 2, LineId = 2, PlannedQuantity = 1_000_000, TaktTimeSeconds = 30m, Model = "M1", Lot = "L1", Customer = "C" });
        _productionPlanStageServiceMock.Setup(s => s.GetByProductionPlanAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ProductionPlanStageDto>
            {
                new() { Id = 1, ProductionPlanId = 2, StageId = Td2StageId, SequenceNumber = 2, PreviousStageId = Td1StageId },
            });

        _stations.Add(new WorkStation { Id = 1, LineId = 2, StageId = Td1StageId, Name = "Trạm TĐ1", UseArduino = true, TesterEnabled = true, TesterRound = TesterRound.First });
        _workStationRepositoryMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<WorkStation, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<WorkStation, bool>> predicate, CancellationToken _) => _stations.Where(predicate.Compile()).ToList());
        _goldens.Add(new TesterGoldenSample { Id = 1, GoldenCrc = "3A7F", Pins = 8, Nets = "1-2;3-4;5-6;7-8" });
        SetupStation(TesterRound.Second);
        _scans.Add(new Scan { Id = 99, TagCode = "TAG1", StageId = Td1StageId, Result = ScanResult.Ok });
    }

    private void SetupStation(TesterRound round, bool enabled = true, bool useArduino = true)
        => _workStationRepositoryMock.Setup(r => r.GetByIdAsync(WorkStationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkStation
            {
                Id = WorkStationId, LineId = 2, StageId = Td2StageId, Name = "Trạm TĐ2", UseArduino = useArduino, TesterEnabled = enabled, TesterRound = round,
            });

    private static CreateTesterScanRequest Request(string tag = "TAG1", int seq = 7, string boot = "8F21C04D") => new()
    {
        TagCode = tag,
        WorkStationId = WorkStationId,
        TesterBootId = boot,
        TesterSeq = seq,
        GoldenCrc = "3A7F",
        FirmwareVersion = "1.6.0",
        TestedAt = new DateTime(2026, 12, 11, 9, 0, 0),
        Nets = "1-2;3-4;7-8",
    };

    [Fact]
    public async Task CreateTesterNgScanAsync_TemHopLe_LuuScanNgVaLogNgCoTemTrong1GiaoDich()
    {
        var result = await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        Assert.Equal(ScanResult.Ng, result.Result);
        Assert.Equal(1, _transactionCalls);
        var ng = Assert.Single(_scans, s => s.StageId == Td2StageId);
        Assert.Equal(ScanResult.Ng, ng.Result);
        Assert.Equal("TAG1", ng.TagCode);
        Assert.Equal(TesterMode.Tester, ng.TesterMode);
        Assert.Equal("8F21C04D", ng.TesterBootId);
        Assert.Equal(7, ng.TesterSeq);
        Assert.Equal("3A7F", ng.GoldenCrc);
        var log = Assert.Single(_logs);
        Assert.Equal(TesterTestResult.Ng, log.Result);
        Assert.Equal("TAG1", log.TagCode);
        Assert.Equal("HỞ: 5-6", log.DefectText);
        Assert.Equal(ng.Id, log.ScanId);
        Assert.Equal(2, log.TestRound);
        Assert.Null(log.NoTagReason);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_KhongTaoBanGhiOkVaKhongBanRealtime()
    {
        await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        Assert.DoesNotContain(_scans, s => s.StageId == Td2StageId && s.Result == ScanResult.Ok);
        _scanNotifierMock.Verify(n => n.NotifyScanRecordedAsync(It.IsAny<int>(), It.IsAny<ScanResultDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_ChuaOkTaiTd1_TraTuChoiKhongLuuGi()
    {
        _scans.Clear();

        var result = await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        Assert.Equal(ScanResult.PreviousStageNotPassed, result.Result);
        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 1", result.RejectionReason);
        Assert.Empty(_scans);
        Assert.Empty(_logs);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_DaOkTaiTd2_TraDuplicateKhongLuuGi()
    {
        _scans.Add(new Scan { Id = 50, TagCode = "TAG1", StageId = Td2StageId, Result = ScanResult.Ok });

        var result = await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        Assert.Equal(ScanResult.DuplicateTag, result.Result);
        Assert.Empty(_logs);
        Assert.DoesNotContain(_scans, s => s.Result == ScanResult.Ng);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_TemDangKhoaReworkThuCong_TraWaitingReworkUnlock()
    {
        _scans.Add(new Scan { Id = 50, TagCode = "TAG1", StageId = Td2StageId, Result = ScanResult.Ng, ScannedAtUtc = DateTime.Now, TesterMode = TesterMode.None });

        var result = await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        Assert.Equal(ScanResult.WaitingReworkUnlock, result.Result);
        Assert.Empty(_logs);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_TemDaNgBoiMayTd2_QuetLaiNgVanLuuDuoc_KhongKhoaRework()
    {
        // AC9: NG do máy báo không khoá rework — nhiều NG, sau đó vẫn quét OK/NG bình thường.
        await _sut.CreateTesterNgScanAsync(WorkStationId, Request(seq: 7));
        var second = await _sut.CreateTesterNgScanAsync(WorkStationId, Request(seq: 8));

        Assert.Equal(ScanResult.Ng, second.Result);
        Assert.Equal(2, _scans.Count(s => s.StageId == Td2StageId && s.Result == ScanResult.Ng));
        Assert.Equal(2, _logs.Count);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_RetryCungBootSeqCungTem_TraBanGhiCuKhongGhiTrung()
    {
        await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        var again = await _sut.CreateTesterNgScanAsync(WorkStationId, Request());

        Assert.Equal(ScanResult.Ng, again.Result);
        Assert.Single(_logs);
        Assert.Single(_scans, s => s.StageId == Td2StageId);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_CungBootSeqKhacTem_NemBusinessRuleException()
    {
        await _sut.CreateTesterNgScanAsync(WorkStationId, Request("TAG1"));
        _scans.Add(new Scan { Id = 98, TagCode = "TAG2", StageId = Td1StageId, Result = ScanResult.Ok });

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterNgScanAsync(WorkStationId, Request("TAG2")));
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_DaCoLogKhongTem_KhongBoSungTemSau()
    {
        // AC8: dòng NG đã ghi không tem (bỏ qua / mất link) rồi nhận lại cùng NG -> không ghi đè, không bổ sung tem.
        _logs.Add(new TesterTestLog
        {
            Id = 1, WorkStationId = WorkStationId, TesterBootId = "8F21C04D", TesterSeq = 7, Result = TesterTestResult.Ng,
            NoTagReason = TesterNoTagReason.SkippedBySupervisor,
        });

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterNgScanAsync(WorkStationId, Request()));
        Assert.Null(Assert.Single(_logs).TagCode);
        Assert.DoesNotContain(_scans, s => s.StageId == Td2StageId);
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_TramLan1_NemBusinessRuleException()
    {
        SetupStation(TesterRound.First);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterNgScanAsync(WorkStationId, Request()));
    }

    [Fact]
    public async Task CreateTesterNgScanAsync_CongTacTat_NemBusinessRuleException()
    {
        SetupStation(TesterRound.Second, enabled: false);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateTesterNgScanAsync(WorkStationId, Request()));
    }

    [Fact]
    public async Task CreateAsync_Sau_NgTd2_DoLaiOk_LuuOkBinhThuong()
    {
        // AC9: sau NG (tem T), dây sửa xong đo lại OK -> lưu OK bình thường dù tem có bản ghi NG trước đó; log có NG rồi OK cho cùng tem.
        await _sut.CreateTesterNgScanAsync(WorkStationId, Request(seq: 7));
        _unitOfWorkMock
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<ScanResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ScanResultDto>> action, CancellationToken _) => action());

        var ok = await _sut.CreateTesterScanAsync(WorkStationId, new CreateTesterScanRequest
        {
            TagCode = "TAG1", WorkStationId = WorkStationId, TesterBootId = "8F21C04D", TesterSeq = 9, GoldenCrc = "3A7F",
            FirmwareVersion = "1.6.0", TestedAt = new DateTime(2026, 12, 11, 9, 5, 0), Nets = "1-2;3-4;5-6;7-8",
        });

        Assert.Equal(ScanResult.Ok, ok.Result);
        Assert.Equal(new[] { TesterTestResult.Ng, TesterTestResult.Ok }, _logs.OrderBy(l => l.TesterSeq).Select(l => l.Result).ToArray());
        Assert.All(_logs, l => Assert.Equal("TAG1", l.TagCode));
    }
}
