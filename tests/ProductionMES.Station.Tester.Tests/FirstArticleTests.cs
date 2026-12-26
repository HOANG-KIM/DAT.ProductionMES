using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-46: sợi đầu tiên của kế hoạch — QC kiểm tra trước khi dán/quét, lưu làm hàng mẫu.</summary>
public class FirstArticleTests
{
    /// <summary>Server + máy in giả: cấp tem hàng mẫu 0001, nhớ trạng thái như server thật.</summary>
    private sealed class Harness
    {
        private int _issued;

        public FakeTesterLink Link { get; } = new();

        public FakeServerApi Api { get; } = new() { FirstArticle = new FirstArticleState(FirstArticlePhase.Required) };

        public FakeLabelGateway Labels { get; } = new();

        public List<TesterNotice> Notices { get; } = new();

        public FirstArticleGate Gate { get; }

        public TesterStationController Sut { get; }

        public Harness()
        {
            Labels.OnIssue = _ =>
            {
                var label = Label($"QR-0001-{(char)('a' + _issued++)}", printCount: 0);
                Api.FirstArticle = new FirstArticleState(FirstArticlePhase.WaitingQc, true, "TĐ1-A", label);
                return Task.FromResult(label);
            };
            Labels.OnRegister = id =>
            {
                var label = Api.FirstArticle.Label! with { PrintCount = 1 };
                Api.FirstArticle = Api.FirstArticle with { Label = label };
                return label;
            };
            Gate = new FirstArticleGate(Api, Labels, NullTesterLog.Instance);
            Sut = new TesterStationController(
                Link, Api, new ImmediateDispatcher(), new ManualScheduler(), new TesterOptions { CommandTimeoutMs = 2000 },
                NullTesterLog.Instance, () => new DateTime(2026, 12, 24, 8, 0, 0), Labels, Gate);
            Sut.NoticeRaised += Notices.Add;
        }

        public static TesterLabel Label(string code, int printCount) => new(1, code, "0001", printCount, false, IsSample: true);

        public void Connect(bool ngLock = false, string pong = "#PONG,ST=IDLE,SEQ=0")
        {
            Sut.Start();
            Link.OpenPort();
            Link.Receive($"#HELLO,FW=1.0.0,PINS=16,GM=3A7F,BOOT=8F21C04D{(ngLock ? ",NGLOCK=1" : string.Empty)}");
            Link.Receive(pong);
        }

        public void TestOk(int seq = 105) => Link.Receive($"#RESULT,SEQ={seq},R=OK,GM=3A7F");

        public async Task ToWaitingQcAsync(bool ngLock = false)
        {
            await Gate.RefreshAsync();
            Connect(ngLock);
            TestOk();
            Assert.Equal(FirstArticlePhase.WaitingQc, Gate.Phase);
        }
    }

    [Fact]
    public async Task SoiDauTienOk_InTemNhaMayVaKhoaChoQc()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();

        Assert.Single(h.Labels.Printed);
        Assert.Equal("3A7F", Assert.Single(h.Labels.Issues).GoldenCrc);
        Assert.Equal(1, h.Gate.State.Label!.PrintCount);
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Equal(TesterState.Ready, h.Sut.State);
        Assert.Equal("CHỜ QC KIỂM TRA SỢI ĐẦU TIÊN — TEM SỐ 0001", h.Gate.Title);
        Assert.Equal("TẠM KHÓA — CHỜ QC XÁC NHẬN", h.Gate.StatusText);
        Assert.True(h.Gate.CanDecide);

