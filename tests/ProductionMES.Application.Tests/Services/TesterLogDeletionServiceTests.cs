using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>US-44 — xoá dòng log thông điện (+Scan) có lý do, chặn theo thứ tự công đoạn / thùng, all-or-nothing, lịch sử xoá.</summary>
public class TesterLogDeletionServiceTests
{
    private const int Tester1Stage = 10;
    private const int Tester2Stage = 20;
    private const int NormalStage = 30;

    private readonly List<TesterTestLog> _logs = new();
    private readonly List<Scan> _scans = new();
    private readonly List<TesterLogDeletion> _archive = new();
    private readonly List<GeneratedTag> _tags = new();
    private readonly List<LotTagCounter> _counters = new();
    private readonly List<PackingBox> _boxes = new();
    private readonly List<LineStageSequence> _sequences = new();
    private readonly List<Stage> _stages = new();
    private readonly List<WorkStation> _stations = new();
    private readonly TesterLogDeletionService _sut;

    public TesterLogDeletionServiceTests()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<TesterTestLog>()).Returns(ListRepositoryMock.Create(_logs).Object);
        uow.Setup(u => u.Repository<Scan>()).Returns(ListRepositoryMock.Create(_scans).Object);
        uow.Setup(u => u.Repository<TesterLogDeletion>()).Returns(ListRepositoryMock.Create(_archive).Object);
        uow.Setup(u => u.Repository<GeneratedTag>()).Returns(ListRepositoryMock.Create(_tags).Object);
        uow.Setup(u => u.Repository<PackingBox>()).Returns(ListRepositoryMock.Create(_boxes).Object);
        uow.Setup(u => u.Repository<LineStageSequence>()).Returns(ListRepositoryMock.Create(_sequences).Object);
        uow.Setup(u => u.Repository<Stage>()).Returns(ListRepositoryMock.Create(_stages).Object);
        uow.Setup(u => u.Repository<WorkStation>()).Returns(ListRepositoryMock.Create(_stations).Object);
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<DeleteTesterLogsResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<DeleteTesterLogsResultDto>> action, CancellationToken _) => action());
        _sut = new TesterLogDeletionService(uow.Object);

        _sequences.Add(new LineStageSequence { Id = 1, LineId = 1, StageId = Tester1Stage, SequenceNumber = 1 });
        _sequences.Add(new LineStageSequence { Id = 2, LineId = 1, StageId = Tester2Stage, SequenceNumber = 2 });
        _sequences.Add(new LineStageSequence { Id = 3, LineId = 1, StageId = NormalStage, SequenceNumber = 3 });
        _stages.Add(new Stage { Id = Tester1Stage, Name = "Thông điện 1" });
        _stages.Add(new Stage { Id = Tester2Stage, Name = "Thông điện 2" });
        _stages.Add(new Stage { Id = NormalStage, Name = "Lắp ráp" });
        _stations.Add(new WorkStation { Id = 1, Name = "TĐ1-A", LineId = 1, StageId = Tester1Stage });
        _stations.Add(new WorkStation { Id = 2, Name = "TĐ2-A", LineId = 1, StageId = Tester2Stage });
        _stations.Add(new WorkStation { Id = 3, Name = "LR-A", LineId = 1, StageId = NormalStage });
        _counters.Add(new LotTagCounter { Id = 1, LotKey = "LOT01", LastSequence = 12 });
    }

    // US-46: không xoá được dòng hàng mẫu.
    [Fact]
    public async Task Delete_HangMau_BiChan()
    {
        AddLog(1, "TAG-MAU", Tester1Stage).IsSample = true;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(Req("in lỗi", 1), 1, "admin"));

        Assert.Contains("hàng mẫu", ex.Message);
        Assert.Single(_logs);
    }

    private static DeleteTesterLogsRequest Req(string reason, params int[] ids) => new() { Ids = ids.ToList(), Reason = reason };

    private Scan AddScan(int id, string tag, int stage, ScanResult result = ScanResult.Ok, int? boxId = null)
    {
        var scan = new Scan
        {
            Id = id, TagCode = tag, StageId = stage, LineId = 1, WorkStationId = stage == Tester1Stage ? 1 : stage == Tester2Stage ? 2 : 3,
            Model = "M-100", Lot = "LOT01", Result = result, PackingBoxId = boxId, ScannedAtUtc = new DateTime(2026, 12, 21, 8, 0, 0),
        };
        _scans.Add(scan);
        return scan;
    }

    private TesterTestLog AddLog(int id, string? tag, int stage, TesterTestResult result = TesterTestResult.Ok, int? scanId = null, int seq = 0)
    {
        var log = new TesterTestLog
        {
            Id = id, TagCode = tag, StageId = stage, LineId = 1, WorkStationId = stage == Tester1Stage ? 1 : 2, TestRound = stage == Tester1Stage ? 1 : 2,
            Model = "M-100", Lot = "LOT01", Result = result, ScanId = scanId, TesterBootId = "AAAA0001", TesterSeq = seq == 0 ? id : seq,
            GoldenCrc = "3A7F", EndedAtUtc = new DateTime(2026, 12, 21, 8, 0, 0),
        };
        _logs.Add(log);
        return log;
    }

    private GeneratedTag AddTag(string tag)
    {
        var generated = new GeneratedTag { Id = _tags.Count + 1, TagCode = tag, Lot = "LOT01", Status = GeneratedTagStatus.Confirmed, SequenceNumber = 5 };
        _tags.Add(generated);
        return generated;
    }

    [Fact]
    public async Task DeleteAsync_DongOkCoScan_LuuSnapshotXoaLogVaScanHuyTemKhongGiamBoDem()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddLog(2, "TAG-2", Tester1Stage, scanId: null);
        var tag = AddTag("TAG-1");

        var result = await _sut.DeleteAsync(Req("  in lệch  ", 1), 7, "admin");

        Assert.Equal(1, result.DeletedLogCount);
        Assert.Equal(1, result.DeletedScanCount);
        Assert.Equal(1, result.DeletedTagCount);
        Assert.Equal(1, result.CancelledGeneratedTagCount);
        Assert.DoesNotContain(_logs, l => l.Id == 1);
        Assert.Empty(_scans);
        var archived = Assert.Single(_archive);
        Assert.Equal(1, archived.TesterTestLogId);
        Assert.Equal("in lệch", archived.Reason);
        Assert.Equal("admin", archived.DeletedByUserName);
        Assert.Equal(7, archived.DeletedByUserId);
        Assert.Equal(result.BatchId, archived.BatchId);
        Assert.Contains("TAG-1", archived.LogSnapshotJson);
        Assert.Contains("TAG-1", archived.ScanSnapshotJson);
        Assert.True(archived.GeneratedTagCancelled);
        Assert.Equal(GeneratedTagStatus.Cancelled, tag.Status);
        Assert.Equal("admin", tag.CancelledBy);
        Assert.Equal("in lệch", tag.CancelReason);
        Assert.NotNull(tag.CancelledAt);
        Assert.Equal(12, _counters.Single().LastSequence);
    }

    [Fact]
    public async Task DeleteAsync_DongNgKhongTem_ChiXoaDongLog()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, null, Tester1Stage, TesterTestResult.Ng);

        var result = await _sut.DeleteAsync(Req("sai", 1), 7, "admin");

        Assert.Equal(0, result.DeletedScanCount);
        Assert.Empty(_logs);
        Assert.Single(_scans);
        var archived = Assert.Single(_archive);
        Assert.Null(archived.ScanSnapshotJson);
        Assert.Null(archived.ScanId);
        Assert.False(archived.GeneratedTagCancelled);
    }

    [Fact]
    public async Task DeleteAsync_NhieuDongMotDongBiChan_KhongXoaDongNaoAllOrNothing()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(101, "TAG-2", Tester1Stage, boxId: 9);
        AddLog(2, "TAG-2", Tester1Stage, scanId: 101);
        _boxes.Add(new PackingBox { Id = 9, BoxNo = 3, ModelSnapshot = "M-100" });
        var tag = AddTag("TAG-1");

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(Req("x", 1, 2), 7, "admin"));

        Assert.Contains("đã vào thùng số 3", ex.Message);
        Assert.Equal(2, _logs.Count);
        Assert.Equal(2, _scans.Count);
        Assert.Empty(_archive);
        Assert.Equal(GeneratedTagStatus.Confirmed, tag.Status);
    }

    [Fact]
    public async Task DeleteAsync_TemDaCoLogOCongDoanThongDienSau_ChanVaYeuCauXoaCongDoanSauTruoc()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(200, "TAG-1", Tester2Stage);
        AddLog(2, "TAG-1", Tester2Stage, scanId: 200);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(Req("x", 1), 7, "admin"));

        Assert.Contains("Thông điện 2", ex.Message);
        Assert.Contains("hãy xoá ở công đoạn đó trước", ex.Message);
        Assert.Equal(2, _logs.Count);
        Assert.Empty(_archive);
    }

    [Fact]
    public async Task DeleteAsync_TemDaQuetOCongDoanThuongSau_ChanChuaHoTro()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(300, "TAG-1", NormalStage);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(Req("x", 1), 7, "admin"));

        Assert.Contains("Lắp ráp", ex.Message);
        Assert.Contains("chưa hỗ trợ xoá tem đã qua công đoạn này", ex.Message);
        Assert.Single(_logs);
    }

    [Fact]
    public async Task DeleteAsync_LuotQuetBiTuChoiOCongDoanSau_KhongChan()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(300, "TAG-1", NormalStage, ScanResult.PreviousStageNotPassed);

        await _sut.DeleteAsync(Req("x", 1), 7, "admin");

        Assert.Empty(_logs);
    }

    [Fact]
    public async Task DeleteAsync_XoaCaTd2VaTd1CungMotLan_DuocVaCancelTem()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(200, "TAG-1", Tester2Stage);
        AddLog(2, "TAG-1", Tester2Stage, scanId: 200);
        var tag = AddTag("TAG-1");

        var result = await _sut.DeleteAsync(Req("tem hỏng", 1, 2), 7, "admin");

        Assert.Equal(2, result.DeletedLogCount);
        Assert.Equal(2, result.DeletedScanCount);
        Assert.Equal(1, result.DeletedTagCount);
        Assert.Empty(_logs);
        Assert.Empty(_scans);
        Assert.Equal(2, _archive.Count);
        Assert.Equal(GeneratedTagStatus.Cancelled, tag.Status);
    }

    [Fact]
    public async Task DeleteAsync_XoaTd2KhiTd1CungTemConNguyen_DuocVaKhongCancelTem()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(200, "TAG-1", Tester2Stage);
        AddLog(2, "TAG-1", Tester2Stage, scanId: 200);
        var tag = AddTag("TAG-1");

        var result = await _sut.DeleteAsync(Req("tem hỏng", 2), 7, "admin");

        Assert.Equal(0, result.CancelledGeneratedTagCount);
        Assert.Equal(GeneratedTagStatus.Confirmed, tag.Status);
        Assert.Single(_logs);
        Assert.Single(_scans);
    }

    [Fact]
    public async Task DeleteAsync_XoaTd1RoiMoiXoaTd2Truoc_ThuTuDungDuocChapNhan()
    {
        AddScan(100, "TAG-1", Tester1Stage);
        AddLog(1, "TAG-1", Tester1Stage, scanId: 100);
        AddScan(200, "TAG-1", Tester2Stage);
        AddLog(2, "TAG-1", Tester2Stage, scanId: 200);

        await _sut.DeleteAsync(Req("a", 2), 7, "admin");
        await _sut.DeleteAsync(Req("b", 1), 7, "admin");

        Assert.Empty(_logs);
        Assert.Equal(2, _archive.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DeleteAsync_LyDoRong_NemBusinessRuleException(string reason)
    {
        AddLog(1, null, Tester1Stage, TesterTestResult.Ng);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(Req(reason, 1), 7, "admin"));

        Assert.Single(_logs);
        Assert.Empty(_archive);
    }

    [Fact]
    public async Task DeleteAsync_DongKhongTonTai_NemEntityNotFoundVaKhongXoaDongNaoKhac()
    {
        AddLog(1, null, Tester1Stage, TesterTestResult.Ng);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.DeleteAsync(Req("x", 1, 99), 7, "admin"));

        Assert.Single(_logs);
        Assert.Empty(_archive);
    }

    [Fact]
    public async Task DeleteAsync_KhongChonDongNao_NemBusinessRuleException()
        => await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteAsync(Req("x"), 7, "admin"));

    [Fact]
    public async Task DeleteAsync_SoOkNgConLaiGiamDungTheoDongXoa()
    {
        for (var i = 1; i <= 10; i++)
        {
            AddScan(100 + i, $"TAG-{i}", Tester1Stage);
            AddLog(i, $"TAG-{i}", Tester1Stage, scanId: 100 + i);
        }

        AddLog(11, null, Tester1Stage, TesterTestResult.Ng);
        AddLog(12, null, Tester1Stage, TesterTestResult.Ng);

        await _sut.DeleteAsync(Req("x", 3), 7, "admin");
        Assert.Equal(9, _logs.Count(l => l.Result == TesterTestResult.Ok));
        Assert.Equal(2, _logs.Count(l => l.Result == TesterTestResult.Ng));

        await _sut.DeleteAsync(Req("y", 11), 7, "admin");
        Assert.Equal(1, _logs.Count(l => l.Result == TesterTestResult.Ng));
        Assert.Equal(12, _counters.Single().LastSequence);
    }

    [Fact]
    public async Task GetPagedAsync_LocTheoLotTemNguoiXoa_MoiNhatTruoc()
    {
        var t = new DateTime(2026, 12, 21, 9, 0, 0);
        _archive.Add(new TesterLogDeletion { Id = 1, Lot = "LOT01", Model = "M", TagCode = "TAG-1", DeletedByUserName = "admin", DeletedAtUtc = t, StageId = Tester1Stage, WorkStationId = 1 });
        _archive.Add(new TesterLogDeletion { Id = 2, Lot = "LOT01", Model = "M", TagCode = "TAG-2", DeletedByUserName = "admin", DeletedAtUtc = t.AddHours(1), StageId = Tester1Stage, WorkStationId = 1 });
        _archive.Add(new TesterLogDeletion { Id = 3, Lot = "LOT02", Model = "M", TagCode = "TAG-3", DeletedByUserName = "boss", DeletedAtUtc = t.AddHours(2), StageId = Tester1Stage, WorkStationId = 1 });

        var byLot = await _sut.GetPagedAsync(new TesterLogDeletionQuery { Lot = "LOT01" });
        var byTag = await _sut.GetPagedAsync(new TesterLogDeletionQuery { TagCode = "TAG-3" });
        var byUser = await _sut.GetPagedAsync(new TesterLogDeletionQuery { DeletedBy = "bos" });
        var byDate = await _sut.GetPagedAsync(new TesterLogDeletionQuery { FromUtc = t.AddMinutes(30), ToUtc = t.AddHours(1).AddMinutes(30) });

        Assert.Equal(new[] { 2, 1 }, byLot.Items.Select(i => i.Id).ToArray());
        Assert.Equal("Thông điện 1", byLot.Items[0].StageName);
        Assert.Equal("TĐ1-A", byLot.Items[0].WorkStationName);
        Assert.Equal(3, byTag.Items.Single().Id);
        Assert.Equal(3, byUser.Items.Single().Id);
        Assert.Equal(2, byDate.Items.Single().Id);
    }

    [Fact]
    public async Task GetDetailAsync_CoVaKhongCo()
    {
        _archive.Add(new TesterLogDeletion { Id = 5, Lot = "L", Model = "M", LogSnapshotJson = "{\"a\":1}", ScanSnapshotJson = null, StageId = Tester1Stage, WorkStationId = 1 });

        var detail = await _sut.GetDetailAsync(5);

        Assert.Equal("{\"a\":1}", detail.LogSnapshotJson);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetDetailAsync(6));
    }
}
