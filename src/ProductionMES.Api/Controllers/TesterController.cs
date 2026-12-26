using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductionMES.Api.Authentication;
using ProductionMES.Api.Authorization;
using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Application.Services.Testers;
using ProductionMES.Domain.Enums;

namespace ProductionMES.Api.Controllers;

/// <summary>
/// Máy thông điện ESP32 theo trạm (US-11, US-14): đọc trạng thái, đổi công tắc "Đang sử dụng máy thông điện",
/// ghi event log sự kiện máy. Trộn 2 scheme theo từng action, cùng cách <c>ScansController</c>/<c>ScanNgController</c>
/// (ADR-005): đọc trạng thái/ghi event do "trạm" thực hiện (StationApiKey); đổi công tắc do "người" thực hiện
/// (Bearer Tổ trưởng + permission <c>TesterMode.Change</c>).
/// </summary>
[ApiController]
[Route("api/v1/tester")]
public class TesterController : ControllerBase
{
    private readonly ITesterStationService _testerStationService;
    private readonly ITesterLogService _testerLogService;
    private readonly ITesterGoldenService _testerGoldenService;
    private readonly ITesterLogExportService _testerLogExportService;
    private readonly ITesterLogDeletionService _testerLogDeletionService;
    private readonly IFirstArticleService _firstArticleService;

    public TesterController(ITesterStationService testerStationService, ITesterLogService testerLogService, ITesterGoldenService testerGoldenService, ITesterLogExportService testerLogExportService, ITesterLogDeletionService testerLogDeletionService, IFirstArticleService firstArticleService)
    {
        _testerStationService = testerStationService;
        _testerLogService = testerLogService;
        _testerGoldenService = testerGoldenService;
        _testerLogExportService = testerLogExportService;
        _testerLogDeletionService = testerLogDeletionService;
        _firstArticleService = firstArticleService;
    }