        h.Link.Receive("#VOID,SEQ=1,REASON=DISCARD");
        Assert.Empty(h.Api.TestLogs);
        Assert.Empty(h.Api.Saves);
    }

    [Fact]
    public async Task ChoQc_MayBaoOkTiep_TuNhaKhongInKhongGhi()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();

        h.TestOk(106);
        Assert.Contains("#DISCARD,SEQ=106", h.Link.SentLines);
        Assert.Single(h.Labels.Issues);
        Assert.Equal(FirstArticlePhase.WaitingQc, h.Gate.Phase);

        // DISCARD rơi mất: PONG kế tiếp gửi lại.
        h.Link.Sent.Clear();
        h.Link.Receive("#PONG,ST=WAIT_BIND,SEQ=106");
        Assert.Contains("#DISCARD,SEQ=106", h.Link.SentLines);
        Assert.Empty(h.Api.TestLogs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChoQc_MayBaoNg_KhongGhiLogNhungMoKhoaMayNgLock(bool ngLock)
    {
        var h = new Harness();
        await h.ToWaitingQcAsync(ngLock);

        h.Link.Receive("#RESULT,SEQ=106,R=NG,GM=3A7F");

        Assert.Empty(h.Api.TestLogs);
        Assert.Null(h.Sut.WireNgText);
        Assert.Equal(ngLock, h.Link.SentLines.Contains("#DISCARD,SEQ=106"));
    }

    [Fact]
    public async Task ChuaCoQc_QuetTemBiChan()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();

        var outcome = await h.Gate.ScanAsync("QR-0001-a");
        Assert.False(outcome.Success);
        Assert.Contains("chờ QC", outcome.Message);
        Assert.Equal(TesterScanOutcomeKind.Blocked, (await h.Sut.HandleScanAsync("QR-0001-a")).Kind);
        Assert.Empty(h.Api.FirstArticleCalls);
        Assert.Equal(0, h.Link.CountSent(TesterCommandKind.Bind));
    }

    [Fact]
    public async Task QcOk_VanKhoaToiKhiQuetDungTem_RoiSoiSauInTemSanXuat()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();

        Assert.True((await h.Gate.ConfirmOkAsync("qc-token")).Success);
        Assert.Equal("DÁN TEM SỐ 0001 VÀ QUÉT MÃ QR", h.Gate.StatusText);
        Assert.True(h.Gate.IsBlocking);
        Assert.False(h.Gate.CanDecide);

        var wrong = await h.Gate.ScanAsync("QR-KHAC");
        Assert.False(wrong.Success);
        Assert.Contains("SAI TEM", wrong.Message);
        Assert.Equal(TesterEventType.LabelMismatch, Assert.Single(h.Api.Events, e => e.TagCode == "QR-KHAC").Type);

        var saved = await h.Gate.ScanAsync("QR-0001-a");
        Assert.True(saved.Success);
        Assert.Equal("ĐÃ LƯU HÀNG MẪU 0001 — không tính vào số lượng. Sợi tiếp theo là 0002.", saved.Message);
        Assert.Equal(new[] { "ok:qc-token:QR-0001-a", "save:QR-0001-a" }, h.Api.FirstArticleCalls);

        h.Labels.OnIssue = _ => Task.FromResult(new TesterLabel(2, "QR-0002", "0002", 1, false));
        h.TestOk(107);
        Assert.Equal(TesterState.WaitScan, h.Sut.State);
        Assert.Equal("QR-0002", h.Sut.CurrentLabel!.TagCode);
    }

    [Fact]
    public async Task QcNg_ThongDienLaiTuInTemMoi_TemCuKhongDungDuoc()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();

        Assert.True((await h.Gate.MarkNgAsync()).Success);
        Assert.False(h.Gate.IsBlocking);
        Assert.Equal("Bỏ tem 0001 cũ — thông điện OK sẽ in tem 0001 mới", h.Gate.OldLabelHint);

        h.TestOk(108);
        Assert.Equal(2, h.Labels.Printed.Count);
        Assert.Empty(h.Labels.Reprints); // in tự động, không cần duyệt
        Assert.Equal("QR-0001-b", h.Gate.State.Label!.TagCode);
        Assert.Equal(FirstArticlePhase.WaitingQc, h.Gate.Phase);

        await h.Gate.ConfirmOkAsync("qc-token");
        Assert.Contains("SAI TEM", (await h.Gate.ScanAsync("QR-0001-a")).Message);
        Assert.True((await h.Gate.ScanAsync("QR-0001-b")).Success);
    }

    [Fact]
    public async Task InLanDauLoi_VanNhaMay_InLaiKhongCanDuyet()
    {
        var h = new Harness();
        h.Labels.OnPrint = _ => throw new InvalidOperationException("kẹt giấy");
        await h.ToWaitingQcAsync();

        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Contains(h.Notices, n => n.Kind == TesterNoticeKind.LabelPrintFailed);
        Assert.Contains("BẤM IN LẠI", h.Gate.StatusText);

        h.Labels.OnPrint = _ => Task.CompletedTask;
        Assert.Equal(TesterReprintOutcomeKind.Done, (await h.Gate.ReprintAsync()).Kind);
        Assert.Empty(h.Labels.Reprints);
        Assert.Equal(1, h.Gate.State.Label!.PrintCount);
        Assert.Equal("TẠM KHÓA — CHỜ QC XÁC NHẬN", h.Gate.StatusText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TemHong_InLaiCanToTruongDuyet_GiuNguyenBuocQc(bool afterQcOk)
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();
        if (afterQcOk)
        {
            await h.Gate.ConfirmOkAsync("qc-token");
        }

        var phase = h.Gate.Phase;
        h.Labels.OnCountReprint = id => Harness.Label("QR-0001-a", printCount: 2);

        Assert.Equal(TesterReprintOutcomeKind.NeedsApproval, (await h.Gate.ReprintAsync()).Kind);
        Assert.Equal(TesterReprintOutcomeKind.Done, (await h.Gate.ReprintAsync("tt-token")).Kind);
        Assert.Equal((1, "tt-token"), Assert.Single(h.Labels.Reprints));
        Assert.Equal(phase, h.Gate.Phase);
        Assert.Equal("QR-0001-a", h.Labels.Printed[^1].TagCode);
    }

    [Fact]
    public async Task InLaiLoiSauKhiDaDuyet_LanSauKhongDuyetLai()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();
        h.Labels.OnCountReprint = id => Harness.Label("QR-0001-a", printCount: 2);
        h.Labels.OnPrint = _ => throw new InvalidOperationException("hết giấy");
        Assert.Equal(TesterReprintOutcomeKind.Failed, (await h.Gate.ReprintAsync("tt-token")).Kind);

        h.Labels.OnPrint = _ => Task.CompletedTask;
        Assert.Equal(TesterReprintOutcomeKind.Done, (await h.Gate.ReprintAsync()).Kind);
        Assert.Single(h.Labels.Reprints);
    }

    [Fact]
    public void AppKhoiDongLai_KhiQcDaOk_MayConGiuSoi_GiuDungBuocVaNhaMay()
    {
        var h = new Harness();
        var label = Harness.Label("QR-0001-a", printCount: 1);
        h.Api.FirstArticle = new FirstArticleState(FirstArticlePhase.QcOk, true, "TĐ1-A", label, "qc");
        h.Labels.OnIssue = _ => Task.FromResult(label);

        // Chưa kịp đọc server (Gate chưa Refresh) thì máy đã trả lại kết quả cũ.
        h.Connect(pong: "#PONG,ST=WAIT_BIND,SEQ=105");
        h.TestOk(105);

        Assert.Equal(FirstArticlePhase.QcOk, h.Gate.Phase);
        Assert.Empty(h.Labels.Printed);
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
    }

    [Fact]
    public async Task MauOTramKhac_XinMaBiTuChoi_KhoaTramVaNhaMay()
    {
        var h = new Harness();
        await h.Gate.RefreshAsync();
        h.Connect();
        h.Api.FirstArticle = new FirstArticleState(FirstArticlePhase.WaitingQc, false, "TĐ1-B", Harness.Label("QR-0001-x", 1));
        h.Labels.OnIssue = _ => Task.FromException<TesterLabel>(new InvalidOperationException("đang chờ QC"));

        h.TestOk();

        Assert.True(h.Gate.IsBlocking);
        Assert.False(h.Gate.CanDecide);
        Assert.False(h.Gate.CanReprint);
        Assert.Contains("TĐ1-B", h.Gate.Hint);
        Assert.Contains("#DISCARD,SEQ=105", h.Link.SentLines);
        Assert.Equal(TesterState.Ready, h.Sut.State);
    }

    [Fact]
    public async Task ServerLoi_GiuNguyenTrangThaiVaBaoLoi()
    {
        var h = new Harness();
        await h.ToWaitingQcAsync();
        h.Api.FirstArticleError = new InvalidOperationException("mất mạng");

        var outcome = await h.Gate.ConfirmOkAsync("qc-token");
        await h.Gate.RefreshAsync();

        Assert.Equal("mất mạng", outcome.Message);
        Assert.Equal(FirstArticlePhase.WaitingQc, h.Gate.Phase);
        Assert.False(h.Gate.IsBusy);
    }
}
