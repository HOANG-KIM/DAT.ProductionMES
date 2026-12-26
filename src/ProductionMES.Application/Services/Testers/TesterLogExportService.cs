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
/// Mỗi sheet Summary/Test Log có khối tiêu đề (6 dòng + 1 dòng trống) rồi tới header bảng tại <see cref="HeaderRow"/>;
/// sheet cuối "Legend" giải thích cột/ký hiệu cho khách. Bản <see cref="TesterLogExportVariant.Customer"/> (18/12/2026) bỏ 4 cột
/// <see cref="InternalOnlyTestLogHeaders"/> cùng phần Legend liên quan; bản <see cref="TesterLogExportVariant.Internal"/> giữ đủ.
/// </remarks>
public class TesterLogExportService : ITesterLogExportService
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";
    private const string ReportTitle = "CIRCUIT TEST LOG DATA";

    /// <summary>Dòng chứa header bảng ở sheet Summary/Test Log (dưới khối tiêu đề 6 dòng + 1 dòng trống).</summary>
    public const int HeaderRow = 8;

    /// <summary>Dòng dữ liệu đầu tiên của Summary/Test Log.</summary>
    public const int FirstDataRow = HeaderRow + 1;

    public const string SummarySheetName = "Summary";
    public const string TestLogSheetName = "Test Log";
    public const string LegendSheetName = "Legend";

    private static readonly XLColor HeaderFill = XLColor.FromHtml("#1F4E78");
    private static readonly XLColor BandFill = XLColor.FromHtml("#F2F6FA");
    private static readonly XLColor NgFill = XLColor.FromHtml("#FDE2E1");
    private static readonly XLColor NgFont = XLColor.FromHtml("#B00020");
    private static readonly XLColor OkFont = XLColor.FromHtml("#1B5E20");
    private static readonly XLColor BorderColor = XLColor.FromHtml("#A6A6A6");

    /// <summary>Cột sheet Test Log của file nội bộ (<see cref="TesterLogExportVariant.Internal"/>).</summary>
    public static readonly string[] TestLogHeaders =
    {
        "Label (QR)", "Start", "End", "Station", "Test Round", "Operator", "Model", "Lot", "Rev", "Result",
        "Measured Nets", "Defect", "Reference Nets", "First Seen", "Note",
    };

    /// <summary>4 cột chỉ có ở file nội bộ — file gửi khách bỏ (yêu cầu 18/12/2026).</summary>
    public static readonly string[] InternalOnlyTestLogHeaders = { "Measured Nets", "Defect", "Reference Nets", "First Seen" };

    /// <summary>Cột sheet Test Log của file gửi khách (<see cref="TesterLogExportVariant.Customer"/>).</summary>
    public static readonly string[] CustomerTestLogHeaders = TestLogHeaders.Except(InternalOnlyTestLogHeaders).ToArray();

    public static string[] GetTestLogHeaders(TesterLogExportVariant variant)
        => variant == TesterLogExportVariant.Customer ? CustomerTestLogHeaders : TestLogHeaders;

    public static readonly string[] SummaryHeaders =
    {
        "Model", "Lot", "Rev", "1st Test OK", "1st Test NG", "2nd Test OK", "2nd Test NG",
    };

    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public TesterLogExportService(IUnitOfWork unitOfWork, TimeProvider? timeProvider = null)
    {
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<TesterLogExportResult> ExportAsync(
        IReadOnlyList<string> lots, DateTime? from, DateTime? to,
        TesterLogExportVariant variant = TesterLogExportVariant.Internal, CancellationToken cancellationToken = default)
    {
        var isCustomer = variant == TesterLogExportVariant.Customer;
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
                     (!isCustomer || !l.IsSample) && // US-46: file gửi khách không có hàng mẫu
                     (!hasLots || lotList.Contains(l.Lot)) &&
                     (from == null || l.EndedAtUtc >= from) &&
                     (to == null || l.EndedAtUtc <= to),
                cancellationToken))
            .OrderBy(l => l.StartedAtUtc).ThenBy(l => l.Id)
            .ToList();

        // File gửi khách không có cột nào dùng mẫu chuẩn -> không cần nạp.
        var gms = isCustomer ? new List<string>() : logs.Select(l => l.GoldenCrc).Distinct().ToList();
        var goldens = gms.Count == 0
            ? new Dictionary<string, TesterGoldenSample>()
            : (await _unitOfWork.Repository<TesterGoldenSample>().FindAsync(g => gms.Contains(g.GoldenCrc), cancellationToken))
                .ToDictionary(g => g.GoldenCrc, g => g);

        var stationIds = logs.Select(l => l.WorkStationId).Distinct().ToList();
        var stationNames = stationIds.Count == 0
            ? new Dictionary<int, string>()
            : (await _unitOfWork.Repository<WorkStation>().FindAsync(w => stationIds.Contains(w.Id), cancellationToken))
                .ToDictionary(w => w.Id, w => w.Name);

        var info = BuildInfo(logs, lotList, from, to, _timeProvider.GetUtcNow().UtcDateTime.AddHours(7));

        using var workbook = new XLWorkbook();
        workbook.Properties.Title = "Circuit Test Log Data";
        workbook.Properties.Subject = "Lot: " + (info.Lots.Length == 0 ? "-" : info.Lots);
        // US-46: hàng mẫu chỉ hiện ở sheet Test Log của file nội bộ, không tính vào Summary.
        BuildSummarySheet(workbook, logs.Where(l => !l.IsSample).ToList(), info);
        BuildTestLogSheet(workbook, logs, goldens, stationNames, info, variant);
        BuildLegendSheet(workbook, variant);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new TesterLogExportResult(stream.ToArray(), BuildFileName(lotList, from, to, variant));
    }

    /// <summary>
    /// Gửi khách: <c>CircuitTestLog_&lt;key&gt;.xlsx</c>; nội bộ thêm hậu tố <c>_Internal</c> để không gửi nhầm file nội bộ cho khách.
    /// </summary>
    public static string BuildFileName(
        IReadOnlyList<string> lots, DateTime? from, DateTime? to, TesterLogExportVariant variant = TesterLogExportVariant.Customer)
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

        return variant == TesterLogExportVariant.Internal ? $"CircuitTestLog_{key}_Internal.xlsx" : $"CircuitTestLog_{key}.xlsx";
    }

    private sealed record ReportInfo(string Customer, string Lots, string Period, string Generated, int TotalRecords);

    private static ReportInfo BuildInfo(
        IReadOnlyList<TesterTestLog> logs, IReadOnlyList<string> selectedLots, DateTime? from, DateTime? to, DateTime generatedLocal)
    {
        var customers = logs.Select(l => l.Customer).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal);
        var lots = logs.Count > 0
            ? logs.Select(l => l.Lot).Where(l => !string.IsNullOrWhiteSpace(l)).Distinct(StringComparer.Ordinal).OrderBy(l => l, StringComparer.Ordinal).ToList()
            : selectedLots.ToList();

        string period;
        if (from is not null || to is not null)
        {
            period = (from, to) switch
            {
                ({ } f, { } t) => $"{f:yyyy-MM-dd} to {t:yyyy-MM-dd}",
                ({ } f, null) => $"from {f:yyyy-MM-dd}",
                _ => $"up to {to!.Value:yyyy-MM-dd}",
            };
        }
        else if (logs.Count > 0)
        {
            period = $"{logs.Min(l => l.EndedAtUtc).ToString(DateTimeFormat, CultureInfo.InvariantCulture)} to " +
                     $"{logs.Max(l => l.EndedAtUtc).ToString(DateTimeFormat, CultureInfo.InvariantCulture)}";
        }
        else
        {
            period = "-";
        }

        return new ReportInfo(
            string.Join(", ", customers), string.Join(", ", lots), period,
            generatedLocal.ToString(DateTimeFormat, CultureInfo.InvariantCulture) + " (UTC+7)", logs.Count);
    }

    /// <summary>Khối tiêu đề 6 dòng (title + Customer/Lot(s)/Period/Generated/Total records); dòng 7 để trống.</summary>
    private static void WriteTitleBlock(IXLWorksheet sheet, int columnCount, ReportInfo? info, int valueLastColumn)
    {
        var title = sheet.Range(1, 1, 1, columnCount).Merge();
        title.Value = ReportTitle;
        title.Style.Font.Bold = true;
        title.Style.Font.FontSize = 16;
        title.Style.Font.FontColor = HeaderFill;
        title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        title.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(1).Height = 28;

        if (info is null)
        {
            return;
        }

        var rows = new (string Label, string Value)[]
        {
            ("Customer", info.Customer),
            ("Lot(s)", info.Lots),
            ("Period", info.Period),
            ("Generated", info.Generated),
            ("Total records", info.TotalRecords.ToString(CultureInfo.InvariantCulture)),
        };
        for (var i = 0; i < rows.Length; i++)
        {
            var r = 2 + i;
            sheet.Cell(r, 1).Value = rows[i].Label;
            sheet.Cell(r, 1).Style.Font.Bold = true;
            var value = sheet.Range(r, 2, r, valueLastColumn).Merge();
            value.Value = rows[i].Value;
            value.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }
    }

    private static void WriteHeader(IXLWorksheet sheet, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(HeaderRow, i + 1).Value = headers[i];
        }

        var range = sheet.Range(HeaderRow, 1, HeaderRow, headers.Length);
        range.Style.Font.Bold = true;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.BackgroundColor = HeaderFill;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        range.Style.Alignment.WrapText = true;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorderColor = BorderColor;
        range.Style.Border.InsideBorderColor = BorderColor;
        sheet.Row(HeaderRow).Height = 30;
    }

    private static void ApplyPageSetup(IXLWorksheet sheet, bool repeatHeader)
    {
        var setup = sheet.PageSetup;
        setup.PaperSize = XLPaperSize.A4Paper;
        setup.PageOrientation = XLPageOrientation.Landscape;
        setup.PagesWide = 1;
        setup.PagesTall = 0;
        if (repeatHeader)
        {
            setup.SetRowsToRepeatAtTop(HeaderRow, HeaderRow);
        }

        setup.Header.Center.AddText("Circuit Test Log Data");
        setup.Footer.Left.AddText("Circuit Test Log Data - " + sheet.Name);
        setup.Footer.Right.AddText("Page ");
        setup.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
        setup.Footer.Right.AddText(" of ");
        setup.Footer.Right.AddText(XLHFPredefinedText.NumberOfPages);
    }

    private static void StyleTableBody(IXLRange body)
    {
        body.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        body.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        body.Style.Border.OutsideBorderColor = BorderColor;
        body.Style.Border.InsideBorderColor = BorderColor;
        body.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
    }

    private static void BuildSummarySheet(XLWorkbook workbook, IReadOnlyList<TesterTestLog> logs, ReportInfo info)
    {
        var sheet = workbook.Worksheets.Add(SummarySheetName);
        var columns = SummaryHeaders.Length;
        WriteTitleBlock(sheet, columns, info, columns);
        WriteHeader(sheet, SummaryHeaders);

        var groups = logs
            .GroupBy(l => (l.Model, l.Lot, Revision: l.Revision ?? string.Empty))
            .OrderBy(g => g.Key.Model, StringComparer.Ordinal).ThenBy(g => g.Key.Lot, StringComparer.Ordinal).ThenBy(g => g.Key.Revision, StringComparer.Ordinal);

        var row = FirstDataRow;
        var totals = new int[4];
        foreach (var group in groups)
        {
            int Count(int round, TesterTestResult result) => group.Count(l => l.TestRound == round && l.Result == result);
            sheet.Cell(row, 1).Value = group.Key.Model;
            sheet.Cell(row, 2).Value = group.Key.Lot;
            sheet.Cell(row, 3).Value = group.Key.Revision;
            var counts = new[] { Count(1, TesterTestResult.Ok), Count(1, TesterTestResult.Ng), Count(2, TesterTestResult.Ok), Count(2, TesterTestResult.Ng) };
            for (var i = 0; i < 4; i++)
            {
                sheet.Cell(row, 4 + i).Value = counts[i];
                totals[i] += counts[i];
            }

            if ((row - FirstDataRow) % 2 == 1)
            {
                sheet.Range(row, 1, row, columns).Style.Fill.BackgroundColor = BandFill;
            }

            row++;
        }

        var lastDataRow = row - 1;

        // Dòng tổng cộng (không phải cột mới).
        sheet.Cell(row, 1).Value = "Total";
        for (var i = 0; i < 4; i++)
        {
            sheet.Cell(row, 4 + i).Value = totals[i];
        }

        var totalRange = sheet.Range(row, 1, row, columns);
        totalRange.Style.Font.Bold = true;
        totalRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#DDEBF7");

        StyleTableBody(sheet.Range(FirstDataRow, 1, row, columns));
        sheet.Range(FirstDataRow, 4, row, columns).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        sheet.Range(HeaderRow, 1, lastDataRow, columns).SetAutoFilter();
        sheet.SheetView.FreezeRows(HeaderRow);

        sheet.Column(1).Width = 20;
        sheet.Column(2).Width = 16;
        sheet.Column(3).Width = 12;
        for (var c = 4; c <= columns; c++)
        {
            sheet.Column(c).Width = 14;
        }

        ApplyPageSetup(sheet, repeatHeader: true);
    }

    private enum CellAlign { Default, Left, Center }

    /// <summary>1 cột của sheet Test Log: tiêu đề, độ rộng cố định, căn lề, xuống dòng, cách lấy giá trị.</summary>
    private sealed record TestLogColumn(
        string Header, int Width, Func<TesterTestLog, TesterGoldenSample?, XLCellValue> Value,
        CellAlign Align = CellAlign.Default, bool Wrap = false, bool IsDateTime = false, bool IsResult = false);

    private static IReadOnlyList<TestLogColumn> BuildTestLogColumns(
        IReadOnlyDictionary<int, string> stationNames, TesterLogExportVariant variant)
    {
        var columns = new List<TestLogColumn>
        {
            new("Label (QR)", 44, (l, _) => l.TagCode ?? string.Empty),
            // Kiểu DateTime thật của Excel, hiển thị đúng "yyyy-MM-dd HH:mm:ss" nhờ NumberFormat (giá trị hiển thị như cũ).
            new("Start", 20, (l, _) => TruncateToSecond(l.StartedAtUtc), CellAlign.Left, IsDateTime: true),
            new("End", 20, (l, _) => TruncateToSecond(l.EndedAtUtc), CellAlign.Left, IsDateTime: true),
            new("Station", 14, (l, _) => stationNames.GetValueOrDefault(l.WorkStationId, string.Empty)),
            new("Test Round", 10, (l, _) => l.TestRound == 2 ? "2nd" : "1st", CellAlign.Center),
            new("Operator", 22, (l, _) => RemoveDiacritics(l.OperatorNames)),
            new("Model", 16, (l, _) => l.Model),
            new("Lot", 12, (l, _) => l.Lot),
            new("Rev", 8, (l, _) => l.Revision ?? string.Empty),
            new("Result", 9, (l, _) => l.Result == TesterTestResult.Ok ? "OK" : "NG", CellAlign.Center, IsResult: true),
            new("Measured Nets", 32, (l, _) => l.Nets ?? string.Empty, Wrap: true),
            new("Defect", 32, (l, g) => l.Result == TesterTestResult.Ng ? EnglishDefect(g, l.Nets) : string.Empty, Wrap: true),
            new("Reference Nets", 32, (_, g) => g?.Nets ?? string.Empty, Wrap: true),
            new("First Seen", 18, (_, g) => g is null ? string.Empty : g.FirstSeenAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
            new("Note", 40, (l, _) => NoTagNote(l), Wrap: true),
        };

        if (variant == TesterLogExportVariant.Customer)
        {
            columns.RemoveAll(c => InternalOnlyTestLogHeaders.Contains(c.Header));
        }

        return columns;
    }

    private static void BuildTestLogSheet(
        XLWorkbook workbook, IReadOnlyList<TesterTestLog> logs, IReadOnlyDictionary<string, TesterGoldenSample> goldens,
        IReadOnlyDictionary<int, string> stationNames, ReportInfo info, TesterLogExportVariant variant)
    {
        var sheet = workbook.Worksheets.Add(TestLogSheetName);
        var definitions = BuildTestLogColumns(stationNames, variant);
        var columns = definitions.Count;
        var resultColumn = definitions.ToList().FindIndex(c => c.IsResult) + 1;
        WriteTitleBlock(sheet, columns, info, 7);
        WriteHeader(sheet, definitions.Select(c => c.Header).ToArray());

        var row = FirstDataRow;
        foreach (var log in logs)
        {
            goldens.TryGetValue(log.GoldenCrc, out var golden);
            for (var c = 0; c < columns; c++)
            {
                sheet.Cell(row, c + 1).Value = definitions[c].Value(log, golden);
            }

            var rowRange = sheet.Range(row, 1, row, columns);
            if (log.Result == TesterTestResult.Ng)
            {
                rowRange.Style.Fill.BackgroundColor = NgFill;
                var result = sheet.Cell(row, resultColumn).Style;
                result.Font.Bold = true;
                result.Font.FontColor = NgFont;
            }
            else
            {
                if ((row - FirstDataRow) % 2 == 1)
                {
                    rowRange.Style.Fill.BackgroundColor = BandFill;
                }

                if (log.Result == TesterTestResult.Ok)
                {
                    var result = sheet.Cell(row, resultColumn).Style;
                    result.Font.Bold = true;
                    result.Font.FontColor = OkFont;
                }
            }

            row++;
        }

        var lastRow = Math.Max(row - 1, HeaderRow);
        if (logs.Count > 0)
        {
            StyleTableBody(sheet.Range(FirstDataRow, 1, lastRow, columns));
            for (var c = 0; c < columns; c++)
            {
                var definition = definitions[c];
                var style = sheet.Range(FirstDataRow, c + 1, lastRow, c + 1).Style;
                if (definition.IsDateTime)
                {
                    style.DateFormat.Format = DateTimeFormat;
                }

                if (definition.Align != CellAlign.Default)
                {
                    style.Alignment.Horizontal = definition.Align == CellAlign.Center
                        ? XLAlignmentHorizontalValues.Center
                        : XLAlignmentHorizontalValues.Left;
                }

                if (definition.Wrap)
                {
                    style.Alignment.WrapText = true;
                }
            }
        }

        sheet.Range(HeaderRow, 1, lastRow, columns).SetAutoFilter();
        sheet.SheetView.FreezeRows(HeaderRow);

        // Với file lớn (20.000 dòng) AdjustToContents chậm — đặt độ rộng cố định cho mọi cột.
        for (var c = 0; c < columns; c++)
        {
            sheet.Column(c + 1).Width = definitions[c].Width;
        }

        ApplyPageSetup(sheet, repeatHeader: true);
    }

    private static DateTime TruncateToSecond(DateTime value) => new(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, value.Kind);

    private static void BuildLegendSheet(XLWorkbook workbook, TesterLogExportVariant variant)
    {
        // File gửi khách: bỏ dòng giải thích 4 cột Measured Nets/Defect/Reference Nets/First Seen, bỏ mục "Net notation" và
        // "Defect codes" (chỉ dùng cho các cột đó), và nêu OK/NG không nhắc tới nets.
        var isCustomer = variant == TesterLogExportVariant.Customer;
        var okMeaning = isCustomer ? "Circuit test passed." : "Measured nets match the reference nets.";
        var ngMeaning = isCustomer ? "Circuit test failed." : "Measured nets differ from the reference nets.";
        var sheet = workbook.Worksheets.Add(LegendSheetName);
        WriteTitleBlock(sheet, 2, null, 2);
        sheet.Cell(1, 1).Value = ReportTitle + " - LEGEND";

        var row = 3;

        void Section(string title, string[] headers, (string, string)[] lines)
        {
            var heading = sheet.Cell(row, 1);
            heading.Value = title;
            heading.Style.Font.Bold = true;
            heading.Style.Font.FontSize = 12;
            heading.Style.Font.FontColor = HeaderFill;
            row++;

            var first = row;
            sheet.Cell(row, 1).Value = headers[0];
            sheet.Cell(row, 2).Value = headers[1];
            var head = sheet.Range(row, 1, row, 2);
            head.Style.Font.Bold = true;
            head.Style.Font.FontColor = XLColor.White;
            head.Style.Fill.BackgroundColor = HeaderFill;
            head.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row++;

            foreach (var (name, description) in lines)
            {
                sheet.Cell(row, 1).Value = name;
                sheet.Cell(row, 1).Style.Font.Bold = true;
                sheet.Cell(row, 2).Value = description;
                row++;
            }

            var table = sheet.Range(first, 1, row - 1, 2);
            StyleTableBody(table);
            table.Style.Alignment.WrapText = true;
            row++;
        }

        var testLogColumns = new (string Name, string Description)[]
        {
            ("Label (QR)", "QR label code of the wire harness. Empty for an NG result that has no label (see Note)."),
            ("Start", "Time the tester started measuring."),
            ("End", "Time the tester finished measuring and reported the result."),
            ("Station", "Work station that performed the test."),
            ("Test Round", "1st = first circuit test (before the QR label is printed). 2nd = re-inspection circuit test of labelled harnesses."),
            ("Operator", "Operator name(s) assigned to the production plan when the test was recorded."),
            ("Model", "Product model of the production plan."),
            ("Lot", "Production lot of the production plan."),
            ("Rev", "Revision of the model."),
            ("Result", isCustomer ? "OK = circuit test passed. NG = circuit test failed." : "OK = measured nets match the reference nets. NG = they differ."),
            ("Measured Nets", "Nets (electrical connections) measured by the tester in this test. See \"Net notation\"."),
            ("Defect", "Differences between Measured Nets and Reference Nets (NG only; empty when OK). See \"Defect codes\"."),
            ("Reference Nets", "Reference (golden) sample nets that this test was compared against."),
            ("First Seen", "Date and time (to the minute) the system first saw this reference (golden) sample."),
            ("Note", "Explains why an NG row has no label. Empty for other rows. See \"Result and Note\"."),
        };
        Section("Column descriptions - sheet \"Test Log\"", new[] { "Column", "Description" },
            testLogColumns.Where(c => GetTestLogHeaders(variant).Contains(c.Name)).ToArray());

        Section("Column descriptions - sheet \"Summary\"", new[] { "Column", "Description" }, new (string, string)[]
        {
            ("Model", "Product model. One row per Model / Lot / Rev combination, plus a Total row."),
            ("Lot", "Production lot."),
            ("Rev", "Revision of the model."),
            ("1st Test OK", "Number of 1st-round tests with result OK."),
            ("1st Test NG", "Number of 1st-round tests with result NG."),
            ("2nd Test OK", "Number of 2nd-round (re-inspection) tests with result OK."),
            ("2nd Test NG", "Number of 2nd-round (re-inspection) tests with result NG."),
        });

        if (!isCustomer)
        {
            Section("Net notation", new[] { "Item", "Meaning" }, new (string, string)[]
            {
                ("1-17-33", "Pins 1, 17 and 33 are electrically connected to each other (one net)."),
                (";", "Separates nets. Example: 1-2;3-4;5-6;7-8 = four nets (1-2), (3-4), (5-6) and (7-8)."),
                ("Pins not listed", "Pins that do not appear in any net are electrically isolated."),
            });

            Section("Defect codes", new[] { "Code", "Meaning" }, new (string, string)[]
            {
                ("OPEN", "A connection that exists in the Reference Nets is missing in the measurement. The open net of the reference is listed. Example: OPEN: 5-6 (reference net 5-6 is not connected)."),
                ("SHORT", "Two reference nets (or pins) that should be separate are connected together. Shown with <->. Example: SHORT: (1-2)<->(3-4) (nets 1-2 and 3-4 are shorted together)."),
                ("Multiple defects", "Several defects of the same kind are separated by commas, e.g. OPEN: 5-6, 7-8. A single pin is shown without brackets, e.g. SHORT: 7<->(5-6). When both kinds occur they are joined with a middle dot, e.g. OPEN: 5-6 · SHORT: (1-2)<->(3-4)."),
            });
        }

        Section("Test Round", new[] { "Value", "Meaning" }, new (string, string)[]
        {
            ("1st", "First circuit test, performed before the QR label is printed. An NG result at the 1st test has no label."),
            ("2nd", "Re-inspection circuit test of harnesses that already have a label."),
        });

        Section("Result and Note", new[] { "Value", "Meaning" }, new (string, string)[]
        {
            ("OK", okMeaning),
            ("NG", ngMeaning + " NG rows are highlighted in red."),
            ("1st test - wire has no label yet", "Note: NG at the 1st test; the harness has no label yet."),
            ("Label scan skipped by supervisor (<name>)", "Note: NG at the 2nd test; the supervisor (name shown) approved skipping the label scan."),
            ("Connection lost / machine reset while waiting for label scan", "Note: NG at the 2nd test; the connection to the tester was lost or the machine was reset while waiting for the label scan."),
        });

        Section("Time zone", new[] { "Item", "Meaning" }, new (string, string)[]
        {
            ("All times", "All times in this file are factory local time (UTC+7)."),
        });

        sheet.Column(1).Width = 42;
        sheet.Column(2).Width = 110;
        ApplyPageSetup(sheet, repeatHeader: false);
    }

    /// <summary>US-37 AC10: dòng NG không có mã tem -> cột Label để trống, lý do (tiếng Anh) ở cột Note; dòng khác để trống.</summary>
    private static string NoTagNote(TesterTestLog log)
    {
        if (log.IsSample)
        {
            return "First article sample - not counted in quantity";
        }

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
