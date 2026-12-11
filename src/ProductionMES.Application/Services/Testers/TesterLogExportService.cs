using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;
using ProductionMES.Shared.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Implementation <see cref="ITesterLogExportService"/> (US-36).</summary>
/// <remarks>
/// Mốc thời gian của log đã là giờ local nhà máy (UTC+7, API-Conventions mục 10 / BUG-01) nên in nguyên văn, không quy đổi.
/// Cột Defect tính lại bằng tiếng Anh (<see cref="NetlistDefectLanguage.English"/>) từ NETS đo + mẫu chuẩn thay vì dùng
/// <c>DefectText</c> tiếng Việt đã lưu. Query lọc ngay tại DB qua repository (WHERE), nạp 1 lần, ghi file bằng ClosedXML.
/// </remarks>
public class TesterLogExportService : ITesterLogExportService
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    private static readonly string[] TestLogHeaders =
    {
        "Label (QR)", "Start", "End", "Station", "Test Round", "Operator", "Model", "Lot", "Rev", "Result",
        "Measured Nets", "Defect", "Reference Nets", "First Seen", "Note",
    };

    private static readonly string[] SummaryHeaders =
    {
        "Model", "Lot", "Rev", "1st Test OK", "1st Test NG", "2nd Test OK", "2nd Test NG",
    };

    private readonly IUnitOfWork _unitOfWork;

    public TesterLogExportService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<TesterLogExportResult> ExportAsync(
        IReadOnlyList<string> lots, DateTime? from, DateTime? to, CancellationToken cancellationToken = default)
    {
        var lotList = (lots ?? Array.Empty<string>())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (lotList.Count == 0 && (from is null || to is null))
        {
            throw new BusinessRuleException("Không chọn Lot thì bắt buộc nhập khoảng ngày (từ ngày - đến ngày).");
        }

        var hasLots = lotList.Count > 0;
        var logs = (await _unitOfWork.Repository<TesterTestLog>().FindAsync(
                l => l.Result != TesterTestResult.Rejected &&
                     (!hasLots || lotList.Contains(l.Lot)) &&
                     (from == null || l.EndedAtUtc >= from) &&
                     (to == null || l.EndedAtUtc <= to),
                cancellationToken))
            .OrderBy(l => l.StartedAtUtc).ThenBy(l => l.Id)
            .ToList();

        var gms = logs.Select(l => l.GoldenCrc).Distinct().ToList();
        var goldens = gms.Count == 0
            ? new Dictionary<string, TesterGoldenSample>()
            : (await _unitOfWork.Repository<TesterGoldenSample>().FindAsync(g => gms.Contains(g.GoldenCrc), cancellationToken))
                .ToDictionary(g => g.GoldenCrc, g => g);

        var stationIds = logs.Select(l => l.WorkStationId).Distinct().ToList();
        var stationNames = stationIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _unitOfWork.Repository<WorkStation>().FindAsync(w => stationIds.Contains(w.Id), cancellationToken))
                .ToDictionary(w => w.Id, w => w.Name);

        using var workbook = new XLWorkbook();
        BuildSummarySheet(workbook, logs);
        BuildTestLogSheet(workbook, logs, goldens, stationNames);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new TesterLogExportResult(stream.ToArray(), BuildFileName(lotList, from, to));
    }

    public static string BuildFileName(IReadOnlyList<string> lots, DateTime? from, DateTime? to)
    {
        string key;
        if (lots.Count == 1)
        {
            key = lots[0];
        }
        else if (from is not null && to is not null)
        {
            key = $"{from.Value:yyyyMMdd}-{to.Value:yyyyMMdd}";
        }
        else
        {
            key = string.Join("+", lots);
        }

        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            key = key.Replace(invalid, '_');
        }

        return $"CircuitTestLog_{key}.xlsx";
    }

    private static void BuildSummarySheet(XLWorkbook workbook, IReadOnlyList<TesterTestLog> logs)
    {
        var sheet = workbook.Worksheets.Add("Summary");
        WriteHeader(sheet, SummaryHeaders);

        var groups = logs
            .GroupBy(l => (l.Model, l.Lot, Revision: l.Revision ?? string.Empty))
            .OrderBy(g => g.Key.Model, StringComparer.Ordinal).ThenBy(g => g.Key.Lot, StringComparer.Ordinal).ThenBy(g => g.Key.Revision, StringComparer.Ordinal);

        var row = 2;
        foreach (var group in groups)
        {
            int Count(int round, TesterTestResult result) => group.Count(l => l.TestRound == round && l.Result == result);
            sheet.Cell(row, 1).Value = group.Key.Model;
            sheet.Cell(row, 2).Value = group.Key.Lot;
            sheet.Cell(row, 3).Value = group.Key.Revision;
            sheet.Cell(row, 4).Value = Count(1, TesterTestResult.Ok);
            sheet.Cell(row, 5).Value = Count(1, TesterTestResult.Ng);
            sheet.Cell(row, 6).Value = Count(2, TesterTestResult.Ok);
            sheet.Cell(row, 7).Value = Count(2, TesterTestResult.Ng);
            row++;
        }

        sheet.Columns().AdjustToContents();
    }

    private static void BuildTestLogSheet(
        XLWorkbook workbook, IReadOnlyList<TesterTestLog> logs, IReadOnlyDictionary<string, TesterGoldenSample> goldens,
        IReadOnlyDictionary<int, string> stationNames)
    {
        var sheet = workbook.Worksheets.Add("Test Log");
        WriteHeader(sheet, TestLogHeaders);

        var row = 2;
        foreach (var log in logs)
        {
            goldens.TryGetValue(log.GoldenCrc, out var golden);
            sheet.Cell(row, 1).Value = log.TagCode ?? string.Empty;
            sheet.Cell(row, 2).Value = log.StartedAtUtc.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            sheet.Cell(row, 3).Value = log.EndedAtUtc.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
            sheet.Cell(row, 4).Value = stationNames.GetValueOrDefault(log.WorkStationId, string.Empty);
            sheet.Cell(row, 5).Value = log.TestRound == 2 ? "2nd" : "1st";
            sheet.Cell(row, 6).Value = RemoveDiacritics(log.OperatorNames);
            sheet.Cell(row, 7).Value = log.Model;
            sheet.Cell(row, 8).Value = log.Lot;
            sheet.Cell(row, 9).Value = log.Revision ?? string.Empty;
            sheet.Cell(row, 10).Value = log.Result == TesterTestResult.Ok ? "OK" : "NG";
            sheet.Cell(row, 11).Value = log.Nets ?? string.Empty;
            sheet.Cell(row, 12).Value = log.Result == TesterTestResult.Ng ? EnglishDefect(golden, log.Nets) : string.Empty;
            sheet.Cell(row, 13).Value = golden?.Nets ?? string.Empty;
            sheet.Cell(row, 14).Value = golden is null ? string.Empty : golden.FirstSeenAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            sheet.Cell(row, 15).Value = NoTagNote(log);
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        if (logs.Count > 0)
        {
            // Với file lớn (20.000 dòng) AdjustToContents chậm — đặt độ rộng cố định cho các cột chữ dài.
            sheet.Column(1).Width = 44;
            sheet.Column(2).Width = 20;
            sheet.Column(3).Width = 20;
            sheet.Column(4).Width = 14;
            sheet.Column(6).Width = 22;
            sheet.Column(7).Width = 16;
            sheet.Column(11).Width = 30;
            sheet.Column(12).Width = 30;
            sheet.Column(13).Width = 30;
            sheet.Column(14).Width = 18;
            sheet.Column(15).Width = 40;
        }
    }

    /// <summary>US-37 AC10: dòng NG không có mã tem -> cột Label để trống, lý do (tiếng Anh) ở cột Note; dòng khác để trống.</summary>
    private static string NoTagNote(TesterTestLog log)
    {
        if (log.Result != TesterTestResult.Ng || !string.IsNullOrEmpty(log.TagCode))
        {
            return string.Empty;
        }

        return log.NoTagReason switch
        {
            TesterNoTagReason.FirstRoundNoLabel => "1st test - wire has no label yet",
            TesterNoTagReason.SkippedBySupervisor => "Label scan skipped by supervisor" +
                (string.IsNullOrWhiteSpace(log.NoTagApprovedByUserName) ? string.Empty : $" ({RemoveDiacritics(log.NoTagApprovedByUserName)})"),
            TesterNoTagReason.LinkLostOrReset => "Connection lost / machine reset while waiting for label scan",
            _ => log.TestRound == 1 ? "1st test - wire has no label yet" : string.Empty,
        };
    }

    private static string EnglishDefect(TesterGoldenSample? golden, string? nets)
    {
        if (golden is null || nets is null)
        {
            return string.Empty;
        }

        var diff = TesterNetlist.Compare(golden.Nets, nets);
        return diff is null || diff.IsMatch ? string.Empty : diff.ToText(NetlistDefectLanguage.English);
    }

    private static void WriteHeader(IXLWorksheet sheet, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        var range = sheet.Range(1, 1, 1, headers.Length);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.FromHtml("#E6F4FF");
    }

    /// <summary>Bỏ dấu tiếng Việt (kể cả đ/Đ): "Nguyễn Văn An" -> "Nguyen Van An".</summary>
    public static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var decomposed = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
