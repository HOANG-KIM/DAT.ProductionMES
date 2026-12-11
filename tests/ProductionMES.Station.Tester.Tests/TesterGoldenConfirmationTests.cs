using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-35 — xác nhận mẫu chuẩn khi áp dụng kế hoạch: chặn ghi/quét tới khi Tổ trưởng xác nhận, xác nhận lại khi GM đổi.</summary>
public class TesterGoldenConfirmationTests
{
    private const string GoldenNets = "1-2;3-4;5-6;7-8";

    private static TesterGoldenConfirmationState Plan(string? confirmedGm = null)
        => new(true, 5, "M-100", "R2", confirmedGm, confirmedGm is null ? null : "tt01");

    private sealed class Harness
    {
        public FakeTesterLink Link { get; } = new();

        public FakeServerApi Api { get; } = new();

        public ManualScheduler Scheduler { get; } = new();

        public List<TesterNotice> Notices { get; } = new();

        public TesterStationController Sut { get; }

        public Harness(TesterGoldenConfirmationState? serverState = null)
        {
            var state = serverState ?? Plan();
            Api.OnGetConfirmation = () => Task.FromResult(state);
            // Server thật: sau khi lưu xác nhận, lần đọc kế tiếp trả GM đã xác nhận.
            Api.OnConfirmGolden = (_, gm) =>
            {
                state = Plan(gm);
                return Task.CompletedTask;
            };
            Sut = new TesterStationController(
                Link, Api, new ImmediateDispatcher(), Scheduler,
                new TesterOptions { CommandTimeoutMs = 2000 }, NullTesterLog.Instance,
                () => new DateTime(2026, 12, 11, 8, 30, 0));
            Sut.NoticeRaised += Notices.Add;
        }

        public void Connect(string gm = "3A7F")
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive($"#HELLO,FW=2.0.0,PINS=16,GM={gm},BOOT=8F21C04D");
            if (gm != "0000")
            {
                Link.Receive($"#GOLDEN,GM={gm},PINS=16,NETS={GoldenNets}");
            }

            Link.Receive("#PONG,ST=IDLE,SEQ=0");
        }

