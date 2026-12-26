using ProductionMES.Application.Services.Scans;

namespace ProductionMES.Application.Tests.Services;

/// <summary>US-47: đối chiếu Model trong mã tem SELIM với Model của kế hoạch.</summary>
public class TagModelCheckerTests
{
    private const string TagA = "LQDA9601489ASK86LCG1241QRINLPF113001/20261216081406/20261216081412/A165-00001-00005-00001/0000000000/";

    [Theory]
    [InlineData(TagA, "DA96-01489A")]
    [InlineData(TagA, " da96-01489a ")]
    [InlineData("LQDA9601489AXX99LCG1241", "DA96-01489A")] // mã NCC khác cấu hình hiện tại -> chỉ so phần đầu
    [InlineData("SL1908261", "DA96-01489A")] // AC3: không phải tem SELIM
    [InlineData(TagA, "")]
    public void GetMismatchReason_DungModelHoacNgoaiPhamVi_TraNull(string tagCode, string model)
        => Assert.Null(TagModelChecker.GetMismatchReason(tagCode, model));

    [Theory]
    [InlineData(TagA, "DA96-01489B", "SAI MODEL: tem của DA9601489A, đang chạy DA96-01489B")]
    [InlineData(TagA, "DA96-01489", "SAI MODEL: tem của DA9601489A, đang chạy DA96-01489")] // Model là phần đầu của Model khác
    [InlineData("LQDA9601489AXX99LCG1241", "DA96-01489B", "SAI MODEL: tem của DA9601489A, đang chạy DA96-01489B")]
    [InlineData("LQ", "DA96-01489B", "SAI MODEL: tem của Model không xác định, đang chạy DA96-01489B")]
    public void GetMismatchReason_SaiModel_TraLyDo(string tagCode, string model, string expected)
        => Assert.Equal(expected, TagModelChecker.GetMismatchReason(tagCode, model));
}
