using System.Linq.Expressions;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Storage;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.QrLabels;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>Unit test TesterLabelService (US-29): cấp tem, idempotent, tem chờ dán, in lại, hủy, in tay, xác nhận.</summary>
public class TesterLabelServiceTests
{
    private static readonly DateTime Now = new(2026, 3, 3, 1, 40, 0);

    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly Mock<ILotTagSequenceGenerator> _sequenceMock = new();
    private readonly Mock<IQrLabelConfigService> _configMock = new();
    private readonly Mock<ITesterLabelTemplateStorage> _storageMock = new();
    private readonly Mock<IPackingLabelGenerator> _generatorMock = new();

    private readonly List<GeneratedTag> _tags = new();
    private readonly List<TesterEventLog> _events = new();
    private readonly List<int> _sequencesIssuedFor = new();
    private readonly WorkStation _station = new() { Id = 7, Name = "SELIM1-TEST", LineId = 1, StageId = 10, UseArduino = true, TesterEnabled = true };
    private readonly ProductionPlan _plan = new() { Id = 3, LineId = 1, Model = "DA96-01506C", Lot = "LOT-A", Revision = "B", TaktTimeSeconds = 38 };
    private readonly ProductionPlanStage _planStage = new() { Id = 1, ProductionPlanId = 3, LineId = 1, StageId = 10, PlanStatus = PlanStatus.Running, TesterLabelTemplateId = 5 };
    private int _nextSequence = 131;
    private int _nextTagId = 1;
    private readonly TesterLabelService _sut;

