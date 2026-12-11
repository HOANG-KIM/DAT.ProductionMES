using ProductionMES.Application.DTOs.Common;
using ProductionMES.Application.DTOs.Scans;

namespace ProductionMES.Application.Services.Scans;

public interface IScanService
{
    /// <summary>
    /// Ghi nhận 1 lượt scan tem tại trạm (US-07/US-08, FR-07/FR-08). CHỈ lưu ngay bản ghi Scan khi kết quả là
    /// <see cref="Domain.Enums.ScanResult.Ok"/> (AC1) — từ US-27 (25/08/2026, đảo ngược 1 phần FR-10 cũ), các kết
    /// quả bị hệ thống TỰ ĐỘNG từ chối (DuplicateTag/PreviousStageNotPassed/WaitingReworkUnlock/...) KHÔNG còn
    /// được lưu tại đây nữa — chỉ trả về <see cref="ScanResultDto"/> để client hiển thị banner Lưu/Thoát (AC3),
    /// lưu thật sự chỉ xảy ra qua <see cref="ConfirmRejectedScanAsync"/> sau khi Tổ trưởng xác nhận (AC5/AC6).
    /// </summary>
    /// <param name="workStationId">
    /// Id trạm THẬT lấy từ danh tính đã xác thực (claim), không phải từ request body — nguồn thật duy nhất
    /// dùng để xác định Line/Stage của lượt scan (ADR-005).
    /// </param>
    /// <param name="tagCode">Mã tem được scan.</param>
    Task<ScanResultDto> CreateAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-12 AC3/AC4: kiểm tra tem theo ĐÚNG logic FR-08 của <see cref="CreateAsync"/> (cùng 1 đường code) nhưng KHÔNG ghi
    /// gì — dùng ở bước "quét QR khi App đang giữ kết quả OK của máy" trước khi gửi BIND. Trả <see cref="ScanResultDto"/>
    /// với <c>Result = Ok</c> nếu hợp lệ, hoặc kết quả bị từ chối (DuplicateTag/PreviousStageNotPassed/WaitingReworkUnlock).
    /// </summary>
    Task<ScanResultDto> CheckAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-12 AC2/AC15: lưu Scan OK gắn kết quả của máy thông điện (sau BIND_OK), idempotent theo
    /// (WorkStationId, TesterBootId, TesterSeq). Chỉ dùng cho trạm có máy (UseArduino) + công tắc BẬT.
    /// </summary>
    Task<ScanResultDto> CreateTesterScanAsync(int workStationId, CreateTesterScanRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-37 AC4: TĐ2 + NGLOCK — kiểm tra tem (FR-08) rồi lưu Scan NG + dòng log thông điện NG có mã tem trong 1 giao dịch,
    /// idempotent theo (WorkStationId, TesterBootId, TesterSeq). Chỉ trạm <c>TesterRound = Second</c>.
    /// </summary>
    Task<ScanResultDto> CreateTesterNgScanAsync(int workStationId, CreateTesterScanRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-27 AC5/AC6: xác nhận LƯU 1 lượt scan bị hệ thống tự động từ chối (đã trả về ở <see cref="CreateAsync"/>
    /// nhưng CHƯA lưu) — client gửi lại nguyên vẹn snapshot đã nhận ở Bước 1. KHÔNG chạy lại 3 bước kiểm tra
    /// FR-08/US-19 (AC6 "bản ghi phải phản ánh đúng thời điểm scan gốc") — chỉ validate
    /// <c>request.Result != Ok/Ng</c> (đã làm ở <c>ConfirmRejectedScanRequestValidator</c>, kiểm tra lại đây phòng
    /// Service bị gọi trực tiếp không qua Controller) rồi lưu kèm người xác nhận.
    /// </summary>
    /// <param name="confirmedByUserId">
    /// Id tài khoản Supervisor/Admin/Manager đã đăng nhập lại (re-auth, AC5) — LẤY TỪ CLAIM token Bearer đã xác
    /// thực ở Controller, KHÔNG nhận trực tiếp từ DTO client gửi lên, để tránh giả mạo (cùng nguyên tắc
    /// <see cref="CreateNgAsync"/>).
    /// </param>
    /// <param name="confirmedByUserName">Tên đăng nhập của <paramref name="confirmedByUserId"/> — cũng lấy từ claim, cùng lý do trên.</param>
    Task<ScanResultDto> ConfirmRejectedScanAsync(
        ConfirmRejectedScanRequest request, int confirmedByUserId, string confirmedByUserName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ghi nhận 1 lượt Scan NG (US-18 AC3/AC5, cập nhật 18/08/2026 — thay đổi yêu cầu bổ sung đăng nhập Tổ
    /// trưởng bắt buộc) — luôn ghi <c>Result = ScanResult.Ng</c> kèm <paramref name="rejectionReason"/>, KHÔNG
    /// chạy 2 bước kiểm tra chống trùng/công đoạn liền trước của <see cref="CreateAsync"/> (tem lỗi được phép
    /// quét bất kể trạng thái trước đó — xem remarks <see cref="ScanService"/>). Tem bị khóa ở công đoạn kế tiếp
    /// là hệ quả tự nhiên của việc KHÔNG có bản ghi <c>Ok</c> tại công đoạn này, không cần xử lý riêng.
    /// </summary>
    /// <param name="workStationId">
    /// Id trạm — KHÁC <see cref="CreateAsync"/>: endpoint Scan NG (`POST api/v1/scans/ng`) không còn dùng scheme
    /// StationApiKey (đổi sang Bearer Tổ trưởng, ADR-005 mục 2), nên giá trị này lấy từ request body do
    /// Station.Wpf tự khai (trạm nào gửi request thì trạm đó chịu trách nhiệm khai đúng, xem
    /// `Documents/BACKLOG-user-story.md` mục US-18).
    /// </param>
    /// <param name="tagCode">Mã tem sản phẩm lỗi.</param>
    /// <param name="rejectionReason">Lý do lỗi (free text, bắt buộc — validate ở FluentValidation lẫn Service).</param>
    /// <param name="confirmedByUserId">
    /// Id tài khoản Tổ trưởng/Admin/Manager đã đăng nhập lại (re-auth, AC2a) ngay trước khi kích hoạt Chế độ
    /// Scan NG — LẤY TỪ CLAIM token Bearer đã xác thực ở Controller (<c>ClaimTypes.NameIdentifier</c>), KHÔNG
    /// nhận trực tiếp từ DTO client gửi lên, để tránh giả mạo.
    /// </param>
    /// <param name="confirmedByUserName">Tên đăng nhập của <paramref name="confirmedByUserId"/> — cũng lấy từ claim, cùng lý do trên.</param>
    Task<ScanResultDto> CreateNgAsync(
        int workStationId, string tagCode, string rejectionReason, int confirmedByUserId, string confirmedByUserName, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-18 AC4: danh sách lý do lỗi đã từng nhập cho đúng công đoạn <paramref name="stageId"/> (phục vụ gợi ý
    /// autocomplete khi nhập lý do lỗi mới) — không trùng lặp, sắp theo lần dùng gần nhất trước (lý do mới nhập
    /// gần đây nhiều khả năng liên quan tới vấn đề chất lượng đang xảy ra hơn lý do cũ).
    /// </summary>
    Task<IReadOnlyList<string>> GetNgReasonSuggestionsAsync(int stageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tra cứu lịch sử scan (US-10 AC2/AC3) — theo mã tem, hoặc theo trạm/Line/khoảng thời gian, có thể kết hợp
    /// nhiều điều kiện cùng lúc (AND). Kết quả luôn sắp theo <c>ScannedAtUtc</c> tăng dần (AC2 "sắp xếp theo thời
    /// gian") và phân trang theo `Documents/API-Conventions.md` mục 9.
    /// </summary>
    Task<PagedResult<ScanHistoryItemDto>> GetHistoryAsync(ScanHistoryQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-23 (FR-23, xuất Excel Sheet 2 "Chi tiết lượt scan") — TOÀN BỘ lượt scan (mọi <see cref="Domain.Enums.ScanResult"/>,
    /// không giới hạn Line/Công đoạn cụ thể) của đúng 1 <paramref name="lot"/>, lọc theo khoảng thời gian tùy
    /// chọn — KHÔNG phân trang (khác <see cref="GetHistoryAsync"/> dùng cho UI), vì export phải lấy TẤT CẢ bản
    /// ghi khớp bộ lọc. Kết quả sắp theo <c>ScannedAtUtc</c> tăng dần, cùng quy tắc AC2.
    /// </summary>
    Task<IReadOnlyList<ScanHistoryItemDto>> GetAllHistoryForLotAsync(
        string lot, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default);
}
