using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductionMES.Api.Authorization;
using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Application.Services.QrLabels;

namespace ProductionMES.Api.Controllers;

/// <summary>
/// Màn hình "Cấu hình tem QR" (US-29/AC7/AC8): hằng số chung, Mã Line, Số hiệu thiết bị và thư viện template tem
/// thông điện. Xem: Admin + Supervisor (Supervisor chọn template khi áp dụng kế hoạch); sửa/upload: chỉ Admin
/// (permission động <c>QrLabelConfig.*</c>, ADR-004).
/// </summary>
[ApiController]
[Route("api/v1/qr-label-config")]
public class QrLabelConfigController : ControllerBase
{
    private const long MaxTemplateFileSizeBytes = 5 * 1024 * 1024;

    private readonly IQrLabelConfigService _service;

    public QrLabelConfigController(IQrLabelConfigService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigView)]
    public async Task<ActionResult<QrLabelConfigDto>> Get(CancellationToken cancellationToken)
        => Ok(await _service.GetConfigAsync(cancellationToken));

    [HttpPut]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigUpdate)]
    public async Task<ActionResult<QrLabelConfigDto>> Update([FromBody] UpdateQrLabelConfigRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateConfigAsync(request, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));

    /// <summary>Danh sách template. Mặc định chỉ template đang dùng; <c>includeInactive=true</c> cho màn quản lý.</summary>
    [HttpGet("templates")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigView)]
    public async Task<ActionResult<IReadOnlyList<TesterLabelTemplateDto>>> GetTemplates([FromQuery] bool includeInactive, CancellationToken cancellationToken)
        => Ok(await _service.GetTemplatesAsync(includeInactive, cancellationToken));

    /// <summary>Tạo template mới: multipart <c>name</c> + <c>file</c> (.xlsx).</summary>
    [HttpPost("templates")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigUpdate)]
    [RequestSizeLimit(MaxTemplateFileSizeBytes)]
    public async Task<ActionResult<UploadTesterLabelTemplateResultDto>> CreateTemplate([FromForm] string name, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Chưa chọn file template (.xlsx)." });
        }

        await using var stream = file.OpenReadStream();
        var result = await _service.CreateTemplateAsync(name, stream, file.FileName, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken);
        return Ok(result);
    }

    [HttpPut("templates/{id:int}")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigUpdate)]
    public async Task<ActionResult<TesterLabelTemplateDto>> UpdateTemplate(int id, [FromBody] UpdateTesterLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateTemplateAsync(id, request, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));

    /// <summary>Thay file của template đã có (multipart <c>file</c>).</summary>
    [HttpPost("templates/{id:int}/file")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigUpdate)]
    [RequestSizeLimit(MaxTemplateFileSizeBytes)]
    public async Task<ActionResult<UploadTesterLabelTemplateResultDto>> ReplaceTemplateFile(int id, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Chưa chọn file template (.xlsx)." });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await _service.ReplaceTemplateFileAsync(id, stream, file.FileName, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));
    }

    /// <summary>US-31/AC2: tạo template loại Thiết kế (khổ tem + bố cục 3 thông số).</summary>
    [HttpPost("templates/designed")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigDesign)]
    public async Task<ActionResult<TesterLabelTemplateDto>> CreateDesignedTemplate([FromBody] SaveDesignedTesterLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.CreateDesignedTemplateAsync(request, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));

    /// <summary>US-31/AC2/AC3: sửa (kể cả ngừng dùng) template Thiết kế — ghi lịch sử trước/sau.</summary>
    [HttpPut("templates/{id:int}/designed")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigDesign)]
    public async Task<ActionResult<TesterLabelTemplateDto>> UpdateDesignedTemplate(int id, [FromBody] SaveDesignedTesterLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateDesignedTemplateAsync(id, request, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));

    [HttpPost("templates/{id:int}/duplicate")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigDesign)]
    public async Task<ActionResult<TesterLabelTemplateDto>> DuplicateDesignedTemplate(int id, [FromBody] DuplicateTesterLabelTemplateRequest request, CancellationToken cancellationToken)
        => Ok(await _service.DuplicateDesignedTemplateAsync(id, request.Name, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));

    /// <summary>US-31/AC3: lịch sử sửa của template.</summary>
    [HttpGet("templates/{id:int}/revisions")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigView)]
    public async Task<ActionResult<IReadOnlyList<TesterLabelTemplateRevisionDto>>> GetTemplateRevisions(int id, CancellationToken cancellationToken)
        => Ok(await _service.GetTemplateRevisionsAsync(id, cancellationToken));

    /// <summary>US-31/AC6: web-admin sửa chỉnh lệch in tem của trạm (cùng permission với Station.Wpf: <c>TesterLabel.Calibrate</c>).</summary>
    [HttpPut("stations/{workStationId:int}/calibration")]
    [Authorize(Policy = PermissionPolicies.TesterLabelCalibrate)]
    public async Task<ActionResult<TesterLabelCalibrationDto>> UpdateStationCalibration(int workStationId, [FromBody] UpdateTesterLabelCalibrationRequest request, CancellationToken cancellationToken)
        => Ok(await _service.UpdateStationCalibrationAsync(workStationId, request, User.FindFirst(ClaimTypes.Name)?.Value, cancellationToken));

    [HttpGet("templates/{id:int}/file")]
    [Authorize(Policy = PermissionPolicies.QrLabelConfigView)]
    public async Task<IActionResult> DownloadTemplate(int id, CancellationToken cancellationToken)
    {
        var (content, fileName) = await _service.DownloadTemplateAsync(id, cancellationToken);
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}
