using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductionMES.Api.Authentication;
using ProductionMES.Api.Authorization;
using ProductionMES.Application.DTOs.QrLabels;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Services.Testers;

namespace ProductionMES.Api.Controllers;

/// <summary>
/// Tem QR tại trạm thông điện (US-29/FR-29). Trộn 2 scheme theo từng action (ADR-005): thao tác do "trạm" thực hiện
/// (cấp tem, lấy tem chờ dán, tải file in, ghi nhận in) dùng StationApiKey — WorkStationId lấy từ claim;
/// thao tác cần "người" duyệt (in lại, hủy tem, in tay ở Bypass) dùng Bearer Tổ trưởng + permission động
/// <c>TesterLabel.*</c> (ADR-004), người duyệt lấy từ claim JWT.
/// </summary>
[ApiController]
[Route("api/v1/tester/labels")]
public class TesterLabelsController : ControllerBase
{
    private readonly ITesterLabelService _service;

    public TesterLabelsController(ITesterLabelService service)
    {
        _service = service;
    }

    /// <summary>AC10/AC14: máy báo OK -> cấp tem Chờ dán mới, hoặc gắn tem Chờ dán hiện có sang kết quả mới (<c>isReused</c>). Idempotent theo (BootId, Seq).</summary>
    [HttpPost]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterLabelDto>> Issue([FromBody] IssueTesterLabelRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _service.IssueAsync(workStationId, request, cancellationToken));
    }

    /// <summary>AC15: tem Chờ dán hiện tại của trạm. 204 nếu không có.</summary>
    [HttpGet("pending")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterLabelDto>> GetPending(CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        var pending = await _service.GetPendingAsync(workStationId, cancellationToken);
        return pending is null ? NoContent() : Ok(pending);
    }

    /// <summary>File .xlsx tem đã merge (Model bỏ dấu <c>-</c> + QR) để trạm in bằng Excel/LibreOffice (cơ chế US-28).</summary>
    [HttpGet("{id:int}/file")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<IActionResult> GetFile(int id, CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        var (content, fileName) = await _service.RenderAsync(workStationId, id, cancellationToken);
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    /// <summary>US-31/AC4: loại template + (loại Thiết kế) khổ tem, bố cục, chữ/QR, chỉnh lệch trạm để trạm tự vẽ và in. Loại Excel dùng <c>{id}/file</c>.</summary>
    [HttpGet("{id:int}/print-spec")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterLabelPrintSpecDto>> GetPrintSpec(int id, CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _service.GetPrintSpecAsync(workStationId, id, cancellationToken));
    }

    /// <summary>US-31/AC6: dữ liệu "In thử" (mẫu) — không cấp số, không tạo bản ghi tem.</summary>
    [HttpGet("test-print-spec")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterLabelPrintSpecDto>> GetTestPrintSpec(CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _service.GetTestPrintSpecAsync(workStationId, cancellationToken));
    }

    /// <summary>US-31/AC6: chỉnh lệch in tem hiện tại của trạm (StationApiKey).</summary>
    [HttpGet("calibration")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterLabelCalibrationDto>> GetCalibration([FromServices] ProductionMES.Application.Services.QrLabels.IQrLabelConfigService configService, CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await configService.GetStationCalibrationAsync(workStationId, cancellationToken));
    }

    /// <summary>US-31/AC6: Tổ trưởng đổi chỉnh lệch của trạm tại Station.Wpf — Bearer + <c>TesterLabel.Calibrate</c>.</summary>
    [HttpPut("calibration")]
    [Authorize(Policy = PermissionPolicies.TesterLabelCalibrate)]
    public async Task<ActionResult<TesterLabelCalibrationDto>> UpdateCalibration(
        [FromBody] StationCalibrationRequest request,
        [FromServices] ProductionMES.Application.Services.QrLabels.IQrLabelConfigService configService,
        CancellationToken cancellationToken)
    {
        var changedBy = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(changedBy))
        {
            return Unauthorized();
        }

        return Ok(await configService.UpdateStationCalibrationAsync(
            request.WorkStationId,
            new ProductionMES.Application.DTOs.QrLabels.UpdateTesterLabelCalibrationRequest { OffsetXMm = request.OffsetXMm, OffsetYMm = request.OffsetYMm, Rotate180 = request.Rotate180 },
            changedBy,
            cancellationToken));
    }

    /// <summary>Trạm báo đã in lần đầu thành công (PrintCount 0 -> 1). Idempotent.</summary>
    [HttpPost("{id:int}/printed")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterLabelDto>> RegisterPrinted(int id, CancellationToken cancellationToken)
    {
        if (!TryGetStationId(out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _service.RegisterPrintedAsync(workStationId, id, cancellationToken));
    }

    /// <summary>AC13: in lại (mọi lần, đổi 06/11/2026) — Bearer Tổ trưởng + <c>TesterLabel.Reprint</c>.</summary>
    [HttpPost("{id:int}/reprint-approved")]
    [Authorize(Policy = PermissionPolicies.TesterLabelReprint)]
    public async Task<ActionResult<TesterLabelDto>> ReprintApproved(int id, [FromBody] TesterLabelApprovalRequest request, CancellationToken cancellationToken)
    {
        var approvedBy = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(approvedBy))
        {
            return Unauthorized();
        }

        return Ok(await _service.ReprintAsync(request.WorkStationId, id, approvedBy, cancellationToken));
    }

    /// <summary>US-45/AC3: tìm tem Đã xác nhận theo mã QR (query vì mã chứa dấu <c>/</c>) — Bearer Tổ trưởng + <c>TesterLabel.Reprint</c>, trạm nào cũng gọi được.</summary>
    [HttpGet("confirmed")]
    [Authorize(Policy = PermissionPolicies.TesterLabelReprint)]
    public async Task<ActionResult<ConfirmedLabelDto>> FindConfirmed([FromQuery] int workStationId, [FromQuery] string tagCode, CancellationToken cancellationToken)
        => Ok(await _service.FindConfirmedAsync(workStationId, tagCode, cancellationToken));

    /// <summary>US-45/AC10: file .xlsx của tem Đã xác nhận (template loại Excel).</summary>
    [HttpGet("confirmed/{id:int}/file")]
    [Authorize(Policy = PermissionPolicies.TesterLabelReprint)]
    public async Task<IActionResult> DownloadConfirmedFile(int id, CancellationToken cancellationToken)
    {
        var (content, fileName) = await _service.RenderConfirmedAsync(id, cancellationToken);
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    /// <summary>US-45/AC13: ghi nhận đã in lại tem Đã xác nhận. Người in lấy từ claim JWT.</summary>
    [HttpPost("confirmed/{id:int}/reprints")]
    [Authorize(Policy = PermissionPolicies.TesterLabelReprint)]
    public async Task<ActionResult<TesterLabelDto>> RecordConfirmedReprint(int id, [FromBody] RecordConfirmedReprintRequest request, CancellationToken cancellationToken)
    {
        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        return Ok(await _service.RecordConfirmedReprintAsync(request.WorkStationId, id, request.Reason, userName, cancellationToken));
    }

    /// <summary>US-45/AC12: ghi nhận đã kiểm tra tem mới (quét khớp mã + chữ rõ).</summary>
    [HttpPost("confirmed/{id:int}/verifications")]
    [Authorize(Policy = PermissionPolicies.TesterLabelReprint)]
    public async Task<IActionResult> VerifyConfirmedReprint(int id, [FromBody] VerifyConfirmedReprintRequest request, CancellationToken cancellationToken)
    {
        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        await _service.VerifyConfirmedReprintAsync(request.WorkStationId, id, request.ScannedTagCode, request.TextConfirmed, userName, cancellationToken);
        return NoContent();
    }

    /// <summary>AC16: hủy tem Chờ dán (kèm lý do) — Bearer Tổ trưởng + <c>TesterLabel.Cancel</c>.</summary>
    [HttpPost("{id:int}/cancel")]
    [Authorize(Policy = PermissionPolicies.TesterLabelCancel)]
    public async Task<ActionResult<TesterLabelDto>> Cancel(int id, [FromBody] CancelTesterLabelRequest request, CancellationToken cancellationToken)
    {
        var cancelledBy = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(cancelledBy))
        {
            return Unauthorized();
        }

        return Ok(await _service.CancelAsync(request.WorkStationId, id, request.Reason, cancelledBy, cancellationToken));
    }

    /// <summary>AC17: in tay ở Bypass, Tổ trưởng duyệt TỪNG tem — Bearer + <c>TesterLabel.ManualPrint</c>.</summary>
    [HttpPost("manual")]
    [Authorize(Policy = PermissionPolicies.TesterLabelManualPrint)]
    public async Task<ActionResult<TesterLabelDto>> IssueManual([FromBody] TesterLabelApprovalRequest request, CancellationToken cancellationToken)
    {
        var approvedBy = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(approvedBy))
        {
            return Unauthorized();
        }

        return Ok(await _service.IssueManualAsync(request.WorkStationId, approvedBy, cancellationToken));
    }

    private bool TryGetStationId(out int workStationId)
        => int.TryParse(User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value, out workStationId);
}
