using System.Buffers.Binary;
using System.Linq.Expressions;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Abstractions.Storage;
using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.QrLabels;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>Unit test US-31: template tem thiết kế (validate, lịch sử sửa), chỉnh lệch theo trạm, print-spec, tuỳ chọn QR tem thông điện.</summary>
public class TesterLabelDesignTests
{
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly Mock<ITesterLabelTemplateStorage> _storageMock = new();
    private readonly List<TesterLabelTemplate> _templates = new();
    private readonly List<TesterLabelTemplateRevision> _revisions = new();
    private readonly List<TesterLabelStationCalibration> _calibrations = new();
    private readonly List<TesterLabelCalibrationLog> _calibrationLogs = new();
    private readonly List<WorkStation> _stations = new()
    {
        new() { Id = 7, Name = "SELIM1-TEST", LineId = 1, StageId = 10, UseArduino = true },
        new() { Id = 8, Name = "OTHER", LineId = 1, StageId = 11, UseArduino = false },
    };
    private readonly List<ProductionPlanStage> _planStages = new();
    private int _nextId = 1;
    private readonly QrLabelConfigService _sut;

    public TesterLabelDesignTests()
    {
        Setup(_templates, t => t.Id = _nextId++);
        Setup(_revisions, r => r.Id = _nextId++);
        Setup(_calibrations, c => c.Id = _nextId++);
        Setup(_calibrationLogs, l => l.Id = _nextId++);
        Setup(_stations);
        Setup(_planStages);
        Setup(new List<Line>());
        Setup(new List<QrLabelSettings>());
        Setup(new List<QrLabelLineCode>());
        Setup(new List<QrLabelEquipmentCode>());
        Setup(new List<GeneratedTag>());
        _sut = new QrLabelConfigService(_unitOfWorkMock.Object, _storageMock.Object);
    }

    private void Setup<T>(List<T> store, Action<T>? assignId = null) where T : class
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

    private static SaveDesignedTesterLabelTemplateRequest ValidRequest(string name = "SELIM 70x15") => new()
    {
        Name = name,
        LabelWidthMm = 70m,
        LabelHeightMm = 15m,
        Layout = TesterLabelLayoutHelper.CreateDefault(),
    };

    private static TesterLabelElementDto Element(SaveDesignedTesterLabelTemplateRequest request, TesterLabelElementKind kind)
        => request.Layout.Elements.Single(e => e.Kind == kind);

    // AC2: tạo template Thiết kế hợp lệ -> lưu loại Designed, khổ tem, bố cục 3 phần tử, ghi lịch sử "Create".
    [Fact]
    public async Task CreateDesignedTemplateAsync_HopLe_LuuLoaiThietKeVaGhiLichSu()
    {
        var dto = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "to.truong");

