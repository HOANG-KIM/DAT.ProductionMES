using FluentValidation.TestHelper;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Validators.Testers;

namespace ProductionMES.Application.Tests.Validators;

/// <summary>US-44 AC5/AC6 — validator request xoá log thông điện.</summary>
public class DeleteTesterLogsRequestValidatorTests
{
    private readonly DeleteTesterLogsRequestValidator _sut = new();

    [Fact]
    public void HopLe_KhongLoi() =>
        _sut.TestValidate(new DeleteTesterLogsRequest { Ids = new List<int> { 1, 2 }, Reason = "in lệch" }).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void LyDoTrongHoacKhoangTrang_BaoLoi(string reason) =>
        _sut.TestValidate(new DeleteTesterLogsRequest { Ids = new List<int> { 1 }, Reason = reason }).ShouldHaveValidationErrorFor(x => x.Reason);

    [Fact]
    public void LyDoQua200KyTu_BaoLoi() =>
        _sut.TestValidate(new DeleteTesterLogsRequest { Ids = new List<int> { 1 }, Reason = new string('a', 201) }).ShouldHaveValidationErrorFor(x => x.Reason);

    [Fact]
    public void LyDoDung200KyTu_KhongLoi() =>
        _sut.TestValidate(new DeleteTesterLogsRequest { Ids = new List<int> { 1 }, Reason = new string('a', 200) }).ShouldNotHaveValidationErrorFor(x => x.Reason);

    [Fact]
    public void KhongChonDong_BaoLoi() =>
        _sut.TestValidate(new DeleteTesterLogsRequest { Ids = new List<int>(), Reason = "x" }).ShouldHaveValidationErrorFor(x => x.Ids);

    [Fact]
    public void QuaNhieuDong_BaoLoi() =>
        _sut.TestValidate(new DeleteTesterLogsRequest { Ids = Enumerable.Range(1, 501).ToList(), Reason = "x" }).ShouldHaveValidationErrorFor(x => x.Ids);
}
