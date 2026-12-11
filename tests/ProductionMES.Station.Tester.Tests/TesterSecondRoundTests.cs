using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-33 — trạm Thông điện Lần 2: không in tem, quét tem có sẵn; từ chối -> REJECTED + tự DISCARD, không Lưu/Thoát.</summary>
public class TesterSecondRoundTests
{
    private const string GoldenNets = "1-2;3-4;5-6;7-8";

    private sealed class Harness
    {
        public FakeTesterLink Link { get; } = new();

        public FakeServerApi Api { get; } = new();

        public FakeLabelGateway Labels { get; } = new();

        public ManualScheduler Scheduler { get; } = new();

        public List<TesterNotice> Notices { get; } = new();

        public TesterStationController Sut { get; }

        public Harness(bool secondRound)
        {
            Sut = new TesterStationController(
                Link, Api, new ImmediateDispatcher(), Scheduler,
                new TesterOptions { CommandTimeoutMs = 2000 }, NullTesterLog.Instance,
                () => new DateTime(2026, 12, 11, 8, 30, 0), Labels)
            {
                SecondRound = secondRound,
            };
            Sut.NoticeRaised += Notices.Add;
        }

        public void ToReady()
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive("#HELLO,FW=2.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D");
            Link.Receive($"#GOLDEN,GM=3A7F,PINS=16,NETS={GoldenNets}");
            Link.Receive("#PONG,ST=IDLE,SEQ=0");
        }

