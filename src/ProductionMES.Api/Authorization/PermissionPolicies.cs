namespace ProductionMES.Api.Authorization;

/// <summary>
/// Hằng số tên policy dạng <c>"{Resource}.{Action}"</c> (ADR-004) — tránh magic string rải rác ở Controller,
/// và tránh gõ sai tên không khớp giữa policy đăng ký ở <c>Program.cs</c> và attribute
/// <c>[Authorize(Policy = ...)]</c> dùng ở Controller. Khớp chính xác catalog seed ở <c>DbSeeder.SeedPermissionsAsync</c>
/// (tổng 34 permission: Line/Stage/WorkStation 4 action x 3 resource = 12, ProductionPlan 3, ProductionPlanStage 7
/// (US-05a bổ sung Apply/Pause/Close, thay cho Activate/Deactivate cấp cả kế hoạch trước đây), BreakWindow 4,
/// StationApiKey 4, Scan 4 (View — US-10, tra cứu lịch sử scan; ConfirmNg — US-18, thay đổi 18/08/2026, xác nhận Scan NG;
/// ReworkUnlock — US-19, mở khóa rework; ConfirmReject — US-27, 25/08/2026, xác nhận lưu scan bị từ chối tự động),
/// Report 1 (View — US-21, báo cáo tổng hợp theo Line/công đoạn) — chưa tính PackingModelConfig/PackingBox (US-24/25)).
/// </summary>
public static class PermissionPolicies
{
    public const string LineView = "Line.View";
    public const string LineCreate = "Line.Create";
    public const string LineUpdate = "Line.Update";
    public const string LineDeactivate = "Line.Deactivate";

    public const string BreakWindowView = "BreakWindow.View";
    public const string BreakWindowCreate = "BreakWindow.Create";
    public const string BreakWindowUpdate = "BreakWindow.Update";
    public const string BreakWindowDelete = "BreakWindow.Delete";

    // US-04a: View = GetCurrent (AC2), Create = Issue (AC1), Update = Reissue (AC4), Deactivate = Revoke (AC3).
    public const string StationApiKeyView = "StationApiKey.View";
    public const string StationApiKeyCreate = "StationApiKey.Create";
    public const string StationApiKeyUpdate = "StationApiKey.Update";
    public const string StationApiKeyDeactivate = "StationApiKey.Deactivate";

    public const string StageView = "Stage.View";
    public const string StageCreate = "Stage.Create";
    public const string StageUpdate = "Stage.Update";
    public const string StageDeactivate = "Stage.Deactivate";

    public const string WorkStationView = "WorkStation.View";
    public const string WorkStationCreate = "WorkStation.Create";
    public const string WorkStationUpdate = "WorkStation.Update";
    public const string WorkStationDeactivate = "WorkStation.Deactivate";

    public const string ProductionPlanView = "ProductionPlan.View";
    public const string ProductionPlanCreate = "ProductionPlan.Create";
    public const string ProductionPlanUpdate = "ProductionPlan.Update";

    public const string ProductionPlanStageView = "ProductionPlanStage.View";
    public const string ProductionPlanStageCreate = "ProductionPlanStage.Create";
    public const string ProductionPlanStageUpdate = "ProductionPlanStage.Update";
    public const string ProductionPlanStageDelete = "ProductionPlanStage.Delete";

    // US-05a: vòng đời trạng thái theo cặp (Kế hoạch, Công đoạn) — Apply = Áp dụng (AC1), Pause = Tạm dừng (AC3),
    // Close = Đóng kế hoạch (AC6).
    public const string ProductionPlanStageApply = "ProductionPlanStage.Apply";
    public const string ProductionPlanStagePause = "ProductionPlanStage.Pause";
    public const string ProductionPlanStageClose = "ProductionPlanStage.Close";

    // US-10 AC2/AC3: tra cứu lịch sử scan — Supervisor/Admin/Manager (KHÔNG dùng scheme StationApiKey).
    public const string ScanView = "Scan.View";

    // US-18 (thay đổi yêu cầu 18/08/2026): xác nhận Scan NG tại trạm — Supervisor/Admin/Manager, yêu cầu đăng
    // nhập lại (re-auth) mỗi lần kích hoạt Chế độ Scan NG (KHÔNG dùng scheme StationApiKey).
    public const string ScanConfirmNg = "Scan.ConfirmNg";

    // US-19 AC2/AC6: "Mở khóa rework" cho tem bị NG — chỉ Supervisor/Admin (KHÔNG cấp Manager, khác ScanConfirmNg).
    public const string ScanReworkUnlock = "Scan.ReworkUnlock";

