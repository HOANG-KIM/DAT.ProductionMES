using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.ProductionPlans;
using ProductionMES.Application.Services.Lots;
using ProductionMES.Application.Services.ProductionPlans;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>
/// US-39 — người vận hành theo cặp (Kế hoạch, Công đoạn): AC1/AC2 (sửa ở công đoạn B không đổi công đoạn A), AC3 (tạo mới),
/// AC9 (409 khi đổi giữa chừng), AC11 (get-or-create Draft), AC12 (công đoạn ngoài Line), AC14 (client cũ thiếu StageId).
/// Dùng kho in-memory (ListRepositoryMock) để kiểm tra đúng dữ liệu cuối cùng của từng cặp.
/// </summary>
public class ProductionPlanServiceOperatorNamesTests
{
    private const int LineId = 1;
    private const int ThongDienStageId = 10; // công đoạn Thông điện
    private const int DongThungStageId = 20; // công đoạn Đóng thùng
    private const int NgoaiLineStageId = 99; // không thuộc trình tự Line

    private readonly List<ProductionPlan> _plans = new();
    private readonly List<ProductionPlanStage> _planStages = new();
    private readonly List<LineStageSequence> _sequence = new();
    private readonly List<Scan> _scans = new();
    private readonly List<Stage> _stages = new();
    private readonly List<ModelTaktTime> _modelTakts = new();
    private readonly ProductionPlanService _sut;

