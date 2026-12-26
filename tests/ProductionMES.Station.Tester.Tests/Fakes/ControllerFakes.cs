using ProductionMES.Station.Tester.Protocol;
using ProductionMES.Station.Tester.Station;

namespace ProductionMES.Station.Tester.Tests.Fakes;

/// <summary>Link giả: ghi lại lệnh đã gửi, cho test bơm sự kiện/dòng giao thức vào controller.</summary>
public sealed class FakeTesterLink : ITesterLink
{
    public List<TesterCommand> Sent { get; } = new();

    public bool Started { get; private set; }

    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public bool IsPortOpen { get; set; }

    /// <summary>Giả lập ghi lỗi (cổng không mở).</summary>
    public bool SendFails { get; set; }

    public event Action? PortOpened;

    public event Action<string>? PortClosed;

    public event Action<TesterMessage>? MessageReceived;

    public void Start()
    {
        Started = true;
        StartCount++;
    }

    public void Stop()
    {
        Started = false;
        IsPortOpen = false;
        StopCount++;
    }

    public bool Send(TesterCommand command)
    {
        if (SendFails)
        {
            return false;
        }

        Sent.Add(command);
        return true;
    }

    public void Dispose()
    {
    }

    public void OpenPort()
    {
        IsPortOpen = true;
        PortOpened?.Invoke();
    }

    public void ClosePort(string reason = "mất kết nối")
    {
        IsPortOpen = false;
        PortClosed?.Invoke(reason);
    }

    /// <summary>Máy gửi 1 dòng giao thức (phải parse được).</summary>
    public void Receive(string line)
    {
        var parsed = ProtocolParser.Parse(line);
        Assert.Equal(ParseStatus.Ok, parsed.Status);
        MessageReceived?.Invoke(parsed.Message!);
    }

    public IEnumerable<string> SentLines => Sent.Select(c => c.ToLine());

    public int CountSent(TesterCommandKind kind) => Sent.Count(c => c.Kind == kind);
}

public sealed class ImmediateDispatcher : ITesterDispatcher
{
    public void Post(Action action) => action();
}

/// <summary>Hẹn giờ thủ công: test tự "bấm" timeout bằng <see cref="FireAll"/>.</summary>
public sealed class ManualScheduler : ITesterScheduler
{
    private sealed class Entry : IDisposable
    {
        public Entry(Action callback) => Callback = callback;

        public Action Callback { get; }

        public bool Cancelled { get; set; }

        public void Dispose() => Cancelled = true;
    }

    private readonly List<Entry> _entries = new();

    public int ActiveCount => _entries.Count(e => !e.Cancelled);

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        var entry = new Entry(callback);
        _entries.Add(entry);
        return entry;
    }

    /// <summary>Kích hoạt mọi timeout đang chờ (chưa bị hủy) đúng 1 lượt.</summary>
    public void FireAll()
    {
        foreach (var entry in _entries.Where(e => !e.Cancelled).ToList())
        {
            entry.Cancelled = true;
            entry.Callback();
        }
    }
}

public sealed class FakeServerApi : ITesterServerApi
{
    public Func<string, Task<TagCheckResult>> OnCheck { get; set; } = _ => Task.FromResult(new TagCheckResult(true, Payload: "check-payload"));

    public Func<TesterScanSave, Task<TesterSaveResult>> OnSave { get; set; } = _ => Task.FromResult(new TesterSaveResult(true, Payload: "save-payload"));

    public Func<TesterEvent, Task> OnEvent { get; set; } = _ => Task.CompletedTask;

    public Func<TesterGoldenSave, Task> OnGolden { get; set; } = _ => Task.CompletedTask;

    public Func<TesterTestLogEntry, Task> OnTestLog { get; set; } = _ => Task.CompletedTask;

    /// <summary>Mặc định: trạm chưa có kế hoạch Running -> không cần xác nhận mẫu (US-35 không ảnh hưởng các test cũ).</summary>
    public Func<Task<TesterGoldenConfirmationState>> OnGetConfirmation { get; set; } =
        () => Task.FromResult(new TesterGoldenConfirmationState(false, null, string.Empty, null, null, null));

    public Func<string, string, Task> OnConfirmGolden { get; set; } = (_, _) => Task.CompletedTask;

    public Func<TesterScanSave, Task<TesterSaveResult>> OnSaveNg { get; set; } = _ => Task.FromResult(new TesterSaveResult(true, Payload: "ng-payload"));

    public Func<string, TesterTestLogEntry, Task> OnSkipNg { get; set; } = (_, _) => Task.CompletedTask;

