using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-37 — máy NGLOCK khóa sau NG: TĐ1 ghi log rồi SAVED, TĐ2 bắt quét tem dây lỗi (AC1..AC8).</summary>
public class TesterNgLockTests
{
    private const string GoldenNets = "1-2;3-4;5-6;7-8";
    private const string NgNets = "1-2;3-4;7-8";
    private const string Hello = "#HELLO,FW=1.6.0,PINS=8,GM=3A7F,BOOT=8F21C04D,NGLOCK=1";
    private const string HelloOld = "#HELLO,FW=1.5.0,PINS=8,GM=3A7F,BOOT=8F21C04D";

    private sealed class Harness
    {
        public FakeTesterLink Link { get; } = new();

        public FakeServerApi Api { get; } = new();

        public ManualScheduler Scheduler { get; } = new();

        public List<TesterNotice> Notices { get; } = new();

        public TesterStationController Sut { get; }

        public Harness(bool secondRound)
        {
            Sut = new TesterStationController(
                Link, Api, new ImmediateDispatcher(), Scheduler,
                new TesterOptions { CommandTimeoutMs = 2000 }, NullTesterLog.Instance,
                () => new DateTime(2026, 12, 11, 8, 30, 0))
            {
                SecondRound = secondRound,
            };
            Sut.NoticeRaised += Notices.Add;
        }

        public void ToReady(string hello = Hello)
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive(hello);
            Link.Receive($"#GOLDEN,GM=3A7F,PINS=8,NETS={GoldenNets}");
            Link.Receive("#PONG,ST=IDLE,SEQ=0");
        }

