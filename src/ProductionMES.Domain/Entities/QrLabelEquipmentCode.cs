namespace ProductionMES.Domain.Entities;

/// <summary>Số hiệu thiết bị kiểm tra của trạm dùng trong mã QR (vd SELIM1-ASSEMBLY -> <c>1130</c>) — US-29/AC2/AC7. Không FK; mỗi trạm tối đa 1 dòng.</summary>
public class QrLabelEquipmentCode
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public string Code { get; set; } = string.Empty;
}
