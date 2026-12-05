using ProductionMES.Application.Services.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>Unit test sinh mã QR SELIM (US-29 AC1-AC4) — đối chiếu với ví dụ trong QR_template_SELIM_tieng_Viet.md.</summary>
public class TesterTagCodeBuilderTests
{
    // AC1: đúng ví dụ mẫu của SELIM.
    [Fact]
    public void Build_VoiGiaTriTrongTaiLieuMau_RaDungChuoiQrMau()
    {
        var code = TesterTagCodeBuilder.Build(
            new QrLabelSettings(), "LPF", "1130", "DA96-01506C",
            new DateTime(2026, 3, 3, 1, 33, 45), new DateTime(2026, 3, 3, 1, 34, 23), 131);

        Assert.Equal("LQDA9601506CSK86L330131QRINLPF113001/20260303013345/20260303013423/A165-00001-00005-00001/0000000000/", code);
    }

    // AC2: bỏ dấu '-' và khoảng trắng đầu/cuối.
    [Theory]
    [InlineData("DA96-01506C", "DA9601506C")]
    [InlineData("  DA96-01506C ", "DA9601506C")]
    [InlineData("AB-CD-EF", "ABCDEF")]
    [InlineData("NODASH", "NODASH")]
    public void ToProductCode_BoDauGachNgang(string model, string expected)
        => Assert.Equal(expected, TesterTagCodeBuilder.ToProductCode(model));

    // US-32 AC5: chữ Model trên tem = mã sản phẩm + Revision ghép LIỀN; tem cũ không có Revision -> như cũ.
    [Theory]
    [InlineData("DA96-01506C", "B", "DA9601506CB")]
    [InlineData("DA96-01506C", " B ", "DA9601506CB")]
    [InlineData("DA96-01506C", "R02", "DA9601506CR02")]
    [InlineData("DA96-01506C", null, "DA9601506C")]
    public void ToLabelModelText_GhepLienRevisionSauMaSanPham(string model, string? revision, string expected)
        => Assert.Equal(expected, TesterTagCodeBuilder.ToLabelModelText(model, revision));

    // AC3: năm A=2015 (đếm liền đủ 26 chữ)..L=2026..O=2029; tháng 1-9, A-C; ngày 1-9, A..V.
    [Theory]
    [InlineData(2026, 3, 3, "L33")]
    [InlineData(2015, 1, 1, "A11")]
    [InlineData(2023, 5, 8, "I58")]
    [InlineData(2022, 5, 9, "H59")]
    [InlineData(2024, 5, 9, "J59")]
    [InlineData(2025, 5, 9, "K59")]
    [InlineData(2027, 10, 10, "MAA")]
    [InlineData(2028, 11, 20, "NBK")]
    [InlineData(2029, 12, 31, "OCV")]
    public void ToDateCode_TheoNgayDuongLich(int year, int month, int day, string expected)
        => Assert.Equal(expected, TesterTagCodeBuilder.ToDateCode(new DateTime(year, month, day, 23, 59, 59), 2015));

    // AC3: tính theo ngày dương lịch của thời điểm KẾT THÚC, không theo ngày ca.
    [Fact]
    public void ToDateCode_SauNuaDem_TinhTheoNgayKetThuc()
    {
        Assert.Equal("L34", TesterTagCodeBuilder.ToDateCode(new DateTime(2026, 3, 4, 0, 0, 5), 2015));
    }

    [Fact]
    public void ToDateCode_NamNgoaiBang_NemBusinessRuleException()
    {
        Assert.Throws<BusinessRuleException>(() => TesterTagCodeBuilder.ToDateCode(new DateTime(2014, 12, 31), 2015));
        Assert.Throws<BusinessRuleException>(() => TesterTagCodeBuilder.ToDateCode(new DateTime(2041, 1, 1), 2015));
    }

    // AC4: tối thiểu 4 chữ số; vượt 9999 in số thật.
    [Theory]
    [InlineData(1, "0001")]
    [InlineData(131, "0131")]
    [InlineData(9999, "9999")]
    [InlineData(10000, "10000")]
    [InlineData(10001, "10001")]
    [InlineData(123456, "123456")]
    public void FormatSequence_ToiThieu4ChuSo(int seq, string expected)
        => Assert.Equal(expected, TesterTagCodeBuilder.FormatSequence(seq));

    [Fact]
    public void Build_SoThuTuTren9999_MaVanDungCauTruc()
    {
        var code = TesterTagCodeBuilder.Build(
            new QrLabelSettings(), "LPF", "1130", "DA96-01506C",
            new DateTime(2026, 3, 3, 1, 33, 45), new DateTime(2026, 3, 3, 1, 34, 23), 10001);

        Assert.StartsWith("LQDA9601506CSK86L3310001QRINLPF113001/", code);
    }
}
