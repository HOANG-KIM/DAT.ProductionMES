using System.Linq.Expressions;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.PackingBoxes;
using ProductionMES.Application.Services.PackingBoxes;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>
/// Unit test cho PackingLabelReprintService, bám theo AC3/AC4/AC5/AC8/AC9/AC10/AC13 của US-42
/// (Documents/backlog/US-42-man-hinh-in-lai-tem-thung-cho-to-truong/README.md) + gợi ý nhập Model/Lot (chốt 21/12/2026).
/// </summary>
public class PackingLabelReprintServiceTests
{
    private const int StageId = 100;
    private const int PackingStationId = 1;
    private const int OtherStationId = 2;

    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly List<ProductionPlan> _plans = new();
    private readonly List<PackingBox> _boxes = new();
    private readonly List<PackingLabelReprintLog> _logs = new();
    private readonly PackingLabelReprintService _sut;

    public PackingLabelReprintServiceTests()
    {
        SetupRepository(_plans);
        SetupRepository(_boxes, b => b.Id);
        SetupRepository(_logs);
        SetupRepository(new List<Line> { new() { Id = 10, Name = "SELIM1" } }, l => l.Id);
        SetupRepository(new List<WorkStation>
        {
            new() { Id = PackingStationId, Name = "SL01-PACKING", LineId = 10, StageId = StageId },
            new() { Id = OtherStationId, Name = "SL02-PACKING", LineId = 10, StageId = StageId },
        }, w => w.Id);
        SetupRepository(new List<ProductionPlanStage>
        {
            new() { Id = 1, ProductionPlanId = 500, StageId = StageId, LineId = 10, PlanStatus = PlanStatus.Completed },
        });

        _plans.AddRange(new[]
        {
            new ProductionPlan { Id = 500, LineId = 10, Model = "ABC-123", Lot = "LOT-A", StartTime = new DateTime(2026, 12, 1) },
            // Cùng (Model, Lot) chạy lại ở kế hoạch khác, khác hoa/thường + khoảng trắng.
            new ProductionPlan { Id = 501, LineId = 10, Model = " abc-123 ", Lot = "lot-a", StartTime = new DateTime(2026, 12, 5) },
            new ProductionPlan { Id = 502, LineId = 10, Model = "ABC-123", Lot = "LOT-B", StartTime = new DateTime(2026, 12, 10) },
            new ProductionPlan { Id = 600, LineId = 10, Model = "XYZ-9", Lot = "LOT-Z", StartTime = new DateTime(2026, 12, 15) },
        });

        _boxes.AddRange(new[]
        {
            Box(1, 500, boxNo: 1, completedAt: new DateTime(2026, 12, 2, 8, 0, 0)),
            Box(2, 501, boxNo: 2, completedAt: new DateTime(2026, 12, 6, 8, 0, 0)),
            Box(3, 501, boxNo: 3, completedAt: null, scanned: 4),
            Box(4, 502, boxNo: 7, completedAt: new DateTime(2026, 12, 11, 8, 0, 0)),
        });

        _sut = new PackingLabelReprintService(_unitOfWorkMock.Object);
    }

    private static PackingBox Box(int id, int planId, int boxNo, DateTime? completedAt, int scanned = 10) => new()
    {
        Id = id,
        ProductionPlanId = planId,
        LineId = 10,
        StageId = StageId,
        WorkStationId = PackingStationId,
        BoxNo = boxNo,
        Status = completedAt is null ? PackingBoxStatus.InProgress : PackingBoxStatus.Completed,
        TargetQuantity = 10,
        ScannedQuantity = scanned,
        ModelSnapshot = "ABC-123",
        PartNameSnapshot = "Sản phẩm A",
        CompletedAtUtc = completedAt,
    };