        public void ResultNg(int seq = 106) => Link.Receive($"#RESULT,SEQ={seq},R=NG,GM=3A7F,NETS={NgNets}");
    }

    // ----- AC1 -----

    [Fact]
    public void Hello_CoNgLock_BatCoVaHelloMoiKhongCoThiTat()
    {
        var h = new Harness(secondRound: false);
        h.ToReady();
        Assert.True(h.Sut.NgLock);

        h.Link.Receive(HelloOld);

        Assert.False(h.Sut.NgLock);
    }

    [Fact]
    public void FirmwareCu_NgGiuHanhViUS34_KhongSavedKhongPopup_CaHaiTram()
    {
        foreach (var second in new[] { false, true })
        {
            var h = new Harness(second);
            h.ToReady(HelloOld);

            h.ResultNg();

            Assert.Equal(TesterState.Ready, h.Sut.State);
            Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
            Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
            var log = Assert.Single(h.Api.TestLogs);
            Assert.Equal(TesterLogResult.Ng, log.Result);
            Assert.Null(log.TagCode);
            Assert.Null(log.NoTagReason);
            Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.WireNgText);
        }
    }

    // ----- AC2 -----

    [Fact]
    public void Td1_Ng_GhiLogKhongTemRoiSavedNgay_KhongPopup()
    {
        var h = new Harness(secondRound: false);
        h.ToReady();

        h.ResultNg();

        Assert.Equal(TesterState.Ready, h.Sut.State);
        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Ng, log.Result);
        Assert.Equal(106, log.Seq);
        Assert.Equal(TesterNoTagReason.FirstRoundNoLabel, log.NoTagReason);
        Assert.Contains("#SAVED,SEQ=106", h.Link.SentLines);
        Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.WireNgText);

        h.Link.Receive("#UNLOCKED,SEQ=106");

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.WireNgText); // banner đỏ vẫn hiển thị sau khi mở khóa
    }

    [Fact]
    public void Td1_Ng_GhiLogLoi_VanGuiSavedDeKhongKetMay()
    {
        var h = new Harness(secondRound: false);
        h.ToReady();
        h.Api.OnTestLog = _ => throw new InvalidOperationException("mất mạng");

        h.ResultNg();

        Assert.Contains("#SAVED,SEQ=106", h.Link.SentLines);
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.Saved));
    }

    [Fact]
    public void Td1_Ng_ChuaCoKeHoach_DiscardKhongGhiLog()
    {
        var h = new Harness(secondRound: false) { };
        h.Sut.HasRunningPlan = () => false;
        h.ToReady();

        h.ResultNg();

        Assert.Empty(h.Api.TestLogs);
        Assert.Contains("#DISCARD,SEQ=106", h.Link.SentLines);
        Assert.Equal(TesterNoticeKind.NoActivePlan, h.Notices[^1].Kind);
    }

    // ----- AC3 -----

    [Fact]
    public void Td2_Ng_VaoWaitNgTag_ChuaGhiLogChuaSavedDiscard()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();

        h.ResultNg();

        Assert.Equal(TesterState.WaitNgTag, h.Sut.State);
        Assert.True(h.Sut.IsWaitingNgTag);
        Assert.Equal(TesterTexts.NgWaitTag, h.Sut.StatusText);
        Assert.Equal("DÂY NG — HỞ: 5-6", h.Sut.WireNgText);
        Assert.True(h.Sut.CanSkipNgTag);
        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));
        Assert.False(h.Sut.CanChangeMode);
    }

    [Fact]
    public void Td2_Ng_PongWaitNgVaRutDay_KhongLamGiThemMayVanKhoa()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();

        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");
        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");

        Assert.Equal(TesterState.WaitNgTag, h.Sut.State);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.ResultQuery));
        Assert.Empty(h.Api.TestLogs);
    }

    // ----- AC4 -----

    [Fact]
    public async Task Td2_QuetTemHopLe_LuuNgKemTemRoiSavedVaUnlocked()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();

        var outcome = await h.Sut.HandleScanAsync("TAG-NG-1");

        Assert.Equal(TesterScanOutcomeKind.NgTagSaved, outcome.Kind);
        var save = Assert.Single(h.Api.NgSaves);
        Assert.Equal("TAG-NG-1", save.TagCode);
        Assert.Equal("8F21C04D", save.BootId);
        Assert.Equal(106, save.Seq);
        Assert.Equal("3A7F", save.GoldenCrc);
        Assert.Equal(NgNets, save.Nets);
        Assert.Contains("#SAVED,SEQ=106", h.Link.SentLines);
        Assert.Empty(h.Api.Saves); // không phải scan OK
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));
        Assert.Empty(h.Api.TestLogs); // log do server ghi cùng giao dịch, trạm không gửi riêng

        h.Link.Receive("#UNLOCKED,SEQ=106");

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal(TesterNoticeKind.Saved, h.Notices[^1].Kind);
        Assert.Equal("ĐÃ LƯU NG TAG-NG-1", h.Notices[^1].Message);
        Assert.Null(h.Sut.WireNgText);
    }

    [Fact]
    public async Task Td2_SavedChiGuiSauKhiServerCommit()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        var gate = new TaskCompletionSource<TesterSaveResult>();
        h.Api.OnSaveNg = _ => gate.Task;

        var pending = h.Sut.HandleScanAsync("TAG-NG-1");

        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        Assert.Equal(TesterTexts.NgSaving, h.Sut.StatusText);
        Assert.False(h.Sut.CanSkipNgTag);
        gate.SetResult(new TesterSaveResult(true));
        await pending;
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.Saved));
    }

    // ----- AC5 -----

    [Fact]
    public async Task Td2_TemKhongHopLe_BaoLoiVanChoKhongSavedDiscardKhongLuu_NhieuLan()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        h.Api.OnSaveNg = _ => Task.FromResult(new TesterSaveResult(false, "CHƯA THÔNG ĐIỆN LẦN 1"));

        for (var i = 0; i < 3; i++)
        {
            var outcome = await h.Sut.HandleScanAsync($"TAG-X{i}");
            Assert.Equal(TesterScanOutcomeKind.NgTagRejected, outcome.Kind);
            Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 1 — Mang dây về Thông điện 1", outcome.Message);
        }

        Assert.Equal(TesterState.WaitNgTag, h.Sut.State);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(3, h.Api.Events.Count(e => e.Type == TesterEventType.NgTagRejected));
        Assert.Equal(TesterNoticeKind.NgTagRejected, h.Notices[^1].Kind);
        Assert.True(h.Sut.CanSkipNgTag);
    }

    [Fact]
    public async Task Td2_LoiServer_PopupOLai_QuetLaiDuoc()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        h.Api.OnSaveNg = _ => throw new InvalidOperationException("mất mạng");

        var failed = await h.Sut.HandleScanAsync("TAG-NG-1");

        Assert.Equal(TesterScanOutcomeKind.ServerError, failed.Kind);
        Assert.Equal("mất mạng", failed.Message);
        Assert.Equal(TesterState.WaitNgTag, h.Sut.State);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));

        h.Api.OnSaveNg = _ => Task.FromResult(new TesterSaveResult(true));
        var ok = await h.Sut.HandleScanAsync("TAG-NG-1");

        Assert.Equal(TesterScanOutcomeKind.NgTagSaved, ok.Kind);
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.Saved));
    }

    // ----- AC6 -----

    [Fact]
    public async Task Td2_ToTruongBoQuaQuetTem_LuuNgKhongTemRoiDiscard_KhongGhiThemLogHayEventHuy()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();

        var outcome = await h.Sut.SkipNgTagAsync("token-tt", "to_truong");

        Assert.True(outcome.Success);
        var (token, entry) = Assert.Single(h.Api.NgSkips);
        Assert.Equal("token-tt", token);
        Assert.Equal(TesterNoTagReason.SkippedBySupervisor, entry.NoTagReason);
        Assert.Null(entry.TagCode);
        Assert.Equal(106, entry.Seq);
        Assert.Contains("#DISCARD,SEQ=106", h.Link.SentLines);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        var skipped = Assert.Single(h.Api.Events, e => e.Type == TesterEventType.NgTagSkipped);
        Assert.Equal("to_truong", skipped.ApprovedBy);

        h.Link.Receive("#VOID,SEQ=106,REASON=DISCARD");

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Empty(h.Api.TestLogs);
        Assert.DoesNotContain(h.Api.Events, e => e.Type == TesterEventType.VoidDiscard);
        Assert.Equal(TesterNoticeKind.NgTagSkipped, h.Notices[^1].Kind);
    }

    [Fact]
    public async Task Td2_BoQuaQuetTem_ServerLoi_PopupOLaiMayVanKhoa()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        h.Api.OnSkipNg = (_, _) => throw new InvalidOperationException("Không đủ quyền");

        var outcome = await h.Sut.SkipNgTagAsync("token-sai", "x");

        Assert.False(outcome.Success);
        Assert.Equal("Không đủ quyền", outcome.Message);
        Assert.Equal(TesterState.WaitNgTag, h.Sut.State);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
        Assert.True(h.Sut.CanSkipNgTag);
    }

    // ----- AC7 -----

    [Fact]
    public void Td2_MatLinkKhiCho_GhiNgKhongTemLyDoMatKetNoi_DongPopup()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();

        h.Link.ClosePort();

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Ng, log.Result);
        Assert.Null(log.TagCode);
        Assert.Equal(TesterNoTagReason.LinkLostOrReset, log.NoTagReason);
        Assert.Equal(106, log.Seq);
        Assert.Equal(TesterState.Disconnected, h.Sut.State);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
    }

    [Fact]
    public void Td2_HelloMoiKhiCho_GhiNgKhongTemVeReady()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();

        h.Link.Receive("#HELLO,FW=1.6.0,PINS=8,GM=3A7F,BOOT=AAAA1111,NGLOCK=1");

        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterNoTagReason.LinkLostOrReset, log.NoTagReason);
        Assert.Equal("8F21C04D", log.BootId); // BOOT của chính kết quả NG, không phải BOOT mới
        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal(TesterNoticeKind.NgTagAbandoned, h.Notices[^1].Kind);
    }

    [Fact]
    public async Task Td2_MatLinkTrongLucDangLuu_LuuThatBai_GhiNgKhongTemDungMotLan()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        var gate = new TaskCompletionSource<TesterSaveResult>();
        h.Api.OnSaveNg = _ => gate.Task;
        var pending = h.Sut.HandleScanAsync("TAG-NG-1");

        h.Link.ClosePort();
        Assert.Empty(h.Api.TestLogs); // đang lưu dở: bước lưu tự quyết định
        gate.SetResult(new TesterSaveResult(false, "Tem bị chiếm"));
        var outcome = await pending;

        Assert.Equal(TesterScanOutcomeKind.Aborted, outcome.Kind);
        Assert.Equal(TesterNoTagReason.LinkLostOrReset, Assert.Single(h.Api.TestLogs).NoTagReason);
    }

    [Fact]
    public async Task Td2_MatLinkTrongLucDangLuu_LuuThanhCong_KhongGhiThemLogKhongTem()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        var gate = new TaskCompletionSource<TesterSaveResult>();
        h.Api.OnSaveNg = _ => gate.Task;
        var pending = h.Sut.HandleScanAsync("TAG-NG-1");

        h.Link.ClosePort();
        gate.SetResult(new TesterSaveResult(true));
        await pending;

        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
    }

    [Fact]
    public void KhoiDongLaiKhiMayDangWaitNg_GuiResultQueryRoiXuLyNhuAc3()
    {
        var h = new Harness(secondRound: true);
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive(Hello);
        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=8,NETS={GoldenNets}");

        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");

        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.ResultQuery));
        h.ResultNg(); // máy gửi lại dòng NG cũ

        Assert.Single(h.Api.Lookups);
        Assert.Equal(TesterState.WaitNgTag, h.Sut.State);
        Assert.Empty(h.Api.TestLogs);
    }

    [Fact]
    public void KhoiDongLaiTd1_KhiMayDangWaitNg_ResultQueryRoiGhiLogVaSaved()
    {
        var h = new Harness(secondRound: false);
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive(Hello);
        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=8,NETS={GoldenNets}");
        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");

        h.ResultNg();

        Assert.Single(h.Api.TestLogs);
        Assert.Contains("#SAVED,SEQ=106", h.Link.SentLines);
        Assert.Empty(h.Api.Lookups);
    }

    // ----- AC8 -----

    [Fact]
    public async Task NgNhanLaiSauKhiDaLuuKemTem_ChiGuiLaiSaved_KhongPopupKhongLogThem()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        await h.Sut.HandleScanAsync("TAG-NG-1"); // SAVED đã gửi nhưng UNLOCKED rơi mất
        h.Scheduler.FireAll();
        h.Scheduler.FireAll();
        h.Scheduler.FireAll(); // hết lượt gửi lại -> bỏ chờ
        Assert.Equal(TesterState.Ready, h.Sut.State);
        var savedBefore = h.Link.CountSent(TesterCommandKind.Saved);

        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");
        Assert.Equal(savedBefore + 1, h.Link.CountSent(TesterCommandKind.Saved)); // PONG WAIT_NG -> tự gửi lại SAVED
        h.ResultNg(); // máy gửi lại dòng NG (RESULT? / retry)

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Empty(h.Api.TestLogs);
        Assert.Single(h.Api.NgSaves);
        Assert.Empty(h.Api.Lookups);
    }

    [Fact]
    public async Task NgNhanLaiSauBoQuaQuetTem_GuiLaiDiscardKhongPhaiSaved()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        await h.Sut.SkipNgTagAsync("t", "tt");
        h.Link.Receive("#VOID,SEQ=106,REASON=DISCARD");

        h.ResultNg();

        Assert.Equal(2, h.Link.CountSent(TesterCommandKind.Discard));
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Saved));
        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    [Fact]
    public void NgDaMatLinkGhiKhongTem_NhanLaiCungNg_ChiSavedKhongBoSungTem()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        h.Link.ClosePort();
        h.Link.OpenPort();
        h.Link.Receive(Hello);
        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.ResultQuery)); // BOOT cũ giữ nguyên => xin lại dòng NG

        h.ResultNg();

        Assert.Contains("#SAVED,SEQ=106", h.Link.SentLines);
        Assert.Single(h.Api.TestLogs);
        Assert.Empty(h.Api.Lookups);
        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    [Fact]
    public void Td2_NgNhanLaiQuaResultQuery_ServerDaCoDong_MoKhoaKhongMoPopup()
    {
        var h = new Harness(secondRound: true);
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive(Hello);
        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=8,NETS={GoldenNets}");
        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");
        h.Api.OnLookup = (_, _) => Task.FromResult(new TesterLogLookup(true, "TAG-NG-1"));

        h.ResultNg();

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Contains("#SAVED,SEQ=106", h.Link.SentLines);
        Assert.Empty(h.Api.TestLogs);
    }

    [Fact]
    public void Td2_NgNhanLaiQuaResultQuery_ServerDaBoQua_GuiDiscard()
    {
        var h = new Harness(secondRound: true);
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive(Hello);
        h.Link.Receive($"#GOLDEN,GM=3A7F,PINS=8,NETS={GoldenNets}");
        h.Link.Receive("#PONG,ST=WAIT_NG,SEQ=106");
        h.Api.OnLookup = (_, _) => Task.FromResult(new TesterLogLookup(true, null, TesterNoTagReason.SkippedBySupervisor));

        h.ResultNg();

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Contains("#DISCARD,SEQ=106", h.Link.SentLines);
    }

    [Fact]
    public async Task Td2_SauNgDoLaiOk_LuongOkBinhThuong()
    {
        // AC9 phía trạm: sau khi NG mở khóa, kết quả OK kế tiếp quét bình thường (WaitScan -> BIND -> lưu OK).
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();
        await h.Sut.HandleScanAsync("TAG-NG-1");
        h.Link.Receive("#UNLOCKED,SEQ=106");

        h.Link.Receive($"#RESULT,SEQ=107,R=OK,GM=3A7F,NETS={GoldenNets}");
        var outcome = await h.Sut.HandleScanAsync("TAG-NG-1");

        Assert.Equal(TesterScanOutcomeKind.Bound, outcome.Kind);
        Assert.Contains("#BIND,SEQ=107", h.Link.SentLines);
    }

    [Fact]
    public async Task Stop_KhiDangChoQuetTemNg_GhiNgKhongTem()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultNg();

        h.Sut.Stop();

        Assert.Equal(TesterNoTagReason.LinkLostOrReset, Assert.Single(h.Api.TestLogs).NoTagReason);
        Assert.Equal(TesterState.Stopped, h.Sut.State);
        await Task.CompletedTask;
    }

    [Theory]
    [InlineData("#HELLO,FW=1.6.0,PINS=8,GM=3A7F,BOOT=8F21C04D,NGLOCK=1", true)]
    [InlineData("#HELLO,FW=1.6.0,PINS=8,GM=3A7F,BOOT=8F21C04D,NGLOCK=0", false)]
    [InlineData("#HELLO,FW=1.5.0,PINS=8,GM=3A7F,BOOT=8F21C04D", false)]
    public void Parser_HelloNgLock(string line, bool expected)
    {
        var parsed = ProtocolParser.Parse(line);

        Assert.Equal(expected, Assert.IsType<HelloMessage>(parsed.Message).NgLock);
    }

    [Fact]
    public void Parser_PongWaitNg()
    {
        var pong = Assert.IsType<PongMessage>(ProtocolParser.Parse("#PONG,ST=WAIT_NG,SEQ=106").Message);

        Assert.Equal(MachineState.WaitNg, pong.State);
        Assert.Equal(106, pong.Seq);
    }
}
