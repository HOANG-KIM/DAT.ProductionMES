namespace ProductionMES.Domain.Enums;

/// <summary>
/// Resource quản lý bởi permission động (ADR-004). KHÔNG có <c>User</c> — API quản lý User
/// (<c>UsersController</c>) thuộc nhóm break-glass, giữ hardcode <c>[Authorize(Roles = "Admin")]</c>,
/// không đi qua hệ thống permission động này.
/// </summary>
public enum PermissionResource
{
    Line = 0,
    Stage = 1,
    WorkStation = 2,
    ProductionPlan = 3,
    ProductionPlanStage = 4,

    /// <summary>Khung giờ nghỉ theo Line (US-01a) — cùng nhóm quản trị danh mục với Line, chỉ Admin thao tác.</summary>
    BreakWindow = 5,

    /// <summary>
    /// Quản lý API Key theo trạm (US-04a, ADR-005) — chỉ Admin thao tác (cấp/xem/thu hồi/cấp lại). Không liên
    /// quan tới permission dùng để xác thực <c>AuthenticationScheme "StationApiKey"</c> chính API key đó (đó là
    /// cơ chế xác thực riêng, không đi qua permission động — xem ADR-005 dòng 28).
    /// </summary>
    StationApiKey = 6,

    /// <summary>
    /// <c>View</c>: tra cứu lịch sử scan (US-10 AC2/AC3) — Tổ trưởng (Supervisor)/Admin/Ban quản lý (Manager)
    /// thao tác, KHÔNG dùng scheme <c>StationApiKey</c> (khác endpoint ghi scan <c>ScansController.Create</c> —
    /// xem ADR-005). <c>ConfirmNg</c> (US-18, thay đổi 18/08/2026): xác nhận Scan NG tại trạm, cũng dùng scheme
    /// Bearer mặc định (KHÔNG dùng <c>StationApiKey</c>) — yêu cầu đăng nhập lại (re-auth) mỗi lần. <c>ReworkUnlock</c>
    /// (US-19): "Mở khóa rework" cho tem bị NG — Bearer mặc định, chỉ Tổ trưởng/Admin (KHÔNG cấp Manager, khác
    /// <c>ConfirmNg</c>/<c>View</c> — xem AC6 US-19). <c>ConfirmReject</c> (US-27, 25/08/2026): xác nhận lưu 1 lượt
    /// scan bị hệ thống TỰ ĐỘNG từ chối (DuplicateTag/PreviousStageNotPassed/WaitingReworkUnlock/...) — Bearer mặc
    /// định, cấp cho Supervisor/Admin/Manager (cùng phạm vi <c>ConfirmNg</c>), thay thế hoàn toàn
    /// <see cref="PermissionAction.ConfirmDuplicate"/> của <see cref="PackingBox"/> cũ (US-25 AC8).
    /// </summary>
    Scan = 7,

    /// <summary>
    /// Báo cáo tổng hợp theo Line/công đoạn (US-21, FR-21) — hiện chỉ dùng <c>View</c>. Tách riêng khỏi
    /// <see cref="Scan"/> dù cùng đọc dữ liệu Scan bên trong, vì đây là góc nhìn tổng hợp (Ban quản lý/Văn phòng)
    /// khác với tra cứu chi tiết lịch sử theo tem — cho phép Admin cấp/thu hồi 2 quyền độc lập nhau qua UI phân
    /// quyền (ADR-004) sau này nếu cần.
    /// </summary>
    Report = 8,

    /// <summary>
    /// Cấu hình Quy cách đóng gói theo Model (US-24/FR-24, công đoạn Đóng thùng) — dùng <c>View</c>/<c>Create</c>/
    /// <c>Update</c> (không có <c>Delete</c>/<c>Deactivate</c> — chưa có AC nào yêu cầu xoá/vô hiệu hóa cấu hình).
    /// Quản lý được từ CẢ web-admin (Admin) lẫn Station.Wpf (Tổ trưởng nâng quyền tại trạm) — cấp cho cả 2 role
    /// (AC6), khác các resource danh mục khác trước đây chỉ Admin.
    /// </summary>
    PackingModelConfig = 9,

