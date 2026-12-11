using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>US-35 — xác nhận mẫu chuẩn theo (trạm, kế hoạch), hiệu lực sau lần Áp dụng gần nhất.</summary>
public class TesterGoldenServiceTests
{
    private const int StageId = 200;
    private const int WorkStationId = 2;

    private readonly List<WorkStation> _stations = new();
    private readonly List<ProductionPlanStage> _planStages = new();
    private readonly List<ProductionPlan> _plans = new();
    private readonly List<TesterGoldenConfirmation> _confirmations = new();
    private readonly TesterGoldenService _sut;

    public TesterGoldenServiceTests()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<WorkStation>()).Returns(ListRepositoryMock.Create(_stations).Object);
        uow.Setup(u => u.Repository<ProductionPlanStage>()).Returns(ListRepositoryMock.Create(_planStages).Object);
        uow.Setup(u => u.Repository<ProductionPlan>()).Returns(ListRepositoryMock.Create(_plans).Object);
        uow.Setup(u => u.Repository<TesterGoldenConfirmation>()).Returns(ListRepositoryMock.Create(_confirmations).Object);
        _sut = new TesterGoldenService(uow.Object);

        _stations.Add(new WorkStation { Id = WorkStationId, LineId = 2, StageId = StageId, Name = "TĐ1", UseArduino = true, TesterEnabled = true });
        _plans.Add(new ProductionPlan { Id = 5, LineId = 2, Model = "M-100", Revision = "R2", Lot = "L1", Customer = "C" });
        _planStages.Add(new ProductionPlanStage
        {
            Id = 1, ProductionPlanId = 5, StageId = StageId, LineId = 2, PlanStatus = PlanStatus.Running,
            AppliedAtUtc = new DateTime(2026, 12, 11, 8, 0, 0),
        });
    }

    [Fact]
    public async Task GetState_ChuaXacNhan_TraModelRevisionVaChuaCoGm()
    {
        var state = await _sut.GetStateAsync(WorkStationId);

        Assert.True(state.HasRunningPlan);
        Assert.Equal(5, state.ProductionPlanId);
        Assert.Equal("M-100", state.Model);
        Assert.Equal("R2", state.Revision);
        Assert.Null(state.ConfirmedGoldenCrc);
    }

    [Fact]
    public async Task GetState_KhongCoKeHoachRunning_HasRunningPlanFalse()
    {
        _planStages[0].PlanStatus = PlanStatus.Paused;

        Assert.False((await _sut.GetStateAsync(WorkStationId)).HasRunningPlan);
    }

    [Fact]
    public async Task Confirm_LuuBanGhiDayDuVaGetStateTraGm()
    {
        var result = await _sut.ConfirmAsync(WorkStationId, "3a7f", 9, "tt01");

        var saved = Assert.Single(_confirmations);
        Assert.Equal(WorkStationId, saved.WorkStationId);
        Assert.Equal(5, saved.ProductionPlanId);
        Assert.Equal("M-100", saved.Model);
        Assert.Equal("R2", saved.Revision);
        Assert.Equal("3A7F", saved.GoldenCrc);
        Assert.Equal(9, saved.ConfirmedByUserId);
        Assert.Equal("tt01", saved.ConfirmedByUserName);
        Assert.Equal("3A7F", result.ConfirmedGoldenCrc);
        Assert.Equal("3A7F", (await _sut.GetStateAsync(WorkStationId)).ConfirmedGoldenCrc);
        Assert.Equal("tt01", (await _sut.GetStateAsync(WorkStationId)).ConfirmedByUserName);
    }

    [Fact]
    public async Task GetState_XacNhanTruocLanApDungGanNhat_KhongConHieuLuc()
    {
        _confirmations.Add(new TesterGoldenConfirmation
        {
            Id = 1, WorkStationId = WorkStationId, ProductionPlanId = 5, GoldenCrc = "3A7F", ConfirmedByUserName = "tt01",
            ConfirmedAtUtc = new DateTime(2026, 12, 11, 7, 0, 0), // trước AppliedAtUtc 08:00 (áp dụng lại sau Paused)
        });

        Assert.Null((await _sut.GetStateAsync(WorkStationId)).ConfirmedGoldenCrc);
    }

    [Fact]
    public async Task GetState_LayXacNhanMoiNhatSauApDung()
    {
        _confirmations.Add(new TesterGoldenConfirmation { Id = 1, WorkStationId = WorkStationId, ProductionPlanId = 5, GoldenCrc = "3A7F", ConfirmedByUserName = "a", ConfirmedAtUtc = new DateTime(2026, 12, 11, 9, 0, 0) });
        _confirmations.Add(new TesterGoldenConfirmation { Id = 2, WorkStationId = WorkStationId, ProductionPlanId = 5, GoldenCrc = "91C2", ConfirmedByUserName = "b", ConfirmedAtUtc = new DateTime(2026, 12, 11, 10, 0, 0) });

        var state = await _sut.GetStateAsync(WorkStationId);

        Assert.Equal("91C2", state.ConfirmedGoldenCrc);
        Assert.Equal("b", state.ConfirmedByUserName);
    }

    [Fact]
    public async Task GetState_XacNhanCuaTramHoacKeHoachKhac_BoQua()
    {
        _confirmations.Add(new TesterGoldenConfirmation { Id = 1, WorkStationId = 99, ProductionPlanId = 5, GoldenCrc = "3A7F", ConfirmedByUserName = "a", ConfirmedAtUtc = new DateTime(2026, 12, 11, 9, 0, 0) });
        _confirmations.Add(new TesterGoldenConfirmation { Id = 2, WorkStationId = WorkStationId, ProductionPlanId = 6, GoldenCrc = "3A7F", ConfirmedByUserName = "a", ConfirmedAtUtc = new DateTime(2026, 12, 11, 9, 0, 0) });

        Assert.Null((await _sut.GetStateAsync(WorkStationId)).ConfirmedGoldenCrc);
    }

    [Fact]
    public async Task GetState_BanGhiCuKhongCoAppliedAt_XacNhanCoHieuLuc()
    {
        _planStages[0].AppliedAtUtc = null;
        _confirmations.Add(new TesterGoldenConfirmation { Id = 1, WorkStationId = WorkStationId, ProductionPlanId = 5, GoldenCrc = "3A7F", ConfirmedByUserName = "a", ConfirmedAtUtc = new DateTime(2026, 1, 1) });

        Assert.Equal("3A7F", (await _sut.GetStateAsync(WorkStationId)).ConfirmedGoldenCrc);
    }

    [Theory]
    [InlineData("0000")]
    [InlineData("")]
    public async Task Confirm_MayChuaCoMau_BiTuChoi(string gm)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmAsync(WorkStationId, gm, 9, "tt01"));
        Assert.Empty(_confirmations);
    }

    [Fact]
    public async Task Confirm_KhongCoKeHoachRunning_BiTuChoi()
    {
        _planStages[0].PlanStatus = PlanStatus.Paused;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmAsync(WorkStationId, "3A7F", 9, "tt01"));
    }

    [Fact]
    public async Task Confirm_TramKhongCoMay_BiTuChoi()
    {
        _stations[0].UseArduino = false;

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmAsync(WorkStationId, "3A7F", 9, "tt01"));
    }

    [Fact]
    public async Task Confirm_ThieuNguoiXacNhan_BiTuChoi()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ConfirmAsync(WorkStationId, "3A7F", 0, ""));
    }

    [Fact]
    public async Task Confirm_TramKhongTonTai_NemEntityNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.ConfirmAsync(404, "3A7F", 9, "tt01"));
    }
}
