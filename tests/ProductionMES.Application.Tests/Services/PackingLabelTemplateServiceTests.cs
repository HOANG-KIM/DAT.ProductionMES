using System.Linq.Expressions;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.PackingLabelTemplates;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Application.Services.PackingLabelTemplates;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>Unit test US-38: thư viện mẫu tem đóng thùng Thiết kế, ngừng dùng kèm mẫu thay thế, lệch in theo trạm, print-spec.</summary>
public class PackingLabelTemplateServiceTests
{
    private const int PackingStageId = 20;

    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly List<PackingLabelTemplate> _templates = new();
    private readonly List<PackingLabelTemplateRevision> _revisions = new();
    private readonly List<PackingLabelStationCalibration> _calibrations = new();
    private readonly List<PackingLabelCalibrationLog> _calibrationLogs = new();
    private readonly List<PackingModelConfig> _configs = new();
    private readonly List<Stage> _stages = new()
    {
        new() { Id = PackingStageId, Name = "PACKING", IsPackingStage = true },
        new() { Id = 21, Name = "ASSEMBLY", IsPackingStage = false },
    };
    private readonly List<WorkStation> _stations = new()
    {
        new() { Id = 7, Name = "SL1-PACKING", LineId = 1, StageId = PackingStageId },
        new() { Id = 8, Name = "SL1-ASSEMBLY", LineId = 1, StageId = 21 },
    };
    private readonly List<ProductionPlanStage> _planStages = new();
    private readonly List<ProductionPlan> _plans = new();
    private int _nextId = 1;
    private readonly PackingLabelTemplateService _sut;

    public PackingLabelTemplateServiceTests()
    {
        Setup(_templates, t => t.Id = _nextId++);
        Setup(_revisions, r => r.Id = _nextId++);
        Setup(_calibrations, c => c.Id = _nextId++);
        Setup(_calibrationLogs, l => l.Id = _nextId++);
        Setup(_configs, c => c.Id = _nextId++);
        Setup(_stages);
        Setup(_stations);
        Setup(_planStages);
        Setup(_plans);
        Setup(new List<Line> { new() { Id = 1, Name = "SELIM1" } });
        _sut = new PackingLabelTemplateService(_unitOfWorkMock.Object);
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

    private static SavePackingLabelTemplateRequest ValidRequest(string name = "SELIM HQ") => new()
    {
        Name = name,
        LabelWidthMm = 80m,
        LabelHeightMm = 45m,
        Layout = PackingLabelLayoutHelper.CreateSelimHq(),
    };

    private PackingModelConfig AddDesignedModel(string model, int templateId)
    {
        var config = new PackingModelConfig
        {
            Id = _nextId++,
            Model = model,
            ModelNormalized = model.ToUpperInvariant(),
            PackingQuantity = 100,
            PartName = "WIRE",
            LabelTemplateType = PackingLabelTemplateType.Designed,
            PackingLabelTemplateId = templateId,
        };
        _configs.Add(config);
        return config;
    }

    // AC2/AC5: tạo mẫu hợp lệ -> lưu khổ + bố cục đã chuẩn hoá, ghi lịch sử "Create".
    [Fact]
    public async Task CreateAsync_HopLe_LuuMauVaGhiLichSu()
    {
        var dto = await _sut.CreateAsync(ValidRequest(), "to.truong");

        var saved = Assert.Single(_templates);
        Assert.Equal("SELIM HQ", saved.Name);
        Assert.Equal(80m, saved.LabelWidthMm);
        Assert.Equal(dto.Layout.Elements.Count, PackingLabelLayoutHelper.CreateSelimHq().Elements.Count);
        var revision = Assert.Single(_revisions);
        Assert.Equal("Create", revision.Action);
        Assert.Equal("to.truong", revision.ChangedByUserName);
    }

    // AC2: tên mẫu duy nhất, không phân biệt hoa/thường.
    [Fact]
    public async Task CreateAsync_TrungTenKhongPhanBietHoaThuong_NemBusinessRuleException()
    {
        await _sut.CreateAsync(ValidRequest("SELIM HQ"), "admin");

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateAsync(ValidRequest("  selim hq "), "admin"));
    }

