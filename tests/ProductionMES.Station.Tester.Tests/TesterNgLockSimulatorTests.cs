using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Tester.Tests.Fakes;
using ProductionMES.Tester.Simulator;

namespace ProductionMES.Station.Tester.Tests;

/// <summary>US-37 AC11 — simulator NGLOCK theo mục 2-3 YC firmware, và chạy end-to-end với controller qua link giả lập.</summary>
public sealed class TesterNgLockSimulatorTests : IDisposable
{
    private readonly long _clock = 1_000_000;
    private long _now;
    private readonly List<string> _lines = new();
    private readonly MachineSimulator _machine;
    private readonly SingleThreadDispatcher _dispatcher = new();
    private TesterStationController? _controller;

    public TesterNgLockSimulatorTests()
    {
        _now = _clock;
        _machine = new MachineSimulator(() => Interlocked.Read(ref _now)) { NgLock = true };
        _machine.Send += line => _lines.Add(line);
    }

    public void Dispose()
    {
        if (_controller is not null)
        {
            _dispatcher.Invoke(() => _controller.Dispose());
        }

        _dispatcher.Dispose();
    }

    private void Ping()
    {
        _machine.HandleLine("#PING");
    }

    private void ToWaitNg(bool keepWire = true)
    {
        _machine.Boot();
        Ping();
        _machine.InsertWire();
        _machine.FinishTest(pass: false);
        if (!keepWire)
        {
            _machine.RemoveWire();
        }

        _lines.Clear();
    }

    [Fact]
    public void MacDinhTat_HelloKhongCoNgLockVaNgKhongKhoa()
    {
        var old = new MachineSimulator(() => _now);
        var lines = new List<string>();
        old.Send += lines.Add;

        old.Boot();
        old.HandleLine("#PING");
        old.InsertWire();
        old.FinishTest(pass: false);

        Assert.DoesNotContain(lines, l => l.Contains("NGLOCK"));
        Assert.Equal("WAIT_REMOVE", old.StateName);
        Assert.Equal(0, old.PendingSeq);
    }

    [Fact]
    public void BatNgLock_HelloCoNgLockVaNgKhoaVoiPongWaitNg()
    {
        _machine.Boot();
        Assert.Contains(_lines, l => l.EndsWith(",NGLOCK=1"));
        Ping();
        _machine.InsertWire();
        _lines.Clear();

        _machine.FinishTest(pass: false);
        Ping();

        Assert.Contains(_lines, l => l.StartsWith("#RESULT,SEQ=1,R=NG,"));
        Assert.Contains("#PONG,ST=WAIT_NG,SEQ=1", _lines);
        Assert.Equal("WAIT_NG", _machine.StateName);
    }

    [Fact]
    public void RutDayKhongVoid_VanKhoa_CamSoiKhacKhongDo()
    {
        ToWaitNg();

        _machine.RemoveWire();
        _machine.InsertWire();
        _machine.FinishTest(pass: true); // không đang Testing nên vô hiệu
        Ping();

        Assert.DoesNotContain(_lines, l => l.StartsWith("#VOID"));
        Assert.DoesNotContain(_lines, l => l.StartsWith("#RESULT"));
        Assert.Contains("#PONG,ST=WAIT_NG,SEQ=1", _lines);
    }

    [Fact]
    public void BindKhiKhoaNg_BindFailNg_ResultQueryGuiLaiDongNgCu()
    {
        ToWaitNg();

        _machine.HandleLine("#BIND,SEQ=1");
        _machine.HandleLine("#RESULT?");

        Assert.Contains("#BIND_FAIL,SEQ=1,REASON=NG", _lines);
        Assert.Contains(_lines, l => l.StartsWith("#RESULT,SEQ=1,R=NG,"));
        Assert.Equal("WAIT_NG", _machine.StateName);
    }

    [Fact]
    public void SavedSaiSeq_BadSeqVanKhoa_SavedDung_UnlockedVeWaitRemoveKhiConDay()
    {
        ToWaitNg(keepWire: true);

        _machine.HandleLine("#SAVED,SEQ=9");
        Assert.Contains("#ERR,CODE=BAD_SEQ", _lines);
        Assert.Equal("WAIT_NG", _machine.StateName);

        _machine.HandleLine("#SAVED,SEQ=1");

        Assert.Contains("#UNLOCKED,SEQ=1", _lines);
        Assert.Equal("WAIT_REMOVE", _machine.StateName);
    }

    [Fact]
    public void SavedKhiDayDaRut_UnlockedVeIdleRoiDoSoiMoiSeqTangLen()
    {
        ToWaitNg(keepWire: false);

        _machine.HandleLine("#SAVED,SEQ=1");
        Assert.Equal("IDLE", _machine.StateName);

        _machine.InsertWire();
        _machine.FinishTest(pass: false);

        Assert.Contains(_lines, l => l.StartsWith("#RESULT,SEQ=2,R=NG,"));
    }

