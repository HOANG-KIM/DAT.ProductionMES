using ProductionMES.Application.DTOs.PackingBoxes;

namespace ProductionMES.Application.Services.PackingBoxes;

/// <summary>
/// US-42: in lại tem thùng theo Model + Lot + Số thùng (trang Tổ trưởng ở <c>MainWindow</c> của trạm Đóng thùng) — gợi ý nhập,
/// tìm thùng đã đóng xong, ghi log in lại (kể cả nút "IN LẠI" nhanh ở Andon). Nội dung tem vẫn lấy qua
/// <see cref="IPackingBoxService.GetPrintSpecAsync"/>/<see cref="IPackingBoxService.GenerateLabelAsync"/> (snapshot của thùng).
/// So khớp Model/Lot không phân biệt hoa/thường, bỏ khoảng trắng 2 đầu (cùng quy tắc dãy số thùng theo (Model, Lot)),
/// không giới hạn theo Line/trạm/kế hoạch/trạng thái kế hoạch (AC3).
/// </summary>
public interface IPackingLabelReprintService
{
    /// <summary>Gợi ý ô Model: Model của các kế hoạch, chứa <paramref name="keyword"/> (nếu có), kế hoạch mới nhất trước.</summary>
    Task<IReadOnlyList<string>> GetModelSuggestionsAsync(string? keyword, CancellationToken cancellationToken = default);

    /// <summary>Gợi ý ô Lot: các Lot của <paramref name="model"/> đã có thùng đóng xong, Lot vừa đóng gần nhất trước, kèm khoảng số thùng.</summary>
    Task<IReadOnlyList<PackingReprintLotSuggestionDto>> GetLotSuggestionsAsync(string model, CancellationToken cancellationToken = default);

    /// <summary>
    /// AC3/AC4/AC5: tìm thùng đã đóng xong theo (Model, Lot, Số thùng). Không có -> <see cref="Domain.Exceptions.EntityNotFoundException"/>;
    /// thùng đang đóng dở -> <see cref="Domain.Exceptions.BusinessRuleException"/>.
    /// </summary>
    Task<PackingReprintBoxDto> FindBoxAsync(string model, string lot, int boxNo, CancellationToken cancellationToken = default);

    /// <summary>AC10: ghi log sau khi trang "In lại tem thùng" đã gửi lệnh in thành công — Tổ trưởng lấy từ token.</summary>
    Task<PackingLabelReprintResultDto> RecordLookupReprintAsync(
        CreatePackingLabelReprintRequest request, int userId, string userName, CancellationToken cancellationToken = default);

    /// <summary>AC10/AC13: ghi log cho nút "IN LẠI" nhanh ở Andon (Operator, không đăng nhập) — 1 bản, ghi theo trạm.</summary>
    Task<PackingLabelReprintResultDto> RecordQuickReprintAsync(int packingBoxId, int workStationId, CancellationToken cancellationToken = default);
}
