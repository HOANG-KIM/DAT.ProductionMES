using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductionMES.Api.Authorization;
using ProductionMES.Application.DTOs.PackingLabelTemplates;
using ProductionMES.Application.Services.PackingLabelTemplates;

namespace ProductionMES.Api.Controllers;

/// <summary>
/// Thư viện mẫu tem đóng thùng Thiết kế (US-38/AC2–AC5) và lệch in tem thùng theo trạm (AC7). Xem: ai xem được Quy cách đóng gói
/// (cần chọn mẫu cho Model); tạo/sửa/nhân bản/ngừng dùng: <c>PackingLabelTemplate.Design</c>; chỉnh lệch: <c>PackingLabel.Calibrate</c>.
/// </summary>
[ApiController]
[Route("api/v1/packing-label-templates")]
public class PackingLabelTemplatesController : ControllerBase
{
    private readonly IPackingLabelTemplateService _service;

    public PackingLabelTemplatesController(IPackingLabelTemplateService service)
    {
        _service = service;
    }

    /// <summary>Danh sách mẫu. Mặc định chỉ mẫu đang dùng; <c>includeInactive=true</c> cho màn quản lý.</summary>
    [HttpGet]
    [Authorize(Policy = PermissionPolicies.PackingModelConfigView)]
    public async Task<ActionResult<IReadOnlyList<PackingLabelTemplateDto>>> GetAll([FromQuery] bool includeInactive, CancellationToken cancellationToken)
        => Ok(await _service.GetAllAsync(includeInactive, cancellationToken));

    [HttpGet("{id:int}")]
    [Authorize(Policy = PermissionPolicies.PackingModelConfigView)]
    public async Task<ActionResult<PackingLabelTemplateDto>> GetById(int id, CancellationToken cancellationToken)
        => Ok(await _service.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Policy = PermissionPolicies.PackingLabelTemplateDesign)]
    public async Task<ActionResult<PackingLabelTemplateDto>> Create([FromBody] SavePackingLabelTemplateRequest request, CancellationToken cancellationToken)
    {
        var created = await _service.CreateAsync(request, UserName, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = PermissionPolicies.PackingLabelTemplateDesign)]
    public async Task<ActionResult<PackingLabelTemplateDto>> Update(int id, [FromBody] SavePackingLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateAsync(id, request, UserName, cancellationToken));

    [HttpPost("{id:int}/duplicate")]
    [Authorize(Policy = PermissionPolicies.PackingLabelTemplateDesign)]
    public async Task<ActionResult<PackingLabelTemplateDto>> Duplicate(int id, [FromBody] DuplicatePackingLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.DuplicateAsync(id, request.Name, UserName, cancellationToken));

    /// <summary>AC2: ngừng dùng ngay, chuyển Model đang dùng sang mẫu thay thế trong cùng thao tác.</summary>
    [HttpPost("{id:int}/deactivate")]
    [Authorize(Policy = PermissionPolicies.PackingLabelTemplateDesign)]
    public async Task<ActionResult<PackingLabelTemplateDto>> Deactivate(int id, [FromBody] DeactivatePackingLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.DeactivateAsync(id, request.ReplacementTemplateId, UserName, cancellationToken));

    [HttpGet("{id:int}/revisions")]
    [Authorize(Policy = PermissionPolicies.PackingModelConfigView)]
    public async Task<ActionResult<IReadOnlyList<PackingLabelTemplateRevisionDto>>> GetRevisions(int id, CancellationToken cancellationToken)
        => Ok(await _service.GetRevisionsAsync(id, cancellationToken));

    /// <summary>AC7: lệch in của mọi trạm Đóng thùng.</summary>
    [HttpGet("calibrations")]
    [Authorize(Policy = PermissionPolicies.PackingModelConfigView)]
    public async Task<ActionResult<IReadOnlyList<PackingLabelCalibrationDto>>> GetCalibrations(CancellationToken cancellationToken)
        => Ok(await _service.GetCalibrationsAsync(cancellationToken));

    /// <summary>AC7: web-admin sửa lệch in của 1 trạm.</summary>
    [HttpPut("calibrations/{workStationId:int}")]
    [Authorize(Policy = PermissionPolicies.PackingLabelCalibrate)]
    public async Task<ActionResult<PackingLabelCalibrationDto>> UpdateCalibration(
        int workStationId, [FromBody] UpdatePackingLabelCalibrationRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateStationCalibrationAsync(workStationId, request, UserName, cancellationToken));

    /// <summary>AC7: Tổ trưởng lưu lệch tại Station.Wpf (Bearer phiên Tổ trưởng; WorkStationId theo cấu hình trạm).</summary>
    [HttpPut("station-calibration")]
    [Authorize(Policy = PermissionPolicies.PackingLabelCalibrate)]
    public async Task<ActionResult<PackingLabelCalibrationDto>> UpdateStationCalibration(
        [FromBody] StationPackingLabelCalibrationRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(UserName))
        {
            return Unauthorized();
        }

        return Ok(await _service.UpdateStationCalibrationAsync(request.WorkStationId, request, UserName, cancellationToken));
    }

    private string? UserName => User.FindFirst(ClaimTypes.Name)?.Value;
}
