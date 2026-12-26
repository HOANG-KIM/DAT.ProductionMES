using System.Diagnostics;
using ClosedXML.Excel;
using Moq;
using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Application.Tests.Support;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Tests.Services;

/// <summary>US-36 — xuất Excel log thông điện gửi khách (Summary + Test Log, tiếng Anh, bỏ dấu, không REJECTED).</summary>
public class TesterLogExportServiceTests
{
    private const string Ref = "1-2;3-4;5-6;7-8";
    private const int H = TesterLogExportService.HeaderRow;
    private const int D = TesterLogExportService.FirstDataRow;
    private const int T = D + 1; // dòng Total của Summary khi có đúng 1 dòng dữ liệu

    private readonly List<TesterTestLog> _logs = new();
    private readonly List<TesterGoldenSample> _goldens = new();
    private readonly List<WorkStation> _stations = new();
    private readonly TesterLogExportService _sut;

    public TesterLogExportServiceTests()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<TesterTestLog>()).Returns(ListRepositoryMock.Create(_logs).Object);
        uow.Setup(u => u.Repository<TesterGoldenSample>()).Returns(ListRepositoryMock.Create(_goldens).Object);
        uow.Setup(u => u.Repository<WorkStation>()).Returns(ListRepositoryMock.Create(_stations).Object);
        _sut = new TesterLogExportService(uow.Object);

        _goldens.Add(new TesterGoldenSample { Id = 1, GoldenCrc = "3A7F", Nets = Ref, FirstSeenAtUtc = new DateTime(2026, 12, 11, 8, 0, 30) });
        _stations.Add(new WorkStation { Id = 1, Name = "L01-TD1" });
        _stations.Add(new WorkStation { Id = 2, Name = "L01-TD2" });
    }

    private static TesterTestLog Log(
        int id, string start, string end, int ws, int round, string operators, TesterTestResult result, string? nets, string? tag = null,
        string lot = "B", string model = "LQDA9601506", string? rev = "A165") => new()
    {
        Id = id, WorkStationId = ws, TestRound = round, OperatorNames = operators, Result = result, Nets = nets, TagCode = tag, Lot = lot,
        Model = model, Revision = rev, GoldenCrc = "3A7F", StartedAtUtc = DateTime.Parse(start), EndedAtUtc = DateTime.Parse(end),
        TesterBootId = "AAAA0001", TesterSeq = id, DefectText = "HỞ: 5-6",
    };

    private void SeedApprovedSample()
    {
        _logs.Add(Log(3, "2026-12-11 08:12:23", "2026-12-11 08:12:30", 2, 2, "Trần Thị Bình", TesterTestResult.Ng, "1-2-3-4;5-6;7-8"));
        _logs.Add(Log(2, "2026-12-11 08:03:40", "2026-12-11 08:03:47", 1, 1, "Nguyễn Văn An", TesterTestResult.Ok, Ref, tag: "LQDA9601506CSK86/A165-00001"));
        _logs.Add(Log(1, "2026-12-11 08:00:05", "2026-12-11 08:00:12", 1, 1, "Nguyễn Văn An", TesterTestResult.Ng, "1-2;3-4;7-8"));
        _logs.Add(Log(4, "2026-12-11 08:20:00", "2026-12-11 08:20:05", 1, 1, "Nguyễn Văn An", TesterTestResult.Rejected, Ref, tag: "X")); // REJECTED: không xuất
    }

    private static XLWorkbook Open(TesterLogExportResult result) => new(new MemoryStream(result.Content));

    [Fact]
    public async Task Export_ViDuDaDuyet_DungCotDungGiaTriSapTheoBatDau()
    {
        SeedApprovedSample();

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var sheet = workbook.Worksheet("Test Log");

        var headers = Enumerable.Range(1, 14).Select(c => sheet.Cell(H, c).GetString()).ToArray();
        Assert.Equal(
            new[] { "Label (QR)", "Start", "End", "Station", "Test Round", "Operator", "Model", "Lot", "Rev", "Result", "Measured Nets", "Defect", "Reference Nets", "First Seen" },
            headers);
        Assert.Equal(H + 3, sheet.LastRowUsed()!.RowNumber()); // header + 3 dòng (REJECTED bị loại)

        string[] Row(int r) => Enumerable.Range(1, 14).Select(c => sheet.Cell(r, c).GetFormattedString()).ToArray();
        Assert.Equal(
            new[] { "", "2026-12-11 08:00:05", "2026-12-11 08:00:12", "L01-TD1", "1st", "Nguyen Van An", "LQDA9601506", "B", "A165", "NG", "1-2;3-4;7-8", "OPEN: 5-6", Ref, "2026-12-11 08:00" },
            Row(D));
        Assert.Equal("LQDA9601506CSK86/A165-00001", Row(D + 1)[0]);
        Assert.Equal("OK", Row(D + 1)[9]);
        Assert.Equal(string.Empty, Row(D + 1)[11]); // OK: Defect trống
        Assert.Equal("2nd", Row(D + 2)[4]);
        Assert.Equal("Tran Thi Binh", Row(D + 2)[5]);
        Assert.Equal("SHORT: (1-2)<->(3-4)", Row(D + 2)[11]);
    }

    [Fact]
    public async Task Export_Summary_DemTheoLuotKhongCoFirstPassYield()
    {
        SeedApprovedSample();
        _logs.Add(Log(5, "2026-12-11 09:00:00", "2026-12-11 09:00:05", 1, 1, "A", TesterTestResult.Ok, Ref));
        _logs.Add(Log(6, "2026-12-11 09:10:00", "2026-12-11 09:10:05", 2, 2, "A", TesterTestResult.Ok, Ref));
        _logs.Add(Log(7, "2026-12-11 09:20:00", "2026-12-11 09:20:05", 2, 2, "A", TesterTestResult.Ok, Ref));

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var sheet = workbook.Worksheet("Summary");

        Assert.Equal(new[] { "Model", "Lot", "Rev", "1st Test OK", "1st Test NG", "2nd Test OK", "2nd Test NG" }, Enumerable.Range(1, 7).Select(c => sheet.Cell(H, c).GetString()).ToArray());
        Assert.Equal(T, sheet.LastRowUsed()!.RowNumber()); // 1 dòng dữ liệu + dòng Total, không cột FPY
        Assert.Equal(new[] { "LQDA9601506", "B", "A165", "2", "1", "2", "1" }, Enumerable.Range(1, 7).Select(c => sheet.Cell(D, c).GetString()).ToArray());
        Assert.Equal(7, sheet.LastColumnUsed()!.ColumnNumber());
    }

    // US-46: hàng mẫu — file nội bộ vẫn hiện dòng (có ghi chú) nhưng không đếm; file gửi khách không có.
    [Theory]
    [InlineData(TesterLogExportVariant.Internal, 2)]
    [InlineData(TesterLogExportVariant.Customer, 1)]
    public async Task Export_HangMau_KhongTinhVaoSummary_KhongGuiKhach(TesterLogExportVariant variant, int expectedRows)
    {
        var sample = Log(1, "2026-12-24 08:00:00", "2026-12-24 08:00:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "L1");
        sample.IsSample = true;
        _logs.Add(sample);
        _logs.Add(Log(2, "2026-12-24 08:10:00", "2026-12-24 08:10:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "L1"));

        using var workbook = Open(await _sut.ExportAsync(new[] { "L1" }, null, null, variant));

        Assert.Equal("1", workbook.Worksheet("Summary").Cell(D, 4).GetString());
        var sheet = workbook.Worksheet("Test Log");
        Assert.Equal(H + expectedRows, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal(
            variant == TesterLogExportVariant.Internal ? 1 : 0,
            sheet.CellsUsed(c => c.GetString().Contains("First article sample")).Count());
    }

    [Fact]
    public async Task Export_NhieuLot_MoiModelLotRevMotDong_VaLocTheoLot()
    {
        _logs.Add(Log(1, "2026-12-11 08:00:00", "2026-12-11 08:00:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "L1"));
        _logs.Add(Log(2, "2026-12-11 08:01:00", "2026-12-11 08:01:05", 1, 1, "A", TesterTestResult.Ng, "1-2", lot: "L2", rev: "A166"));
        _logs.Add(Log(3, "2026-12-11 08:02:00", "2026-12-11 08:02:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "L3"));

        using var workbook = Open(await _sut.ExportAsync(new[] { "L1", "L2" }, null, null));

        Assert.Equal(H + 3, workbook.Worksheet("Summary").LastRowUsed()!.RowNumber());
        Assert.Equal(H + 2, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
    }

    [Fact]
    public async Task Export_KhongChonLotVaThieuKhoangNgay_NemBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ExportAsync(Array.Empty<string>(), null, null));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ExportAsync(Array.Empty<string>(), new DateTime(2026, 12, 1), null));
    }

    [Fact]
    public async Task Export_KhongChonLotCoKhoangNgay_LocTheoNgayVaDatTenTheoNgay()
    {
        SeedApprovedSample();
        _logs.Add(Log(9, "2026-12-20 08:00:00", "2026-12-20 08:00:05", 1, 1, "A", TesterTestResult.Ok, Ref));

        var result = await _sut.ExportAsync(Array.Empty<string>(), new DateTime(2026, 12, 11), new DateTime(2026, 12, 11, 23, 59, 59));

        using var workbook = Open(result);
        Assert.Equal(H + 3, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
        Assert.Equal("CircuitTestLog_20261211-20261211_Internal.xlsx", result.FileName);
    }

    [Fact]
    public async Task Export_GuiKhach_BoCotNetsDefectReferenceFirstSeen_GiuCacCotConLai()
    {
        SeedApprovedSample();

        var result = await _sut.ExportAsync(new[] { "B" }, null, null, TesterLogExportVariant.Customer);
        using var workbook = Open(result);
        var sheet = workbook.Worksheet("Test Log");

        Assert.Equal("CircuitTestLog_B.xlsx", result.FileName);
        Assert.Equal(
            new[] { "Label (QR)", "Start", "End", "Station", "Test Round", "Operator", "Model", "Lot", "Rev", "Result", "Note" },
            Enumerable.Range(1, 11).Select(c => sheet.Cell(H, c).GetString()).ToArray());
        Assert.Equal(11, sheet.LastColumnUsed()!.ColumnNumber());

        string[] Row(int r) => Enumerable.Range(1, 11).Select(c => sheet.Cell(r, c).GetFormattedString()).ToArray();
        Assert.Equal(
            new[] { "", "2026-12-11 08:00:05", "2026-12-11 08:00:12", "L01-TD1", "1st", "Nguyen Van An", "LQDA9601506", "B", "A165", "NG", "1st test - wire has no label yet" },
            Row(D));
        // Màu NG/OK vẫn áp cho cột Result (cột 10) và cả dòng NG.
        Assert.Equal(XLColor.FromHtml("#B00020"), sheet.Cell(D, 10).Style.Font.FontColor);
        Assert.Equal(XLColor.FromHtml("#FDE2E1"), sheet.Cell(D, 11).Style.Fill.BackgroundColor);
        Assert.Equal(XLColor.FromHtml("#1B5E20"), sheet.Cell(D + 1, 10).Style.Font.FontColor);
        Assert.Equal("2026-12-11 08:00:05", sheet.Cell(D, 2).GetFormattedString());

        // Summary giữ nguyên.
        Assert.Equal(new[] { "LQDA9601506", "B", "A165", "1", "1", "0", "1" },
            Enumerable.Range(1, 7).Select(c => workbook.Worksheet("Summary").Cell(D, c).GetString()).ToArray());
    }

    [Fact]
    public async Task Export_GuiKhach_LegendKhongConThongTinCuaCacCotDaBo()
    {
        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null, TesterLogExportVariant.Customer));
        var legend = workbook.Worksheet("Legend");
        var text = string.Join("\n", legend.CellsUsed().Select(c => c.GetString()));

        foreach (var removed in new[] { "Measured Nets", "Defect", "Reference Nets", "First Seen", "Net notation", "OPEN", "SHORT", "reference nets", "Measured nets" })
        {
            Assert.DoesNotContain(removed, text);
        }

        foreach (var header in TesterLogExportService.CustomerTestLogHeaders.Concat(TesterLogExportService.SummaryHeaders))
        {
            Assert.Contains(legend.Column(1).CellsUsed(), c => c.GetString() == header);
        }

        Assert.Contains("Circuit test passed.", text);
        Assert.Contains("Time zone", text);
    }

    [Fact]
    public async Task Export_NoiBo_LegendVanDuNetNotationVaDefectCodes()
    {
        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null, TesterLogExportVariant.Internal));
        var text = string.Join("\n", workbook.Worksheet("Legend").CellsUsed().Select(c => c.GetString()));

        Assert.Contains("Net notation", text);
        Assert.Contains("Defect codes", text);
        Assert.Contains("Reference Nets", text);
        Assert.Contains("First Seen", text);
    }

    [Theory]
    [InlineData("LOT-01", null, null, "CircuitTestLog_LOT-01.xlsx")]
    [InlineData("A,B", "2026-12-01", "2026-12-07", "CircuitTestLog_20261201-20261207.xlsx")]
    [InlineData("A,B", null, null, "CircuitTestLog_A+B.xlsx")]
    [InlineData("L/1", null, null, "CircuitTestLog_L_1.xlsx")]
    public void BuildFileName_TheoLotHoacKhoangNgay(string lots, string? from, string? to, string expected)
    {
        var name = TesterLogExportService.BuildFileName(lots.Split(','), from is null ? null : DateTime.Parse(from), to is null ? null : DateTime.Parse(to));

        Assert.Equal(expected, name);
        Assert.Equal(expected.Replace(".xlsx", "_Internal.xlsx"),
            TesterLogExportService.BuildFileName(lots.Split(','), from is null ? null : DateTime.Parse(from), to is null ? null : DateTime.Parse(to), TesterLogExportVariant.Internal));
    }

    [Theory]
    [InlineData("Nguyễn Văn An", "Nguyen Van An")]
    [InlineData("Đặng Thị Hồng, Lê Quốc Việt", "Dang Thi Hong, Le Quoc Viet")]
    [InlineData("Phạm Ngọc Ánh", "Pham Ngoc Anh")]
    [InlineData("", "")]
    public void RemoveDiacritics_BoDauTiengViet(string input, string expected)
    {
        Assert.Equal(expected, TesterLogExportService.RemoveDiacritics(input));
    }

    // US-37 AC10: NG TĐ2 có tem hiện mã tem (Note trống); NG không tem để trống mã tem và ghi lý do ở cột Note; Summary không đổi cách tính.
    [Fact]
    public async Task Export_NgTd2_HienMaTemVaLyDoKhongTem()
    {
        var withTag = Log(1, "2026-12-11 09:00:00", "2026-12-11 09:00:07", 2, 2, "A", TesterTestResult.Ng, "1-2;3-4;7-8", tag: "TAG-NG-1");
        var skipped = Log(2, "2026-12-11 09:10:00", "2026-12-11 09:10:07", 2, 2, "A", TesterTestResult.Ng, "1-2;3-4;7-8");
        skipped.NoTagReason = TesterNoTagReason.SkippedBySupervisor;
        skipped.NoTagApprovedByUserName = "tổ trưởng";
        var lost = Log(3, "2026-12-11 09:20:00", "2026-12-11 09:20:07", 2, 2, "A", TesterTestResult.Ng, "1-2;3-4;7-8");
        lost.NoTagReason = TesterNoTagReason.LinkLostOrReset;
        var first = Log(4, "2026-12-11 09:30:00", "2026-12-11 09:30:07", 1, 1, "A", TesterTestResult.Ng, "1-2;3-4;7-8");
        first.NoTagReason = TesterNoTagReason.FirstRoundNoLabel;
        _logs.AddRange(new[] { withTag, skipped, lost, first });

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var sheet = workbook.Worksheet("Test Log");

        Assert.Equal("Note", sheet.Cell(H, 15).GetString());
        Assert.Equal("TAG-NG-1", sheet.Cell(D, 1).GetString());
        Assert.Equal(string.Empty, sheet.Cell(D, 15).GetString());
        Assert.Equal(string.Empty, sheet.Cell(D + 1, 1).GetString());
        Assert.Equal("Label scan skipped by supervisor (to truong)", sheet.Cell(D + 1, 15).GetString());
        Assert.Equal(string.Empty, sheet.Cell(D + 2, 1).GetString());
        Assert.Equal("Connection lost / machine reset while waiting for label scan", sheet.Cell(D + 2, 15).GetString());
        Assert.Equal("1st test - wire has no label yet", sheet.Cell(D + 3, 15).GetString());
        var summary = workbook.Worksheet("Summary");
        Assert.Equal(new[] { "LQDA9601506", "B", "A165", "0", "1", "0", "3" }, Enumerable.Range(1, 7).Select(c => summary.Cell(D, c).GetString()).ToArray());
    }

    [Fact]
    public async Task Export_KhongCoDuLieu_VanRaFileHaiSheetChiCoTieuDe()
    {
        using var workbook = Open(await _sut.ExportAsync(new[] { "KHONG-CO" }, null, null));

        Assert.Equal(H + 1, workbook.Worksheet("Summary").LastRowUsed()!.RowNumber());
        Assert.Equal(H, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
    }

    [Fact]
    public async Task Export_ChuaCoMauChuan_DefectVaReferenceTrong()
    {
        _goldens.Clear();
        _logs.Add(Log(1, "2026-12-11 08:00:00", "2026-12-11 08:00:05", 1, 1, "A", TesterTestResult.Ng, "1-2"));

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var sheet = workbook.Worksheet("Test Log");

        Assert.Equal(string.Empty, sheet.Cell(D, 12).GetString());
        Assert.Equal(string.Empty, sheet.Cell(D, 13).GetString());
        Assert.Equal(string.Empty, sheet.Cell(D, 14).GetString());
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }

    private TesterLogExportService SutAt(DateTimeOffset utcNow)
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.Repository<TesterTestLog>()).Returns(ListRepositoryMock.Create(_logs).Object);
        uow.Setup(u => u.Repository<TesterGoldenSample>()).Returns(ListRepositoryMock.Create(_goldens).Object);
        uow.Setup(u => u.Repository<WorkStation>()).Returns(ListRepositoryMock.Create(_stations).Object);
        return new TesterLogExportService(uow.Object, new FixedTimeProvider(utcNow));
    }

    [Fact]
    public async Task Export_KhoiTieuDe_DuThongTinOCaSummaryVaTestLog()
    {
        SeedApprovedSample();
        foreach (var log in _logs) { log.Customer = "SELIM"; }
        _logs[0].Customer = "ACME";
        _logs.Add(Log(8, "2026-12-12 07:00:00", "2026-12-12 07:00:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "A"));
        _logs[^1].Customer = "SELIM";

        using var workbook = Open(await SutAt(new DateTimeOffset(2026, 12, 11, 3, 0, 0, TimeSpan.Zero)).ExportAsync(new[] { "B", "A" }, null, null));

        foreach (var name in new[] { "Summary", "Test Log" })
        {
            var sheet = workbook.Worksheet(name);
            Assert.Equal("CIRCUIT TEST LOG DATA", sheet.Cell(1, 1).GetString());
            Assert.True(sheet.Cell(1, 1).Style.Font.Bold);
            Assert.Equal(16, sheet.Cell(1, 1).Style.Font.FontSize);
            Assert.True(sheet.Range(1, 1, 1, 7).IsMerged());
            Assert.Equal("Customer", sheet.Cell(2, 1).GetString());
            Assert.Equal("ACME, SELIM", sheet.Cell(2, 2).GetString());
            Assert.Equal("Lot(s)", sheet.Cell(3, 1).GetString());
            Assert.Equal("A, B", sheet.Cell(3, 2).GetString());
            Assert.Equal("Period", sheet.Cell(4, 1).GetString());
            Assert.Equal("2026-12-11 08:00:12 to 2026-12-12 07:00:05", sheet.Cell(4, 2).GetString());
            Assert.Equal("Generated", sheet.Cell(5, 1).GetString());
            Assert.Equal("2026-12-11 10:00:00 (UTC+7)", sheet.Cell(5, 2).GetString());
            Assert.Equal("Total records", sheet.Cell(6, 1).GetString());
            Assert.Equal("4", sheet.Cell(6, 2).GetString());
            Assert.True(sheet.Row(7).IsEmpty());
            Assert.Equal(XLColor.FromHtml("#1F4E78"), sheet.Cell(H, 1).Style.Fill.BackgroundColor);
            Assert.Equal(XLColor.White, sheet.Cell(H, 1).Style.Font.FontColor);
            Assert.True(sheet.AutoFilter.IsEnabled);
            Assert.Equal(H, sheet.SheetView.SplitRow);
            Assert.Equal(XLPaperSize.A4Paper, sheet.PageSetup.PaperSize);
            Assert.Equal(XLPageOrientation.Landscape, sheet.PageSetup.PageOrientation);
            Assert.Equal(1, sheet.PageSetup.PagesWide);
        }

        Assert.Equal("Circuit Test Log Data", workbook.Properties.Title);
        Assert.Equal("Lot: A, B", workbook.Properties.Subject);
    }

    [Fact]
    public async Task Export_KhoangNgayDaChon_PeriodLaKhoangNgayDaChon()
    {
        SeedApprovedSample();

        using var workbook = Open(await _sut.ExportAsync(Array.Empty<string>(), new DateTime(2026, 12, 1), new DateTime(2026, 12, 31, 23, 59, 59)));

        Assert.Equal("2026-12-01 to 2026-12-31", workbook.Worksheet("Test Log").Cell(4, 2).GetString());
    }

    [Fact]
    public async Task Export_SheetLegend_NamCuoiVaLietKeDuMoiCotTestLogVaSummary()
    {
        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));

        Assert.Equal(new[] { "Summary", "Test Log", "Legend" }, workbook.Worksheets.Select(w => w.Name).ToArray());
        var legend = workbook.Worksheet("Legend");
        Assert.Equal("CIRCUIT TEST LOG DATA - LEGEND", legend.Cell(1, 1).GetString());
        var names = legend.Column(1).CellsUsed().Select(c => c.GetString()).ToList();
        foreach (var header in TesterLogExportService.TestLogHeaders.Concat(TesterLogExportService.SummaryHeaders))
        {
            Assert.Contains(header, names);
        }

        var text = string.Join("\n", legend.CellsUsed().Select(c => c.GetString()));
        foreach (var keyword in new[] { "Net notation", "1-17-33", "OPEN", "SHORT", "<->", "1st", "2nd", "UTC+7",
                     "1st test - wire has no label yet", "Connection lost / machine reset while waiting for label scan", "Label scan skipped by supervisor" })
        {
            Assert.Contains(keyword, text);
        }
    }

    [Fact]
    public async Task Export_DongNg_ToMauNenVaChuDo_OkChuXanh()
    {
        SeedApprovedSample();

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var sheet = workbook.Worksheet("Test Log");

        // Thứ tự theo Start: dòng D = NG, D+1 = OK, D+2 = NG.
        foreach (var r in new[] { D, D + 2 })
        {
            Assert.Equal(XLColor.FromHtml("#FDE2E1"), sheet.Cell(r, 1).Style.Fill.BackgroundColor);
            Assert.Equal(XLColor.FromHtml("#FDE2E1"), sheet.Cell(r, 15).Style.Fill.BackgroundColor);
            Assert.Equal(XLColor.FromHtml("#B00020"), sheet.Cell(r, 10).Style.Font.FontColor);
        }

        Assert.NotEqual(XLColor.FromHtml("#FDE2E1"), sheet.Cell(D + 1, 1).Style.Fill.BackgroundColor);
        Assert.Equal(XLColor.FromHtml("#1B5E20"), sheet.Cell(D + 1, 10).Style.Font.FontColor);
    }

    [Fact]
    public async Task Export_StartEnd_LaDateTimeThatHienThiDungDinhDangCu()
    {
        SeedApprovedSample();

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var cell = workbook.Worksheet("Test Log").Cell(D, 2);

        Assert.Equal(XLDataType.DateTime, cell.DataType);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 0, 5), cell.GetDateTime());
        Assert.Equal("yyyy-MM-dd HH:mm:ss", cell.Style.DateFormat.Format);
        Assert.Equal("2026-12-11 08:00:05", cell.GetFormattedString());
    }

    [Fact]
    public async Task Export_Summary_CoDongTotalCongDonCacCotSo()
    {
        SeedApprovedSample();
        _logs.Add(Log(5, "2026-12-11 09:00:00", "2026-12-11 09:00:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "C", rev: "A166"));

        using var workbook = Open(await _sut.ExportAsync(new[] { "B", "C" }, null, null));
        var sheet = workbook.Worksheet("Summary");

        var total = D + 2;
        Assert.Equal("Total", sheet.Cell(total, 1).GetString());
        Assert.True(sheet.Cell(total, 1).Style.Font.Bold);
        Assert.Equal(new[] { "2", "1", "0", "1" }, Enumerable.Range(4, 4).Select(c => sheet.Cell(total, c).GetString()).ToArray());
        Assert.Equal(XLAlignmentHorizontalValues.Right, sheet.Cell(D, 4).Style.Alignment.Horizontal);
        Assert.Equal(total, sheet.LastRowUsed()!.RowNumber());
    }

    [Fact]
    public async Task Export_20000Dong_DuoiGioiHan30Giay()
    {
        for (var i = 1; i <= 20_000; i++)
        {
            var start = new DateTime(2026, 12, 1, 8, 0, 0).AddSeconds(i * 10);
            _logs.Add(Log(i, start.ToString("yyyy-MM-dd HH:mm:ss"), start.AddSeconds(7).ToString("yyyy-MM-dd HH:mm:ss"), 1 + i % 2, 1 + i % 2, "Nguyễn Văn An",
                i % 5 == 0 ? TesterTestResult.Ng : TesterTestResult.Ok, i % 5 == 0 ? "1-2;3-4;7-8" : Ref, tag: i % 5 == 0 ? null : $"TAG-{i:D6}"));
        }

        var watch = Stopwatch.StartNew();
        var result = await _sut.ExportAsync(new[] { "B" }, null, null);
        watch.Stop();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"mất {watch.Elapsed.TotalSeconds:F1}s");
        using var workbook = Open(result);
        Assert.Equal(H + 20_000, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
    }
}
