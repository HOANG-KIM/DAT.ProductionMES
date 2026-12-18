using ProductionMES.Station.Tester.Serial;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-43 — chọn cổng COM máy thông điện tại trạm: đổi ngay khi rảnh, chặn khi đang giữ kết quả; danh sách cổng.</summary>
public class TesterPortChangeTests
{
    private const string GoldenNets = "1-2;3-4;5-6;7-8";

    private sealed class Harness
    {
        public FakeTesterLink Link { get; } = new();

        public TesterOptions Options { get; } = new() { PortName = "COM10", CommandTimeoutMs = 2000 };

        public TesterStationController Sut { get; }

        public Harness()
        {
            Sut = new TesterStationController(
                Link, new FakeServerApi(), new ImmediateDispatcher(), new ManualScheduler(),
                Options, NullTesterLog.Instance, () => new DateTime(2026, 12, 15, 8, 30, 0));
        }

        public void Connect()
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
            Link.Receive($"#GOLDEN,GM=3A7F,PINS=16,NETS={GoldenNets}");
            Link.Receive("#PONG,ST=IDLE,SEQ=0");
        }

        public void TestOk(int seq = 105) => Link.Receive($"#RESULT,SEQ={seq},R=OK,GM=3A7F,NETS={GoldenNets}");
    }

    [Fact]
    public void ChangePort_KhiReady_DongCongCuMoCongMoiVaXoaThongTinMayCu()
    {
        var h = new Harness();
        h.Connect();
        Assert.Equal(TesterState.Ready, h.Sut.State);

        var changed = h.Sut.ChangePort("COM7");

        Assert.True(changed);
        Assert.Equal("COM7", h.Options.PortName);
        Assert.Equal("COM7", h.Sut.PortName);
        Assert.Equal(1, h.Link.StopCount);
        Assert.Equal(2, h.Link.StartCount);
        Assert.Equal(TesterState.Disconnected, h.Sut.State);
        Assert.Null(h.Sut.Firmware);
        Assert.Null(h.Sut.Pins);
        Assert.Null(h.Sut.GoldenCrc);
        Assert.Null(h.Sut.BootId);
    }

    [Fact]
    public void ChangePort_SauKhiDoi_MayMoiGuiHelloBootKhac_KhongBaoMayReset()
    {
        var h = new Harness();
        h.Connect();
        h.Sut.ChangePort("COM7");
        var notices = new List<TesterNotice>();
        h.Sut.NoticeRaised += notices.Add;

        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=LEDOK-1.0.0,PINS=256,GM=A001,BOOT=00000001");
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal("LEDOK-1.0.0", h.Sut.Firmware);
        Assert.Equal(256, h.Sut.Pins);
        Assert.DoesNotContain(notices, n => n.Kind == TesterNoticeKind.MachineReset);
    }

    [Fact]
    public void ChangePort_KhiDangChoQuetTem_TuChoiVaGiuCongCu()
    {
        var h = new Harness();
        h.Connect();
        h.TestOk();
        Assert.Equal(TesterState.WaitScan, h.Sut.State);

        Assert.False(h.Sut.CanChangePort);
        Assert.False(h.Sut.ChangePort("COM7"));
        Assert.Equal("COM10", h.Options.PortName);
        Assert.Equal(0, h.Link.StopCount);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    [Fact]
    public void ChangePort_MatKetNoiNhungConGiuKetQua_TuChoi()
    {
        var h = new Harness();
        h.Connect();
        h.TestOk();
        h.Link.ClosePort();
        Assert.Equal(TesterState.Disconnected, h.Sut.State);

        Assert.False(h.Sut.ChangePort("COM7"));
        Assert.Equal("COM10", h.Options.PortName);
    }

    [Fact]
    public void ChangePort_CongTacTat_ChiGhiNhanCongKhongMoLink()
    {
        var h = new Harness();

        Assert.True(h.Sut.ChangePort("COM7"));

        Assert.Equal("COM7", h.Options.PortName);
        Assert.Equal(0, h.Link.StartCount);
        Assert.Equal(TesterState.Stopped, h.Sut.State);
    }

    [Fact]
    public void ChangePort_CungCongHoacRong_KhongLamGi()
    {
        var h = new Harness();
        h.Connect();

        Assert.True(h.Sut.ChangePort("com10"));
        Assert.False(h.Sut.ChangePort("  "));

        Assert.Equal(0, h.Link.StopCount);
        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    [Fact]
    public void PortLabel_LayTenDaDatTheoCongDangDung()
    {
        var h = new Harness();
        h.Options.Ports.Add(new TesterPortOption { Port = "com10", Name = "Máy thương mại 256 pin" });

        Assert.Equal("Máy thương mại 256 pin", h.Sut.PortLabel);
        h.Sut.ChangePort("COM7");
        Assert.Null(h.Sut.PortLabel);
    }

    [Fact]
    public void Catalog_GopCongDangCoCongDaDatTenVaCongDangDung_SapTheoSo()
    {
        var options = new TesterOptions
        {
            PortName = "COM3",
            Ports =
            {
                new TesterPortOption { Port = "COM10", Name = "Máy thương mại 256 pin" },
                new TesterPortOption { Port = "COM5", Name = "Máy ESP32 64 pin" },
            },
        };

        var entries = TesterPortCatalog.Build(new[] { "COM5", "com12", "COM1" }, options);

        Assert.Equal(new[] { "COM1", "COM3", "COM5", "COM10", "COM12" }, entries.Select(e => e.Port));
        Assert.Equal("COM5 — Máy ESP32 64 pin", entries.Single(e => e.Port == "COM5").Display);
        Assert.Equal("COM10 — Máy thương mại 256 pin (không thấy)", entries.Single(e => e.Port == "COM10").Display);
        Assert.False(entries.Single(e => e.Port == "COM3").IsPresent);
        Assert.True(entries.Single(e => e.Port == "COM12").IsPresent);
    }
}
