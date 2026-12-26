using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Realtime;
using ProductionMES.Application.Abstractions.Storage;
using ProductionMES.Application.DTOs.ProductionPlanStages;
using ProductionMES.Application.DTOs.Scans;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.ProductionPlanStages;
using ProductionMES.Application.Services.QrLabels;
using ProductionMES.Application.Services.Scans;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>US-46: QC xác nhận sợi đầu tiên + lưu hàng mẫu — chạy chung FirstArticleService, TesterLabelService và ScanService trên cùng dữ liệu.</summary>
public class FirstArticleServiceTests
{
    private const int StationA = 7;
    private const int StationB = 8;
    private const int NextStageStation = 9;
    private const int PlanId = 3;

    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly List<FirstArticle> _articles = new();
    private readonly List<GeneratedTag> _tags = new();
    private readonly List<Scan> _scans = new();
    private readonly List<TesterTestLog> _logs = new();
    private readonly List<TesterEventLog> _events = new();
    private readonly List<WorkStation> _stations = new()
    {
        new() { Id = StationA, Name = "TĐ1-A", LineId = 1, StageId = 10, UseArduino = true, TesterEnabled = true, TesterRound = TesterRound.First },
        new() { Id = StationB, Name = "TĐ1-B", LineId = 1, StageId = 10, UseArduino = true, TesterEnabled = true, TesterRound = TesterRound.First },
        new() { Id = NextStageStation, Name = "LR", LineId = 1, StageId = 20 },
    };

    private readonly ProductionPlan _plan = new()
    {
        Id = PlanId, LineId = 1, Customer = "SELIM", Model = "DA96-01506C", Lot = "B204", Revision = "A", TaktTimeSeconds = 45, PlannedQuantity = 1,
    };

    private readonly ProductionPlanStage _planStage = new()
    {
        Id = 1, ProductionPlanId = PlanId, LineId = 1, StageId = 10, PlanStatus = PlanStatus.Running, TesterLabelTemplateId = 5, OperatorNames = "An",
    };

    private int _nextSequence = 1;
    private readonly FirstArticleService _sut;
    private readonly TesterLabelService _labels;
    private readonly ScanService _scanService;

