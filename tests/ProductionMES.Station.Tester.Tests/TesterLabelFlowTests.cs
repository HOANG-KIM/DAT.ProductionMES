using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>
/// State machine với luồng in tem QR (US-29): Printing, quét sai tem, tem chờ dán dùng lại, in lại, đồng bộ sau reconnect/restart.
/// </summary>
public class TesterLabelFlowTests
{
    private sealed class Harness
    {
        public FakeTesterLink Link { get; } = new();

        public FakeServerApi Api { get; } = new();

        public FakeLabelGateway Labels { get; } = new();

        public ManualScheduler Scheduler { get; } = new();

        public List<TesterNotice> Notices { get; } = new();

        public DateTime Clock { get; set; } = new DateTime(2026, 11, 5, 8, 30, 0);

        public TesterStationController Sut { get; }

        public Harness()
        {
            Sut = new TesterStationController(
                Link, Api, new ImmediateDispatcher(), Scheduler,
                new TesterOptions { CommandTimeoutMs = 2000 }, NullTesterLog.Instance,
                () => Clock, Labels);
            Sut.NoticeRaised += Notices.Add;
        }

        public void Connect(string boot = "8F21C04D", string pong = "#PONG,ST=IDLE,SEQ=0")
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive($"#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT={boot}");
            Link.Receive(pong);
        }

        public void TestOk(int seq = 105) => Link.Receive($"#RESULT,SEQ={seq},R=OK,GM=3A7F");

