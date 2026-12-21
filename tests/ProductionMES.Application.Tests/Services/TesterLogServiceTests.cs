using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;
using Moq;

namespace ProductionMES.Application.Tests.Services;

/// <summary>US-34 — mẫu chuẩn, log NG/REJECTED, tra cứu log thông điện.</summary>
public class TesterLogServiceTests
{
    private const int StageId = 200;
    private const int WorkStationId = 2;

    private readonly List<WorkStation> _stations = new();
    private readonly List<ProductionPlanStage> _planStages = new();
    private readonly List<ProductionPlan> _plans = new();
    private readonly List<TesterGoldenSample> _goldens = new();
    private readonly List<TesterTestLog> _logs = new();
    private readonly List<TesterLogDeletion> _archive = new();
    private readonly TesterLogService _sut;

    public TesterLogServiceTests()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<WorkStation>()).Returns(ListRepositoryMock.Create(_stations).Object);
        uow.Setup(u => u.Repository<ProductionPlanStage>()).Returns(ListRepositoryMock.Create(_planStages).Object);
        uow.Setup(u => u.Repository<ProductionPlan>()).Returns(ListRepositoryMock.Create(_plans).Object);
        uow.Setup(u => u.Repository<TesterGoldenSample>()).Returns(ListRepositoryMock.Create(_goldens).Object);
        uow.Setup(u => u.Repository<TesterTestLog>()).Returns(ListRepositoryMock.Create(_logs).Object);
        uow.Setup(u => u.Repository<TesterLogDeletion>()).Returns(ListRepositoryMock.Create(_archive).Object);
        _sut = new TesterLogService(uow.Object);

        _stations.Add(new WorkStation { Id = WorkStationId, LineId = 2, StageId = StageId, Name = "Trạm TĐ 1", UseArduino = true, TesterEnabled = true });
        _plans.Add(new ProductionPlan
        {
            Id = 5, LineId = 2, Customer = "SELIM", Model = "M-100", Lot = "LOT01", Revision = "R2",
            PlannedQuantity = 1000, TaktTimeSeconds = 60m,
        });
        _planStages.Add(new ProductionPlanStage { Id = 1, ProductionPlanId = 5, StageId = StageId, LineId = 2, PlanStatus = PlanStatus.Running, OperatorNames = "Nguyễn A" });
        _goldens.Add(new TesterGoldenSample { Id = 1, GoldenCrc = "3A7F", Pins = 8, Nets = "1-2;3-4;5-6;7-8" });
    }

    private static RecordTesterTestLogRequest NgRequest(string nets = "1-2;3-4;7-8", int seq = 1, string boot = "8F21C04D") => new()
    {
        WorkStationId = WorkStationId,
        Result = TesterTestResult.Ng,
        TesterBootId = boot,
        TesterSeq = seq,
        GoldenCrc = "3A7F",
        Nets = nets,
        FirmwareVersion = "2.0.0",
        StartedAt = new DateTime(2026, 12, 11, 8, 29, 0),
        EndedAt = new DateTime(2026, 12, 11, 8, 30, 0),
    };

    // ----- Mẫu chuẩn -----

    [Fact]
    public async Task SaveGoldenAsync_GmChuaCo_LuuChuanHoaNets()
    {
        await _sut.SaveGoldenAsync(WorkStationId, new SaveTesterGoldenRequest
        {
            WorkStationId = WorkStationId, GoldenCrc = "91c2", Pins = 16, Nets = "4-3;2-1", FirmwareVersion = "2.0.0", BootId = "AAAA0001",
        });

        var sample = _goldens.Single(g => g.GoldenCrc == "91C2");
        Assert.Equal("1-2;3-4", sample.Nets);
        Assert.Equal(16, sample.Pins);
        Assert.Equal("2.0.0", sample.FirmwareVersion);
        Assert.Equal("AAAA0001", sample.FirstSeenBootId);
        Assert.Equal(WorkStationId, sample.FirstSeenWorkStationId);
    }

    [Fact]
    public async Task SaveGoldenAsync_GmDaCo_GiuBanCuKhongLoi()
    {
        await _sut.SaveGoldenAsync(WorkStationId, new SaveTesterGoldenRequest { GoldenCrc = "3A7F", Pins = 99, Nets = "1-2" });

        var sample = Assert.Single(_goldens);
        Assert.Equal("1-2;3-4;5-6;7-8", sample.Nets);
        Assert.Equal(8, sample.Pins);
    }

    [Fact]
    public async Task SaveGoldenAsync_Gm0000_KhongLuu()
    {
        await _sut.SaveGoldenAsync(WorkStationId, new SaveTesterGoldenRequest { GoldenCrc = "0000", Pins = 16, Nets = string.Empty });

        Assert.Single(_goldens);
    }

    [Fact]
    public async Task SaveGoldenAsync_NetsSaiCuPhap_NemBusinessRuleException()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.SaveGoldenAsync(WorkStationId, new SaveTesterGoldenRequest { GoldenCrc = "91C2", Pins = 16, Nets = "1-x" }));
    }

    // ----- US-37: lý do NG không tem, Tổ trưởng bỏ qua, tra cứu -----

    [Fact]
    public async Task RecordTestLogAsync_NgTramLan1_TuDatLyDoKhongInTem()
    {
        await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        var log = Assert.Single(_logs);
        Assert.Equal(TesterNoTagReason.FirstRoundNoLabel, log.NoTagReason);
        Assert.Null(log.TagCode);
    }

    [Fact]
    public async Task RecordTestLogAsync_NgTramLan2_MatKetNoi_GhiLyDoLinkLostOrReset()
    {
        _stations[0].TesterRound = TesterRound.Second;
        var request = NgRequest();
        request.NoTagReason = TesterNoTagReason.LinkLostOrReset;

        await _sut.RecordTestLogAsync(WorkStationId, request);

        var log = Assert.Single(_logs);
        Assert.Equal(TesterNoTagReason.LinkLostOrReset, log.NoTagReason);
        Assert.Equal(2, log.TestRound);
    }

    [Fact]
    public async Task RecordTestLogAsync_NgTramLan2_FirmwareCuKhongLyDo_NoTagReasonNull()
    {
        _stations[0].TesterRound = TesterRound.Second;

        await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        Assert.Null(Assert.Single(_logs).NoTagReason);
    }

    [Fact]
    public async Task RecordTestLogAsync_TramGuiLyDoBoQuaQuetTem_BiTuChoi()
    {
        _stations[0].TesterRound = TesterRound.Second;
        var request = NgRequest();
        request.NoTagReason = TesterNoTagReason.SkippedBySupervisor;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordTestLogAsync(WorkStationId, request));
        Assert.Empty(_logs);
    }

    [Fact]
    public async Task RecordNgSkippedAsync_TramLan2_GhiNgKhongTemKemNguoiDuyet()
    {
        _stations[0].TesterRound = TesterRound.Second;

        var dto = await _sut.RecordNgSkippedAsync(WorkStationId, NgRequest(), 15, "to_truong");

        var log = Assert.Single(_logs);
        Assert.Equal(TesterTestResult.Ng, log.Result);
        Assert.Null(log.TagCode);
        Assert.Equal(TesterNoTagReason.SkippedBySupervisor, log.NoTagReason);
        Assert.Equal(15, log.NoTagApprovedByUserId);
        Assert.Equal("to_truong", log.NoTagApprovedByUserName);
        Assert.Equal("to_truong", dto.NoTagApprovedByUserName);
        Assert.Equal(TesterNoTagReason.SkippedBySupervisor, dto.NoTagReason);
    }

    [Fact]
    public async Task RecordNgSkippedAsync_TramLan1_BiTuChoi()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordNgSkippedAsync(WorkStationId, NgRequest(), 15, "to_truong"));
    }

    [Fact]
    public async Task RecordNgSkippedAsync_DaCoDongLogCungBootSeq_GiuNguyenKhongGhiDe()
    {
        _stations[0].TesterRound = TesterRound.Second;
        var first = NgRequest();
        first.NoTagReason = TesterNoTagReason.LinkLostOrReset;
        await _sut.RecordTestLogAsync(WorkStationId, first);

        await _sut.RecordNgSkippedAsync(WorkStationId, NgRequest(), 15, "to_truong");

        var log = Assert.Single(_logs);
        Assert.Equal(TesterNoTagReason.LinkLostOrReset, log.NoTagReason);
        Assert.Null(log.NoTagApprovedByUserName);
    }

    [Fact]
    public async Task RecordNgSkippedAsync_ThieuNguoiDuyet_NemBusinessRuleException()
    {
        _stations[0].TesterRound = TesterRound.Second;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordNgSkippedAsync(WorkStationId, NgRequest(), 0, ""));
    }

    [Fact]
    public async Task LookupAsync_CoVaKhongCoDongLog()
    {
        await _sut.RecordTestLogAsync(WorkStationId, NgRequest(seq: 3));

        var found = await _sut.LookupAsync(WorkStationId, "8f21c04d", 3);
        var missing = await _sut.LookupAsync(WorkStationId, "8F21C04D", 4);

        Assert.True(found.Exists);
        Assert.Equal(TesterTestResult.Ng, found.Result);
        Assert.Equal(TesterNoTagReason.FirstRoundNoLabel, found.NoTagReason);
        Assert.False(missing.Exists);
    }

    [Fact]
    public async Task LookupAsync_DongDaXoaCoTrongBangLuuTru_VanTinhLaDaXuLy()
    {
        _archive.Add(new TesterLogDeletion
        {
            WorkStationId = WorkStationId, TesterBootId = "8F21C04D", TesterSeq = 9, TagCode = "TAG-X", Result = TesterTestResult.Ok,
            LogSnapshotJson = "{}",
        });

        var found = await _sut.LookupAsync(WorkStationId, "8f21c04d", 9);

        Assert.True(found.Exists);
        Assert.True(found.Deleted);
        Assert.Equal("TAG-X", found.TagCode);
        Assert.Equal(TesterTestResult.Ok, found.Result);
    }

    [Fact]
    public async Task RecordTestLogAsync_DongDaXoaTrongBangLuuTru_KhongTaoLaiVaTraBanLuuTru()
    {
        var first = await _sut.RecordTestLogAsync(WorkStationId, NgRequest(seq: 5));
        var snapshot = System.Text.Json.JsonSerializer.Serialize(_logs.Single(), new System.Text.Json.JsonSerializerOptions { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } });
        _archive.Add(new TesterLogDeletion { WorkStationId = WorkStationId, TesterBootId = "8F21C04D", TesterSeq = 5, Result = TesterTestResult.Ng, LogSnapshotJson = snapshot });
        _logs.Clear();

        var retry = await _sut.RecordTestLogAsync(WorkStationId, NgRequest(seq: 5));

        Assert.Empty(_logs);
        Assert.Equal(first.TesterSeq, retry.TesterSeq);
        Assert.Equal(TesterTestResult.Ng, retry.Result);
    }

    [Fact]
    public async Task GetPagedAsync_LocTheoMaTem_KhopDungApDungMoiKetQua()
    {
        _logs.Add(new TesterTestLog { Id = 1, TagCode = "TAG-A", Result = TesterTestResult.Ng, EndedAtUtc = new DateTime(2026, 12, 11, 8, 0, 0) });
        _logs.Add(new TesterTestLog { Id = 2, TagCode = "TAG-A", Result = TesterTestResult.Ok, EndedAtUtc = new DateTime(2026, 12, 11, 9, 0, 0) });
        _logs.Add(new TesterTestLog { Id = 3, TagCode = "TAG-B", Result = TesterTestResult.Ng, EndedAtUtc = new DateTime(2026, 12, 11, 10, 0, 0) });

        var page = await _sut.GetPagedAsync(new TesterTestLogQuery { TagCode = " TAG-A " });

        Assert.Equal(new[] { 2, 1 }, page.Items.Select(i => i.Id).ToArray());
    }

    // ----- Ghi log NG / REJECTED -----

    [Fact]
    public async Task RecordTestLogAsync_Ng_SnapshotKeHoachVaTuTinhLoiHo()
    {
        var dto = await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        var log = Assert.Single(_logs);
        Assert.Equal(TesterTestResult.Ng, log.Result);
        Assert.Null(log.TagCode);
        Assert.Equal("HỞ: 5-6", log.DefectText);
        Assert.Equal("1-2;3-4;7-8", log.Nets);
        Assert.Equal("SELIM", log.Customer);
        Assert.Equal("M-100", log.Model);
        Assert.Equal("LOT01", log.Lot);
        Assert.Equal("R2", log.Revision);
        Assert.Equal("Nguyễn A", log.OperatorNames);
        Assert.Equal(5, log.ProductionPlanId);
        Assert.Equal(2, log.LineId);
        Assert.Equal(StageId, log.StageId);
        Assert.Equal(1, log.TestRound);
        Assert.Equal("8F21C04D", log.TesterBootId);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 29, 0), log.StartedAtUtc);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 30, 0), log.EndedAtUtc);
        Assert.Equal("Trạm TĐ 1", dto.WorkStationName);
        Assert.Equal("HỞ: 5-6", dto.DefectText);
    }

    [Theory]
    [InlineData("1-2-3-4;5-6;7-8", "CHẬP: (1-2)↔(3-4)")]
    [InlineData("1-2;3-4;5-6-7", "HỞ: 7-8 · CHẬP: 7↔(5-6)")]
    public async Task RecordTestLogAsync_Ng_TinhDungLoiChap(string nets, string expected)
    {
        await _sut.RecordTestLogAsync(WorkStationId, NgRequest(nets));

        Assert.Equal(expected, Assert.Single(_logs).DefectText);
    }

    [Fact]
    public async Task RecordTestLogAsync_Ng_ChuaCoMauTrongDb_DefectNull()
    {
        _goldens.Clear();

        await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        Assert.Null(Assert.Single(_logs).DefectText);
    }

    [Fact]
    public async Task RecordTestLogAsync_KhongCoStartedAt_BatDauBangKetThucTruTakt()
    {
        var request = NgRequest();
        request.StartedAt = null;

        await _sut.RecordTestLogAsync(WorkStationId, request);

        Assert.Equal(new DateTime(2026, 12, 11, 8, 29, 0), Assert.Single(_logs).StartedAtUtc);
    }

    [Fact]
    public async Task RecordTestLogAsync_Rejected_LuuLyDoVaMaTem()
    {
        var request = NgRequest();
        request.Result = TesterTestResult.Rejected;
        request.Nets = "1-2;3-4;5-6;7-8";
        request.TagCode = "TAG1";
        request.RejectReason = "Tổ trưởng hủy kết quả";

        await _sut.RecordTestLogAsync(WorkStationId, request);

        var log = Assert.Single(_logs);
        Assert.Equal(TesterTestResult.Rejected, log.Result);
        Assert.Equal("TAG1", log.TagCode);
        Assert.Equal("Tổ trưởng hủy kết quả", log.RejectReason);
        Assert.Null(log.DefectText);
    }

    [Fact]
    public async Task RecordTestLogAsync_RejectedThieuLyDo_NemBusinessRuleException()
    {
        var request = NgRequest();
        request.Result = TesterTestResult.Rejected;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordTestLogAsync(WorkStationId, request));
        Assert.Empty(_logs);
    }

    [Fact]
    public async Task RecordTestLogAsync_KetQuaOk_BiTuChoi()
    {
        var request = NgRequest();
        request.Result = TesterTestResult.Ok;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordTestLogAsync(WorkStationId, request));
    }

    [Fact]
    public async Task RecordTestLogAsync_RetryCungKhoa_TraDongCuKhongGhiTrung()
    {
        var first = await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        var retry = await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        Assert.Single(_logs);
        Assert.Equal(first.Id, retry.Id);
    }

    [Fact]
    public async Task RecordTestLogAsync_CungSeqKhacBoot_GhiDongMoi()
    {
        await _sut.RecordTestLogAsync(WorkStationId, NgRequest(seq: 1, boot: "AAAA0001"));
        await _sut.RecordTestLogAsync(WorkStationId, NgRequest(seq: 1, boot: "BBBB0002"));

        Assert.Equal(2, _logs.Count);
    }

    [Fact]
    public async Task RecordTestLogAsync_KhongCoKeHoachRunning_NemBusinessRuleKhongGhi()
    {
        _planStages[0].PlanStatus = PlanStatus.Paused;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordTestLogAsync(WorkStationId, NgRequest()));
        Assert.Empty(_logs);
    }

    [Fact]
    public async Task RecordTestLogAsync_Bypass_KhongGhi()
    {
        _stations[0].TesterEnabled = false;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordTestLogAsync(WorkStationId, NgRequest()));
        Assert.Empty(_logs);
    }

    [Fact]
    public async Task RecordTestLogAsync_TramKhongCoMay_NemBusinessRule()
    {
        _stations[0].UseArduino = false;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordTestLogAsync(WorkStationId, NgRequest()));
    }

    [Fact]
    public async Task RecordTestLogAsync_TramKhongTonTai_NemEntityNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.RecordTestLogAsync(999, NgRequest()));
    }

    // ----- Tra cứu -----

    private void SeedLogs()
    {
        TesterTestLog Make(int id, string lot, string model, TesterTestResult result, int ws, int round, string? tag, DateTime end) => new()
        {
            Id = id, Lot = lot, Model = model, Result = result, WorkStationId = ws, TestRound = round, TagCode = tag, EndedAtUtc = end,
            StartedAtUtc = end.AddMinutes(-1), GoldenCrc = "3A7F", TesterBootId = "AAAA0001", TesterSeq = id,
        };

        _logs.AddRange(new[]
        {
            Make(1, "LOT01", "M-100", TesterTestResult.Ok, 2, 1, "TAG1", new DateTime(2026, 12, 1, 9, 0, 0)),
            Make(2, "LOT01", "M-100", TesterTestResult.Ng, 2, 1, null, new DateTime(2026, 12, 2, 9, 0, 0)),
            Make(3, "LOT02", "M-200", TesterTestResult.Rejected, 3, 2, "TAG3", new DateTime(2026, 12, 3, 9, 0, 0)),
            Make(4, "LOT02", "M-200", TesterTestResult.Ok, 3, 2, "TAG4", new DateTime(2026, 12, 4, 9, 0, 0)),
        });
        _stations.Add(new WorkStation { Id = 3, LineId = 2, StageId = StageId, Name = "Trạm TĐ 2", UseArduino = true });
    }

    [Fact]
    public async Task GetPagedAsync_KhongLoc_MoiNhatTruocVaCoTenTram()
    {
        SeedLogs();

        var result = await _sut.GetPagedAsync(new TesterTestLogQuery());

        Assert.Equal(4, result.TotalCount);
        Assert.Equal(new[] { 4, 3, 2, 1 }, result.Items.Select(i => i.Id));
        Assert.Equal("Trạm TĐ 2", result.Items[0].WorkStationName);
        Assert.Equal("Trạm TĐ 1", result.Items[3].WorkStationName);
    }

    [Fact]
    public async Task GetPagedAsync_PhanTrang()
    {
        SeedLogs();

        var result = await _sut.GetPagedAsync(new TesterTestLogQuery { Page = 2, PageSize = 3 });

        Assert.Equal(4, result.TotalCount);
        Assert.Equal(2, result.Page);
        Assert.Equal(3, result.PageSize);
        Assert.Equal(new[] { 1 }, result.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task GetPagedAsync_PageSizeKhongHopLe_VeMacDinh20()
    {
        SeedLogs();

        var result = await _sut.GetPagedAsync(new TesterTestLogQuery { Page = 0, PageSize = 5000 });

        Assert.Equal(1, result.Page);
        Assert.Equal(20, result.PageSize);
    }

    [Fact]
    public async Task GetPagedAsync_LocTheoTungTruongVaKetHopAnd()
    {
        SeedLogs();

        Assert.Equal(new[] { 2, 1 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { Lot = "LOT01" })).Items.Select(i => i.Id));
        Assert.Equal(new[] { 4, 3 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { Model = "M-200" })).Items.Select(i => i.Id));
        Assert.Equal(new[] { 4, 3 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { WorkStationId = 3 })).Items.Select(i => i.Id));
        Assert.Equal(new[] { 4, 3 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { TestRound = 2 })).Items.Select(i => i.Id));
        Assert.Equal(new[] { 2 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { Result = TesterTestResult.Ng })).Items.Select(i => i.Id));
        Assert.Equal(new[] { 3 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { TagCode = "TAG3" })).Items.Select(i => i.Id));
        Assert.Equal(
            new[] { 3, 2 },
            (await _sut.GetPagedAsync(new TesterTestLogQuery { FromUtc = new DateTime(2026, 12, 2), ToUtc = new DateTime(2026, 12, 3, 23, 59, 59) })).Items.Select(i => i.Id));
        Assert.Equal(new[] { 4 }, (await _sut.GetPagedAsync(new TesterTestLogQuery { Lot = "LOT02", Result = TesterTestResult.Ok })).Items.Select(i => i.Id));
    }

    [Fact]
    public async Task GetDetailAsync_KemNetsMauChuan()
    {
        SeedLogs();
        _logs[1].Nets = "1-2;3-4;7-8";
        _logs[1].DefectText = "HỞ: 5-6";

        var detail = await _sut.GetDetailAsync(2);

        Assert.Equal("1-2;3-4;7-8", detail.Nets);
        Assert.Equal("1-2;3-4;5-6;7-8", detail.GoldenNets);
        Assert.Equal(8, detail.GoldenPins);
        Assert.Equal("HỞ: 5-6", detail.DefectText);
        Assert.Equal("Trạm TĐ 1", detail.WorkStationName);
    }

    [Fact]
    public async Task GetDetailAsync_KhongCoMau_GoldenNetsNull()
    {
        SeedLogs();
        _goldens.Clear();

        Assert.Null((await _sut.GetDetailAsync(1)).GoldenNets);
    }

    [Fact]
    public async Task GetDetailAsync_KhongTonTai_NemEntityNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetDetailAsync(404));
    }

    // US-33 AC1 — log mang lần thông điện của trạm.
    [Fact]
    public async Task RecordTestLogAsync_TramLan2_GhiTestRound2()
    {
        _stations[0].TesterRound = TesterRound.Second;

        var dto = await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        Assert.Equal(2, Assert.Single(_logs).TestRound);
        Assert.Equal(2, dto.TestRound);
    }

    [Fact]
    public async Task RecordTestLogAsync_TramLan1MacDinh_GhiTestRound1()
    {
        await _sut.RecordTestLogAsync(WorkStationId, NgRequest());

        Assert.Equal(1, Assert.Single(_logs).TestRound);
    }
}
