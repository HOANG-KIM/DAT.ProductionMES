using ProductionMES.Application.Services.PackingBoxes;

namespace ProductionMES.Application.Tests.Services;

public class PackingWeekResolverTests
{
    // 22/12/2026 thuộc tuần ISO 52.
    private static readonly DateTime PackedInWeek52 = new(2026, 12, 22, 8, 0, 0);

    [Theory]
    [InlineData("POSK2651-0001", 51)]
    [InlineData(" posk2651-0001 ", 51)]
    [InlineData("POSK2705-0001", 5)]
    [InlineData("POSK2653-0001", 53)]
    public void Resolve_LotCoTuan_LayTuanTheoLotKhongTheoNgayDong(string lot, int expected)
        => Assert.Equal(expected, PackingWeekResolver.Resolve(lot, PackedInWeek52));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("LOT-001")]
    [InlineData("POSK2600-0001")]
    [InlineData("POSK2654-0001")]
    [InlineData("POSK26511-0001")]
    [InlineData("POSK2651")]
    [InlineData("2651-0001")]
    public void Resolve_LotKhongDungDinhDang_LayTuanIsoCuaNgayDong(string? lot)
        => Assert.Equal(52, PackingWeekResolver.Resolve(lot, PackedInWeek52));

    [Fact]
    public void BuildReplacements_LotTuan51DongTuan52_TokenWeekLa51NgayGiuThucTe()
    {
        var data = new PackingLabelData { Lot = "POSK2651-0001", PackedAtLocal = PackedInWeek52 };

        var values = PackingLabelGenerator.BuildReplacements(data).ToDictionary(x => x.Token, x => x.Value);

        Assert.Equal("51", values["{{Week}}"]);
        Assert.Equal("22/12/2026", values["{{PackedDate}}"]);
    }
}