        Assert.Equal(TesterLabelTemplateType.Designed, dto.TemplateType);
        Assert.Equal(70m, dto.LabelWidthMm);
        Assert.Equal(3, dto.Layout!.Elements.Count);
        Assert.Equal("SELIM ELEC.", dto.Layout.Elements.Single(e => e.Kind == TesterLabelElementKind.StaticText).Text);
        var revision = Assert.Single(_revisions);
        Assert.Equal("Create", revision.Action);
        Assert.Null(revision.BeforeJson);
        Assert.Equal("to.truong", revision.ChangedByUserName);
        Assert.Contains("SELIM 70x15", revision.AfterJson);
    }

    // AC3: mỗi lần sửa ghi người, thời điểm, bố cục trước và sau.
    [Fact]
    public async Task UpdateDesignedTemplateAsync_SuaViTriQr_GhiLichSuTruocVaSau()
    {
        var created = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "admin");
        var request = ValidRequest();
        Element(request, TesterLabelElementKind.QrCode).XMm = 50m;

        await _sut.UpdateDesignedTemplateAsync(created.Id, request, "to.truong");

        var revisions = await _sut.GetTemplateRevisionsAsync(created.Id);
        Assert.Equal(2, revisions.Count);
        var latest = revisions[0];
        Assert.Equal("Update", latest.Action);
        Assert.Equal("to.truong", latest.ChangedByUserName);
        Assert.Contains("\"xMm\":44", latest.BeforeJson);
        Assert.Contains("\"xMm\":50", latest.AfterJson);
    }

    [Fact]
    public async Task UpdateDesignedTemplateAsync_NgungDung_DatIsActiveFalse()
    {
        var created = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "admin");
        var request = ValidRequest();
        request.IsActive = false;

        var dto = await _sut.UpdateDesignedTemplateAsync(created.Id, request, "admin");

        Assert.False(dto.IsActive);
        Assert.Empty(await _sut.GetTemplatesAsync(includeInactive: false));
    }

    [Fact]
    public async Task DuplicateDesignedTemplateAsync_NhanBan_CungBoCucTenMoi()
    {
        var created = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "admin");

        var copy = await _sut.DuplicateDesignedTemplateAsync(created.Id, "Bản sao", "admin");

        Assert.NotEqual(created.Id, copy.Id);
        Assert.Equal("Bản sao", copy.Name);
        Assert.Equal(created.Layout!.Elements.Count, copy.Layout!.Elements.Count);
        Assert.Equal(2, _templates.Count);
    }

    // AC3: template đang dùng ở N trạm (chỉ tính kế hoạch Running).
    [Fact]
    public async Task GetTemplatesAsync_DemSoTramDangDungTemplate()
    {
        var created = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "admin");
        _planStages.Add(new ProductionPlanStage { LineId = 1, StageId = 10, PlanStatus = PlanStatus.Running, TesterLabelTemplateId = created.Id });
        _planStages.Add(new ProductionPlanStage { LineId = 2, StageId = 10, PlanStatus = PlanStatus.Paused, TesterLabelTemplateId = created.Id });

        var templates = await _sut.GetTemplatesAsync(includeInactive: true);

        Assert.Equal(1, templates.Single().InUseStationCount);
    }

    [Fact]
    public async Task UpdateTemplateAsync_TemplateThietKe_BiTuChoi()
    {
        var created = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "admin");

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.UpdateTemplateAsync(created.Id, new UpdateTesterLabelTemplateRequest { Name = "x", IsActive = true }, "admin"));
    }

    // ---- Validate bố cục ----

    [Fact]
    public void Validate_BoCucMacDinh_HopLe()
        => TesterLabelLayoutHelper.Validate("A", 70m, 15m, TesterLabelLayoutHelper.CreateDefault());

    [Fact]
    public void Validate_ThieuMotThongSo_NemLoi()
    {
        var layout = TesterLabelLayoutHelper.CreateDefault();
        layout.Elements = layout.Elements.Where(e => e.Kind != TesterLabelElementKind.Model).ToList();

        var ex = Assert.Throws<BusinessRuleException>(() => TesterLabelLayoutHelper.Validate("A", 70m, 15m, layout));
        Assert.Contains("Model", ex.Message);
    }

    [Fact]
    public void Validate_ThemThongSoThuaHaiQr_NemLoi()
    {
        var layout = TesterLabelLayoutHelper.CreateDefault();
        layout.Elements = layout.Elements.Append(layout.Elements.Single(e => e.Kind == TesterLabelElementKind.QrCode)).ToList();

        Assert.Throws<BusinessRuleException>(() => TesterLabelLayoutHelper.Validate("A", 70m, 15m, layout));
    }

    [Theory]
    [InlineData(45)]
    [InlineData(360)]
    [InlineData(-90)]
    public void Validate_GocXoayKhongHopLe_NemLoi(int rotation)
    {
        var layout = TesterLabelLayoutHelper.CreateDefault();
        layout.Elements.Single(e => e.Kind == TesterLabelElementKind.Model).Rotation = rotation;

        Assert.Throws<BusinessRuleException>(() => TesterLabelLayoutHelper.Validate("A", 70m, 15m, layout));
    }

    [Theory]
    [InlineData(0, 15)]
    [InlineData(70, 0)]
    [InlineData(500, 15)]
    public void Validate_KhoTemKhongHopLe_NemLoi(double width, double height)
        => Assert.Throws<BusinessRuleException>(() =>
            TesterLabelLayoutHelper.Validate("A", (decimal)width, (decimal)height, TesterLabelLayoutHelper.CreateDefault()));

    [Fact]
    public void Validate_TenRongHoacQrKhongCoCanh_NemLoi()
    {
        Assert.Throws<BusinessRuleException>(() => TesterLabelLayoutHelper.Validate(" ", 70m, 15m, TesterLabelLayoutHelper.CreateDefault()));

        var layout = TesterLabelLayoutHelper.CreateDefault();
        layout.Elements.Single(e => e.Kind == TesterLabelElementKind.QrCode).SizeMm = null;
        Assert.Throws<BusinessRuleException>(() => TesterLabelLayoutHelper.Validate("A", 70m, 15m, layout));
    }

    [Fact]
    public void LayoutJson_SerializeRoiDeserialize_GiuNguyenGiaTri()
    {
        var layout = TesterLabelLayoutHelper.CreateDefault();
        var round = TesterLabelLayoutHelper.Deserialize(TesterLabelLayoutHelper.Serialize(layout))!;

        Assert.Equal(3, round.Elements.Count);
        Assert.Equal(layout.Elements[2].SizeMm, round.Elements[2].SizeMm);
        Assert.Equal(TesterLabelElementKind.QrCode, round.Elements[2].Kind);
    }

    // ---- Chỉnh lệch theo trạm (AC6) ----

    [Fact]
    public async Task UpdateStationCalibrationAsync_DoiGiaTri_LuuVaGhiLog()
    {
        var dto = await _sut.UpdateStationCalibrationAsync(
            7, new UpdateTesterLabelCalibrationRequest { OffsetXMm = -1.5m, OffsetYMm = 0.25m, Rotate180 = true }, "to.truong");

        Assert.Equal(-1.5m, dto.OffsetXMm);
        Assert.Equal(0.3m, dto.OffsetYMm);
        var log = Assert.Single(_calibrationLogs);
        Assert.Equal("to.truong", log.ChangedByUserName);
        Assert.Equal(0m, log.OldOffsetXMm);
        Assert.Equal(-1.5m, log.NewOffsetXMm);
        Assert.False(log.OldRotate180);
        Assert.True(log.NewRotate180);
    }

    [Fact]
    public async Task UpdateStationCalibrationAsync_GiaTriKhongDoi_KhongGhiLogMoi()
    {
        var request = new UpdateTesterLabelCalibrationRequest { OffsetXMm = 1m, OffsetYMm = 2m, Rotate180 = false };
        await _sut.UpdateStationCalibrationAsync(7, request, "a");
        await _sut.UpdateStationCalibrationAsync(7, request, "b");

        Assert.Single(_calibrationLogs);
        Assert.Single(_calibrations);
    }

    [Fact]
    public async Task UpdateStationCalibrationAsync_LanHai_LogGhiGiaTriCuVaMoi()
    {
        await _sut.UpdateStationCalibrationAsync(7, new UpdateTesterLabelCalibrationRequest { OffsetXMm = 1m }, "a");
        await _sut.UpdateStationCalibrationAsync(7, new UpdateTesterLabelCalibrationRequest { OffsetXMm = 2m, Rotate180 = true }, "b");

        Assert.Equal(2, _calibrationLogs.Count);
        Assert.Equal(1m, _calibrationLogs[1].OldOffsetXMm);
        Assert.Equal(2m, _calibrationLogs[1].NewOffsetXMm);
        Assert.Single(_calibrations);
    }

    [Fact]
    public async Task UpdateStationCalibrationAsync_TramKhongCoMayHoacLechQuaLon_NemLoi()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.UpdateStationCalibrationAsync(8, new UpdateTesterLabelCalibrationRequest(), "a"));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.UpdateStationCalibrationAsync(7, new UpdateTesterLabelCalibrationRequest { OffsetXMm = 99m }, "a"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            _sut.UpdateStationCalibrationAsync(999, new UpdateTesterLabelCalibrationRequest(), "a"));
    }

    [Fact]
    public async Task GetConfigAsync_TraVeChinhLechTungTram()
    {
        await _sut.UpdateStationCalibrationAsync(7, new UpdateTesterLabelCalibrationRequest { OffsetXMm = 1.2m, Rotate180 = true }, "a");

        var config = await _sut.GetConfigAsync();

        var station = config.StationCodes.Single(s => s.WorkStationId == 7);
        Assert.Equal(1.2m, station.OffsetXMm);
        Assert.True(station.Rotate180);
        Assert.Equal(0m, config.StationCodes.Single(s => s.WorkStationId == 8).OffsetXMm);
    }

    // ---- Print spec (AC4/AC6) ----

    private TesterLabelService CreateLabelService()
        => new(_unitOfWorkMock.Object, Mock.Of<ILotTagSequenceGenerator>(), _sut, _storageMock.Object, Mock.Of<IPackingLabelGenerator>(), () => DateTime.Now);

    [Fact]
    public async Task GetTestPrintSpecAsync_TemplateThietKe_TraDuLieuMauVaChinhLech_KhongCapSo()
    {
        var created = await _sut.CreateDesignedTemplateAsync(ValidRequest(), "admin");
        _planStages.Add(new ProductionPlanStage { LineId = 1, StageId = 10, PlanStatus = PlanStatus.Running, TesterLabelTemplateId = created.Id });
        await _sut.UpdateStationCalibrationAsync(7, new UpdateTesterLabelCalibrationRequest { OffsetXMm = 0.5m, Rotate180 = true }, "a");
        var sequenceMock = new Mock<ILotTagSequenceGenerator>();
        var service = new TesterLabelService(
            _unitOfWorkMock.Object, sequenceMock.Object, _sut, _storageMock.Object, Mock.Of<IPackingLabelGenerator>(), () => DateTime.Now);

        var spec = await service.GetTestPrintSpecAsync(7);

        Assert.Equal(TesterLabelTemplateType.Designed, spec.TemplateType);
        Assert.True(spec.IsTest);
        Assert.Equal("DA9601506CB", spec.ModelText); // US-32 AC7: Model mẫu + Revision mẫu ghép liền
        Assert.Equal(TesterLabelSamples.QrCode, spec.TagCode);
        Assert.Equal(0.5m, spec.OffsetXMm);
        Assert.True(spec.Rotate180);
        Assert.Equal(3, spec.Layout!.Elements.Count);
        sequenceMock.Verify(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetTestPrintSpecAsync_ChuaCoKeHoachChayHoacTemplateExcel_NemLoi()
    {
        var service = CreateLabelService();
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.GetTestPrintSpecAsync(7));

        _templates.Add(new TesterLabelTemplate { Id = 50, Name = "xlsx", TemplateType = TesterLabelTemplateType.Excel });
        _planStages.Add(new ProductionPlanStage { LineId = 1, StageId = 10, PlanStatus = PlanStatus.Running, TesterLabelTemplateId = 50 });
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.GetTestPrintSpecAsync(7));
    }

    // ---- Tuỳ chọn QR (AC5) ----

    [Fact]
    public void QrImageOptions_TemThongDienKhacTemDongThung()
    {
        Assert.Equal(QRCoder.QRCodeGenerator.ECCLevel.L, QrImageOptions.Tester.Ecc);
        Assert.False(QrImageOptions.Tester.ForceUtf8);
        Assert.False(QrImageOptions.Tester.DrawQuietZones);

        // US-28 không đổi.
        Assert.Equal(QRCoder.QRCodeGenerator.ECCLevel.M, QrImageOptions.Packing.Ecc);
        Assert.True(QrImageOptions.Packing.ForceUtf8);
        Assert.True(QrImageOptions.Packing.DrawQuietZones);
    }

    [Fact]
    public void BuildQrPng_ChuoiMauTemThongDien_PhienBan4KhongVienTrang()
    {
        var png = PackingLabelGenerator.BuildQrPng(TesterLabelSamples.QrCode, QrImageOptions.Tester);

        // 33 ô (phiên bản 4) x 10 px, không viền.
        Assert.Equal(330, PngWidth(png));
    }

    [Fact]
    public void BuildQrPng_CungChuoiVoiCauHinhDongThung_LonHonDoPhienBanCaoVaCoVien()
    {
        var tester = PngWidth(PackingLabelGenerator.BuildQrPng(TesterLabelSamples.QrCode, QrImageOptions.Tester));
        var packing = PngWidth(PackingLabelGenerator.BuildQrPng(TesterLabelSamples.QrCode, QrImageOptions.Packing));

        Assert.True(packing > tester);
    }

    // Station.Wpf (DesignedLabelPrinter) cắt viền 4 ô của QRCoder: ma trận phải là 33 ô dữ liệu + 8 ô viền.
    [Fact]
    public void ModuleMatrix_ChuoiMau_Co33OVa4OVienMoiPhia()
    {
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(TesterLabelSamples.QrCode, QRCoder.QRCodeGenerator.ECCLevel.L, forceUtf8: false);

        Assert.Equal(33 + 8, data.ModuleMatrix.Count);
    }

    private static int PngWidth(byte[] png) => BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
}
