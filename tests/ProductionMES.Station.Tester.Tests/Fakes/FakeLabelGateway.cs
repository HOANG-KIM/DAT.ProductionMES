using ProductionMES.Station.Tester.Station;

namespace ProductionMES.Station.Tester.Tests.Fakes;

/// <summary>Cổng xin mã + in tem giả (US-29): ghi lại lời gọi, test chỉnh hành vi qua các delegate.</summary>
public sealed class FakeLabelGateway : ITesterLabelGateway
{
    public Func<TesterLabelIssue, Task<TesterLabel>> OnIssue { get; set; }

    public Func<TesterLabel, Task> OnPrint { get; set; } = _ => Task.CompletedTask;

    public Func<int, TesterLabel> OnRegister { get; set; } = id => new TesterLabel(id, "QR-0131", "0131", 1, false);

    public Func<int, TesterLabel>? OnCountReprint { get; set; }

    public List<TesterLabelIssue> Issues { get; } = new();

    public List<TesterLabel> Printed { get; } = new();

    public List<int> Registered { get; } = new();

    public List<(int Id, string? Token)> Reprints { get; } = new();

    /// <summary>PrintCount mà server trả về sau mỗi lần tính in lại.</summary>
    public int ReprintsAfterCount { get; set; } = 2;

    public FakeLabelGateway()
    {
        OnIssue = _ => Task.FromResult(new TesterLabel(1, "QR-0131", "0131", 0, false));
    }

    public Task<TesterLabel> IssueAsync(TesterLabelIssue issue, CancellationToken cancellationToken)
    {
        Issues.Add(issue);
        return OnIssue(issue);
    }

    public async Task PrintAsync(TesterLabel label, CancellationToken cancellationToken)
    {
        Printed.Add(label);
        await OnPrint(label);
    }

    public Task<TesterLabel> RegisterPrintedAsync(int labelId, CancellationToken cancellationToken)
    {
        Registered.Add(labelId);
        return Task.FromResult(OnRegister(labelId));
    }

    public Task<TesterLabel> CountReprintAsync(int labelId, string approverAccessToken, CancellationToken cancellationToken)
    {
        Reprints.Add((labelId, approverAccessToken));
        return Task.FromResult(OnCountReprint?.Invoke(labelId) ?? new TesterLabel(labelId, "QR-0131", "0131", ReprintsAfterCount, false));
    }
}