    public Func<string, int, Task<TesterLogLookup>> OnLookup { get; set; } = (_, _) => Task.FromResult(new TesterLogLookup(false));

    /// <summary>US-46: trạng thái hàng mẫu "trên server".</summary>
    public FirstArticleState FirstArticle { get; set; } = FirstArticleState.None;

    public Exception? FirstArticleError { get; set; }

    public List<string> FirstArticleCalls { get; } = new();

    public List<TesterScanSave> NgSaves { get; } = new();

    public List<(string Token, TesterTestLogEntry Entry)> NgSkips { get; } = new();

    public List<(string Boot, int Seq)> Lookups { get; } = new();

    public int ConfirmationFetches { get; private set; }

    public List<(string Token, string Gm)> ConfirmCalls { get; } = new();

    public List<string> Checks { get; } = new();

    public List<TesterScanSave> Saves { get; } = new();

    public List<TesterEvent> Events { get; } = new();

    public List<TesterGoldenSave> Goldens { get; } = new();

    public List<TesterTestLogEntry> TestLogs { get; } = new();

    public Task<TagCheckResult> CheckTagAsync(string tagCode, CancellationToken cancellationToken)
    {
        Checks.Add(tagCode);
        return OnCheck(tagCode);
    }

    public Task<TesterSaveResult> SaveTesterScanAsync(TesterScanSave save, CancellationToken cancellationToken)
    {
        Saves.Add(save);
        return OnSave(save);
    }

    public Task RecordEventAsync(TesterEvent testerEvent, CancellationToken cancellationToken)
    {
        Events.Add(testerEvent);
        return OnEvent(testerEvent);
    }

    public Task SaveGoldenAsync(TesterGoldenSave golden, CancellationToken cancellationToken)
    {
        Goldens.Add(golden);
        return OnGolden(golden);
    }

    public Task RecordTestLogAsync(TesterTestLogEntry entry, CancellationToken cancellationToken)
    {
        TestLogs.Add(entry);
        return OnTestLog(entry);
    }

    public Task<TesterSaveResult> SaveTesterNgScanAsync(TesterScanSave save, CancellationToken cancellationToken)
    {
        NgSaves.Add(save);
        return OnSaveNg(save);
    }

    public Task SkipNgTagAsync(string supervisorAccessToken, TesterTestLogEntry entry, CancellationToken cancellationToken)
    {
        NgSkips.Add((supervisorAccessToken, entry));
        return OnSkipNg(supervisorAccessToken, entry);
    }

    public Task<TesterLogLookup> LookupTestLogAsync(string bootId, int seq, CancellationToken cancellationToken)
    {
        Lookups.Add((bootId, seq));
        return OnLookup(bootId, seq);
    }

    public Task<FirstArticleState> GetFirstArticleAsync(CancellationToken cancellationToken)
        => FirstArticleError is null ? Task.FromResult(FirstArticle) : Task.FromException<FirstArticleState>(FirstArticleError);

    public Task<FirstArticleState> ConfirmFirstArticleAsync(string qcAccessToken, string tagCode, CancellationToken cancellationToken)
        => ChangeFirstArticle($"ok:{qcAccessToken}:{tagCode}", s => s with { Phase = FirstArticlePhase.QcOk, ConfirmedBy = "qc" });

    public Task<FirstArticleState> MarkFirstArticleNgAsync(string tagCode, CancellationToken cancellationToken)
        => ChangeFirstArticle($"ng:{tagCode}", s => s with { Phase = FirstArticlePhase.QcNg });

    public Task<FirstArticleState> SaveFirstArticleAsync(string tagCode, CancellationToken cancellationToken)
        => ChangeFirstArticle($"save:{tagCode}", _ => FirstArticleState.None);

    private Task<FirstArticleState> ChangeFirstArticle(string call, Func<FirstArticleState, FirstArticleState> change)
    {
        FirstArticleCalls.Add(call);
        if (FirstArticleError is not null)
        {
            return Task.FromException<FirstArticleState>(FirstArticleError);
        }

        FirstArticle = change(FirstArticle);
        return Task.FromResult(FirstArticle);
    }

    public Task<TesterGoldenConfirmationState> GetGoldenConfirmationAsync(CancellationToken cancellationToken)
    {
        ConfirmationFetches++;
        return OnGetConfirmation();
    }

    public Task ConfirmGoldenAsync(string supervisorAccessToken, string goldenCrc, CancellationToken cancellationToken)
    {
        ConfirmCalls.Add((supervisorAccessToken, goldenCrc));
        return OnConfirmGolden(supervisorAccessToken, goldenCrc);
    }
}