    // US-27 AC5/AC6 (25/08/2026): xác nhận lưu 1 lượt scan bị hệ thống TỰ ĐỘNG từ chối — Supervisor/Admin/Manager
    // (cùng phạm vi ScanConfirmNg), thay thế hoàn toàn PackingBoxConfirmDuplicate cũ (US-25 AC8, xem AC12).
    public const string ScanConfirmReject = "Scan.ConfirmReject";

    // US-21: báo cáo tổng hợp ACTUAL/PLAN/BALANCE theo Line/công đoạn — Supervisor/Admin/Manager, cùng đối tượng với ScanView.
    public const string ReportView = "Report.View";

    // US-24: cấu hình Quy cách đóng gói theo Model — Admin (web-admin) + Supervisor (Station.Wpf nâng quyền), AC6.
    public const string PackingModelConfigView = "PackingModelConfig.View";
    public const string PackingModelConfigCreate = "PackingModelConfig.Create";
    public const string PackingModelConfigUpdate = "PackingModelConfig.Update";

    // US-25 AC7: thao tác Supervisor tại "Đóng thùng" — Admin + Supervisor (KHÔNG Manager, cùng phạm vi ScanReworkUnlock).
    // PackingBoxConfirmDuplicate (AC8) đã bị XÓA — SUPERSEDED bởi ScanConfirmReject (US-27 AC12, 25/08/2026).
    public const string PackingBoxUpdate = "PackingBox.Update";

    // US-11: đổi công tắc "Đang sử dụng máy thông điện" tại trạm — Supervisor/Admin/Manager.
    public const string TesterModeChange = "TesterMode.Change";

    // US-12 AC11: Hủy kết quả thông điện đang chờ (DISCARD) — Supervisor/Admin/Manager. Policy này chưa gắn endpoint
    // nào (quyền được Station.Wpf kiểm tra qua danh sách Permissions của phiên đăng nhập nâng quyền), khai báo để
    // đồng bộ catalog seed.
    public const string TesterResultDiscard = "TesterResult.Discard";

    // US-29: tem QR trạm thông điện — in lại (AC13, mọi lần), hủy tem chờ dán (AC16), duyệt in tay ở Bypass (AC17):
    // Supervisor/Admin/Manager. Cấu hình tem QR + template (AC7/AC8): xem Admin/Supervisor, sửa chỉ Admin.
    public const string TesterLabelReprint = "TesterLabel.Reprint";
    public const string TesterLabelCancel = "TesterLabel.Cancel";
    public const string TesterLabelManualPrint = "TesterLabel.ManualPrint";
    public const string QrLabelConfigView = "QrLabelConfig.View";
    public const string QrLabelConfigUpdate = "QrLabelConfig.Update";

    // US-31: thiết kế bố cục tem (AC3) và chỉnh lệch in tem theo trạm (AC6) — mặc định Admin + Supervisor.
    public const string QrLabelConfigDesign = "QrLabelConfig.Design";
    public const string TesterLabelCalibrate = "TesterLabel.Calibrate";

    /// <summary>US-38: thiết kế mẫu tem đóng thùng (tạo/sửa/nhân bản/ngừng dùng).</summary>
    public const string PackingLabelTemplateDesign = "PackingLabelTemplate.Design";

    /// <summary>US-38: chỉnh lệch in tem đóng thùng theo trạm.</summary>
    public const string PackingLabelCalibrate = "PackingLabel.Calibrate";

    /// <summary>US-42: in lại tem thùng theo Model + Lot + Số thùng (Tổ trưởng tại trạm Đóng thùng).</summary>
    public const string PackingLabelReprint = "PackingLabel.Reprint";

    // US-34 AC6: xem log thông điện (web-admin) — Admin/Manager/Supervisor.
    public const string TesterLogView = "TesterLog.View";

    // US-36: xuất Excel log thông điện gửi khách — Admin/Manager/Supervisor.
    public const string TesterLogExport = "TesterLog.Export";

    // US-44: xoá dòng log thông điện (+Scan) có lý do — mặc định chỉ Admin.
    public const string TesterLogDelete = "TesterLog.Delete";

    // US-44 AC15: xem lịch sử xoá log thông điện — mặc định chỉ Admin.
    public const string TesterLogDeletionView = "TesterLogDeletion.View";

    // US-35: xác nhận mẫu chuẩn khi áp dụng kế hoạch — Supervisor/Admin/Manager.
    public const string TesterGoldenConfirm = "TesterGolden.Confirm";

    // US-46: QC xác nhận sợi đầu tiên của kế hoạch — Supervisor/Admin/Manager.
    public const string FirstArticleConfirm = "FirstArticle.Confirm";
}