        public void ToWaitScan(int seq = 105)
        {
            Connect();
            TestOk(seq);
            Assert.Equal(TesterState.WaitScan, Sut.State);
        }
    }

    // AC10: RESULT OK -> xin mã (gửi BOOT/SEQ/thời gian) + in -> WaitScan "DÁN TEM SỐ ... VÀ QUÉT".
    [Fact]
    public void ResultOk_XinMaVaInTem_SangWaitScan()
    {
        var h = new Harness();

        h.ToWaitScan(seq: 105);

        var issue = Assert.Single(h.Labels.Issues);
        Assert.Equal("8F21C04D", issue.BootId);
        Assert.Equal(105, issue.Seq);
        Assert.Equal(h.Clock, issue.EndedAt);
        Assert.Single(h.Labels.Printed);
        Assert.Equal(new[] { 1 }, h.Labels.Registered);
        Assert.Equal("DÁN TEM SỐ 0131 VÀ QUÉT MÃ QR", h.Sut.StatusText);
        Assert.Equal("QR-0131", h.Sut.CurrentLabel!.TagCode);
        Assert.Empty(h.Api.Checks);
    }

    // AC10: trong lúc xin mã/in, trạng thái là Printing và chặn quét.
    [Fact]
    public async Task DangXinMa_TrangThaiPrintingVaChanQuet()
    {
        var h = new Harness();
        var gate = new TaskCompletionSource<TesterLabel>();
        h.Labels.OnIssue = _ => gate.Task;
        h.Connect();

        h.TestOk();

        Assert.Equal(TesterState.Printing, h.Sut.State);
        Assert.Equal("ĐANG IN TEM…", h.Sut.StatusText);
        var scan = await h.Sut.HandleScanAsync("QR-0131");
        Assert.Equal(TesterScanOutcomeKind.Busy, scan.Kind);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));

        gate.SetResult(new TesterLabel(1, "QR-0131", "0131", 0, false));
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    // AC12: quét đúng mã -> BIND (không gọi CheckTag) -> BIND_OK -> lưu Scan -> SAVED -> UNLOCKED -> Ready.
    [Fact]
    public async Task QuetDungMa_BindLuuRoiMoKhoa()
    {
        var h = new Harness();
        h.ToWaitScan();

        var outcome = await h.Sut.HandleScanAsync("QR-0131");

        Assert.Equal(TesterScanOutcomeKind.Bound, outcome.Kind);
        Assert.Equal(TesterState.Binding, h.Sut.State);
        Assert.Empty(h.Api.Checks);
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.Bind));

        h.Link.Receive("#BIND_OK,SEQ=105");
        Assert.Equal("QR-0131", Assert.Single(h.Api.Saves).TagCode);
        Assert.Equal(1, h.Link.CountSent(TesterCommandKind.Saved));

        h.Link.Receive("#UNLOCKED,SEQ=105");
        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    // AC12: quét mã khác -> SAI TEM, không BIND, không lưu, ghi event LABEL_MISMATCH; quét lại đúng thì chạy tiếp.
    [Fact]
    public async Task QuetSaiMa_KhongBindGhiEventMismatch()
    {
        var h = new Harness();
        h.ToWaitScan();

        var outcome = await h.Sut.HandleScanAsync("TEM-KHAC");

        Assert.Equal(TesterScanOutcomeKind.LabelMismatch, outcome.Kind);
        Assert.Equal("SAI TEM — quét tem số 0131 vừa in", outcome.Message);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));
        Assert.Empty(h.Api.Saves);
        Assert.Contains(h.Api.Events, e => e.Type == TesterEventType.LabelMismatch && e.TagCode == "TEM-KHAC");

        var retry = await h.Sut.HandleScanAsync("QR-0131");
        Assert.Equal(TesterScanOutcomeKind.Bound, retry.Kind);
    }

    // AC11: lệnh in lỗi -> vẫn Printing, "IN LỖI — bấm In lại", máy khóa; In lại lần đầu không tính lượt in lại.
    [Fact]
    public async Task InLoi_ChoInLaiKhongTinhLuotInLai()
    {
        var h = new Harness();
        var fail = true;
        h.Labels.OnPrint = _ => fail ? throw new InvalidOperationException("Thiếu Excel") : Task.CompletedTask;
        h.Connect();

        h.TestOk();

        Assert.Equal(TesterState.Printing, h.Sut.State);
        Assert.Equal("IN LỖI — bấm In lại", h.Sut.StatusText);
        Assert.True(h.Sut.CanReprint);
        Assert.Empty(h.Labels.Registered);
        Assert.Contains(h.Notices, n => n.Kind == TesterNoticeKind.LabelPrintFailed);

        fail = false;
        var outcome = await h.Sut.ReprintAsync();

        Assert.Equal(TesterReprintOutcomeKind.Done, outcome.Kind);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Empty(h.Labels.Reprints);
        Assert.Equal(new[] { 1 }, h.Labels.Registered);
    }

    // AC11: lỗi server khi xin mã -> báo lỗi, "Thử lại"; máy khóa; không hàng đợi.
    [Fact]
    public void XinMaLoi_ThuLaiThanhCong()
    {
        var h = new Harness();
        var fail = true;
        h.Labels.OnIssue = _ => fail
            ? Task.FromException<TesterLabel>(new InvalidOperationException("Chưa cấu hình Mã Line / Số hiệu thiết bị cho trạm X"))
            : Task.FromResult(new TesterLabel(1, "QR-0131", "0131", 0, false));
        h.Connect();

        h.TestOk();

        Assert.Equal(TesterState.Printing, h.Sut.State);
        Assert.Equal("LỖI XIN MÃ TEM — bấm Thử lại", h.Sut.StatusText);
        Assert.True(h.Sut.CanRetryLabel);
        Assert.Empty(h.Labels.Printed);

        fail = false;
        Assert.True(h.Sut.RetryLabel());

        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Equal(2, h.Labels.Issues.Count);
        Assert.Equal(h.Labels.Issues[0].Seq, h.Labels.Issues[1].Seq);
    }

    // AC14: tem chờ dán đã in được gắn lại -> KHÔNG in tem mới, hiện "DÙNG TEM ĐÃ IN SỐ ...".
    [Fact]
    public void TemChoDanDungLai_KhongInTemMoi()
    {
        var h = new Harness();
        h.Labels.OnIssue = _ => Task.FromResult(new TesterLabel(1, "QR-0131", "0131", 1, true));

        h.ToWaitScan();

        Assert.Empty(h.Labels.Printed);
        Assert.Equal("DÙNG TEM ĐÃ IN SỐ 0131 — DÁN VÀ QUÉT", h.Sut.StatusText);
        Assert.Contains(h.Notices, n => n.Kind == TesterNoticeKind.LabelReused);
    }

    // AC14: rút dây sau khi đã in -> kết quả mới gọi lại Issue (server trả tem cũ) và không in lại.
    [Fact]
    public void RutDayRoiThongDienLai_XinMaLaiNhanTemCu()
    {
        var h = new Harness();
        h.ToWaitScan(seq: 105);
        h.Labels.OnIssue = _ => Task.FromResult(new TesterLabel(1, "QR-0131", "0131", 1, true));

        h.Link.Receive("#VOID,SEQ=105,REASON=REMOVED");
        Assert.Equal(TesterState.Ready, h.Sut.State);
        h.TestOk(seq: 106);

        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Equal(2, h.Labels.Issues.Count);
        Assert.Equal(106, h.Labels.Issues[1].Seq);
        Assert.Single(h.Labels.Printed);
    }

    // AC5: PONG TESTING -> RESULT: gửi kèm thời điểm bắt đầu; không thấy TESTING -> StartedAt = null (server tính theo takt).
    [Fact]
    public void ThoiGianBatDau_GhiNhanKhiPongBaoTesting()
    {
        var h = new Harness();
        h.Connect();
        h.Clock = new DateTime(2026, 11, 5, 8, 30, 10);
        h.Link.Receive("#PONG,ST=TESTING,SEQ=0");
        h.Clock = new DateTime(2026, 11, 5, 8, 30, 12);
        h.Link.Receive("#PONG,ST=TESTING,SEQ=0");
        h.Clock = new DateTime(2026, 11, 5, 8, 30, 40);

        h.TestOk();

        var issue = Assert.Single(h.Labels.Issues);
        Assert.Equal(new DateTime(2026, 11, 5, 8, 30, 10), issue.StartedAt);
        Assert.Equal(new DateTime(2026, 11, 5, 8, 30, 40), issue.EndedAt);
    }

    [Fact]
    public void ThoiGianBatDau_KhongBatDuocTesting_LaNull()
    {
        var h = new Harness();
        h.ToWaitScan();

        Assert.Null(Assert.Single(h.Labels.Issues).StartedAt);
    }

    // Khởi động lại App: máy vẫn giữ OK -> #RESULT? -> xin mã -> server trả tem chờ dán cũ (AC15), về đúng WaitScan.
    [Fact]
    public void KhoiDongLaiApp_MayVanGiuKetQua_VeWaitScanVoiTemCu()
    {
        var h = new Harness();
        h.Labels.OnIssue = _ => Task.FromResult(new TesterLabel(1, "QR-0131", "0131", 1, true));
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");

        h.Link.Receive("#PONG,ST=WAIT_BIND,SEQ=105");
        h.TestOk(105);

        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Empty(h.Labels.Printed);
        Assert.Equal("DÙNG TEM ĐÃ IN SỐ 0131 — DÁN VÀ QUÉT", h.Sut.StatusText);
    }

    // Mất kết nối khi đang WaitScan rồi nối lại, máy vẫn giữ đúng SEQ -> WaitScan với tem cũ, KHÔNG xin mã lần nữa.
    [Fact]
    public void MatKetNoiRoiNoiLai_VeWaitScanKhongXinMaLai()
    {
        var h = new Harness();
        h.ToWaitScan();

        h.Link.ClosePort();
        Assert.Equal(TesterState.Disconnected, h.Sut.State);
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#PONG,ST=WAIT_BIND,SEQ=105");

        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Single(h.Labels.Issues);
        Assert.Equal("QR-0131", h.Sut.CurrentLabel!.TagCode);
    }

    // Mất kết nối ngay lúc đang xin mã/in: nối lại và hoàn tất -> WaitScan.
    [Fact]
    public void MatKetNoiKhiDangIn_NoiLaiRoiHoanTat_VeWaitScan()
    {
        var h = new Harness();
        var gate = new TaskCompletionSource<TesterLabel>();
        h.Labels.OnIssue = _ => gate.Task;
        h.Connect();
        h.TestOk();
        Assert.Equal(TesterState.Printing, h.Sut.State);

        h.Link.ClosePort();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#PONG,ST=WAIT_BIND,SEQ=105");
        Assert.Equal(TesterState.Printing, h.Sut.State);
        Assert.Single(h.Labels.Issues);

        gate.SetResult(new TesterLabel(1, "QR-0131", "0131", 0, false));

        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    // Máy reset (BOOT khác) khi đang chờ dán: kết quả mất, về Ready; tem vẫn Chờ dán trên server (client không hủy).
    [Fact]
    public void MayResetKhiChoDan_VeReadyKhongHuyTem()
    {
        var h = new Harness();
        h.ToWaitScan();

        h.Link.Receive("#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=AAAA0001");

        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Null(h.Sut.CurrentLabel);
        Assert.Contains(h.Api.Events, e => e.Type == TesterEventType.VoidReboot);
    }

    // AC13 (đổi 06/11/2026): mọi lần in lại cần Tổ trưởng, kể cả lần thứ 1; luôn in đúng mã cũ.
    [Fact]
    public async Task InLai_MoiLanCanToTruongDuyet()
    {
        var h = new Harness();
        h.Labels.ReprintsAfterCount = 2;
        h.ToWaitScan();
        Assert.True(h.Sut.ReprintNeedsApproval);

        var noToken = await h.Sut.ReprintAsync();
        Assert.Equal(TesterReprintOutcomeKind.NeedsApproval, noToken.Kind);
        Assert.Empty(h.Labels.Reprints);

        var first = await h.Sut.ReprintAsync("token-1");
        Assert.Equal(TesterReprintOutcomeKind.Done, first.Kind);
        var firstCall = Assert.Single(h.Labels.Reprints);
        Assert.Equal(1, firstCall.Id);
        Assert.Equal("token-1", firstCall.Token);
        Assert.True(h.Sut.ReprintNeedsApproval);

        var second = await h.Sut.ReprintAsync();
        Assert.Equal(TesterReprintOutcomeKind.NeedsApproval, second.Kind);
        Assert.Single(h.Labels.Reprints);

        h.Labels.ReprintsAfterCount = 3;
        var approved = await h.Sut.ReprintAsync("token-2");
        Assert.Equal(TesterReprintOutcomeKind.Done, approved.Kind);
        Assert.Equal("token-2", h.Labels.Reprints[1].Token);
        Assert.All(h.Labels.Printed, p => Assert.Equal("QR-0131", p.TagCode));
        Assert.Equal(3, h.Labels.Printed.Count);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    // AC13: lần in lại đã duyệt + tính lượt nhưng in lỗi -> bấm In lại tiếp không phải duyệt lại, không tính thêm lượt.
    [Fact]
    public async Task InLai_DaDuyetNhungInLoi_InLaiKhongCanDuyetLai()
    {
        var h = new Harness();
        h.ToWaitScan();
        var fail = true;
        h.Labels.OnPrint = _ => fail ? throw new InvalidOperationException("Kẹt giấy") : Task.CompletedTask;

        var failed = await h.Sut.ReprintAsync("token-1");
        Assert.Equal(TesterReprintOutcomeKind.Failed, failed.Kind);
        Assert.Single(h.Labels.Reprints);
        Assert.False(h.Sut.ReprintNeedsApproval);

        fail = false;
        var retry = await h.Sut.ReprintAsync();
        Assert.Equal(TesterReprintOutcomeKind.Done, retry.Kind);
        Assert.Single(h.Labels.Reprints);
        Assert.True(h.Sut.ReprintNeedsApproval);
    }

    // Không in lại được khi đang Binding (đã quét đúng).
    [Fact]
    public async Task InLai_KhiDangBinding_KhongChoPhep()
    {
        var h = new Harness();
        h.ToWaitScan();
        await h.Sut.HandleScanAsync("QR-0131");

        Assert.False(h.Sut.CanReprint);
        var outcome = await h.Sut.ReprintAsync();
        Assert.Equal(TesterReprintOutcomeKind.NotAllowed, outcome.Kind);
    }

    // Tổ trưởng hủy kết quả khi đang Printing (in lỗi kéo dài): được phép; máy về Ready sau VOID.
    [Fact]
    public void HuyKetQua_KhiInLoi_DuocPhep()
    {
        var h = new Harness();
        h.Labels.OnPrint = _ => throw new InvalidOperationException("lỗi in");
        h.Connect();
        h.TestOk();

        Assert.True(h.Sut.CanDiscard);
        Assert.True(h.Sut.Discard("to.truong"));
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");

        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    // Công tắc: đang Printing không được đổi chế độ (phải hủy kết quả trước).
    [Fact]
    public void DangPrinting_KhongDoiDuocCongTac()
    {
        var h = new Harness();
        h.Labels.OnIssue = _ => new TaskCompletionSource<TesterLabel>().Task;
        h.Connect();
        h.TestOk();

        Assert.Equal(TesterState.Printing, h.Sut.State);
        Assert.False(h.Sut.CanChangeMode);
    }
}
