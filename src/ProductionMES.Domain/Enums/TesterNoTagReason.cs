namespace ProductionMES.Domain.Enums;

/// <summary>
/// Lý do dòng log thông điện <see cref="TesterTestResult.Ng"/> KHÔNG có mã tem (US-37 AC10). Lưu dạng chuỗi ở DB.
/// </summary>
public enum TesterNoTagReason
{
    /// <summary>Thông điện lần 1: dây chưa có tem nên NG không có mã tem (US-34 AC1).</summary>
    FirstRoundNoLabel = 1,

    /// <summary>Thông điện lần 2: Tổ trưởng "Bỏ qua quét tem" (tem hỏng/mất/không đọc được) — kèm người duyệt.</summary>
    SkippedBySupervisor = 2,

    /// <summary>Thông điện lần 2: mất kết nối/máy reset khi đang chờ quét tem NG.</summary>
    LinkLostOrReset = 3,
}