    /// <summary>
    /// Thao tác trên thùng tại công đoạn "Đóng thùng" (US-25/FR-25) CẦN đăng nhập Supervisor (tái sử dụng cơ chế
    /// re-auth mỗi lần của US-18): <c>Update</c> — sửa số thùng hiện tại (AC7). Đọc trạng thái thùng hiện tại
    /// (GetState) và nhập số thùng bắt đầu (AC5) KHÔNG đi qua permission này — dùng scheme <c>StationApiKey</c>
    /// như luồng scan chuẩn (Operator không đăng nhập cá nhân, xem <see cref="Scan"/>).
    /// <c>ConfirmDuplicate</c> (US-25 AC8, xác nhận đã biết tình huống tem trùng) đã bị SUPERSEDED bởi
    /// <c>Scan.ConfirmReject</c> (US-27 AC12, 25/08/2026) — không còn Controller/Policy nào cấp/dùng action này
    /// cho resource này nữa (giữ nguyên <see cref="PermissionAction.ConfirmDuplicate"/> trong enum chỉ để tương
    /// thích dữ liệu Permission cũ).
    /// </summary>
    PackingBox = 10,

    /// <summary>
    /// US-11: <c>Change</c> — bật/tắt công tắc "Đang sử dụng máy thông điện" tại trạm (Bearer Tổ trưởng, đăng nhập
    /// nâng quyền mỗi lần). Seed cho Supervisor/Admin/Manager.
    /// </summary>
    TesterMode = 11,

    /// <summary>
    /// US-12 AC11: <c>Discard</c> — Hủy kết quả thông điện OK đang chờ (gửi DISCARD xuống máy). Seed cho
    /// Supervisor/Admin/Manager.
    /// </summary>
    TesterResult = 12,

    /// <summary>
    /// US-29: tem QR tại trạm thông điện — <c>Reprint</c> (in lại, mọi lần), <c>Cancel</c> (hủy tem chờ dán),
    /// <c>ManualPrint</c> (duyệt in tay ở Bypass). Seed cho Supervisor/Admin/Manager.
    /// </summary>
    TesterLabel = 13,

    /// <summary>
    /// US-29 AC7/AC8: cấu hình tem QR (hằng số, Mã Line, Số hiệu thiết bị) + thư viện template tem. <c>View</c> cho
    /// Admin/Supervisor (Supervisor chọn template khi áp dụng kế hoạch), <c>Update</c> chỉ Admin.
    /// </summary>
    QrLabelConfig = 14,

    /// <summary>US-34 AC6: xem log thông điện (web-admin trang "Log thông điện") — Admin/Manager/Supervisor.</summary>
    TesterLog = 15,

    /// <summary>US-35: xác nhận mẫu chuẩn trên máy thông điện khi áp dụng kế hoạch (<c>Confirm</c>) — Supervisor/Admin/Manager.</summary>
    TesterGolden = 16,

    /// <summary>US-38 AC5: <c>Design</c> — tạo/sửa/nhân bản/ngừng dùng mẫu tem đóng thùng Thiết kế. Admin + Tổ trưởng (cấp 1 lần khi tạo permission).</summary>
    PackingLabelTemplate = 17,

    /// <summary>US-38 AC7: <c>Calibrate</c> — chỉnh lệch in tem đóng thùng theo trạm. Admin + Tổ trưởng (cấp 1 lần khi tạo permission).</summary>
    PackingLabel = 18,

    /// <summary>US-44 AC15: <c>View</c> — mục menu riêng "Lịch sử xoá log thông điện" (chỉ đọc). Mặc định chỉ Admin.</summary>
    TesterLogDeletion = 19,

    /// <summary>US-46: <c>Confirm</c> — QC xác nhận sợi đầu tiên của kế hoạch ở Thông điện 1. Mặc định Admin/Supervisor/Manager.</summary>
    FirstArticle = 20,
}