    public ProductionPlanServiceOperatorNamesTests()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<ProductionPlan>()).Returns(ListRepositoryMock.Create(_plans).Object);
        uow.Setup(u => u.Repository<ProductionPlanStage>()).Returns(ListRepositoryMock.Create(_planStages).Object);
        uow.Setup(u => u.Repository<LineStageSequence>()).Returns(ListRepositoryMock.Create(_sequence).Object);
        uow.Setup(u => u.Repository<Scan>()).Returns(ListRepositoryMock.Create(_scans).Object);
        uow.Setup(u => u.Repository<Stage>()).Returns(ListRepositoryMock.Create(_stages).Object);
        uow.Setup(u => u.Repository<ModelTaktTime>()).Returns(ListRepositoryMock.Create(_modelTakts).Object);
        var lines = new List<Line> { new() { Id = LineId, Name = "Line 1", IsActive = true } };
        uow.Setup(u => u.Repository<Line>()).Returns(ListRepositoryMock.Create(lines).Object);

        var lotService = new Mock<ILotService>();
        lotService.Setup(s => s.HasAnyProductionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        lotService.Setup(s => s.GetByCodesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, ProductionMES.Application.DTOs.Lots.LotDto>());
        _sut = new ProductionPlanService(uow.Object, lotService.Object);

        _sequence.Add(new LineStageSequence { Id = 1, LineId = LineId, StageId = ThongDienStageId, SequenceNumber = 1 });
        _sequence.Add(new LineStageSequence { Id = 2, LineId = LineId, StageId = DongThungStageId, SequenceNumber = 2 });
        _stages.Add(new Stage { Id = ThongDienStageId, Name = "Thông điện" });
        _stages.Add(new Stage { Id = DongThungStageId, Name = "Đóng thùng" });
        _plans.Add(new ProductionPlan
        {
            Id = 1, LineId = LineId, Customer = "SELIM", Model = "M1", Lot = "L1", Revision = "A",
            PlannedQuantity = 100, TaktTimeSeconds = 30, StartTime = new DateTime(2026, 12, 14, 7, 0, 0),
        });
        _planStages.Add(new ProductionPlanStage { Id = 1, ProductionPlanId = 1, StageId = ThongDienStageId, LineId = LineId, PlanStatus = PlanStatus.Running, OperatorNames = "XXX" });
        _planStages.Add(new ProductionPlanStage { Id = 2, ProductionPlanId = 1, StageId = DongThungStageId, LineId = LineId, PlanStatus = PlanStatus.Draft, OperatorNames = "XXX" });
    }

    private static UpdateProductionPlanRequest UpdateRequest(int? stageId, string operatorNames, bool confirm = false) => new()
    {
        Customer = "SELIM", Model = "M1", Lot = "L1", Revision = "A",
        PlannedQuantity = 100, TaktTimeSeconds = 30, StartTime = new DateTime(2026, 12, 14, 7, 0, 0),
        StageId = stageId, OperatorNames = operatorNames, Confirm = confirm,
    };

    private static CreateProductionPlanRequest CreateRequest(int? stageId, string operatorNames) => new()
    {
        LineId = LineId, Customer = "SELIM", Model = "M1", Lot = "L2", Revision = "A",
        PlannedQuantity = 100, TaktTimeSeconds = 30, StartTime = new DateTime(2026, 12, 14, 7, 0, 0),
        StageId = stageId, OperatorNames = operatorNames,
    };

    // AC2 — kịch bản nghiệm thu chính (tái hiện lỗi): sửa ở trạm Đóng thùng thành YYY, Thông điện vẫn XXX.
    [Fact]
    public async Task UpdateAsync_SuaNguoiVanHanhTaiDongThung_KhongDoiCongDoanThongDien()
    {
        var result = await _sut.UpdateAsync(1, UpdateRequest(DongThungStageId, "YYY"), updatedByUserName: "tt");

        Assert.Equal("YYY", result.OperatorNames);
        Assert.Equal(DongThungStageId, result.StageId);
        Assert.Equal("YYY", _planStages.Single(x => x.StageId == DongThungStageId).OperatorNames);
        Assert.Equal("XXX", _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames);
    }

    // AC2 — màn Cài đặt kế hoạch đọc đúng giá trị của cặp (P, S) khi gửi stageId.
    [Fact]
    public async Task GetAllAsync_TheoStageId_TraNguoiVanHanhCuaDungCongDoan()
    {
        _planStages.Single(x => x.StageId == DongThungStageId).OperatorNames = "YYY";

        var thongDien = (await _sut.GetAllAsync(ThongDienStageId)).Single();
        var dongThung = (await _sut.GetAllAsync(DongThungStageId)).Single();
        var khongStage = (await _sut.GetAllAsync()).Single();

        Assert.Equal("XXX", thongDien.OperatorNames);
        Assert.Equal("YYY", dongThung.OperatorNames);
        Assert.Equal(string.Empty, khongStage.OperatorNames);
    }

    // AC1/AC11 — cặp chưa có bản ghi thì get-or-create Draft, không đổi công đoạn khác.
    [Fact]
    public async Task UpdateAsync_CapChuaCoBanGhi_TaoBanGhiDraftVaGhiNguoiVanHanh()
    {
        _planStages.Clear();

        await _sut.UpdateAsync(1, UpdateRequest(DongThungStageId, "YYY"), updatedByUserName: "tt");

        var created = Assert.Single(_planStages);
        Assert.Equal(DongThungStageId, created.StageId);
        Assert.Equal(PlanStatus.Draft, created.PlanStatus);
        Assert.Equal(LineId, created.LineId);
        Assert.Equal("YYY", created.OperatorNames);
    }

    // AC9 — cặp Running + đã có scan + đổi tên (đã khai báo trước đó) mà chưa Confirm -> 409 nêu rõ công đoạn.
    [Fact]
    public async Task UpdateAsync_DoiGiuaChungDaCoScan_ChuaConfirm_NemBusinessRuleExceptionNeuRoCongDoan()
    {
        _scans.Add(new Scan { Id = 1, ProductionPlanId = 1, StageId = ThongDienStageId, TagCode = "T1", Result = ScanResult.Ok });

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _sut.UpdateAsync(1, UpdateRequest(ThongDienStageId, "YYY"), updatedByUserName: "tt"));

        Assert.Contains("Thông điện", ex.Message);
        Assert.Contains("'XXX'", ex.Message);
        Assert.Contains("'YYY'", ex.Message);
        Assert.Equal("XXX", _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames); // chưa lưu
    }

    // AC9 — đã Confirm thì lưu.
    [Fact]
    public async Task UpdateAsync_DoiGiuaChungDaCoScan_DaConfirm_LuuThanhCong()
    {
        _scans.Add(new Scan { Id = 1, ProductionPlanId = 1, StageId = ThongDienStageId, TagCode = "T1", Result = ScanResult.Ok });

        await _sut.UpdateAsync(1, UpdateRequest(ThongDienStageId, "YYY", confirm: true), updatedByUserName: "tt");

        Assert.Equal("YYY", _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames);
    }

    // AC9 — chưa có scan ở công đoạn đó (dù Running): sửa tự do. Scan của công đoạn KHÁC không tính.
    [Fact]
    public async Task UpdateAsync_RunningNhungChuaCoScanTaiCongDoanNay_SuaTuDoKhongCanConfirm()
    {
        _scans.Add(new Scan { Id = 1, ProductionPlanId = 1, StageId = DongThungStageId, TagCode = "T1", Result = ScanResult.Ok });

        await _sut.UpdateAsync(1, UpdateRequest(ThongDienStageId, "YYY"), updatedByUserName: "tt");

        Assert.Equal("YYY", _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames);
    }

    // AC9 — Draft đã có scan lịch sử/Completed: sửa tự do; Lần đầu khai báo (cũ rỗng): không cần xác nhận.
    [Fact]
    public async Task UpdateAsync_LanDauKhaiBaoGiaTriCuRong_KhongCanConfirmDuDaCoScan()
    {
        _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames = string.Empty;
        _scans.Add(new Scan { Id = 1, ProductionPlanId = 1, StageId = ThongDienStageId, TagCode = "T1", Result = ScanResult.Ok });

        await _sut.UpdateAsync(1, UpdateRequest(ThongDienStageId, "YYY"), updatedByUserName: "tt");

        Assert.Equal("YYY", _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames);
    }

    [Fact]
    public async Task UpdateAsync_TenSauKhiTrimKhongDoi_KhongCanConfirm()
    {
        _scans.Add(new Scan { Id = 1, ProductionPlanId = 1, StageId = ThongDienStageId, TagCode = "T1", Result = ScanResult.Ok });

        await _sut.UpdateAsync(1, UpdateRequest(ThongDienStageId, "  XXX  "), updatedByUserName: "tt");

        Assert.Equal("XXX", _planStages.Single(x => x.StageId == ThongDienStageId).OperatorNames);
    }

    // AC14 — client cũ (không StageId) gửi OperatorNames không rỗng -> từ chối "Cập nhật phần mềm trạm", không ghi gì.
    [Fact]
    public async Task UpdateAsync_ThieuStageIdMaCoNguoiVanHanh_TuChoiYeuCauCapNhatPhanMemTram()
    {
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _sut.UpdateAsync(1, UpdateRequest(stageId: null, "YYY"), updatedByUserName: "tt"));

        Assert.Contains("Cập nhật phần mềm trạm", ex.Message);
        Assert.All(_planStages, x => Assert.Equal("XXX", x.OperatorNames));
    }

    // AC12/AC3 — công đoạn không thuộc trình tự Line: có tên -> từ chối; tên rỗng -> vẫn lưu kế hoạch, không ghi gì.
    [Fact]
    public async Task UpdateAsync_CongDoanNgoaiLineCoTen_TuChoi()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.UpdateAsync(1, UpdateRequest(NgoaiLineStageId, "YYY"), updatedByUserName: "tt"));
    }

    [Fact]
    public async Task UpdateAsync_CongDoanNgoaiLineTenRong_VanLuuKeHoachKhongGhiNguoiVanHanh()
    {
        var result = await _sut.UpdateAsync(1, UpdateRequest(NgoaiLineStageId, ""), updatedByUserName: "tt");

        Assert.Equal(2, _planStages.Count);
        Assert.All(_planStages, x => Assert.Equal("XXX", x.OperatorNames));
        Assert.Equal(string.Empty, result.OperatorNames);
    }

    // AC3 — công đoạn thuộc Line mà tên rỗng: bắt buộc.
    [Fact]
    public async Task UpdateAsync_CongDoanThuocLineMaTenRong_TuChoi()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(
            () => _sut.UpdateAsync(1, UpdateRequest(ThongDienStageId, "   "), updatedByUserName: "tt"));
    }

    // AC3 — tạo kế hoạch mới: chỉ ghi cho cặp (kế hoạch mới, công đoạn của trạm); công đoạn khác của kế hoạch mới để rỗng/không có bản ghi.
    [Fact]
    public async Task CreateAsync_NguoiVanHanhChiGhiChoCongDoanCuaTram()
    {
        var result = await _sut.CreateAsync(CreateRequest(DongThungStageId, "  YYY  "), updatedByUserName: "tt");

        var newPlanStages = _planStages.Where(x => x.ProductionPlanId == result.Id).ToList();
        var item = Assert.Single(newPlanStages);
        Assert.Equal(DongThungStageId, item.StageId);
        Assert.Equal("YYY", item.OperatorNames);
        Assert.Equal(PlanStatus.Draft, item.PlanStatus);
        Assert.Equal("YYY", result.OperatorNames);
        // Kế hoạch cũ không bị ảnh hưởng.
        Assert.Equal("XXX", _planStages.Single(x => x.ProductionPlanId == 1 && x.StageId == ThongDienStageId).OperatorNames);
    }

    [Fact]
    public async Task CreateAsync_ThieuStageIdMaCoNguoiVanHanh_TuChoiVaKhongTaoKeHoach()
    {
        var before = _plans.Count;

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _sut.CreateAsync(CreateRequest(stageId: null, "YYY"), updatedByUserName: "tt"));

        Assert.Contains("Cập nhật phần mềm trạm", ex.Message);
        Assert.Equal(before, _plans.Count);
    }

    [Fact]
    public async Task CreateAsync_CongDoanThuocLineMaTenRong_TuChoiVaKhongTaoKeHoach()
    {
        var before = _plans.Count;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateAsync(CreateRequest(DongThungStageId, ""), updatedByUserName: "tt"));

        Assert.Equal(before, _plans.Count);
    }

    [Fact]
    public async Task CreateAsync_CongDoanNgoaiLineTenRong_TaoKeHoachKhongCoBanGhiCongDoan()
    {
        var result = await _sut.CreateAsync(CreateRequest(NgoaiLineStageId, ""), updatedByUserName: "tt");

        Assert.Contains(_plans, p => p.Id == result.Id);
        Assert.DoesNotContain(_planStages, x => x.ProductionPlanId == result.Id);
    }
}
