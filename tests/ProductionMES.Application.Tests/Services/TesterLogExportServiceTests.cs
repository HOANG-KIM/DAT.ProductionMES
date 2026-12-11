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

        var headers = Enumerable.Range(1, 14).Select(c => sheet.Cell(1, c).GetString()).ToArray();
        Assert.Equal(
            new[] { "Label (QR)", "Start", "End", "Station", "Test Round", "Operator", "Model", "Lot", "Rev", "Result", "Measured Nets", "Defect", "Reference Nets", "First Seen" },
            headers);
        Assert.Equal(4, sheet.LastRowUsed()!.RowNumber()); // header + 3 dòng (REJECTED bị loại)

        string[] Row(int r) => Enumerable.Range(1, 14).Select(c => sheet.Cell(r, c).GetString()).ToArray();
        Assert.Equal(
            new[] { "", "2026-12-11 08:00:05", "2026-12-11 08:00:12", "L01-TD1", "1st", "Nguyen Van An", "LQDA9601506", "B", "A165", "NG", "1-2;3-4;7-8", "OPEN: 5-6", Ref, "2026-12-11 08:00" },
            Row(2));
        Assert.Equal("LQDA9601506CSK86/A165-00001", Row(3)[0]);
        Assert.Equal("OK", Row(3)[9]);
        Assert.Equal(string.Empty, Row(3)[11]); // OK: Defect trống
        Assert.Equal("2nd", Row(4)[4]);
        Assert.Equal("Tran Thi Binh", Row(4)[5]);
        Assert.Equal("SHORT: (1-2)<->(3-4)", Row(4)[11]);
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

        Assert.Equal(new[] { "Model", "Lot", "Rev", "1st Test OK", "1st Test NG", "2nd Test OK", "2nd Test NG" }, Enumerable.Range(1, 7).Select(c => sheet.Cell(1, c).GetString()).ToArray());
        Assert.Equal(2, sheet.LastRowUsed()!.RowNumber()); // 1 dòng dữ liệu, không cột FPY
        Assert.Equal(new[] { "LQDA9601506", "B", "A165", "2", "1", "2", "1" }, Enumerable.Range(1, 7).Select(c => sheet.Cell(2, c).GetString()).ToArray());
        Assert.Equal(7, sheet.LastColumnUsed()!.ColumnNumber());
    }

    [Fact]
    public async Task Export_NhieuLot_MoiModelLotRevMotDong_VaLocTheoLot()
    {
        _logs.Add(Log(1, "2026-12-11 08:00:00", "2026-12-11 08:00:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "L1"));
        _logs.Add(Log(2, "2026-12-11 08:01:00", "2026-12-11 08:01:05", 1, 1, "A", TesterTestResult.Ng, "1-2", lot: "L2", rev: "A166"));
        _logs.Add(Log(3, "2026-12-11 08:02:00", "2026-12-11 08:02:05", 1, 1, "A", TesterTestResult.Ok, Ref, lot: "L3"));

        using var workbook = Open(await _sut.ExportAsync(new[] { "L1", "L2" }, null, null));

        Assert.Equal(3, workbook.Worksheet("Summary").LastRowUsed()!.RowNumber());
        Assert.Equal(3, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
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
        Assert.Equal(4, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
        Assert.Equal("CircuitTestLog_20261211-20261211.xlsx", result.FileName);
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

        Assert.Equal("Note", sheet.Cell(1, 15).GetString());
        Assert.Equal("TAG-NG-1", sheet.Cell(2, 1).GetString());
        Assert.Equal(string.Empty, sheet.Cell(2, 15).GetString());
        Assert.Equal(string.Empty, sheet.Cell(3, 1).GetString());
        Assert.Equal("Label scan skipped by supervisor (to truong)", sheet.Cell(3, 15).GetString());
        Assert.Equal(string.Empty, sheet.Cell(4, 1).GetString());
        Assert.Equal("Connection lost / machine reset while waiting for label scan", sheet.Cell(4, 15).GetString());
        Assert.Equal("1st test - wire has no label yet", sheet.Cell(5, 15).GetString());
        var summary = workbook.Worksheet("Summary");
        Assert.Equal(new[] { "LQDA9601506", "B", "A165", "0", "1", "0", "3" }, Enumerable.Range(1, 7).Select(c => summary.Cell(2, c).GetString()).ToArray());
    }

    [Fact]
    public async Task Export_KhongCoDuLieu_VanRaFileHaiSheetChiCoTieuDe()
    {
        using var workbook = Open(await _sut.ExportAsync(new[] { "KHONG-CO" }, null, null));

        Assert.Equal(1, workbook.Worksheet("Summary").LastRowUsed()!.RowNumber());
        Assert.Equal(1, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
    }

    [Fact]
    public async Task Export_ChuaCoMauChuan_DefectVaReferenceTrong()
    {
        _goldens.Clear();
        _logs.Add(Log(1, "2026-12-11 08:00:00", "2026-12-11 08:00:05", 1, 1, "A", TesterTestResult.Ng, "1-2"));

        using var workbook = Open(await _sut.ExportAsync(new[] { "B" }, null, null));
        var sheet = workbook.Worksheet("Test Log");

        Assert.Equal(string.Empty, sheet.Cell(2, 12).GetString());
        Assert.Equal(string.Empty, sheet.Cell(2, 13).GetString());
        Assert.Equal(string.Empty, sheet.Cell(2, 14).GetString());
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
        Assert.Equal(20_001, workbook.Worksheet("Test Log").LastRowUsed()!.RowNumber());
    }
}