        public void ResultOk(int seq = 105, string gm = "3A7F") => Link.Receive($"#RESULT,SEQ={seq},R=OK,GM={gm},NETS={GoldenNets}");
    }

    [Fact]
    public void SauApDungChuaXacNhan_ChoXacNhanKhoaQuetBannerKhongCoGm()
    {
        var h = new Harness();

        h.Connect();

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.True(h.Sut.CanConfirmGolden);
        Assert.False(h.Sut.GoldenChangedSinceConfirmation);
        Assert.Equal(TesterTexts.AwaitGoldenConfirm, h.Sut.StatusText);
        Assert.Equal("M-100", h.Sut.GoldenPlanModel);
        Assert.Equal("R2", h.Sut.GoldenPlanRevision);
        var question = TesterTexts.GoldenConfirmQuestion(h.Sut.GoldenPlanModel, h.Sut.GoldenPlanRevision);
        Assert.Equal("ĐÃ CÀI MẪU CHUẨN ĐÚNG CHO MODEL M-100 / REV R2 CHƯA?", question);
        Assert.DoesNotContain("3A7F", question);
    }

    [Fact]
    public async Task ChuaXacNhan_OkTuDiscardKhongGiuKhongLogKhongChoQuet()
    {
        var h = new Harness();
        h.Connect();

        h.ResultOk(105);

        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Null(h.Sut.HeldSeq);
        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(TesterNoticeKind.GoldenConfirmRequired, h.Notices[^1].Kind);
        var scan = await h.Sut.HandleScanAsync("TAG1");
        Assert.Equal(TesterScanOutcomeKind.Blocked, scan.Kind);
        Assert.Equal(TesterTexts.AwaitGoldenConfirm, scan.Message);

        // Máy trả VOID DISCARD: không giữ gì, không ghi log, không báo "Đã hủy".
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");
        Assert.Empty(h.Api.TestLogs);
        Assert.DoesNotContain(h.Api.Events, e => e.Type == TesterEventType.VoidDiscard);
    }

    [Fact]
    public void ChuaXacNhan_NgBoQuaKhongLogKhongBanner()
    {
        var h = new Harness();
        h.Connect();

        h.Link.Receive($"#RESULT,SEQ=106,R=NG,GM=3A7F,NETS=1-2;3-4;7-8");

        Assert.Empty(h.Api.TestLogs);
        Assert.Null(h.Sut.WireNgText);
        Assert.DoesNotContain(h.Notices, n => n.Kind == TesterNoticeKind.WireNg);
    }

    [Fact]
    public void ChuaXacNhan_PongVanBaoWaitBind_GuiLaiDiscard()
    {
        var h = new Harness();
        h.Connect();
        var before = h.Link.CountSent(TesterCommandKind.Discard);

        h.Link.Receive("#PONG,ST=WAIT_BIND,SEQ=105");

        Assert.Equal(before + 1, h.Link.CountSent(TesterCommandKind.Discard));
    }

    [Fact]
    public async Task XacNhan_LuuVoiTokenVaGmHienTai_MoKhoaVaNhanKetQuaOk()
    {
        var h = new Harness();
        h.Connect();

        var outcome = await h.Sut.ConfirmGoldenAsync("tok-tt01");

        Assert.True(outcome.Success);
        Assert.Equal(("tok-tt01", "3A7F"), Assert.Single(h.Api.ConfirmCalls));
        Assert.False(h.Sut.AwaitingGoldenConfirmation);
        Assert.Equal(TesterTexts.Ready, h.Sut.StatusText);

        h.ResultOk(105);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Equal(105, h.Sut.HeldSeq);
    }

    [Fact]
    public async Task XacNhanLoi_BannerGiuNguyen()
    {
        var h = new Harness();
        h.Connect();
        h.Api.OnConfirmGolden = (_, _) => throw new InvalidOperationException("Không đủ quyền");

        var outcome = await h.Sut.ConfirmGoldenAsync("tok");

        Assert.False(outcome.Success);
        Assert.Equal("Không đủ quyền", outcome.Message);
        Assert.True(h.Sut.AwaitingGoldenConfirmation);
    }

    [Fact]
    public async Task MayChuaCoMau_KhongChoLuu()
    {
        var h = new Harness();
        h.Connect(gm: "0000");

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.False(h.Sut.CanConfirmGolden);
        var outcome = await h.Sut.ConfirmGoldenAsync("tok");

        Assert.False(outcome.Success);
        Assert.Empty(h.Api.ConfirmCalls);
    }

    [Fact]
    public void KhoiDongLaiCungKeHoachVaGmKhongDoi_KhongHoiLai()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));

        h.Connect();

        Assert.False(h.Sut.AwaitingGoldenConfirmation);
        Assert.Equal(TesterTexts.Ready, h.Sut.StatusText);
        h.ResultOk();
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    [Fact]
    public void KhoiDongLaiGmKhacLanXacNhan_HoiLaiKemDongPhuVaEventGoldenChanged()
    {
        var h = new Harness(Plan(confirmedGm: "AAAA"));

        h.Connect();

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.True(h.Sut.GoldenChangedSinceConfirmation);
        var evt = Assert.Single(h.Api.Events, e => e.Type == TesterEventType.GoldenChanged);
        Assert.Equal("AAAA -> 3A7F", evt.Detail);
    }

    [Fact]
    public void MauDoiGiuaCa_QuaGolden_QuayLaiKhoaQuetGhiEventTuDen()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));
        h.Connect();
        Assert.False(h.Sut.AwaitingGoldenConfirmation);

        h.Link.Receive("#GOLDEN,GM=91C2,PINS=16,NETS=1-2;3-4;5-6;7-8;9-10"); // máy tự gửi sau Learn + Lưu

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.True(h.Sut.GoldenChangedSinceConfirmation);
        Assert.Equal(TesterTexts.AwaitGoldenConfirm, h.Sut.StatusText);
        Assert.Equal("3A7F -> 91C2", Assert.Single(h.Api.Events, e => e.Type == TesterEventType.GoldenChanged).Detail);
    }

    [Fact]
    public void MauDoiGiuaCa_QuaResult_OkBiTuDiscard()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));
        h.Connect();

        h.ResultOk(105, gm: "91C2");

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Null(h.Sut.HeldSeq);
        Assert.Empty(h.Api.TestLogs);
    }

    [Fact]
    public void MauDoiKhiDangGiuKetQuaOk_TuDiscardKetQuaDangCho()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));
        h.Connect();
        h.ResultOk(105);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);

        h.Link.Receive("#GOLDEN,GM=91C2,PINS=16,NETS=1-2;3-4");

        Assert.Equal(TesterState.Discarding, h.Sut.State);
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");
        Assert.Empty(h.Api.TestLogs); // không ghi log REJECTED
        Assert.True(h.Sut.AwaitingGoldenConfirmation);
    }

    [Fact]
    public void KhongCoKeHoachRunning_KhongCanXacNhan()
    {
        var h = new Harness(new TesterGoldenConfirmationState(false, null, string.Empty, null, null, null));

        h.Connect();

        Assert.False(h.Sut.AwaitingGoldenConfirmation);
    }

    [Fact]
    public void ChuaKetNoiMay_KhongHienBanner_HienSauKhiKetNoiLanDau()
    {
        var h = new Harness();
        h.Sut.Start();
        Assert.False(h.Sut.AwaitingGoldenConfirmation);

        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
        h.Link.Receive("#GOLDEN,GM=3A7F,PINS=16,NETS=1-2");
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
    }

    [Fact]
    public void KhongDocDuocTuServer_CoiNhuChuaXacNhanVaTuThuLaiSau5Giay()
    {
        var h = new Harness();
        var ok = false;
        h.Api.OnGetConfirmation = () => ok
            ? Task.FromResult(Plan(confirmedGm: "3A7F"))
            : throw new InvalidOperationException("mất mạng");
        h.Connect();

        Assert.True(h.Sut.AwaitingGoldenConfirmation); // an toàn: chưa biết = chưa xác nhận
        ok = true;
        h.Scheduler.FireAll();

        Assert.False(h.Sut.AwaitingGoldenConfirmation);
    }

    [Fact]
    public void Bypass_TatCongTacKhongHoi_BatLaiHoiTheoGm()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));
        h.Connect();
        Assert.False(h.Sut.AwaitingGoldenConfirmation);

        h.Sut.Stop(); // công tắc TẮT
        Assert.False(h.Sut.AwaitingGoldenConfirmation);

        // Trong lúc Bypass máy bị Learn mẫu khác; bật lại công tắc -> đọc lại từ server, GM khác -> hỏi lại (AC5).
        h.Sut.Start();
        h.Link.OpenPort();
        h.Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=91C2,BOOT=8F21C04D");
        h.Link.Receive("#GOLDEN,GM=91C2,PINS=16,NETS=1-2");
        h.Link.Receive("#PONG,ST=IDLE,SEQ=0");

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.True(h.Sut.GoldenChangedSinceConfirmation);
        Assert.True(h.Api.ConfirmationFetches >= 2);
    }

    [Fact]
    public void ApDungLaiKeHoach_RefreshDocXacNhanMoi_HoiLai()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));
        h.Connect();
        Assert.False(h.Sut.AwaitingGoldenConfirmation);

        // Server: xác nhận cũ không còn hiệu lực sau lần Áp dụng mới.
        h.Api.OnGetConfirmation = () => Task.FromResult(Plan());
        h.Sut.RefreshGoldenConfirmation();

        Assert.True(h.Sut.AwaitingGoldenConfirmation);
        Assert.False(h.Sut.GoldenChangedSinceConfirmation);
    }

    // Hồi quy: GM đổi khi đang giữ kết quả OK (US-35 AC3) — tự hủy đúng 1 thông báo, event "Tự hủy" không người duyệt, không log.
    [Fact]
    public void MauDoiKhiDangGiuKetQua_TuHuy_MotThongBaoEventTuHuy()
    {
        var h = new Harness(Plan(confirmedGm: "3A7F"));
        h.Connect();
        h.ResultOk(105);

        h.Link.Receive("#GOLDEN,GM=91C2,PINS=16,NETS=1-2;3-4");
        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.GoldenConfirmRequired);
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");

        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.GoldenConfirmRequired);
        Assert.Empty(h.Api.TestLogs);
        var discard = Assert.Single(h.Api.Events, e => e.Type == TesterEventType.VoidDiscard);
        Assert.Equal($"Tự hủy: {TesterTexts.AwaitGoldenConfirm}", discard.Detail);
        Assert.Null(discard.ApprovedBy);
    }
}
