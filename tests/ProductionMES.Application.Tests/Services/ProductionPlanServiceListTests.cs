using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Lots;
using ProductionMES.Application.Services.Lots;
using ProductionMES.Application.Services.ProductionPlans;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.Tests.Services;

/// <summary>
/// US-40 — danh sách tab "Cài đặt kế hoạch" (<see cref="ProductionPlanService.GetAllAsync"/>): ẩn kế hoạch đã
/// kết thúc tại công đoạn của trạm (AC1/AC2), trả trạng thái theo công đoạn (AC5), sắp Running → Paused → mới
/// nhất (AC3), không lọc khi không gửi stageId (AC7).
/// </summary>
public class ProductionPlanServiceListTests
{
    private const int StageId = 10;
    private const int OtherStageId = 20;

    private readonly List<ProductionPlan> _plans = new();
    private readonly List<ProductionPlanStage> _planStages = new();
    private readonly ProductionPlanService _sut;

    public ProductionPlanServiceListTests()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<ProductionPlan>()).Returns(ListRepositoryMock.Create(_plans).Object);
        uow.Setup(u => u.Repository<ProductionPlanStage>()).Returns(ListRepositoryMock.Create(_planStages).Object);

        var lotService = new Mock<ILotService>();
        lotService.Setup(s => s.GetByCodesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, LotDto>());
        _sut = new ProductionPlanService(uow.Object, lotService.Object);
    }

    private void AddPlan(int id, DateTime startTime, PlanStatus? statusAtStage = null, PlanStatus? statusAtOtherStage = null)
    {
        _plans.Add(new ProductionPlan
        {
            Id = id, LineId = 1, Customer = "C", Model = "M", Lot = $"L{id}", Revision = "A",
            PlannedQuantity = 100, TaktTimeSeconds = 30, StartTime = startTime,
        });
        if (statusAtStage is { } s)
        {
            _planStages.Add(new ProductionPlanStage { Id = id * 10, ProductionPlanId = id, StageId = StageId, LineId = 1, PlanStatus = s });
        }

        if (statusAtOtherStage is { } o)
        {
            _planStages.Add(new ProductionPlanStage { Id = id * 10 + 1, ProductionPlanId = id, StageId = OtherStageId, LineId = 1, PlanStatus = o });
        }
    }

    // AC1 — mặc định ẩn kế hoạch Completed/Cancelled tại công đoạn của trạm.
    [Fact]
    public async Task GetAllAsync_CoStageId_MacDinhAnKeHoachDaKetThucTaiCongDoanTram()
    {
        AddPlan(1, new DateTime(2026, 12, 1), PlanStatus.Running);
        AddPlan(2, new DateTime(2026, 12, 2), PlanStatus.Completed);
        AddPlan(3, new DateTime(2026, 12, 3), PlanStatus.Cancelled);
        AddPlan(4, new DateTime(2026, 12, 4)); // chưa có bản ghi -> Draft

        var result = await _sut.GetAllAsync(StageId);

        Assert.Equal(new[] { 1, 4 }, result.Select(p => p.Id).OrderBy(x => x));
    }

    // AC1 — "kết thúc" xét theo công đoạn của trạm: xong ở công đoạn khác vẫn hiện; xong ở công đoạn trạm thì ẩn dù công đoạn khác còn chạy.
    [Fact]
    public async Task GetAllAsync_KetThucOCongDoanKhac_VanHien_KetThucOCongDoanTram_An()
    {
        AddPlan(1, new DateTime(2026, 12, 1), statusAtStage: PlanStatus.Running, statusAtOtherStage: PlanStatus.Completed);
        AddPlan(2, new DateTime(2026, 12, 2), statusAtStage: PlanStatus.Completed, statusAtOtherStage: PlanStatus.Running);

        var result = await _sut.GetAllAsync(StageId);

        Assert.Equal(1, Assert.Single(result).Id);
    }

    // AC2 — includeClosed = true hiện lại đầy đủ.
    [Fact]
    public async Task GetAllAsync_IncludeClosedTrue_HienCaKeHoachDaKetThuc()
    {
        AddPlan(1, new DateTime(2026, 12, 1), PlanStatus.Completed);
        AddPlan(2, new DateTime(2026, 12, 2), PlanStatus.Cancelled);

        var result = await _sut.GetAllAsync(StageId, includeClosed: true);

        Assert.Equal(2, result.Count);
    }

    // AC3 — Running trước, Paused sau, còn lại mới nhất trước; cùng StartTime thì Id lớn trước.
    [Fact]
    public async Task GetAllAsync_SapXep_RunningPausedGhimDau_ConLaiMoiNhatTruoc()
    {
        AddPlan(1, new DateTime(2026, 12, 1), PlanStatus.Draft);
        AddPlan(2, new DateTime(2026, 12, 5), PlanStatus.Draft);
        AddPlan(3, new DateTime(2026, 11, 1), PlanStatus.Paused);
        AddPlan(4, new DateTime(2026, 10, 1), PlanStatus.Running);
        AddPlan(5, new DateTime(2026, 12, 5)); // cùng StartTime với Id 2, Draft ngầm

        var result = await _sut.GetAllAsync(StageId);

        Assert.Equal(new[] { 4, 3, 5, 2, 1 }, result.Select(p => p.Id));
    }

    // AC5 — DTO mang trạng thái tại công đoạn được hỏi; chưa có bản ghi = Draft.
    [Fact]
    public async Task GetAllAsync_TraTrangThaiTheoCongDoanTram()
    {
        AddPlan(1, new DateTime(2026, 12, 1), statusAtStage: PlanStatus.Paused, statusAtOtherStage: PlanStatus.Running);
        AddPlan(2, new DateTime(2026, 12, 2));

        var result = await _sut.GetAllAsync(StageId);

        Assert.Equal(PlanStatus.Paused, result.Single(p => p.Id == 1).PlanStatus);
        Assert.Equal(PlanStatus.Draft, result.Single(p => p.Id == 2).PlanStatus);
    }

    // AC7 — không gửi stageId: không lọc, PlanStatus = null, sắp mới nhất trước.
    [Fact]
    public async Task GetAllAsync_KhongCoStageId_KhongLocVaKhongCoTrangThai()
    {
        AddPlan(1, new DateTime(2026, 12, 1), PlanStatus.Completed);
        AddPlan(2, new DateTime(2026, 12, 2), PlanStatus.Running);

        var result = await _sut.GetAllAsync();

        Assert.Equal(new[] { 2, 1 }, result.Select(p => p.Id));
        Assert.All(result, p => Assert.Null(p.PlanStatus));
    }
}
