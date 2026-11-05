namespace ProductionMES.Domain.Entities;

/// <summary>Mã Line dùng trong mã QR (vd SELIM1 -> <c>LPF</c>) — US-29/AC2/AC7. Không FK; mỗi Line tối đa 1 dòng.</summary>
public class QrLabelLineCode
{
    public int Id { get; set; }

    public int LineId { get; set; }

    public string Code { get; set; } = string.Empty;
}
