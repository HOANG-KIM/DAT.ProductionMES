namespace ProductionMES.Domain.Enums;

/// <summary>
/// Lần thông điện của trạm có máy thông điện (US-33 AC1): <see cref="First"/> = TĐ1 (in tem QR, US-29), <see cref="Second"/> = TĐ2
/// (không in tem, quét lại tem đã dán từ TĐ1). Giá trị số (1/2) khớp cột <c>TestRound</c> của log thông điện.
/// </summary>
public enum TesterRound
{
    First = 1,
    Second = 2,
}
