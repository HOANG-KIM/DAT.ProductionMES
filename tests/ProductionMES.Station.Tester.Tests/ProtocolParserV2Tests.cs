using ProductionMES.Station.Tester.Protocol;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-34 — giao thức v2: <c>RESULT</c> OK/NG kèm <c>NETS</c>, <c>#GOLDEN</c>, lệnh <c>#GOLDEN?</c> (spec-firmware-app-link.md mục 4).</summary>
public class ProtocolParserV2Tests
{
    [Fact]
    public void Result_OkCoNets()
    {
        var message = Assert.IsType<ResultMessage>(ProtocolParser.Parse("#RESULT,SEQ=105,R=OK,GM=3A7F,NETS=1-2;3-4;5-6;7-8").Message);

        Assert.Equal(105, message.Seq);
        Assert.Equal(TesterResultKind.Ok, message.Kind);
        Assert.Equal("1-2;3-4;5-6;7-8", message.Nets);
    }

    [Fact]
    public void Result_NgCoNets()
    {
        var message = Assert.IsType<ResultMessage>(ProtocolParser.Parse("#RESULT,SEQ=106,R=NG,GM=3A7F,NETS=1-2;3-4;7-8").Message);

        Assert.Equal(TesterResultKind.Ng, message.Kind);
        Assert.Equal("1-2;3-4;7-8", message.Nets);
    }

    [Fact]
    public void Result_NetsRong_LaChuoiRongKhongPhaiNull()
    {
        var message = Assert.IsType<ResultMessage>(ProtocolParser.Parse("#RESULT,SEQ=106,R=NG,GM=3A7F,NETS=").Message);

        Assert.Equal(string.Empty, message.Nets);
    }

    [Fact]
    public void Result_FirmwareCuKhongNets_NetsNull()
    {
        var message = Assert.IsType<ResultMessage>(ProtocolParser.Parse("#RESULT,SEQ=105,R=OK,GM=3A7F").Message);

        Assert.Null(message.Nets);
        Assert.Equal(TesterResultKind.Ok, message.Kind);
    }

    [Fact]
    public void Result_RLa()
    {
        var message = Assert.IsType<ResultMessage>(ProtocolParser.Parse("#RESULT,SEQ=1,R=MAYBE,GM=3A7F").Message);

        Assert.Equal(TesterResultKind.Unknown, message.Kind);
    }

    [Fact]
    public void Golden_DayDu()
    {
        var message = Assert.IsType<GoldenMessage>(ProtocolParser.Parse("#GOLDEN,GM=3a7f,PINS=16,NETS=1-2;3-4;5-6;7-8").Message);

        Assert.Equal("3A7F", message.GoldenCrc);
        Assert.Equal(16, message.Pins);
        Assert.Equal("1-2;3-4;5-6;7-8", message.Nets);
    }

    [Fact]
    public void Golden_ChuaCoMau_Gm0000NetsRong()
    {
        var message = Assert.IsType<GoldenMessage>(ProtocolParser.Parse("#GOLDEN,GM=0000,PINS=16,NETS=").Message);

        Assert.Equal("0000", message.GoldenCrc);
        Assert.Equal(string.Empty, message.Nets);
    }

    [Theory]
    [InlineData("#GOLDEN,PINS=16,NETS=1-2")]
    [InlineData("#GOLDEN,GM=3A7F,NETS=1-2")]
    [InlineData("#GOLDEN,GM=3A7F,PINS=16")]
    [InlineData("#GOLDEN,GM=3A7F,PINS=abc,NETS=1-2")]
    public void Golden_ThieuHoacSaiKeyBatBuoc_LaDongHong(string line)
    {
        Assert.Equal(ParseStatus.Invalid, ProtocolParser.Parse(line).Status);
    }

    [Fact]
    public void Result_DayNeu64Pin_DaiToi226ByteVanParseDuoc()
    {
        // Worst case spec 4.5: 64 pin, mỗi pin 1 lần -> ≤ 183 ký tự NETS; dòng đầy đủ ≤ 226 byte < 256.
        var nets = string.Join(';', Enumerable.Range(0, 21).Select(i => $"{3 * i + 1}-{3 * i + 2}-{3 * i + 3}")) + ";64-63";
        // SEQ tối đa của int (10 ký tự) tương đương độ dài SEQ 4294967295 trong spec.
        var line = $"#RESULT,SEQ=2147483647,R=NG,GM=FFFF,NETS={nets}";

        Assert.True(line.Length + 1 <= 256, $"dòng {line.Length + 1} byte");
        var message = Assert.IsType<ResultMessage>(ProtocolParser.Parse(line).Message);
        Assert.Equal(nets, message.Nets);
    }

    [Fact]
    public void Golden_Dong64PinDai_Parse()
    {
        var nets = string.Join(';', Enumerable.Range(0, 32).Select(i => $"{2 * i + 1}-{2 * i + 2}"));
        var line = $"#GOLDEN,GM=FFFF,PINS=64,NETS={nets}";

        var message = Assert.IsType<GoldenMessage>(ProtocolParser.Parse(line).Message);

        Assert.Equal(64, message.Pins);
        Assert.Equal(nets, message.Nets);
    }

    [Fact]
    public void Command_GoldenQuery_ToLine()
    {
        Assert.Equal("#GOLDEN?", TesterCommand.GoldenQuery().ToLine());
        Assert.Equal("#GOLDEN?,GM=3A7F", TesterCommand.GoldenQuery("3A7F").ToLine());
    }
}
