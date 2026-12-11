using ProductionMES.Shared.Testers;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-34 — parse/chuẩn hóa <c>NETS</c> và so mẫu ra lỗi HỞ/CHẬP (spec-firmware-app-link.md mục 4.5).</summary>
public class TesterNetlistTests
{
    private const string Golden = "1-2;3-4;5-6;7-8";

    [Theory]
    [InlineData("1-2;3-4;5-6;7-8", "")]
    [InlineData("1-2;3-4;7-8", "HỞ: 5-6")]
    [InlineData("1-2-3-4;5-6;7-8", "CHẬP: (1-2)↔(3-4)")]
    [InlineData("1-2;3-4;5-6-7", "HỞ: 7-8 · CHẬP: 7↔(5-6)")]
    public void Compare_4ViDuTrongSpec_RaDungLoiTiengViet(string measured, string expected)
    {
        var diff = TesterNetlist.Compare(Golden, measured);

        Assert.NotNull(diff);
        Assert.Equal(expected, diff.ToText());
        Assert.Equal(expected.Length == 0, diff.IsMatch);
    }

    [Theory]
    [InlineData("1-2;3-4;7-8", "OPEN: 5-6")]
    [InlineData("1-2-3-4;5-6;7-8", "SHORT: (1-2)<->(3-4)")]
    [InlineData("1-2;3-4;5-6-7", "OPEN: 7-8 · SHORT: 7<->(5-6)")]
    public void Compare_BanTiengAnhChoExcel(string measured, string expected)
    {
        Assert.Equal(expected, TesterNetlist.Compare(Golden, measured)!.ToText(NetlistDefectLanguage.English));
    }

    [Fact]
    public void Compare_NetsDoRong_TatCaNetMauDeuHo()
    {
        var diff = TesterNetlist.Compare(Golden, string.Empty)!;

        Assert.Equal("HỞ: 1-2, 3-4, 5-6, 7-8", diff.ToText());
        Assert.Empty(diff.Shorts);
    }

    [Fact]
    public void Compare_MauRongVaDoRong_Khop()
    {
        Assert.True(TesterNetlist.Compare(string.Empty, string.Empty)!.IsMatch);
    }

    [Fact]
    public void Compare_PinNgoaiMauDinhVaoNetMau_LaChap()
    {
        // Pin 9 không thuộc net nào của mẫu nhưng đo thấy thông với 5-6.
        var diff = TesterNetlist.Compare(Golden, "1-2;3-4;5-6-9;7-8")!;

        Assert.Equal("CHẬP: 9↔(5-6)", diff.ToText());
    }

    [Fact]
    public void Compare_NetMau3PinDutMotPin_HienToanBoNetMau()
    {
        var diff = TesterNetlist.Compare("1-2-3", "1-3")!;

        Assert.Equal("HỞ: 1-2-3", diff.ToText());
    }

    [Fact]
    public void Compare_NetKhongHopLe_TraNull()
    {
        Assert.Null(TesterNetlist.Compare(Golden, "1-x;3-4"));
        Assert.Null(TesterNetlist.Compare("a-b", Golden));
    }

    [Fact]
    public void Compare_Mang64Pin_HoVaChapTinhDung()
    {
        // Mẫu: 32 net 2 pin (1-2, 3-4, ... 63-64).
        var golden = string.Join(';', Enumerable.Range(0, 32).Select(i => $"{2 * i + 1}-{2 * i + 2}"));
        Assert.True(TesterNetlist.Compare(golden, golden)!.IsMatch);

        // Hở 63-64 + chập 1-2 với 3-4.
        var measured = string.Join(';', new[] { "1-2-3-4" }.Concat(Enumerable.Range(2, 29).Select(i => $"{2 * i + 1}-{2 * i + 2}")));
        var diff = TesterNetlist.Compare(golden, measured)!;

        Assert.Equal("HỞ: 63-64 · CHẬP: (1-2)↔(3-4)", diff.ToText());
    }

    [Theory]
    [InlineData("7-8;2-1;4-3;6-5", "1-2;3-4;5-6;7-8")]
    [InlineData("3-1-2;9-7", "1-2-3;7-9")]
    [InlineData("1-2;2-3", "1-2-3")]
    [InlineData("5;1-2", "1-2")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_PinTangDanNetTheoPinNhoNhat(string? input, string expected)
    {
        Assert.Equal(expected, TesterNetlist.Normalize(input));
    }

    [Theory]
    [InlineData("1-a")]
    [InlineData("0-1")]
    [InlineData("1--2")]
    [InlineData("-1")]
    public void Normalize_SaiCuPhap_TraNull(string input)
    {
        Assert.Null(TesterNetlist.Normalize(input));
    }

    [Fact]
    public void AreEquivalent_BoQuaThuTuVaDinhDang()
    {
        Assert.True(TesterNetlist.AreEquivalent("1-2;3-4", "4-3;2-1"));
        Assert.False(TesterNetlist.AreEquivalent("1-2;3-4", "1-2"));
        Assert.False(TesterNetlist.AreEquivalent("1-2", "1-x"));
        Assert.True(TesterNetlist.AreEquivalent(string.Empty, string.Empty));
    }
}