    /// <summary>
    /// US-11 AC10: trạm đọc trạng thái máy thông điện CỦA CHÍNH NÓ (<c>UseArduino</c> + công tắc) — WorkStationId lấy
    /// từ claim API key, không nhận từ client.
    /// </summary>
    [HttpGet("station-state")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterStationStateDto>> GetStationState(CancellationToken cancellationToken)
    {
        var workStationIdClaim = User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value;
        if (!int.TryParse(workStationIdClaim, out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _testerStationService.GetStateAsync(workStationId, cancellationToken));
    }

    /// <summary>
    /// US-14 AC12: trạm ghi event log sự kiện máy (VOID_REMOVED, LINK_LOST, SCAN_ON_NG...). WorkStationId lấy từ claim API
    /// key. Station.Wpf chỉ ghi file khi gọi lỗi và KHÔNG chặn thao tác của người vận hành.
    /// </summary>
    [HttpPost("events")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<IActionResult> RecordEvent([FromBody] RecordTesterEventRequest request, CancellationToken cancellationToken)
    {
        var workStationIdClaim = User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value;
        if (!int.TryParse(workStationIdClaim, out var workStationId))
        {
            return Unauthorized();
        }

        await _testerStationService.RecordEventAsync(workStationId, request, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// US-34 AC3: trạm đẩy mẫu chuẩn lấy từ máy (<c>#GOLDEN</c>) lên server — chỉ lưu nếu GM chưa có (idempotent). WorkStationId
    /// lấy từ claim API key.
    /// </summary>
    [HttpPost("golden")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<IActionResult> SaveGolden([FromBody] SaveTesterGoldenRequest request, CancellationToken cancellationToken)
    {
        var workStationIdClaim = User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value;
        if (!int.TryParse(workStationIdClaim, out var workStationId))
        {
            return Unauthorized();
        }

        await _testerLogService.SaveGoldenAsync(workStationId, request, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// US-34 AC1/AC2: trạm ghi 1 dòng log thông điện NG / REJECTED (idempotent theo BOOT + SEQ). Không có kế hoạch Running -> 409,
    /// không ghi (AC5). Dòng OK do server tự ghi cùng giao dịch lưu Scan (<c>POST api/v1/scans/tester</c>).
    /// </summary>
    [HttpPost("test-logs")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterTestLogDto>> RecordTestLog([FromBody] RecordTesterTestLogRequest request, CancellationToken cancellationToken)
    {
        var workStationIdClaim = User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value;
        if (!int.TryParse(workStationIdClaim, out var workStationId))
        {
            return Unauthorized();
        }

        var dto = await _testerLogService.RecordTestLogAsync(workStationId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, dto);
    }

    /// <summary>
    /// US-37 AC6: Tổ trưởng "Bỏ qua quét tem NG" ở trạm Lần 2 — BẮT BUỘC token Tổ trưởng của lần đăng nhập này (Bearer + <c>Scan.ConfirmReject</c>,
    /// cùng cơ chế duyệt US-27); người duyệt lấy từ claim. Ghi dòng NG không tem (idempotent theo BOOT + SEQ).
    /// </summary>
    [HttpPost("test-logs/ng-skip")]
    [Authorize(Policy = PermissionPolicies.ScanConfirmReject)]
    public async Task<ActionResult<TesterTestLogDto>> SkipNgTag([FromBody] RecordTesterTestLogRequest request, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        var dto = await _testerLogService.RecordNgSkippedAsync(request.WorkStationId, request, userId, userName, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, dto);
    }

    /// <summary>US-37 AC8: trạm hỏi đã có dòng log cho (BOOT, SEQ) chưa (API Key trạm; WorkStationId từ claim).</summary>
    [HttpGet("test-logs/lookup")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterTestLogLookupDto>> LookupTestLog([FromQuery] string bootId, [FromQuery] int seq, CancellationToken cancellationToken)
    {
        var workStationIdClaim = User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value;
        if (!int.TryParse(workStationIdClaim, out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _testerLogService.LookupAsync(workStationId, bootId, seq, cancellationToken));
    }

    /// <summary>
    /// US-34 AC6: tra cứu log thông điện (web-admin, <c>TesterLog.View</c>) — lọc theo Lot, Model, khoảng ngày (<c>from</c>/<c>to</c>
    /// trên thời điểm kết thúc), trạm, lần thông điện, kết quả, mã tem; phân trang theo API-Conventions mục 9, mới nhất trước.
    /// </summary>
    [HttpGet("test-logs")]
    [Authorize(Policy = PermissionPolicies.TesterLogView)]
    public async Task<ActionResult<PagedResult<TesterTestLogDto>>> GetTestLogs(
        [FromQuery] string? lot,
        [FromQuery] string? model,
        [FromQuery] int? workStationId,
        [FromQuery] int? testRound,
        [FromQuery] TesterTestResult? result,
        [FromQuery] string? tagCode,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new TesterTestLogQuery
        {
            Lot = lot,
            Model = model,
            WorkStationId = workStationId,
            TestRound = testRound,
            Result = result,
            TagCode = tagCode,
            FromUtc = from,
            ToUtc = to,
            Page = page,
            PageSize = pageSize,
        };

        return Ok(await _testerLogService.GetPagedAsync(query, cancellationToken));
    }

    /// <summary>
    /// US-36: xuất file Excel log thông điện (permission <c>TesterLog.Export</c>) — <c>lot</c> truyền lặp lại để chọn nhiều Lot;
    /// không chọn Lot thì bắt buộc <c>from</c> + <c>to</c>. Chỉ dòng OK/NG (không REJECTED). <c>variant</c> = <c>Internal</c> (mặc định,
    /// đủ cột) hoặc <c>Customer</c> (bỏ Measured Nets/Defect/Reference Nets/First Seen). Phải khai báo TRƯỚC route <c>{id:int}</c>.
    /// </summary>
    [HttpGet("test-logs/export")]
    [Authorize(Policy = PermissionPolicies.TesterLogExport)]
    public async Task<IActionResult> ExportTestLogs(
        [FromQuery] string[]? lot, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] TesterLogExportVariant variant = TesterLogExportVariant.Internal, CancellationToken cancellationToken = default)
    {
        var result = await _testerLogExportService.ExportAsync(lot ?? Array.Empty<string>(), from, to, variant, cancellationToken);
        return File(result.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.FileName);
    }

    /// <summary>
    /// US-44 AC3-AC11: xoá 1/nhiều dòng log thông điện (+ Scan liên kết) kèm lý do (<c>TesterLog.Delete</c>). Dùng POST có body vì có snapshot + lý do
    /// (API-Conventions mục 3 — DELETE chỉ cho bản ghi liên kết). Người xoá lấy từ claim. Vi phạm thứ tự công đoạn/đã vào thùng -> 409; dòng không còn -> 404.
    /// </summary>
    [HttpPost("test-logs/delete")]
    [Authorize(Policy = PermissionPolicies.TesterLogDelete)]
    public async Task<ActionResult<DeleteTesterLogsResultDto>> DeleteTestLogs([FromBody] DeleteTesterLogsRequest request, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        return Ok(await _testerLogDeletionService.DeleteAsync(request, userId, userName, cancellationToken));
    }

    /// <summary>US-44 AC15: lịch sử xoá log thông điện (<c>TesterLogDeletion.View</c>, mặc định chỉ Admin) — lọc + phân trang, mới nhất trước.</summary>
    [HttpGet("test-log-deletions")]
    [Authorize(Policy = PermissionPolicies.TesterLogDeletionView)]
    public async Task<ActionResult<PagedResult<TesterLogDeletionDto>>> GetTestLogDeletions(
        [FromQuery] string? lot,
        [FromQuery] string? model,
        [FromQuery] string? tagCode,
        [FromQuery] string? deletedBy,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new TesterLogDeletionQuery
        {
            Lot = lot,
            Model = model,
            TagCode = tagCode,
            DeletedBy = deletedBy,
            FromUtc = from,
            ToUtc = to,
            Page = page,
            PageSize = pageSize,
        };

        return Ok(await _testerLogDeletionService.GetPagedAsync(query, cancellationToken));
    }

    /// <summary>US-44 AC15: chi tiết 1 bản lưu trữ (kèm snapshot dòng log + Scan trước khi xoá).</summary>
    [HttpGet("test-log-deletions/{id:int}")]
    [Authorize(Policy = PermissionPolicies.TesterLogDeletionView)]
    public async Task<ActionResult<TesterLogDeletionDetailDto>> GetTestLogDeletion(int id, CancellationToken cancellationToken)
        => Ok(await _testerLogDeletionService.GetDetailAsync(id, cancellationToken));

    /// <summary>US-34 AC6: chi tiết 1 dòng log — kèm NETS mẫu chuẩn để so với NETS đo được.</summary>
    [HttpGet("test-logs/{id:int}")]
    [Authorize(Policy = PermissionPolicies.TesterLogView)]
    public async Task<ActionResult<TesterTestLogDetailDto>> GetTestLog(int id, CancellationToken cancellationToken)
        => Ok(await _testerLogService.GetDetailAsync(id, cancellationToken));


    /// <summary>
    /// US-35 AC2-AC4: trạm đọc xác nhận mẫu chuẩn CÒN HIỆU LỰC cho kế hoạch đang Running của chính nó (kèm Model/Revision để hiển thị
    /// banner). WorkStationId lấy từ claim API key.
    /// </summary>
    [HttpGet("golden-confirmation")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<TesterGoldenConfirmationStateDto>> GetGoldenConfirmation(CancellationToken cancellationToken)
    {
        var workStationIdClaim = User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value;
        if (!int.TryParse(workStationIdClaim, out var workStationId))
        {
            return Unauthorized();
        }

        return Ok(await _testerGoldenService.GetStateAsync(workStationId, cancellationToken));
    }

    /// <summary>
    /// US-35 AC1/AC4: Tổ trưởng xác nhận đã cài mẫu chuẩn đúng — BẮT BUỘC token Tổ trưởng của lần đăng nhập này (Bearer +
    /// <c>TesterGolden.Confirm</c>), người xác nhận lấy từ claim, không tin body.
    /// </summary>
    [HttpPost("golden-confirmations")]
    [Authorize(Policy = PermissionPolicies.TesterGoldenConfirm)]
    public async Task<ActionResult<TesterGoldenConfirmationStateDto>> ConfirmGolden([FromBody] ConfirmTesterGoldenRequest request, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        var state = await _testerGoldenService.ConfirmAsync(request.WorkStationId, request.GoldenCrc, userId, userName, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, state);
    }

    /// <summary>US-46: trạm đọc trạng thái hàng mẫu (sợi đầu tiên) của kế hoạch đang chạy. WorkStationId lấy từ claim API key.</summary>
    [HttpGet("first-article")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<FirstArticleStateDto>> GetFirstArticle(CancellationToken cancellationToken)
        => TryGetStationId(out var workStationId)
            ? Ok(await _firstArticleService.GetStateAsync(workStationId, cancellationToken))
            : Unauthorized();

    /// <summary>US-46: QC xác nhận sợi đầu tiên OK — Bearer của lần đăng nhập này + <c>FirstArticle.Confirm</c>, người xác nhận lấy từ claim.</summary>
    [HttpPost("first-article/confirm")]
    [Authorize(Policy = PermissionPolicies.FirstArticleConfirm)]
    public async Task<ActionResult<FirstArticleStateDto>> ConfirmFirstArticle([FromBody] FirstArticleActionRequest request, CancellationToken cancellationToken)
    {
        var userName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) || string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        return Ok(await _firstArticleService.ConfirmOkAsync(request.WorkStationId, request.TagCode, userId, userName, cancellationToken));
    }

    /// <summary>US-46: sợi đầu tiên NG — không cần đăng nhập, phải thông điện lại. WorkStationId lấy từ claim API key.</summary>
    [HttpPost("first-article/ng")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<FirstArticleStateDto>> MarkFirstArticleNg([FromBody] FirstArticleActionRequest request, CancellationToken cancellationToken)
        => TryGetStationId(out var workStationId)
            ? Ok(await _firstArticleService.MarkNgAsync(workStationId, request.TagCode, cancellationToken))
            : Unauthorized();

    /// <summary>US-46: đã quét đúng tem sau khi QC xác nhận — lưu hàng mẫu, không tạo Scan. WorkStationId lấy từ claim API key.</summary>
    [HttpPost("first-article/save")]
    [Authorize(AuthenticationSchemes = StationApiKeyDefaults.AuthenticationScheme)]
    public async Task<ActionResult<FirstArticleStateDto>> SaveFirstArticle([FromBody] FirstArticleActionRequest request, CancellationToken cancellationToken)
        => TryGetStationId(out var workStationId)
            ? Ok(await _firstArticleService.SaveSampleAsync(workStationId, request.TagCode, cancellationToken))
            : Unauthorized();

    private bool TryGetStationId(out int workStationId)
        => int.TryParse(User.FindFirst(StationApiKeyDefaults.WorkStationIdClaimType)?.Value, out workStationId);
    /// <summary>
    /// US-11 AC4/AC5: đổi công tắc "Đang sử dụng máy thông điện" — người duyệt lấy từ claim Bearer (không tin body).
    /// Trạm không có máy / thiếu lý do -> 409 / 400, công tắc giữ nguyên, không ghi log.
    /// </summary>
    [HttpPut("enabled")]
    [Authorize(Policy = PermissionPolicies.TesterModeChange)]
    public async Task<ActionResult<TesterStationStateDto>> SetEnabled([FromBody] SetTesterEnabledRequest request, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdClaim, out var approvedByUserId))
        {
            return Unauthorized();
        }

        var approvedByUserName = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrWhiteSpace(approvedByUserName))
        {
            return Unauthorized();
        }

        var state = await _testerStationService.SetEnabledAsync(
            request.WorkStationId, request.Enabled, request.Reason, approvedByUserId, approvedByUserName, cancellationToken);
        return Ok(state);
    }
}
