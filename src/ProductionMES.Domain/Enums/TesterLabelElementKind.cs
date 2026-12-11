namespace ProductionMES.Domain.Enums;

/// <summary>3 thông số của tem thiết kế (US-31/AC2).</summary>
public enum TesterLabelElementKind
{
    /// <summary>Chữ cố định (mặc định <c>SELIM ELEC.</c>).</summary>
    StaticText = 0,

    /// <summary>Model của kế hoạch, đã bỏ dấu <c>-</c>.</summary>
    Model = 1,

    /// <summary>Mã QR chứa toàn bộ <c>TagCode</c>.</summary>
    QrCode = 2,
}
