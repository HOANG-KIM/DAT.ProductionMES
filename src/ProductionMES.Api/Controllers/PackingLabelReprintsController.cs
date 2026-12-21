using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductionMES.Api.Authorization;
using ProductionMES.Application.DTOs.PackingBoxes;
using ProductionMES.Application.Services.PackingBoxes;

namespace ProductionMES.Api.Controllers;

/// <summary>
/// US-42: trang "In lại tem thùng" của Tổ trưởng tại trạm Đóng thùng (Station.Wpf <c>MainWindow</c>) — gợi ý Model/Lot, tìm thùng theo
/// Model + Lot + Số thùng, ghi log sau khi in lại thành công. Bearer Tổ trưởng + permission <c>PackingLabel.Reprint</c> (ADR-004/ADR-005);
/// nội dung tem trạm vẫn lấy qua <c>api/v1/packing-boxes/{id}/print-spec</c> (StationApiKey, snapshot của thùng).
/// </summary>
[ApiController]
[Route("api/v1/packing-label-reprints")]
[Authorize(Policy = PermissionPolicies.PackingLabelReprint)]
public class PackingLabelReprintsController : ControllerBase
{
    private readonly IPackingLabelReprintService _service;

    public PackingLabelReprintsController(IPackingLabelReprintService service)
    {
        _service = service;
    }

    /// <summary>Gợi ý ô Model (kế hoạch mới nhất trước).</summary>
    [HttpGet("model-suggestions")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetModelSuggestions([FromQuery] string? keyword, CancellationToken cancellationToken)
        => Ok(await _service.GetModelSuggestionsAsync(keyword, cancellationToken));

    /// <summary>Gợi ý ô Lot của 1 Model (chỉ Lot đã có thùng đóng xong), kèm khoảng số thùng.</summary>
    [HttpGet("lot-suggestions")]
    public async Task<ActionResult<IReadOnlyList<PackingReprintLotSuggestionDto>>> GetLotSuggestions([FromQuery] string model, CancellationToken cancellationToken)
        => Ok(await _service.GetLotSuggestionsAsync(model, cancellationToken));

    /// <summary>AC3/AC4/AC5: tìm thùng đã đóng xong — 404 không có, 409 thùng đang đóng dở.</summary>
    [HttpGet("box")]
    public async Task<ActionResult<PackingReprintBoxDto>> FindBox(
        [FromQuery] string model, [FromQuery] string lot, [FromQuery] int boxNo, CancellationToken cancellationToken)
        => Ok(await _service.FindBoxAsync(model, lot, boxNo, cancellationToken));

    /// <summary>AC10: ghi log sau khi trạm đã gửi lệnh in lại thành công. Người thực hiện lấy từ claim JWT, không tin request body.</summary>
    [HttpPost]
    public async Task<ActionResult<PackingLabelReprintResultDto>> Create([FromBody] CreatePackingLabelReprintRequest request, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (!int.TryParse(userIdClaim, out var userId) || string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        var result = await _service.RecordLookupReprintAsync(request, userId, userName, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