    // AC3: phần tử thiếu thuộc tính bắt buộc theo loại -> từ chối.
    [Theory]
    [InlineData(PackingLabelElementKind.Text)]
    [InlineData(PackingLabelElementKind.Line)]
    [InlineData(PackingLabelElementKind.Rectangle)]
    [InlineData(PackingLabelElementKind.QrCode)]
    public async Task CreateAsync_PhanTuThieuThuocTinh_NemBusinessRuleException(PackingLabelElementKind kind)
    {
        var request = ValidRequest();
        request.Layout.Elements = new List<PackingLabelElementDto> { new() { Kind = kind, XMm = 1m, YMm = 1m } };

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateAsync(request, "admin"));
    }

    // AC3: bố cục tự do — được thêm nhiều phần tử cùng loại, thứ tự giữ nguyên (thứ tự vẽ), mm làm tròn 0,1.
    [Fact]
    public async Task CreateAsync_NhieuPhanTuCungLoai_GiuThuTuVaLamTron()
    {
        var request = ValidRequest();
        request.Layout.Elements = new List<PackingLabelElementDto>
        {
            new() { Kind = PackingLabelElementKind.QrCode, XMm = 1.04m, YMm = 2m, SizeMm = 20m },
            new() { Kind = PackingLabelElementKind.Text, XMm = 25m, YMm = 2m, WidthMm = 30m, HeightMm = 5m, Text = "{{Model}}", FontFamily = "Tahoma", FontSizePt = 9m },
            new() { Kind = PackingLabelElementKind.Text, XMm = 25m, YMm = 8m, WidthMm = 30m, HeightMm = 5m, Text = "Lot {{Lot}}", FontFamily = "Tahoma", FontSizePt = 9m },
        };

        var dto = await _sut.CreateAsync(request, "admin");

        Assert.Equal(new[] { PackingLabelElementKind.QrCode, PackingLabelElementKind.Text, PackingLabelElementKind.Text }, dto.Layout.Elements.Select(e => e.Kind));
        Assert.Equal(1.0m, dto.Layout.Elements[0].XMm);
        Assert.Equal(PackingLabelHorizontalAlign.Left, dto.Layout.Elements[1].HorizontalAlign);
    }

    // AC5: sửa mẫu ghi lịch sử trước/sau; danh sách Model đang dùng trả kèm để web hiện xác nhận.
    [Fact]
    public async Task UpdateAsync_GhiLichSuTruocSauVaTraModelDangDung()
    {
        var created = await _sut.CreateAsync(ValidRequest(), "admin");
        AddDesignedModel("DA9601506C", created.Id);
        var request = ValidRequest();
        request.LabelHeightMm = 50m;

        var dto = await _sut.UpdateAsync(created.Id, request, "to.truong");

        Assert.Equal(50m, _templates.Single().LabelHeightMm);
        Assert.Equal(new[] { "DA9601506C" }, dto.InUseModels);
        var revision = _revisions.Single(r => r.Action == "Update");
        Assert.Contains("\"labelHeightMm\":45", revision.BeforeJson);
        Assert.Contains("\"labelHeightMm\":50", revision.AfterJson);
    }

    // AC2: tắt IsActive qua "Sửa" khi còn Model dùng -> từ chối, phải dùng Ngừng dùng để chọn mẫu thay thế.
    [Fact]
    public async Task UpdateAsync_TatMauDangCoModelDung_NemBusinessRuleException()
    {
        var created = await _sut.CreateAsync(ValidRequest(), "admin");
        AddDesignedModel("DA9601506C", created.Id);
        var request = ValidRequest();
        request.IsActive = false;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.UpdateAsync(created.Id, request, "admin"));
    }

    // AC2 (chốt 12/12/2026): ngừng dùng ngay + chuyển các Model sang mẫu thay thế trong cùng thao tác.
    [Fact]
    public async Task DeactivateAsync_CoModelDungVaCoMauThayThe_NgungDungVaChuyenModel()
    {
        var oldTemplate = await _sut.CreateAsync(ValidRequest("CU"), "admin");
        var newTemplate = await _sut.CreateAsync(ValidRequest("MOI"), "admin");
        var a = AddDesignedModel("A", oldTemplate.Id);
        var b = AddDesignedModel("B", oldTemplate.Id);
        var other = AddDesignedModel("C", newTemplate.Id);

        var dto = await _sut.DeactivateAsync(oldTemplate.Id, newTemplate.Id, "admin");

        Assert.False(dto.IsActive);
        Assert.Empty(dto.InUseModels);
        Assert.Equal(newTemplate.Id, a.PackingLabelTemplateId);
        Assert.Equal(newTemplate.Id, b.PackingLabelTemplateId);
        Assert.Equal(newTemplate.Id, other.PackingLabelTemplateId);
        Assert.Contains(_revisions, r => r.TemplateId == oldTemplate.Id && r.Action == "Deactivate");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(5)); // 2 lần/tạo mẫu x2 + 1 lần ngừng dùng
    }

    // AC2: còn Model dùng mà không chọn mẫu thay thế -> từ chối, không đổi gì.
    [Fact]
    public async Task DeactivateAsync_CoModelDungMaKhongChonMauThayThe_NemBusinessRuleException()
    {
        var template = await _sut.CreateAsync(ValidRequest(), "admin");
        AddDesignedModel("A", template.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeactivateAsync(template.Id, null, "admin"));
        Assert.True(_templates.Single().IsActive);
    }

    // AC2: mẫu thay thế đã ngừng dùng hoặc trùng chính nó -> từ chối.
    [Fact]
    public async Task DeactivateAsync_MauThayTheDaNgungHoacTrungChinhNo_NemBusinessRuleException()
    {
        var template = await _sut.CreateAsync(ValidRequest("A"), "admin");
        var inactive = await _sut.CreateAsync(ValidRequest("B"), "admin");
        _templates.Single(t => t.Id == inactive.Id).IsActive = false;
        AddDesignedModel("M", template.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeactivateAsync(template.Id, inactive.Id, "admin"));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeactivateAsync(template.Id, template.Id, "admin"));
    }

    // AC2: không Model nào dùng -> ngừng ngay, không cần mẫu thay thế; mẫu Excel của Model khác không bị tính.
    [Fact]
    public async Task DeactivateAsync_KhongModelNaoDung_NgungNgay()
    {
        var template = await _sut.CreateAsync(ValidRequest(), "admin");
        _configs.Add(new PackingModelConfig { Id = 99, Model = "X", LabelTemplateType = PackingLabelTemplateType.Excel, PackingLabelTemplateId = template.Id });

        var dto = await _sut.DeactivateAsync(template.Id, null, "admin");

        Assert.False(dto.IsActive);
    }

    // AC2: nhân bản -> mẫu mới cùng khổ/bố cục, lịch sử "Duplicate".
    [Fact]
    public async Task DuplicateAsync_TaoMauMoiCungBoCuc()
    {
        var source = await _sut.CreateAsync(ValidRequest(), "admin");

        var copy = await _sut.DuplicateAsync(source.Id, "SELIM HQ (2)", "admin");

        Assert.NotEqual(source.Id, copy.Id);
        Assert.Equal(source.Layout.Elements.Count, copy.Layout.Elements.Count);
        Assert.Contains(_revisions, r => r.TemplateId == copy.Id && r.Action == "Duplicate");
    }

    // AC7: lưu lệch làm tròn 0,1 mm, ghi log cũ -> mới; lưu lại cùng giá trị không ghi thêm log.
    [Fact]
    public async Task UpdateStationCalibrationAsync_LamTronVaGhiLogKhiCoThayDoi()
    {
        var request = new UpdatePackingLabelCalibrationRequest { OffsetXMm = 1.26m, OffsetYMm = -0.84m, Rotate180 = true };

        var dto = await _sut.UpdateStationCalibrationAsync(7, request, "to.truong");
        await _sut.UpdateStationCalibrationAsync(7, request, "to.truong");

        Assert.Equal(1.3m, dto.OffsetXMm);
        Assert.Equal(-0.8m, dto.OffsetYMm);
        var log = Assert.Single(_calibrationLogs);
        Assert.Equal(0m, log.OldOffsetXMm);
        Assert.Equal(1.3m, log.NewOffsetXMm);
        Assert.True(log.NewRotate180);
    }

    // AC7: trạm không thuộc công đoạn Đóng thùng / lệch quá giới hạn -> từ chối.
    [Fact]
    public async Task UpdateStationCalibrationAsync_TramKhongPhaiDongThungHoacLechQuaLon_NemBusinessRuleException()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.UpdateStationCalibrationAsync(8, new UpdatePackingLabelCalibrationRequest(), "admin"));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.UpdateStationCalibrationAsync(7, new UpdatePackingLabelCalibrationRequest { OffsetXMm = 25m }, "admin"));
    }

    // AC7: danh sách lệch chỉ gồm trạm Đóng thùng.
    [Fact]
    public async Task GetCalibrationsAsync_ChiTraTramDongThung()
    {
        var list = await _sut.GetCalibrationsAsync();

        var only = Assert.Single(list);
        Assert.Equal(7, only.WorkStationId);
    }

    // AC6: print-spec thay token trong chữ, giữ nguyên token sai, kèm QR + lệch trạm.
    [Fact]
    public async Task BuildPrintSpecAsync_ThayTokenVaKemLechTram()
    {
        var request = ValidRequest();
        request.Layout.Elements = new List<PackingLabelElementDto>
        {
            new() { Kind = PackingLabelElementKind.Text, XMm = 1m, YMm = 1m, WidthMm = 40m, HeightMm = 5m, Text = "{{PackingQuantity}} EA / W{{Week}} {{Sai}}", FontFamily = "Tahoma", FontSizePt = 9m },
            new() { Kind = PackingLabelElementKind.QrCode, XMm = 50m, YMm = 1m, SizeMm = 20m },
        };
        var template = await _sut.CreateAsync(request, "admin");
        await _sut.UpdateStationCalibrationAsync(7, new UpdatePackingLabelCalibrationRequest { OffsetXMm = 0.5m, Rotate180 = true }, "admin");
        var data = PackingLabelLayoutHelper.SampleData(new DateTime(2026, 12, 12));
        data.PackingQuantity = 37;

        var spec = await _sut.BuildPrintSpecAsync(template.Id, data, 7, isTest: false);

        Assert.Equal(PackingLabelTemplateType.Designed, spec.TemplateType);
        Assert.Equal("37 EA / W50 {{Sai}}", spec.Layout!.Elements[0].Text);
        Assert.Equal(PackingLabelGenerator.BuildQrContent(data), spec.QrContent);
        Assert.Equal(0.5m, spec.OffsetXMm);
        Assert.True(spec.Rotate180);
        Assert.Equal("{{PackingQuantity}} EA / W{{Week}} {{Sai}}", PackingLabelLayoutHelper.Deserialize(_templates.Single().LayoutJson).Elements[0].Text);
    }

    // AC7: In thử không chỉ định mẫu -> dùng mẫu Thiết kế của Model kế hoạch đang chạy tại trạm; Model dùng Excel -> báo lỗi.
    [Fact]
    public async Task GetTestPrintSpecAsync_KhongChiDinhMau_DungMauCuaModelDangChay()
    {
        var template = await _sut.CreateAsync(ValidRequest(), "admin");
        _plans.Add(new ProductionPlan { Id = 500, LineId = 1, Model = "DA9601506C", Lot = "L1" });
        _planStages.Add(new ProductionPlanStage { Id = 1, ProductionPlanId = 500, LineId = 1, StageId = PackingStageId, PlanStatus = PlanStatus.Running });
        var config = AddDesignedModel("DA9601506C", template.Id);

        var spec = await _sut.GetTestPrintSpecAsync(7, null);
        Assert.True(spec.IsTest);
        Assert.Equal("SELIM HQ", spec.TemplateName);

        config.LabelTemplateType = PackingLabelTemplateType.Excel;
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.GetTestPrintSpecAsync(7, null));
    }

    // AC3: token không hợp lệ (kể cả {{QrCode}} — QR là phần tử riêng) được liệt kê để cảnh báo.
    [Fact]
    public void FindInvalidTokens_LietKeTokenSai()
    {
        var layout = new PackingLabelLayoutDto
        {
            Elements = new List<PackingLabelElementDto>
            {
                new() { Kind = PackingLabelElementKind.Text, Text = "{{Model}} {{Quantity}}" },
                new() { Kind = PackingLabelElementKind.Text, Text = "{{QrCode}} {{Quantity}}" },
            },
        };

        Assert.Equal(new[] { "{{Quantity}}", "{{QrCode}}" }, PackingLabelLayoutHelper.FindInvalidTokens(layout));
    }

    // AC2: mẫu SELIM HQ dựng sẵn hợp lệ và nằm gọn trong khổ 80 x 45.
    [Fact]
    public void CreateSelimHq_HopLeVaNamTrongKhoTem()
    {
        var layout = PackingLabelLayoutHelper.CreateSelimHq();

        PackingLabelLayoutHelper.Validate("SELIM HQ", 80m, 45m, layout);
        Assert.Empty(PackingLabelLayoutHelper.FindInvalidTokens(layout));
        foreach (var e in layout.Elements)
        {
            var right = e.XMm + (e.WidthMm ?? (e.Orientation == PackingLabelLineOrientation.Horizontal ? e.LengthMm : 0m) ?? 0m);
            var bottom = e.YMm + (e.HeightMm ?? (e.Orientation == PackingLabelLineOrientation.Vertical ? e.LengthMm : 0m) ?? 0m);
            Assert.InRange(right, 0m, 80m);
            Assert.InRange(bottom, 0m, 45m);
        }
    }
}