    private void SetupRepository<T>(List<T> items, Func<T, int>? idOf = null) where T : class
    {
        var repository = new Mock<IRepository<T>>();
        repository.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => items.ToList());
        repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate, CancellationToken _) => items.Where(predicate.Compile()).ToList());
        repository.Setup(r => r.AddAsync(It.IsAny<T>(), It.IsAny<CancellationToken>()))
            .Callback<T, CancellationToken>((item, _) => items.Add(item))
            .Returns(Task.CompletedTask);
        if (idOf is not null)
        {
            repository.Setup(r => r.GetByIdAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((object id, CancellationToken _) => items.FirstOrDefault(i => idOf(i) == (int)id));
        }

        _unitOfWorkMock.Setup(u => u.Repository<T>()).Returns(repository.Object);
    }

    [Fact]
    public async Task GetModelSuggestionsAsync_GopModelTrungKhongPhanBietHoaThuong_KeHoachMoiNhatTruoc()
    {
        var result = await _sut.GetModelSuggestionsAsync(keyword: null);

        Assert.Equal(new[] { "XYZ-9", "ABC-123" }, result);
    }

    [Fact]
    public async Task GetModelSuggestionsAsync_CoTuKhoa_ChiTraModelChuaTuKhoa()
    {
        var result = await _sut.GetModelSuggestionsAsync(" xyz ");

        Assert.Equal(new[] { "XYZ-9" }, result);
    }

    [Fact]
    public async Task GetLotSuggestionsAsync_ChiLotCoThungDongXong_KemKhoangSoThung_LotDongGanNhatTruoc()
    {
        var result = await _sut.GetLotSuggestionsAsync("abc-123");

        Assert.Collection(result,
            lotB =>
            {
                Assert.Equal("LOT-B", lotB.Lot);
                Assert.Equal(7, lotB.MinBoxNo);
                Assert.Equal(7, lotB.MaxBoxNo);
            },
            lotA =>
            {
                // Gộp 2 kế hoạch cùng (Model, Lot); thùng 3 đang đóng dở không tính.
                Assert.Equal(1, lotA.MinBoxNo);
                Assert.Equal(2, lotA.MaxBoxNo);
                Assert.Equal(2, lotA.CompletedBoxCount);
            });
    }

    [Fact]
    public async Task GetLotSuggestionsAsync_ModelKhongCoThungNao_TraRong()
    {
        Assert.Empty(await _sut.GetLotSuggestionsAsync("XYZ-9"));
        Assert.Empty(await _sut.GetLotSuggestionsAsync("  "));
    }

    // AC3/AC4: tìm thấy thùng đã đóng xong (khớp không phân biệt hoa/thường, qua mọi kế hoạch cùng Model + Lot).
    [Fact]
    public async Task FindBoxAsync_ThungDaDongXong_TraThongTinXemTruoc()
    {
        _logs.Add(new PackingLabelReprintLog { PackingBoxId = 1, WorkStationId = PackingStationId, Source = PackingLabelReprintSource.QuickReprint, Copies = 1 });

        var result = await _sut.FindBoxAsync(" abc-123", "lot-a ", 1);

        Assert.Equal(1, result.BoxId);
        Assert.Equal("LOT-A", result.Lot);
        Assert.Equal(10, result.Quantity);
        Assert.Equal(49, result.Week); // 02/12/2026 thuộc tuần ISO 49.
        Assert.Equal("SELIM1", result.LineName);
        Assert.Equal("SL01-PACKING", result.WorkStationName);
        Assert.Equal(PlanStatus.Completed, result.PlanStatus);
        Assert.Equal(1, result.ReprintCount);
    }

    // 22/12/2026: Week theo mã Lot — Lot tuần 51 đóng ở tuần 52 vẫn là 51, ngày đóng giữ nguyên thực tế.
    [Fact]
    public async Task FindBoxAsync_LotCoTuan_WeekTheoLotKhongTheoNgayDong()
    {
        var packedAt = new DateTime(2026, 12, 22, 8, 0, 0);
        _plans.Add(new ProductionPlan { Id = 700, LineId = 10, Model = "ABC-123", Lot = "POSK2651-0001", StartTime = packedAt });
        _boxes.Add(Box(9, 700, boxNo: 1, completedAt: packedAt));

        var result = await _sut.FindBoxAsync("ABC-123", "POSK2651-0001", 1);

        Assert.Equal(51, result.Week);
        Assert.Equal(packedAt, result.PackedAt);
    }

    // AC5: không tìm thấy.
    [Fact]
    public async Task FindBoxAsync_KhongCoThung_NemEntityNotFound()
    {
        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.FindBoxAsync("ABC-123", "LOT-A", 99));
        Assert.Contains("thùng số 99", ex.Message);
    }

    // AC5: thùng đang đóng dở.
    [Fact]
    public async Task FindBoxAsync_ThungDangDongDo_NemBusinessRule()
    {
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.FindBoxAsync("ABC-123", "LOT-A", 3));
        Assert.Contains("đang đóng dở (4/10)", ex.Message);
    }

    // AC2: thiếu/không hợp lệ.
    [Theory]
    [InlineData("", "LOT-A", 1)]
    [InlineData("ABC-123", " ", 1)]
    [InlineData("ABC-123", "LOT-A", 0)]
    public async Task FindBoxAsync_ThieuThongTin_NemBusinessRule(string model, string lot, int boxNo)
        => await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.FindBoxAsync(model, lot, boxNo));

    // AC7/AC10: ghi log trạm đang in + người thực hiện + số bản + lý do.
    [Fact]
    public async Task RecordLookupReprintAsync_HopLe_GhiLogVaTraSoLanInLai()
    {
        var request = new CreatePackingLabelReprintRequest { PackingBoxId = 1, WorkStationId = OtherStationId, Copies = 2, Reason = "  Kẹt giấy " };

        var result = await _sut.RecordLookupReprintAsync(request, userId: 7, userName: "to.truong");

        Assert.Equal(1, result.ReprintCount);
        var log = Assert.Single(_logs);
        Assert.Equal(PackingLabelReprintSource.Lookup, log.Source);
        Assert.Equal(OtherStationId, log.WorkStationId);
        Assert.Equal(2, log.Copies);
        Assert.Equal("Kẹt giấy", log.Reason);
        Assert.Equal(7, log.ReprintedByUserId);
        Assert.Equal("to.truong", log.ReprintedByUserName);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // AC8: số bản 1..5.
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task RecordLookupReprintAsync_SoBanNgoaiGioiHan_NemBusinessRule_KhongGhiLog(int copies)
    {
        var request = new CreatePackingLabelReprintRequest { PackingBoxId = 1, WorkStationId = PackingStationId, Copies = copies };

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordLookupReprintAsync(request, 7, "to.truong"));
        Assert.Empty(_logs);
    }

    // AC9: lý do không bắt buộc, để trống lưu null.
    [Fact]
    public async Task RecordLookupReprintAsync_LyDoTrong_LuuNull()
    {
        var request = new CreatePackingLabelReprintRequest { PackingBoxId = 1, WorkStationId = PackingStationId, Copies = 1, Reason = "  " };

        await _sut.RecordLookupReprintAsync(request, 7, "to.truong");

        Assert.Null(Assert.Single(_logs).Reason);
    }

    [Fact]
    public async Task RecordLookupReprintAsync_ThungDangDongDo_NemBusinessRule_KhongGhiLog()
    {
        var request = new CreatePackingLabelReprintRequest { PackingBoxId = 3, WorkStationId = PackingStationId, Copies = 1 };

        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.RecordLookupReprintAsync(request, 7, "to.truong"));
        Assert.Empty(_logs);
    }

    // AC10/AC13: nút nhanh ở Andon — ghi theo trạm, không có người.
    [Fact]
    public async Task RecordQuickReprintAsync_GhiLogTheoTram_KhongCoNguoiThucHien()
    {
        await _sut.RecordQuickReprintAsync(packingBoxId: 2, workStationId: PackingStationId);
        var result = await _sut.RecordQuickReprintAsync(packingBoxId: 2, workStationId: PackingStationId);

        Assert.Equal(2, result.ReprintCount);
        Assert.All(_logs, log =>
        {
            Assert.Equal(PackingLabelReprintSource.QuickReprint, log.Source);
            Assert.Equal(1, log.Copies);
            Assert.Null(log.ReprintedByUserId);
            Assert.Null(log.ReprintedByUserName);
        });
    }

    [Fact]
    public async Task RecordQuickReprintAsync_KhongCoThung_NemEntityNotFound()
        => await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.RecordQuickReprintAsync(999, PackingStationId));
}