    public FirstArticleServiceTests()
    {
        Setup(_articles);
        Setup(_tags);
        Setup(_scans);
        Setup(_logs);
        Setup(_events);
        Setup(_stations);
        Setup(new List<ProductionPlan> { _plan });
        Setup(new List<ProductionPlanStage> { _planStage, new() { Id = 2, ProductionPlanId = PlanId, LineId = 1, StageId = 20, PlanStatus = PlanStatus.Running } });
        Setup(new List<QrLabelLineCode> { new() { LineId = 1, Code = "LPF" } });
        Setup(new List<QrLabelEquipmentCode> { new() { WorkStationId = StationA, Code = "1130" }, new() { WorkStationId = StationB, Code = "1131" } });
        Setup(new List<Stage> { new() { Id = 10, Name = "Thông điện 1" }, new() { Id = 20, Name = "Lắp ráp" } });
        Setup(new List<ReworkUnlock>());
        Setup(new List<TesterGoldenSample>());
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<GeneratedTag>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<GeneratedTag>> action, CancellationToken _) => action());
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<ScanResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ScanResultDto>> action, CancellationToken _) => action());

        var sequence = new Mock<ILotTagSequenceGenerator>();
        sequence.Setup(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => _nextSequence++);
        var config = new Mock<IQrLabelConfigService>();
        config.Setup(c => c.GetEffectiveSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new QrLabelSettings());
        var planStages = new Mock<IProductionPlanStageService>();
        planStages.Setup(s => s.GetByProductionPlanAsync(PlanId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ProductionPlanStageDto>
        {
            new() { Id = 1, ProductionPlanId = PlanId, StageId = 10, SequenceNumber = 1 },
            new() { Id = 2, ProductionPlanId = PlanId, StageId = 20, SequenceNumber = 2, PreviousStageId = 10 },
        });

        _sut = new FirstArticleService(_uow.Object);
        _labels = new TesterLabelService(
            _uow.Object, sequence.Object, config.Object, Mock.Of<ITesterLabelTemplateStorage>(), Mock.Of<IPackingLabelGenerator>(),
            () => new DateTime(2026, 12, 24, 8, 30, 0));
        _scanService = new ScanService(_uow.Object, planStages.Object, Mock.Of<IScanNotifier>(), Mock.Of<IPackingBoxService>(), _labels, _sut);
    }

    private void Setup<T>(List<T> store) where T : class
        => _uow.Setup(u => u.Repository<T>()).Returns(ListRepositoryMock.Create(store).Object);

    private Task<TesterLabelDto> IssueAsync(int seq, int station = StationA)
        => _labels.IssueAsync(station, new IssueTesterLabelRequest
        {
            WorkStationId = station, TesterBootId = "8F21C04D", TesterSeq = seq, GoldenCrc = "3A7F", Nets = "1-2;3-4", FirmwareVersion = "1.0.0",
            TestStartedAt = new DateTime(2026, 12, 24, 8, 0, 0).AddMinutes(seq), TestEndedAt = new DateTime(2026, 12, 24, 8, 0, 9).AddMinutes(seq),
        });

    private Task<ScanResultDto> ScanAsync(string tagCode, int seq)
        => _scanService.CreateTesterScanAsync(StationA, new CreateTesterScanRequest
        {
            WorkStationId = StationA, TagCode = tagCode, TesterBootId = "8F21C04D", TesterSeq = seq, GoldenCrc = "3A7F", FirmwareVersion = "1.0.0",
            TestedAt = new DateTime(2026, 12, 24, 8, 30, 0),
        });

    private async Task<TesterLabelDto> SaveFirstArticleAsync()
    {
        var label = await IssueAsync(1);
        await _sut.ConfirmOkAsync(StationA, label.TagCode, 5, "totruong");
        await _sut.SaveSampleAsync(StationA, label.TagCode);
        return label;
    }

    [Fact]
    public async Task LuongChinh_MauKhongTinhSoLuong_SoiSauLa0002()
    {
        Assert.Equal(FirstArticlePhase.Required, (await _sut.GetStateAsync(StationA)).Phase);

        var label = await IssueAsync(1);
        Assert.True(label.IsSample);
        Assert.Equal("0001", label.SequenceDisplay);
        var waiting = await _sut.GetStateAsync(StationA);
        Assert.Equal(FirstArticlePhase.WaitingQc, waiting.Phase);
        Assert.True(waiting.IsOwnStation);
        Assert.Equal(label.TagCode, waiting.Label!.TagCode);

        var confirmed = await _sut.ConfirmOkAsync(StationA, label.TagCode, 5, "totruong");
        Assert.Equal(FirstArticlePhase.QcOk, confirmed.Phase);
        Assert.Equal("totruong", confirmed.QcConfirmedByUserName);

        Assert.Equal(FirstArticlePhase.NotRequired, (await _sut.SaveSampleAsync(StationA, label.TagCode)).Phase);
        Assert.Empty(_scans);
        Assert.Equal(PlanStatus.Running, _planStage.PlanStatus); // kế hoạch 1 sợi vẫn chưa xong
        var log = Assert.Single(_logs);
        Assert.True(log.IsSample);
        Assert.Null(log.ScanId);
        Assert.Equal((TesterTestResult.Ok, "3A7F", label.TagCode, "An"), (log.Result, log.GoldenCrc, log.TagCode, log.OperatorNames));
        var detail = await new TesterLogService(_uow.Object).GetDetailAsync(log.Id);
        Assert.True(detail.IsSample);
        Assert.Equal("totruong", detail.QcConfirmedByUserName);

        var next = await IssueAsync(2);
        Assert.False(next.IsSample);
        Assert.Equal("0002", next.SequenceDisplay);
        Assert.Equal(ScanResult.Ok, (await ScanAsync(next.TagCode, 2)).Result);
        Assert.Equal(PlanStatus.Completed, _planStage.PlanStatus);
    }

    [Fact]
    public async Task ChuaQcXacNhan_KhongLuuMauDuoc_KhongCapTemTiep_KhongLuuScan()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => ScanAsync("TEM-KHAC", 9)); // chưa có sợi đầu tiên
        var label = await IssueAsync(1);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.SaveSampleAsync(StationA, label.TagCode));
        await Assert.ThrowsAsync<BusinessRuleException>(() => IssueAsync(2));
        await Assert.ThrowsAsync<BusinessRuleException>(() => ScanAsync("TEM-KHAC", 2));

        await _sut.ConfirmOkAsync(StationA, label.TagCode, 5, "totruong");
        await Assert.ThrowsAsync<BusinessRuleException>(() => IssueAsync(2)); // QC OK nhưng chưa quét
        Assert.Empty(_scans);
        Assert.Single(_tags);
    }

    [Fact]
    public async Task GoiLaiCungKetQuaMay_TraDungTemMau()
    {
        var first = await IssueAsync(1);
        var again = await IssueAsync(1);

        Assert.Equal((first.Id, first.TagCode), (again.Id, again.TagCode));
        Assert.True(again.IsSample);
        Assert.Single(_articles);
    }

    [Fact]
    public async Task Ng_ThongDienLai_GiuSoDoiMaQr_TemCuKhongDungDuoc()
    {
        var old = await IssueAsync(1);
        await _labels.RegisterPrintedAsync(StationA, old.Id);
        Assert.Equal(1, (await _sut.MarkNgAsync(StationA, old.TagCode)).NgCount);
        Assert.Equal(1, (await _sut.MarkNgAsync(StationA, old.TagCode)).NgCount); // gửi lại không đếm thêm
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmOkAsync(StationA, old.TagCode, 5, "totruong"));

        var redo = await IssueAsync(2);

        Assert.Equal("0001", redo.SequenceDisplay);
        Assert.NotEqual(old.TagCode, redo.TagCode);
        Assert.Equal(0, redo.PrintCount);
        Assert.Single(_tags);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmOkAsync(StationA, old.TagCode, 5, "totruong"));
        await _sut.ConfirmOkAsync(StationA, redo.TagCode, 5, "totruong");
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.SaveSampleAsync(StationA, old.TagCode));
        await _sut.SaveSampleAsync(StationA, redo.TagCode);
        Assert.Equal(2, Assert.Single(_logs).TesterSeq);
        Assert.Equal("0002", (await IssueAsync(3)).SequenceDisplay);
    }

    [Fact]
    public async Task LuuMauGoiLai_KhongGhiTrungLog()
    {
        var label = await SaveFirstArticleAsync();
        await _sut.SaveSampleAsync(StationA, label.TagCode);

        Assert.Single(_logs);
    }

    [Fact]
    public async Task TemMau_QuetOCongDoanNao_CungBiTuChoi()
    {
        var label = await SaveFirstArticleAsync();

        var atSameStage = await ScanAsync(label.TagCode, 2);
        var atNextStage = await _scanService.CreateAsync(NextStageStation, label.TagCode);

        Assert.All(new[] { atSameStage, atNextStage }, r =>
        {
            Assert.NotEqual(ScanResult.Ok, r.Result);
            Assert.Equal("Tem hàng mẫu — không đưa vào sản xuất", r.RejectionReason);
        });
        Assert.Empty(_scans);
    }

    [Fact]
    public async Task InLai_TruocKhiLuuCanDuyet_SauKhiLuuQuaTrangUs45()
    {
        var label = await IssueAsync(1);
        await _labels.RegisterPrintedAsync(StationA, label.Id);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _labels.ReprintAsync(StationA, label.Id, null));
        var reprinted = await _labels.ReprintAsync(StationA, label.Id, "totruong");
        Assert.Equal((label.TagCode, 2), (reprinted.TagCode, reprinted.PrintCount));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _labels.RecordConfirmedReprintAsync(StationA, label.Id, "mờ", "totruong"));

        await _sut.ConfirmOkAsync(StationA, label.TagCode, 5, "totruong");
        await _sut.SaveSampleAsync(StationA, label.TagCode);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _labels.ReprintAsync(StationA, label.Id, "totruong"));
        Assert.Equal(3, (await _labels.RecordConfirmedReprintAsync(StationA, label.Id, "mờ", "totruong")).PrintCount);
    }

    [Fact]
    public async Task HaiTramCungKeHoach_DungChungMotMau()
    {
        var label = await IssueAsync(1);

        var other = await _sut.GetStateAsync(StationB);
        Assert.Equal((FirstArticlePhase.WaitingQc, false, "TĐ1-A"), (other.Phase, other.IsOwnStation, other.StationName));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmOkAsync(StationB, label.TagCode, 5, "totruong"));
        await Assert.ThrowsAsync<BusinessRuleException>(() => IssueAsync(5, StationB));

        await _sut.ConfirmOkAsync(StationA, label.TagCode, 5, "totruong");
        await _sut.SaveSampleAsync(StationA, label.TagCode);
        Assert.False((await IssueAsync(5, StationB)).IsSample);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeHoachDaChayTuTruoc_KhongHoiQc(bool hasOkScan)
    {
        if (hasOkScan)
        {
            _scans.Add(new Scan { Id = 1, ProductionPlanId = PlanId, StageId = 10, Result = ScanResult.Ok, TagCode = "CU" });
        }
        else
        {
            _tags.Add(new GeneratedTag { Id = 1, ProductionPlanId = PlanId, WorkStationId = StationA, Status = GeneratedTagStatus.Pending, TagCode = "CHO", SequenceNumber = 1 });
        }

        Assert.Equal(FirstArticlePhase.NotRequired, (await _sut.GetStateAsync(StationA)).Phase);
        Assert.False((await IssueAsync(1)).IsSample);
    }

    [Fact]
    public async Task TamDungRoiApDungLai_GiuNguyenTrangThai()
    {
        await SaveFirstArticleAsync();
        _planStage.PlanStatus = PlanStatus.Paused;
        Assert.Equal(FirstArticlePhase.NotRequired, (await _sut.GetStateAsync(StationA)).Phase);
        _planStage.PlanStatus = PlanStatus.Running;
        _planStage.AppliedAtUtc = DateTime.Now;

        Assert.Equal(FirstArticlePhase.NotRequired, (await _sut.GetStateAsync(StationA)).Phase);
        Assert.False((await IssueAsync(2)).IsSample);
    }

    [Fact]
    public async Task Bypass_TemInTayDauTienCungLaMau_KhongGhiLogThongDien()
    {
        _stations[0].TesterEnabled = false;

        var label = await _labels.IssueManualAsync(StationA, "totruong");
        Assert.True(label.IsSample);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _scanService.CreateAsync(StationA, "TEM-KHAC"));
        await _sut.ConfirmOkAsync(StationA, label.TagCode, 5, "totruong");
        await _sut.SaveSampleAsync(StationA, label.TagCode);

        Assert.Empty(_logs);
        var next = await _labels.IssueManualAsync(StationA, "totruong");
        Assert.False(next.IsSample);
        Assert.Equal(ScanResult.Ok, (await _scanService.CreateAsync(StationA, next.TagCode)).Result);
    }

    [Fact]
    public async Task XacNhanOk_KhongCoNguoiDangNhap_BiTuChoi()
    {
        var label = await IssueAsync(1);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmOkAsync(StationA, label.TagCode, 0, " "));
        Assert.Equal(FirstArticleStatus.WaitingQc, _articles[0].Status);
    }
}