    [Fact]
    public void Discard_VoidDiscardVaMoKhoa()
    {
        ToWaitNg();

        _machine.HandleLine("#DISCARD,SEQ=1");

        Assert.Contains("#VOID,SEQ=1,REASON=DISCARD", _lines);
        Assert.Equal("WAIT_REMOVE", _machine.StateName);
    }

    [Fact]
    public void MatLinkKhiKhoaNg_TuMoKhoa()
    {
        ToWaitNg();

        Interlocked.Add(ref _now, MachineSimulator.LinkTimeoutMs + 1);
        _machine.Tick();

        Assert.Equal("WAIT_REMOVE", _machine.StateName);
        Assert.Equal(0, _machine.PendingSeq);
    }

    [Fact]
    public void KhongCoApp_NgKhongKhoa()
    {
        _machine.Boot();
        _machine.InsertWire();
        _machine.FinishTest(pass: false);

        Assert.Equal("WAIT_REMOVE", _machine.StateName);
    }

    // ----- End-to-end: controller (TĐ2) + link + simulator NGLOCK -----

    private (FakeServerApi Api, List<TesterNotice> Notices) StartController(bool secondRound)
    {
        var factory = new SimulatorPortFactory(_machine);
        var options = new TesterOptions { PortName = "SIM", PingIntervalMs = 20, LinkTimeoutMs = 4000, CommandTimeoutMs = 300, ReconnectIntervalMs = 30 };
        var api = new FakeServerApi();
        var notices = new List<TesterNotice>();
        var link = new TesterLink(options, factory, NullTesterLog.Instance);
        _controller = new TesterStationController(link, api, _dispatcher, new ThreadTimerScheduler(_dispatcher), options, NullTesterLog.Instance)
        {
            SecondRound = secondRound,
        };
        _controller.NoticeRaised += n => notices.Add(n);
        _dispatcher.Invoke(() => _controller.Start());
        Assert.True(WaitFor(() => State == TesterState.Ready), $"Phải về Ready, đang {State}.");
        return (api, notices);
    }

    private TesterState State => _dispatcher.Invoke(() => _controller!.State);

    private static bool WaitFor(Func<bool> condition, int timeoutMs = 4000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return condition();
    }

    [Fact]
    public async Task E2E_Td2_NgKhoaMay_QuetTemLuuNgRoiUnlocked()
    {
        var (api, notices) = StartController(secondRound: true);
        _machine.InsertWire();
        _machine.FinishTest(pass: false);
        Assert.True(WaitFor(() => State == TesterState.WaitNgTag), $"Phải vào WaitNgTag, đang {State}.");
        Assert.Equal("WAIT_NG", _machine.StateName);

        _machine.RemoveWire(); // rút dây cầm trên tay — máy vẫn khóa, App vẫn chờ
        Thread.Sleep(80);
        Assert.Equal(TesterState.WaitNgTag, State);

        var outcome = await _dispatcher.InvokeAsync(() => _controller!.HandleScanAsync("TAG-NG-9"));

        Assert.Equal(TesterScanOutcomeKind.NgTagSaved, outcome.Kind);
        Assert.True(WaitFor(() => State == TesterState.Ready));
        Assert.Equal("IDLE", _machine.StateName); // dây đã rút -> chờ cắm
        Assert.Equal("TAG-NG-9", Assert.Single(api.NgSaves).TagCode);
        Assert.Contains(notices, n => n.Kind == TesterNoticeKind.Saved && n.Message == "ĐÃ LƯU NG TAG-NG-9");
    }

    [Fact]
    public async Task E2E_Td2_ToTruongBoQua_DiscardVoidDiscardMoKhoa()
    {
        var (api, _) = StartController(secondRound: true);
        _machine.InsertWire();
        _machine.FinishTest(pass: false);
        Assert.True(WaitFor(() => State == TesterState.WaitNgTag));

        var skip = await _dispatcher.InvokeAsync(() => _controller!.SkipNgTagAsync("tok", "tt"));

        Assert.True(skip.Success);
        Assert.True(WaitFor(() => State == TesterState.Ready));
        Assert.Equal("WAIT_REMOVE", _machine.StateName);
        Assert.Empty(api.TestLogs);
        Assert.Single(api.NgSkips);
    }

    [Fact]
    public void E2E_Td1_NgGhiLogRoiSavedTuDong_KhongPopup()
    {
        var (api, _) = StartController(secondRound: false);
        _machine.InsertWire();
        _machine.FinishTest(pass: false);

        Assert.True(WaitFor(() => _machine.StateName != "WAIT_NG" && _machine.StateName != "TESTING"));
        Assert.Equal(TesterState.Ready, State);
        Assert.Equal(TesterNoTagReason.FirstRoundNoLabel, Assert.Single(_dispatcher.Invoke(() => api.TestLogs.ToList())).NoTagReason);
    }
}
