using ProductionMES.Station.Tester.Labels;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-38: hình học vẽ tem đóng thùng Thiết kế (co chữ, căn lề, đường kẻ, khung) và chọn khổ 80×45 trong driver khai báo bằng inch.</summary>
public class PackingLabelGeometryTests
{
    // AC3: chữ vừa hộp -> giữ nguyên cỡ; dài hơn hộp -> co đúng tỉ lệ để vừa chiều rộng.
    [Theory]
    [InlineData(100, 200, 1.0)]
    [InlineData(200, 200, 1.0)]
    [InlineData(400, 200, 0.5)]
    public void FitScale_CoChuVuaChieuRongHop(double textWidth, double boxWidth, double expected)
        => Assert.Equal(expected, PackingLabelGeometry.FitScale(textWidth, boxWidth), 6);

    [Theory]
    [InlineData(0, 100, 40, 0)]
    [InlineData(1, 100, 40, 30)]
    [InlineData(2, 100, 40, 60)]
    public void AlignOffset_TraiGiuaPhai(int align, double box, double content, double expected)
        => Assert.Equal(expected, PackingLabelGeometry.AlignOffset(box, content, align));

    // Chữ xoay 90/270 chạy dọc theo chiều cao hộp -> hệ trục của chữ đổi rộng-cao.
    [Theory]
    [InlineData(0, 300, 60)]
    [InlineData(90, 60, 300)]
    [InlineData(180, 300, 60)]
    [InlineData(270, 60, 300)]
    public void LocalBoxSize_XoayDoiRongCao(int rotation, double expectedWidth, double expectedHeight)
        => Assert.Equal((expectedWidth, expectedHeight), PackingLabelGeometry.LocalBoxSize(300, 60, rotation));

    // Đường kẻ: tâm nét nằm đúng toạ độ đặt.
    [Fact]
    public void LineRect_TamNetTaiToaDoDat()
    {
        Assert.Equal((10, 46, 200, 4), PackingLabelGeometry.LineRect(10, 48, 200, 4, vertical: false));
        Assert.Equal((8, 20, 4, 150), PackingLabelGeometry.LineRect(10, 20, 150, 4, vertical: true));
        Assert.Equal((10, 48, 200, 1), PackingLabelGeometry.LineRect(10, 48, 200, 0, vertical: false));
    }

    // Khung: viền nằm phía trong, 4 dải không chồng ở góc, tổng diện tích đúng.
    [Fact]
    public void FrameRects_VienPhiaTrongKhongChongGoc()
    {
        var rects = PackingLabelGeometry.FrameRects(0, 0, 100, 50, 5);

        Assert.Equal(4, rects.Count);
        Assert.All(rects, r => Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 100 && r.Y + r.Height <= 50));
        Assert.Equal(100 * 50 - 90 * 40, rects.Sum(r => r.Width * r.Height));
    }

    [Fact]
    public void FrameRects_VienDayHonNuaCanh_ToKin()
        => Assert.Equal(new[] { (0, 0, 8, 50) }, PackingLabelGeometry.FrameRects(0, 0, 8, 50, 5));

    // Driver BIXOLON khai báo khổ bằng inch: 3.15 x 1.77 in khớp tem 80 x 45 mm; 3 x 2 in (làm tròn thô) thì không.
    [Fact]
    public void FindPaperSizeIndex_KhoInchDungKichThuocThat_KhopTem80x45()
    {
        var sizes = new List<(int RawKind, int Width, int Height)> { (256, 300, 200), (300, 315, 177) };

        Assert.Equal(1, DesignedLabelGeometry.FindPaperSizeIndex(sizes, 80, 45));
        Assert.Null(DesignedLabelGeometry.FindPaperSizeIndex(new List<(int, int, int)> { (256, 300, 200) }, 80, 45));
    }
}
