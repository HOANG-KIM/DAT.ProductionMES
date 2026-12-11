using ProductionMES.Application.DTOs.ProductionPlans;
using ProductionMES.Application.Validators.ProductionPlans;

namespace ProductionMES.Application.Tests.Validators;

/// <summary>US-32 AC1: Revision bắt buộc khi tạo/sửa kế hoạch (thay US-05 AC2 cũ "có thể để trống").</summary>
public class ProductionPlanRequestValidatorTests
{
    private static CreateProductionPlanRequest ValidCreate() => new()
    {
        LineId = 1,
        Customer = "Khách hàng A",
        Model = "DA96-01506C",
        Lot = "LOT001",
        Revision = "B",
        PlannedQuantity = 1000,
        TaktTimeSeconds = 30,
        StartTime = new DateTime(2026, 12, 5, 7, 30, 0),
        OperatorNames = "Nguyễn Văn A",
    };

    private static UpdateProductionPlanRequest ValidUpdate() => new()
    {
        Customer = "Khách hàng A",
        Model = "DA96-01506C",
        Lot = "LOT001",
        Revision = "B",
        PlannedQuantity = 1000,
        TaktTimeSeconds = 30,
        StartTime = new DateTime(2026, 12, 5, 7, 30, 0),
        OperatorNames = "Nguyễn Văn A",
    };

    [Fact]
    public void Create_CoRevision_HopLe()
        => Assert.True(new CreateProductionPlanRequestValidator().Validate(ValidCreate()).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RevisionTrong_KhongHopLe(string? revision)
    {
        var request = ValidCreate();
        request.Revision = revision;

        var result = new CreateProductionPlanRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProductionPlanRequest.Revision));
    }

    [Fact]
    public void Update_CoRevision_HopLe()
        => Assert.True(new UpdateProductionPlanRequestValidator().Validate(ValidUpdate()).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_RevisionTrong_KhongHopLe(string? revision)
    {
        var request = ValidUpdate();
        request.Revision = revision;

        var result = new UpdateProductionPlanRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateProductionPlanRequest.Revision));
    }
}