    public TesterLabelServiceTests()
    {
        SetupRepository(new List<WorkStation> { _station });
        SetupRepository(new List<ProductionPlan> { _plan });
        SetupRepository(new List<ProductionPlanStage> { _planStage });
        SetupRepository(new List<QrLabelLineCode> { new() { LineId = 1, Code = "LPF" } });
        SetupRepository(new List<QrLabelEquipmentCode> { new() { WorkStationId = 7, Code = "1130" } });
        SetupRepository(_events);
        // US-46: kế hoạch đã có lượt OK nên không còn phải làm hàng mẫu (luồng hàng mẫu test ở FirstArticleServiceTests).
        SetupRepository(new List<FirstArticle>());
        SetupRepository(new List<Scan> { new() { Id = 1, ProductionPlanId = 3, StageId = 10, Result = ScanResult.Ok } });
        SetupRepository(_tags, assignId: t => t.Id = _nextTagId++);

        _unitOfWorkMock
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task<GeneratedTag>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<GeneratedTag>> action, CancellationToken _) => action());
        _sequenceMock.Setup(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _nextSequence++);
        _configMock.Setup(c => c.GetEffectiveSettingsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new QrLabelSettings());

        _sut = new TesterLabelService(
            _unitOfWorkMock.Object, _sequenceMock.Object, _configMock.Object, _storageMock.Object, _generatorMock.Object, () => Now);
    }

    private void SetupRepository<T>(List<T> store, Action<T>? assignId = null) where T : class
    {
        var mock = new Mock<IRepository<T>>();
        mock.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<T, bool>> p, CancellationToken _) => store.Where(p.Compile()).ToList());
        mock.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => store.ToList());
        mock.Setup(r => r.GetByIdAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((object id, CancellationToken _) =>
                store.FirstOrDefault(e => (int)typeof(T).GetProperty("Id")!.GetValue(e)! == (int)id));
        mock.Setup(r => r.AddAsync(It.IsAny<T>(), It.IsAny<CancellationToken>()))
            .Callback((T e, CancellationToken _) => { assignId?.Invoke(e); store.Add(e); })
            .Returns(Task.CompletedTask);
        _unitOfWorkMock.Setup(u => u.Repository<T>()).Returns(mock.Object);
    }

    private static IssueTesterLabelRequest Request(int seq = 1, string boot = "AABBCCDD", DateTime? started = null) => new()
    {
        WorkStationId = 7,
        TesterBootId = boot,
        TesterSeq = seq,
        TestStartedAt = started ?? new DateTime(2026, 3, 3, 1, 33, 45),
        TestEndedAt = new DateTime(2026, 3, 3, 1, 34, 23),
    };

    // AC10: OK -> cấp tem Chờ dán, mã đúng cấu trúc, số thứ tự theo Lot.
    [Fact]
    public async Task IssueAsync_MayBaoOk_CapTemChoDanDungMa()
    {
        var dto = await _sut.IssueAsync(7, Request());

        Assert.Equal("LQDA9601506CSK86L330131QRINLPF113001/20260303013345/20260303013423/A165-00001-00005-00001/0000000000/", dto.TagCode);
        Assert.Equal(GeneratedTagStatus.Pending, dto.Status);
        Assert.Equal("0131", dto.SequenceDisplay);
        Assert.False(dto.IsReused);
        Assert.False(dto.TestStartEstimated);
        Assert.Equal(0, dto.PrintCount);
        var tag = Assert.Single(_tags);
        Assert.Equal(5, tag.TemplateId);
        Assert.Equal("LOT-A", tag.Lot);
        _sequenceMock.Verify(s => s.NextAsync("LOT-A", It.IsAny<CancellationToken>()), Times.Once);
    }

    // AC10: gọi lại cùng (BootId, Seq) -> đúng mã cũ, KHÔNG cấp số mới.
    [Fact]
    public async Task IssueAsync_TramLan2_NemBusinessRuleKhongCapTem()
    {
        _station.TesterRound = TesterRound.Second;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueAsync(7, Request()));

        Assert.Empty(_tags);
    }

    [Fact]
    public async Task IssueAsync_GoiLaiCungBootVaSeq_TraDungMaCuKhongCapSoMoi()
    {
        var first = await _sut.IssueAsync(7, Request(seq: 1));
        var second = await _sut.IssueAsync(7, Request(seq: 1));

        Assert.Equal(first.TagCode, second.TagCode);
        Assert.Equal(first.Id, second.Id);
        Assert.Single(_tags);
        _sequenceMock.Verify(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // AC5: không bắt được TESTING -> bắt đầu = kết thúc - takt (38 giây), đánh dấu estimated.
    [Fact]
    public async Task IssueAsync_KhongCoThoiGianBatDau_TinhTheoTaktTime()
    {
        var request = Request();
        request.TestStartedAt = null;

        var dto = await _sut.IssueAsync(7, request);

        Assert.True(dto.TestStartEstimated);
        Assert.Equal(new DateTime(2026, 3, 3, 1, 33, 45), dto.TestStartedAt);
        Assert.Contains("/20260303013345/20260303013423/", dto.TagCode);
    }

    // AC14: còn tem chờ dán -> KHÔNG cấp số mới, gắn sang (Boot, Seq) mới, giữ nguyên mã + thời gian.
    [Fact]
    public async Task IssueAsync_ConTemChoDan_DungLaiKhongBoSo()
    {
        var first = await _sut.IssueAsync(7, Request(seq: 1));

        var second = await _sut.IssueAsync(7, Request(seq: 2, boot: "11223344"));

        Assert.True(second.IsReused);
        Assert.Equal(first.TagCode, second.TagCode);
        Assert.Single(_tags);
        Assert.Equal(2, _tags[0].TesterSeq);
        Assert.Equal("11223344", _tags[0].TesterBootId);
        _sequenceMock.Verify(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // AC7: thiếu Mã Line / Số hiệu thiết bị -> lỗi rõ ràng, không cấp số.
    [Fact]
    public async Task IssueAsync_ThieuSoHieuThietBi_NemLoiRoRangVaKhongCapSo()
    {
        SetupRepository(new List<QrLabelEquipmentCode>());

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueAsync(7, Request()));

        Assert.Contains("Chưa cấu hình Mã Line / Số hiệu thiết bị cho trạm SELIM1-TEST", ex.Message);
        _sequenceMock.Verify(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // US-32 AC5/AC6: tem lưu snapshot Revision của kế hoạch; mã QR KHÔNG chứa Revision (giữ nguyên như trước).
    [Fact]
    public async Task IssueAsync_KeHoachCoRevision_LuuSnapshotRevisionVaQrKhongDoi()
    {
        var dto = await _sut.IssueAsync(7, Request());

        var tag = Assert.Single(_tags);
        Assert.Equal("B", tag.Revision);
        Assert.Equal("LQDA9601506CSK86L330131QRINLPF113001/20260303013345/20260303013423/A165-00001-00005-00001/0000000000/", dto.TagCode);
        Assert.Equal("DA9601506CB", TesterTagCodeBuilder.ToLabelModelText(tag.Model, tag.Revision));
    }

    // US-32 AC3: kế hoạch cũ còn trống Revision -> không cấp tem, không bỏ số.
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task IssueAsync_KeHoachChuaCoRevision_NemBusinessRuleExceptionVaKhongCapSo(string? revision)
    {
        _plan.Revision = revision;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueAsync(7, Request()));

        Assert.Contains("chưa có Revision", ex.Message);
        Assert.Empty(_tags);
        _sequenceMock.Verify(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // AC9: chưa chọn template -> không cấp tem.
    [Fact]
    public async Task IssueAsync_ChuaChonTemplate_NemBusinessRuleException()
    {
        _planStage.TesterLabelTemplateId = null;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueAsync(7, Request()));
        Assert.Empty(_tags);
    }

    [Fact]
    public async Task IssueAsync_TramKhongCoMay_NemBusinessRuleException()
    {
        _station.UseArduino = false;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueAsync(7, Request()));
    }

    // AC13 (đổi 06/11/2026): mọi lần in lại cần người duyệt, kể cả lần thứ 1; mọi lần tăng PrintCount + ghi log người duyệt.
    [Fact]
    public async Task ReprintAsync_MoiLanCanTruongDuyet()
    {
        var label = await _sut.IssueAsync(7, Request());
        await _sut.RegisterPrintedAsync(7, label.Id);
        Assert.Equal(1, _tags[0].PrintCount);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ReprintAsync(7, label.Id, approvedByUserName: null));
        Assert.Equal(1, _tags[0].PrintCount);

        var first = await _sut.ReprintAsync(7, label.Id, approvedByUserName: "to.truong");
        Assert.Equal(2, first.PrintCount);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ReprintAsync(7, label.Id, approvedByUserName: " "));
        Assert.Equal(2, _tags[0].PrintCount);

        var second = await _sut.ReprintAsync(7, label.Id, approvedByUserName: "to.truong.2");
        Assert.Equal(3, second.PrintCount);
        Assert.Equal(2, _events.Count(e => e.EventType == TesterEventType.LabelReprinted));
        Assert.All(_events.Where(e => e.EventType == TesterEventType.LabelReprinted), e => Assert.False(string.IsNullOrEmpty(e.ApprovedByUserName)));
    }

    // AC11: in lỗi (PrintCount = 0) rồi "In lại" -> vẫn là lần in đầu, không tính lượt in lại.
    [Fact]
    public async Task ReprintAsync_LanInDauBiLoi_KhongTinhLuotInLai()
    {
        var label = await _sut.IssueAsync(7, Request());

        var dto = await _sut.ReprintAsync(7, label.Id, approvedByUserName: null);

        Assert.Equal(1, dto.PrintCount);
        Assert.DoesNotContain(_events, e => e.EventType == TesterEventType.LabelReprinted);
        Assert.Contains(_events, e => e.EventType == TesterEventType.LabelPrinted);
    }

    // AC16: hủy tem Chờ dán -> Cancelled, số bị bỏ trống, ghi log người hủy + lý do; tem mới sau đó nhận số kế tiếp.
    [Fact]
    public async Task CancelAsync_TemChoDan_ChuyenDaHuyVaSoBiBoTrong()
    {
        var label = await _sut.IssueAsync(7, Request(seq: 1));

        var cancelled = await _sut.CancelAsync(7, label.Id, "Tem hỏng", "to.truong");

        Assert.Equal(GeneratedTagStatus.Cancelled, cancelled.Status);
        Assert.Equal("to.truong", _tags[0].CancelledBy);
        Assert.Equal("Tem hỏng", _tags[0].CancelReason);
        Assert.Contains(_events, e => e.EventType == TesterEventType.LabelCancelled);
        Assert.Null(await _sut.GetPendingAsync(7));

        var next = await _sut.IssueAsync(7, Request(seq: 2));
        Assert.Equal("0132", next.SequenceDisplay);
    }

    [Fact]
    public async Task CancelAsync_ThieuLyDo_NemBusinessRuleException()
    {
        var label = await _sut.IssueAsync(7, Request());

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CancelAsync(7, label.Id, "  ", "to.truong"));
        Assert.Equal(GeneratedTagStatus.Pending, _tags[0].Status);
    }

    // AC12/AC18: quét đúng mã + lưu Scan -> tem Đã xác nhận.
    [Fact]
    public async Task ConfirmByTagCodeAsync_DungMa_ChuyenDaXacNhan()
    {
        var label = await _sut.IssueAsync(7, Request());

        await _sut.ConfirmByTagCodeAsync(7, label.TagCode);

        Assert.Equal(GeneratedTagStatus.Confirmed, _tags[0].Status);
        Assert.Equal(Now, _tags[0].ConfirmedAt);
        Assert.Null(await _sut.GetPendingAsync(7));
    }

    [Fact]
    public async Task ConfirmByTagCodeAsync_MaKhongPhaiTemDaCap_BoQua()
    {
        await _sut.IssueAsync(7, Request());

        await _sut.ConfirmByTagCodeAsync(7, "MA-LA");

        Assert.Equal(GeneratedTagStatus.Pending, _tags[0].Status);
    }

    // AC17: in tay ở Bypass -> cờ In tay + người duyệt, thời gian theo takt, ghi log.
    [Fact]
    public async Task IssueManualAsync_Bypass_CapTemInTayVoiNguoiDuyet()
    {
        _station.TesterEnabled = false;

        var dto = await _sut.IssueManualAsync(7, "to.truong");

        Assert.True(dto.IsManualPrint);
        Assert.True(dto.TestStartEstimated);
        Assert.Equal(Now, dto.TestEndedAt);
        Assert.Equal(Now - TimeSpan.FromSeconds(38), dto.TestStartedAt);
        Assert.Equal("to.truong", _tags[0].ManualPrintApprovedBy);
        Assert.Null(_tags[0].TesterBootId);
        Assert.Contains(_events, e => e.EventType == TesterEventType.LabelManualPrint && e.ApprovedByUserName == "to.truong");
    }

    [Fact]
    public async Task IssueManualAsync_CongTacDangBat_NemBusinessRuleException()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueManualAsync(7, "to.truong"));
    }

    // AC18: có tem chờ dán -> không cấp mã mới.
    [Fact]
    public async Task IssueManualAsync_ConTemChoDan_KhongCapMaMoi()
    {
        _station.TesterEnabled = false;
        await _sut.IssueManualAsync(7, "to.truong");

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueManualAsync(7, "to.truong"));

        Assert.Contains("0131", ex.Message);
        Assert.Single(_tags);
    }

    [Fact]
    public async Task IssueManualAsync_ThieuNguoiDuyet_NemBusinessRuleException()
    {
        _station.TesterEnabled = false;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.IssueManualAsync(7, " "));
        Assert.Empty(_tags);
    }

    // Tem của trạm khác không thao tác được.
    [Fact]
    public async Task RegisterPrintedAsync_TemCuaTramKhac_NemEntityNotFoundException()
    {
        var label = await _sut.IssueAsync(7, Request());

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.RegisterPrintedAsync(8, label.Id));
    }

    // ------------------------------------------------------------------ US-45: in lại tem Đã xác nhận

    /// <summary>Tem đã xác nhận do trạm 7 cấp; trạm 8 (không có máy thông điện) là trạm in lại.</summary>
    private async Task<GeneratedTag> ArrangeConfirmedTagAsync(TesterLabelTemplateType templateType = TesterLabelTemplateType.Designed)
    {
        SetupRepository(new List<WorkStation> { _station, new() { Id = 8, Name = "SELIM1-PACKING", LineId = 1, StageId = 20 } });
        SetupRepository(new List<TesterLabelTemplate> { new() { Id = 5, TemplateType = templateType, LabelWidthMm = 70, LabelHeightMm = 15, LayoutJson = "{\"elements\":[]}" } });
        await _sut.IssueAsync(7, Request());
        await _sut.RegisterPrintedAsync(7, _tags[0].Id);
        await _sut.ConfirmByTagCodeAsync(7, _tags[0].TagCode);
        return _tags[0];
    }

    [Fact]
    public async Task FindConfirmedAsync_TramKhacCap_TraThongTinVaLechInCuaTramDangIn()
    {
        var tag = await ArrangeConfirmedTagAsync();
        _configMock.Setup(c => c.GetStationCalibrationAsync(8, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionMES.Application.DTOs.QrLabels.TesterLabelCalibrationDto { WorkStationId = 8, OffsetXMm = 1.5m });

        var found = await _sut.FindConfirmedAsync(8, $" {tag.TagCode}\r");

        Assert.Equal(tag.Id, found.Id);
        Assert.Equal("SELIM1-TEST", found.IssuedWorkStationName);
        Assert.Equal("B", found.Revision);
        Assert.Equal("DA9601506CB", found.PrintSpec.ModelText);
        Assert.Equal(tag.TagCode, found.PrintSpec.TagCode);
        Assert.Equal(70m, found.PrintSpec.LabelWidthMm);
        Assert.Equal(1.5m, found.PrintSpec.OffsetXMm);
    }

    [Theory]
    [InlineData(GeneratedTagStatus.Pending)]
    [InlineData(GeneratedTagStatus.Cancelled)]
    public async Task InLaiTemDaXacNhan_TemChoDanHoacDaHuy_BiTuChoi(GeneratedTagStatus status)
    {
        var tag = await ArrangeConfirmedTagAsync();
        tag.Status = status;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.FindConfirmedAsync(8, tag.TagCode));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RenderConfirmedAsync(tag.Id));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordConfirmedReprintAsync(8, tag.Id, "Mất chữ", "to.truong"));
        Assert.Equal(1, tag.PrintCount);
    }

    [Fact]
    public async Task FindConfirmedAsync_MaKhongCoHoacKhacHoaThuong_NemEntityNotFound()
    {
        var tag = await ArrangeConfirmedTagAsync();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.FindConfirmedAsync(8, "MA-LA"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.FindConfirmedAsync(8, tag.TagCode.ToLowerInvariant()));
    }

    [Fact]
    public async Task RecordConfirmedReprintAsync_TangSoLanInGhiLogTheoTramIn_KhongDoiTrangThai()
    {
        var tag = await ArrangeConfirmedTagAsync();
        var code = tag.TagCode;

        var dto = await _sut.RecordConfirmedReprintAsync(8, tag.Id, " Mất chữ ", "to.truong");

        Assert.Equal(2, dto.PrintCount);
        Assert.Equal(GeneratedTagStatus.Confirmed, tag.Status);
        Assert.Equal(code, tag.TagCode);
        var log = Assert.Single(_events, e => e.EventType == TesterEventType.LabelReprinted);
        Assert.Equal(8, log.WorkStationId);
        Assert.Equal("to.truong", log.ApprovedByUserName);
        Assert.EndsWith("Lý do: Mất chữ", log.Detail);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task RecordConfirmedReprintAsync_ThieuLyDo_BiTuChoi(string reason)
    {
        var tag = await ArrangeConfirmedTagAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordConfirmedReprintAsync(8, tag.Id, reason, "to.truong"));
        Assert.Equal(1, tag.PrintCount);
    }

    [Fact]
    public async Task VerifyConfirmedReprintAsync_CanDuCaMaKhopVaChuRo()
    {
        var tag = await ArrangeConfirmedTagAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.VerifyConfirmedReprintAsync(8, tag.Id, "MA-KHAC", true, "to.truong"));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.VerifyConfirmedReprintAsync(8, tag.Id, tag.TagCode, false, "to.truong"));
        Assert.DoesNotContain(_events, e => e.EventType == TesterEventType.LabelReprintVerified);

        await _sut.VerifyConfirmedReprintAsync(8, tag.Id, tag.TagCode, true, "to.truong");

        Assert.Single(_events, e => e.EventType == TesterEventType.LabelReprintVerified && e.WorkStationId == 8);
    }
}