        public void ResultOk(int seq = 105) => Link.Receive($"#RESULT,SEQ={seq},R=OK,GM=3A7F,NETS={GoldenNets}");
    }

    [Fact]
    public void Lan2_OkVaoThangChoQuet_KhongXinMaKhongIn()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();

        h.ResultOk();

        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Equal("THÔNG ĐIỆN LẦN 2 OK — QUÉT TEM TRÊN DÂY", h.Sut.StatusText);
        Assert.Empty(h.Labels.Issues);
        Assert.Empty(h.Labels.Printed);
        Assert.False(h.Sut.LabelMode);
        Assert.False(h.Sut.CanReprint);
    }

    [Fact]
    public void Lan1_VanXinMaVaIn_GiuHanhViUS29()
    {
        var h = new Harness(secondRound: false);
        h.ToReady();

        h.ResultOk();

        Assert.Single(h.Labels.Issues);
        Assert.Single(h.Labels.Printed);
        Assert.True(h.Sut.LabelMode);
    }

    [Fact]
    public async Task Lan2_TemHopLe_BindLuuSavedNhuUS12()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultOk();

        var outcome = await h.Sut.HandleScanAsync("TAG-TD1");
        Assert.Equal(TesterScanOutcomeKind.Bound, outcome.Kind);
        h.Link.Receive("#BIND_OK,SEQ=105");
        h.Link.Receive("#UNLOCKED,SEQ=105");

        Assert.Contains("#BIND,SEQ=105", h.Link.SentLines);
        Assert.Contains("#SAVED,SEQ=105", h.Link.SentLines);
        var save = Assert.Single(h.Api.Saves);
        Assert.Equal("TAG-TD1", save.TagCode);
        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    [Fact]
    public async Task Lan2_TemChuaQuaTd1_BannerMangDayVeTd1_RejectedCoMaTemVaLyDo_TuDiscard_KhongBindKhongLuu()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultOk();
        h.Api.OnCheck = _ => Task.FromResult(new TagCheckResult(false, "CHƯA THÔNG ĐIỆN LẦN 1", "payload"));

        var outcome = await h.Sut.HandleScanAsync("TAG-X");

        Assert.Equal(TesterScanOutcomeKind.RejectedAutoDiscarded, outcome.Kind);
        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 1 — Mang dây về Thông điện 1", outcome.Message);
        Assert.Equal(TesterNoticeKind.TagRejected, h.Notices[^1].Kind);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Empty(h.Api.Saves);
        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterLogResult.Rejected, log.Result);
        Assert.Equal("TAG-X", log.TagCode);
        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 1", log.RejectReason);

        // Máy trả VOID DISCARD: mở khóa, không ghi thêm dòng log, thông báo giữ đúng lý do.
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");
        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Single(h.Api.TestLogs);
        Assert.Equal(TesterNoticeKind.TagRejected, h.Notices[^1].Kind);
    }

    [Fact]
    public async Task Lan2_TemTrungTd2_CungCachXuLy_BannerDungLyDo()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultOk();
        h.Api.OnCheck = _ => Task.FromResult(new TagCheckResult(false, "Trùng tem tại công đoạn này.", "payload"));

        var outcome = await h.Sut.HandleScanAsync("TAG-DUP");

        Assert.Equal(TesterScanOutcomeKind.RejectedAutoDiscarded, outcome.Kind);
        Assert.Equal("Trùng tem tại công đoạn này.", outcome.Message);
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Equal("Trùng tem tại công đoạn này.", Assert.Single(h.Api.TestLogs).RejectReason);
    }

    // AC5 — trạm Lần 1 giữ nguyên: tem bị từ chối FR-08 -> Rejected (banner Lưu/Thoát), KHÔNG tự DISCARD, KHÔNG REJECTED.
    [Fact]
    public async Task Lan1_TemBiTuChoi_GiuHanhViCu_KhongTuDiscard()
    {
        var h = new Harness(secondRound: false);
        h.ToReady();
        h.ResultOk();
        h.Api.OnCheck = _ => Task.FromResult(new TagCheckResult(false, "Trùng tem", "payload"));

        // Lần 1: WaitScan dùng luồng tem in -> quét đúng mã vừa in mới BIND; mã khác = SAI TEM, máy vẫn khóa.
        var outcome = await h.Sut.HandleScanAsync("QR-KHAC");

        Assert.Equal(TesterScanOutcomeKind.LabelMismatch, outcome.Kind);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Discard));
        Assert.Empty(h.Api.TestLogs);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
    }

    [Fact]
    public void SecondRoundWaitScan_VaThongBaoTuChoi_DungChuoiTheoSpec()
    {
        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 2 — Mang dây về Thông điện 2", TesterTexts.SecondRoundRejected("CHƯA THÔNG ĐIỆN LẦN 2"));
        Assert.Equal("Sản phẩm đang chờ mở khóa rework.", TesterTexts.SecondRoundRejected("Sản phẩm đang chờ mở khóa rework."));
    }

    // Hồi quy: tự hủy do TĐ2 từ chối tem — đúng 1 thông báo (kể cả sau khi VOID về), đúng 1 dòng REJECTED lý do đúng, event "Tự hủy" không người duyệt.
    [Fact]
    public async Task Lan2_TuChoiTem_ChiMotThongBaoMotDongRejectedVaEventTuHuy()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultOk();
        h.Api.OnCheck = _ => Task.FromResult(new TagCheckResult(false, "CHƯA THÔNG ĐIỆN LẦN 1", "payload"));

        await h.Sut.HandleScanAsync("TAG-X");
        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.TagRejected); // thấy ngay, kể cả khi VOID chưa về

        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");

        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.TagRejected);
        Assert.DoesNotContain(h.Notices, n => n.Kind == TesterNoticeKind.Discarded);
        var log = Assert.Single(h.Api.TestLogs);
        Assert.Equal("CHƯA THÔNG ĐIỆN LẦN 1", log.RejectReason);
        var discard = Assert.Single(h.Api.Events, e => e.Type == TesterEventType.VoidDiscard);
        Assert.StartsWith("Tự hủy:", discard.Detail);
        Assert.DoesNotContain("Tổ trưởng", discard.Detail);
        Assert.Null(discard.ApprovedBy);
        Assert.Equal("TAG-X", discard.TagCode);
    }

    [Fact]
    public async Task Lan2_TuChoiTem_MayBaoErrNoPending_KhongThemThongBaoThuHai()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultOk();
        h.Api.OnCheck = _ => Task.FromResult(new TagCheckResult(false, "Trùng tem tại công đoạn này.", "payload"));
        await h.Sut.HandleScanAsync("TAG-DUP");

        h.Link.Receive("#ERR,CODE=NO_PENDING");

        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.TagRejected);
        Assert.DoesNotContain(h.Notices, n => n.Kind == TesterNoticeKind.Discarded);
        Assert.Single(h.Api.TestLogs);
    }

    // Ca Tổ trưởng hủy thật giữ nguyên: REJECTED "Tổ trưởng hủy", event kèm người duyệt, đúng 1 thông báo "Đã hủy".
    [Fact]
    public async Task ToTruongHuyThat_GiuNguyenLyDoEventVaThongBao()
    {
        var h = new Harness(secondRound: true);
        h.ToReady();
        h.ResultOk();
        h.Api.OnSave = _ => Task.FromResult(new TesterSaveResult(false, "Server từ chối"));
        await h.Sut.HandleScanAsync("TAG1");
        h.Link.Receive("#BIND_OK,SEQ=105");

        Assert.True(h.Sut.Discard("tt01"));
        h.Link.Receive("#VOID,SEQ=105,REASON=DISCARD");

        Assert.Equal(TesterRejectReasons.Discarded, Assert.Single(h.Api.TestLogs).RejectReason);
        var discard = Assert.Single(h.Api.Events, e => e.Type == TesterEventType.VoidDiscard);
        Assert.Equal("Tổ trưởng hủy kết quả.", discard.Detail);
        Assert.Equal("tt01", discard.ApprovedBy);
        Assert.Single(h.Notices, n => n.Kind == TesterNoticeKind.Discarded);
    }
}
