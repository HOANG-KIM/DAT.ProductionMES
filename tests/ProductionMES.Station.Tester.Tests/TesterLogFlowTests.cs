using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>
/// US-34: kết quả NG + chi tiết pin (NETS), mẫu chuẩn (#GOLDEN), log thông điện (OK/NG/REJECTED), tương thích firmware cũ.
/// </summary>
public class TesterLogFlowTests
{
    private const string GoldenNets = "1-2;3-4;5-6;7-8";

    private sealed class Harness
    {
        public FakeTesterLink Link { get; } = new();

        public FakeServerApi Api { get; } = new();

        public ManualScheduler Scheduler { get; } = new();

        public List<TesterNotice> Notices { get; } = new();

        public TesterStationController Sut { get; }

        public Harness()
        {
            Sut = new TesterStationController(
                Link, Api, new ImmediateDispatcher(), Scheduler,
                new TesterOptions { CommandTimeoutMs = 2000 }, NullTesterLog.Instance,
                () => new DateTime(2026, 12, 11, 8, 30, 0));
            Sut.NoticeRaised += Notices.Add;
        }

        public TesterNotice? LastNotice => Notices.Count == 0 ? null : Notices[^1];

        /// <summary>Kết nối firmware v2: HELLO, máy trả #GOLDEN, PONG IDLE -> Ready.</summary>
        public void ConnectV2(string gm = "3A7F", string boot = "8F21C04D")
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive($"#HELLO,FW=2.0.0,PINS=16,GM={gm},BOOT={boot}");
            Link.Receive($"#GOLDEN,GM={gm},PINS=16,NETS={GoldenNets}");
            Link.Receive("#PONG,ST=IDLE,SEQ=0");
        }

        public void ResultOk(int seq = 105, string nets = GoldenNets, string gm = "3A7F")
            => Link.Receive($"#RESULT,SEQ={seq},R=OK,GM={gm},NETS={nets}");

        public void ResultNg(int seq = 106, string nets = "1-2;3-4;7-8", string gm = "3A7F")
            => Link.Receive($"#RESULT,SEQ={seq},R=NG,GM={gm},NETS={nets}");

