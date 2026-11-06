using ProductionMES.Station.Tester.Labels;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-31: hình học vẽ tem thiết kế ở độ phân giải máy in.</summary>
public class DesignedLabelGeometryTests
{
    [Theory]
    [InlineData(70, 300, 827)]
    [InlineData(15, 300, 177)]
    [InlineData(25.4, 300, 300)]
    public void MmToDots_Quy_Doi_Dung(double mm, double dpi, int expected)
        => Assert.Equal(expected, DesignedLabelGeometry.MmToDots(mm, dpi));

    // QR 12 mm, 33 ô, 300 dpi: 141,7 chấm / 33 = 4,29 -> 4 chấm/ô (làm tròn xuống), tổng 132 chấm <= 141 chấm đã đặt.
    [Fact]
    public void ModuleDots_LamTronXuongSoNguyenChamIn()
    {
        var dots = DesignedLabelGeometry.ModuleDots(12, 33, 300);

        Assert.Equal(4, dots);
        Assert.True(dots * 33 <= DesignedLabelGeometry.MmToDots(12, 300));
    }

    [Fact]
    public void ModuleDots_QrQuaNho_DuoiMucToiThieu()
        => Assert.True(DesignedLabelGeometry.ModuleDots(9, 33, 300) < DesignedLabelGeometry.MinModuleDots);

    [Fact]
    public void ModuleDots_KhongVuotCanhDaDat_KhiChiaHet()
        => Assert.Equal(5, DesignedLabelGeometry.ModuleDots(25.4 * 165 / 300, 33, 300)); // 165 chấm / 33 ô = 5

    [Theory]
    [InlineData(0, 100, 20, 100, 20)]
    [InlineData(90, 100, 20, 20, 100)]
    [InlineData(180, 100, 20, 100, 20)]
    [InlineData(270, 100, 20, 20, 100)]
    public void RotatedSize_DoiChoRongCaoVoi90Va270(int rotation, int w, int h, int ew, int eh)
        => Assert.Equal((ew, eh), DesignedLabelGeometry.RotatedSize(w, h, rotation));

    [Theory]
    [InlineData(0, 0, 1, 0, 1)]
    [InlineData(90, 0, 1, 1, 3)]   // (r,c)=(0,1) -> (1, n-1-0=3) với n=4
    [InlineData(180, 0, 1, 3, 2)]
    [InlineData(270, 0, 1, 2, 0)]
    public void RotateModule_XoayTheoChieuKimDongHo(int rotation, int row, int col, int er, int ec)
        => Assert.Equal((er, ec), DesignedLabelGeometry.RotateModule(row, col, 4, rotation));

    [Fact]
    public void RotateModule_BonLan90_VeViTriCu()
    {
        var pos = (Row: 1, Col: 2);
        for (var i = 0; i < 4; i++)
        {
            pos = DesignedLabelGeometry.RotateModule(pos.Row, pos.Col, 7, 90);
        }

        Assert.Equal((1, 2), pos);
    }

    [Fact]
    public void RotateRect180_PhanChieuQuaTamTrang()
    {
        var rect = DesignedLabelGeometry.RotateRect180(10, 5, 20, 8, 100, 40);

        Assert.Equal((70, 27, 20, 8), rect);
        // Xoay 2 lần trả về ban đầu.
        Assert.Equal((10, 5, 20, 8), DesignedLabelGeometry.RotateRect180(rect.X, rect.Y, rect.Width, rect.Height, 100, 40));
    }

    [Fact]
    public void HasQuietZone_SatMepTem_KhongDu()
    {
        Assert.False(DesignedLabelGeometry.HasQuietZone(4, 20, 132, 4, 827, 177));   // cách mép trái 4 chấm < 8
        Assert.True(DesignedLabelGeometry.HasQuietZone(520, 20, 132, 4, 827, 177));
    }

    // Danh sách khổ thật của driver BIXOLON SLP-TX403 (rút gọn): khổ mặc định "User defined" 70x15 đứng cuối.
    private static readonly IReadOnlyList<(int RawKind, int Width, int Height)> BixolonPaperSizes = new[]
    {
        (257, 150, 100),
        (292, 276, 59),   // BIXOLON 70x15mm
        (293, 79, 59),    // BIXOLON 20x15 mm
        (256, 276, 59),   // User defined
    };

    [Theory]
    [InlineData(70, 15, 1)]
    [InlineData(20, 15, 2)]
    public void FindPaperSizeIndex_ChonKhoCoSanTrongDriver_UuTienKhoDatTen(double widthMm, double heightMm, int expected)
        => Assert.Equal(expected, DesignedLabelGeometry.FindPaperSizeIndex(BixolonPaperSizes, widthMm, heightMm));

    [Fact]
    public void FindPaperSizeIndex_ChiCoUserDefinedKhop_DungUserDefined()
        => Assert.Equal(1, DesignedLabelGeometry.FindPaperSizeIndex(new[] { (257, 150, 100), (256, 276, 59) }, 70, 15));

    [Theory]
    [InlineData(30, 15)]   // driver chưa có khổ này
    [InlineData(15, 20)]   // khổ xoay ngang không tính là khớp
    public void FindPaperSizeIndex_KhongCoKhoKhop_TraNull(double widthMm, double heightMm)
        => Assert.Null(DesignedLabelGeometry.FindPaperSizeIndex(BixolonPaperSizes, widthMm, heightMm));
}
