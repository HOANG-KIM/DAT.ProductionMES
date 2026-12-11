using FluentValidation.TestHelper;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Validators.Testers;
using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.Tests.Validators;

/// <summary>US-34 — validator request mẫu chuẩn + log NG/REJECTED.</summary>
public class TesterLogValidatorTests
{
    private readonly SaveTesterGoldenRequestValidator _golden = new();
    private readonly RecordTesterTestLogRequestValidator _log = new();

    private static RecordTesterTestLogRequest ValidNg() => new()
    {
        Result = TesterTestResult.Ng, TesterBootId = "8F21C04D", TesterSeq = 1, GoldenCrc = "3A7F", Nets = "1-2", EndedAt = DateTime.Now,
    };

    [Fact]
    public void Golden_HopLe_KhongLoi() =>
        _golden.TestValidate(new SaveTesterGoldenRequest { GoldenCrc = "3A7F", Pins = 16, Nets = string.Empty }).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Golden_ThieuGmHoacNets_BaoLoi()
    {
        var result = _golden.TestValidate(new SaveTesterGoldenRequest { GoldenCrc = string.Empty, Pins = 16, Nets = null! });

        result.ShouldHaveValidationErrorFor(x => x.GoldenCrc);
        result.ShouldHaveValidationErrorFor(x => x.Nets);
    }

    [Fact]
    public void Log_NgHopLe_KhongLoi() => _log.TestValidate(ValidNg()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Log_NetsNull_HopLeChoFirmwareCu() => _log.TestValidate(ValidNg().With(r => r.Nets = null)).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Log_KetQuaOk_BaoLoi() =>
        _log.TestValidate(ValidNg().With(r => r.Result = TesterTestResult.Ok)).ShouldHaveValidationErrorFor(x => x.Result);

    [Fact]
    public void Log_RejectedThieuLyDo_BaoLoi() =>
        _log.TestValidate(ValidNg().With(r => r.Result = TesterTestResult.Rejected)).ShouldHaveValidationErrorFor(x => x.RejectReason);

    [Fact]
    public void Log_ThieuBootHoacSeqKhongHopLe_BaoLoi()
    {
        var result = _log.TestValidate(ValidNg().With(r =>
        {
            r.TesterBootId = string.Empty;
            r.TesterSeq = 0;
        }));

        result.ShouldHaveValidationErrorFor(x => x.TesterBootId);
        result.ShouldHaveValidationErrorFor(x => x.TesterSeq);
    }
}

internal static class RequestExtensions
{
    public static T With<T>(this T request, Action<T> change)
    {
        change(request);
        return request;
    }
}