        public async Task ToSavingAsync(string tag = "TAG1", int seq = 105)
        {
            ResultOk(seq);
            var outcome = await Sut.HandleScanAsync(tag);
            Assert.Equal(TesterScanOutcomeKind.Bound, outcome.Kind);
            Link.Receive($"#BIND_OK,SEQ={seq}");
        }
    }

    // ------------------------------------------------------------------------------------------------------
    // AC1 — kết quả NG
    // ------------------------------------------------------------------------------------------------------

    [Fact]
    public void KetQuaNg_GhiLogNgBaoLoiHoO_OLaiReadyKhongBindSavedDiscard()
    {
        var h = new Harness();
        h.ConnectV2();

        h.Link.Receive("#PONG,ST=TESTING,SEQ=0");
        h.ResultNg(106, "1-2;3-4;7-8");

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.WireNgText);
        Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.StatusText);
        Assert.Equal(TesterNoticeKind.WireNg, h.LastNotice!.Kind);
        Assert.Equal("DÂY NG — HỞ: 5-6", h.LastNotice.Message);

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Ng, log.Result);
        Assert.Null(log.TagCode);
        Assert.Equal(106, log.Seq);
        Assert.Equal("8F21C04D", log.BootId);
        Assert.Equal("3A7F", log.GoldenCrc);
        Assert.Equal("1-2;3-4;7-8", log.Nets);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 30, 0), log.StartedAt); // thấy TESTING qua PONG
        Assert.Equal("2.0.0", log.FirmwareVersion);

        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
    }

    [Theory]
    [InlineData("1-2-3-4;5-6;7-8", "DÂY NG — CHẬP: (1-2)↔(3-4)")]
    [InlineData("1-2;3-4;5-6-7", "DÂY NG — HỞ: 7-8 · CHẬP: 7↔(5-6)")]
    public void KetQuaNg_TinhDungLoiHoChap(string nets, string expected)
    {
        var h = new Harness();
        h.ConnectV2();

        h.ResultNg(106, nets);

        Assert.Equal(expected, h.Sut.WireNgText);
    }

    [Fact]
    public async Task QuetQrKhiDayNg_VanBindVaDoiThongBaoSuaXongThongDienLai()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultNg();

        var outcome = await h.Sut.HandleScanAsync("TAG-NG");
        h.Link.Receive("#BIND_FAIL,SEQ=0,REASON=NG");

        Assert.Equal(TesterScanOutcomeKind.SentToMachine, outcome.Kind);
        Assert.Equal(TesterNoticeKind.WireNg, h.LastNotice!.Kind);
        Assert.Equal("DÂY NG — sửa xong thông điện lại", h.LastNotice.Message);
        Assert.Empty(h.Api.Saves);
        Assert.Single(h.Api.TestLogs); // không ghi thêm gì
    }

    [Fact]
    public void KetQuaTiepTheo_XoaBannerDayNg()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultNg();
        Assert.NotNull(h.Sut.WireNgText);

        h.ResultOk(107);

        Assert.Null(h.Sut.WireNgText);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    [Fact]
    public void BatDauThongDienLai_XoaBannerDayNg()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultNg();

        h.Link.Receive("#PONG,ST=TESTING,SEQ=0");

        Assert.Null(h.Sut.WireNgText);
        Assert.Equal(TesterTexts.Ready, h.Sut.StatusText);
    }

    [Fact]
    public void KetQuaNgTrungSeq_ChiGhiMotLanVaKhongBoQuaSeqMoi()
    {
        var h = new Harness();
        h.ConnectV2();

        h.ResultNg(106);
        h.ResultNg(106);
        h.ResultNg(107);

        Assert.Equal(new[] { 106, 107 }, h.Api.TestLogs.Select(l => l.Seq));
    }

    [Fact]
    public void KetQuaNgKhiKhongKhopTrangThai_BoQua()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultOk(105); // đang WaitScan

        h.ResultNg(106);

        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    // ------------------------------------------------------------------------------------------------------
    // AC3 — mẫu chuẩn
    // ------------------------------------------------------------------------------------------------------

    [Fact]
    public void GmChuaBiet_GuiGoldenQuery_NhanGoldenThiDayLenServerDungMotLan()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();

        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");

        Assert.Contains("#GOLDEN?,GM=3A7F", h.Link.SentLines);

        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=16,NETS=1-2;3-4;5-6;7-8");

        var golden = Assert.Single(h.Api.Goldens);
        Assert.Equal("3A7F", golden.GoldenCrc);
        Assert.Equal(16, golden.Pins);
        Assert.Equal(GoldenNets, golden.Nets);
        Assert.Equal("2.0.0", golden.FirmwareVersion);
        Assert.Equal("8F21C04D", golden.BootId);

        // GM đã biết: HELLO/RESULT sau đó không hỏi lại, không đẩy lại.
        var queries = h.Link.CountSent(TesterCommandKind.GoldenQuery);
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");
        h.ResultOk();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        Assert.Equal(queries, h.Link.CountSent(TesterCommandKind.GoldenQuery));
        Assert.Single(h.Api.Goldens);
    }

    [Fact]
    public void GoldenChuanHoaNetsTruocKhiLuu()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");

        h.Link.Receive("#GOLDEN,GM=3A7F,PINS=16,NETS=7-8;2-1;4-3;6-5");

        Assert.Equal(GoldenNets, Assert.Single(h.Api.Goldens).Nets);
    }

    [Fact]
    public void GmKhong0000_KhongHoiGoldenVaBaoChuaCoMau()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=0000,BOOT=8F21C04D");
        h.Link.Receive("#PONG,ST=NO_SAMPLE,SEQ=0");

        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.GoldenQuery));
        Assert.True(h.Sut.NoSample);
        Assert.False(h.Sut.GoldenUnavailable);
    }

    [Fact]
    public async Task KhongLayDuocGolden_ThuDu3LanRoiKhoaQuet_TuHetKhoaKhiCoGolden()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.GoldenQuery));

        h.Scheduler.FireAll(); // gửi lại lần 2
        h.Scheduler.FireAll(); // gửi lại lần 3
        Assert.Equal(3, h.Link.CountSent(TesterCommandKind.GoldenQuery));
        Assert.False(h.Sut.GoldenUnavailable);

        h.Scheduler.FireAll(); // hết lượt thử
        Assert.True(h.Sut.GoldenUnavailable);
        var blocked = await h.Sut.HandleScanAsync("TAG1");
        Assert.Equal(TesterScanOutcomeKind.Blocked, blocked.Kind);
        Assert.Equal(TesterTexts.GoldenUnavailable, blocked.Message);

        // Tự thử lại khi có RESULT/HELLO kế tiếp.
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        Assert.Equal(4, h.Link.CountSent(TesterCommandKind.GoldenQuery));
        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=16,NETS={GoldenNets}");

        Assert.False(h.Sut.GoldenUnavailable);
        var next = await h.Sut.HandleScanAsync("TAG1");
        Assert.Equal(TesterScanOutcomeKind.SentToMachine, next.Kind);
    }

    [Fact]
    public void NgDenTruocGolden_LogChoMauLenServerRoiMoiGui_BannerCapNhatLoi()
    {
        var h = new Harness();
        var uploadGate = new TaskCompletionSource();
        h.Api.OnGolden = _ => uploadGate.Task;
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        h.ResultNg(106, "1-2;3-4;7-8");

        // Chưa có mẫu: banner chưa có chi tiết, log NG chờ.
        Assert.Equal("DÂY NG", h.Sut.WireNgText);
        Assert.Empty(h.Api.TestLogs);

        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=16,NETS={GoldenNets}");
        Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.WireNgText);
        Assert.Empty(h.Api.TestLogs); // mẫu đang lên server

        uploadGate.SetResult();

        Assert.Single(h.Api.TestLogs);
    }

    // ------------------------------------------------------------------------------------------------------
    // AC2/AC4 — log OK (server ghi cùng giao dịch Scan) + REJECTED
    // ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task KetQuaOk_LuuScanKemNetsVaThoiDiemBatDau_KhongGuiLogRiengTuTram()
    {
        var h = new Harness();
        h.ConnectV2();
        h.Link.Receive("#PONG,ST=TESTING,SEQ=0");

        await h.ToSavingAsync();

        var save = Assert.Single(h.Api.Saves);
        Assert.Equal(GoldenNets, save.Nets);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 30, 0), save.StartedAt);
        Assert.Empty(h.Api.TestLogs);
        h.Link.Receive("#UNLOCKED,SEQ=105");
        Assert.Empty(h.Api.TestLogs); // OK đã lưu: không có dòng REJECTED
    }

    [Fact]
    public void Rejected_RutDayTruocKhiQuet_DungMotDongKemLyDo()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultOk();

        h.Link.Receive("#VOID,SEQ=105,REASON=REMOVED");
        h.Link.Receive("#VOID,SEQ=105,REASON=REMOVED"); // lặp: không ghi thêm

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Rejected, log.Result);
        Assert.Equal(TesterRejectReasons.WireRemoved, log.RejectReason);
        Assert.Equal(105, log.Seq);
        Assert.Equal(GoldenNets, log.Nets);
        Assert.Null(log.TagCode);
    }

    [Fact]
    public async Task Rejected_ToTruongHuyKhiDaQuet_KemMaTem()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultOk();
        h.Api.OnSave = _ => Task.FromResult(new TesterSaveResult(false, "Server từ chối"));
        await h.Sut.HandleScanAsync("TAG1");
        h.Link.Receive("#BIND_OK,SEQ=105");
        Assert.True(h.Sut.CanDiscard);

        Assert.True(h.Sut.Discard("tt01"));
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Rejected, log.Result);
        Assert.Equal(TesterRejectReasons.Discarded, log.RejectReason);
        Assert.Equal("TAG1", log.TagCode);
    }

    [Fact]
    public void Rejected_MayKhoiDongLaiKhiDangGiuKetQua()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultOk();

        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=AAAA0001");

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Rejected, log.Result);
        Assert.Equal(TesterRejectReasons.MachineReboot, log.RejectReason);
        Assert.Equal("8F21C04D", log.BootId); // BOOT của lượt đo, không phải BOOT mới
    }

    [Fact]
    public void Rejected_MatKetNoiRoiMayDaHuyKetQua()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultOk();
        h.Link.ClosePort();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");

        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterRejectReasons.LinkLost, log.RejectReason);
    }

    [Fact]
    public async Task Rejected_DayRutKhiDangBind_BindFailRemoved()
    {
        var h = new Harness();
        h.ConnectV2();
        h.ResultOk();
        await h.Sut.HandleScanAsync("TAG1");

        h.Link.Receive("#BIND_FAIL,SEQ=105,REASON=NO_PENDING");

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterRejectReasons.WireRemoved, log.RejectReason);
        Assert.Equal("TAG1", log.TagCode);
    }

    [Fact]
    public async Task LuuServerLoi_ThuLaiThanhCongThiKhongCoDongRejected()
    {
        var h = new Harness();
        h.ConnectV2();
        var failures = 1;
        h.Api.OnSave = _ => failures-- > 0 ? throw new InvalidOperationException("mất mạng") : Task.FromResult(new TesterSaveResult(true));
        h.ResultOk();
        await h.Sut.HandleScanAsync("TAG1");
        h.Link.Receive("#BIND_OK,SEQ=105");
        Assert.True(h.Sut.CanRetrySave);

        h.Sut.RetrySave();
        h.Link.Receive("#UNLOCKED,SEQ=105");

        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(2, h.Api.Saves.Count);
    }

    [Fact]
    public void GhiLogLoi_TuThuLaiToiDa3Lan()
    {
        var h = new Harness();
        h.ConnectV2();
        var attempts = 0;
        h.Api.OnTestLog = _ => ++attempts < 3 ? throw new InvalidOperationException("mất mạng") : Task.CompletedTask;

        h.ResultNg();
        Assert.Equal(1, attempts);
        h.Scheduler.FireAll();
        Assert.Equal(2, attempts);
        h.Scheduler.FireAll();
        Assert.Equal(3, attempts);
        h.Scheduler.FireAll();
        Assert.Equal(3, attempts); // thành công ở lần 3, không thử thêm
    }

    // ------------------------------------------------------------------------------------------------------
    // AC5 — không có kế hoạch Running
    // ------------------------------------------------------------------------------------------------------

    [Fact]
    public void KhongCoKeHoach_OkBiTuDiscardKhongGhiLog_NgKhongGhiLog()
    {
        var h = new Harness();
        h.ConnectV2();
        h.Sut.HasRunningPlan = () => false;

        h.ResultOk(105);

        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.Discard));
        Assert.Equal(TesterNoticeKind.NoActivePlan, h.LastNotice!.Kind);
        Assert.Equal(TesterTexts.NoActivePlan, h.LastNotice.Message);

        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");
        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal(TesterNoticeKind.NoActivePlan, h.LastNotice!.Kind);

        h.ResultNg(106);
        Assert.Empty(h.Api.TestLogs);
        Assert.Empty(h.Api.Saves);
    }

    // ------------------------------------------------------------------------------------------------------
    // AC7 — firmware cũ
    // ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task FirmwareCu_ResultKhongNets_VanChayLuongOkLogNetsNullVaCoCoBannerVang()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#ERR,CODE=BAD_CMD"); // trả lời #GOLDEN? — firmware cũ không biết lệnh
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        Assert.False(h.Sut.GoldenUnavailable);
        Assert.True(h.Sut.FirmwareLacksDetail);

        h.Link.Receive("#RESULT,SEQ=105,R=OK,GM=3A7F");
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.True(h.Sut.FirmwareLacksDetail);

        await h.Sut.HandleScanAsync("TAG1");
        h.Link.Receive("#BIND_OK,SEQ=105");

        var save = Assert.Single(h.Api.Saves);
        Assert.Null(save.Nets);
        Assert.Empty(h.Api.Goldens);
    }

    [Fact]
    public void FirmwareCu_ErrBadCmdChoGoldenKhongBiHieuNhamLaLoiBind()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        h.Link.Receive("#ERR,CODE=BAD_CMD");

        Assert.Equal(0, h.Scheduler.ActiveCount);
        Assert.DoesNotContain(h.Notices, n => n.Kind == TesterNoticeKind.MachineError);
        Assert.True(h.Sut.FirmwareLacksDetail);
    }

    [Fact]
    public void FirmwareMoi_ResultCoNets_KhongCoBannerFirmwareCu()
    {
        var h = new Harness();
        h.ConnectV2();

        h.ResultOk();

        Assert.False(h.Sut.FirmwareLacksDetail);
        Assert.True(h.Sut.NetsSupported);
    }

    [Fact]
    public void NapLaiFirmware_HelloFwKhac_BietLaiCoNetsHayKhong()
    {
        var h = new Harness();
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#ERR,CODE=BAD_CMD");
        Assert.True(h.Sut.FirmwareLacksDetail);

        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=AAAA0001");

        Assert.False(h.Sut.FirmwareLacksDetail);
        Assert.Equal(2, h.Link.CountSent(TesterCommandKind.GoldenQuery));
    }

    // Hồi quy: tự hủy do chưa có kế hoạch (US-34 AC5) — đúng 1 thông báo, event "Tự hủy" không người duyệt, không dòng log.
    [Fact]
    public void KhongCoKeHoach_TuHuy_MotThongBaoEventTuHuyKhongNguoiDuyet()
    {
        var h = new Harness();
        h.ConnectV2();
        h.Sut.HasRunningPlan = () => false;

        h.ResultOk(105);
        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.NoActivePlan);
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");

        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.NoActivePlan);
        Assert.Empty(h.Api.TestLogs);
        var discard = Assert.Single(h.Api.Events, e => e.Type == TesterEventType.VoidDiscard);
        Assert.Equal($"Tự hủy: {TesterTexts.NoActivePlan}", discard.Detail);
        Assert.Null(discard.ApprovedBy);
    }
}
