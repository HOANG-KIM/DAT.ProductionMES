/**
 * Type khớp DTO log thông điện backend (`ProductionMES.Application/DTOs/Testers/TesterLogDtos.cs`, US-34 AC6).
 * Mọi mốc thời gian `...AtUtc` là giờ local nhà máy, KHÔNG quy đổi UTC (xem API-Conventions.md mục 10).
 */

/** Khớp enum `TesterTestResult` (serialize dạng chuỗi). */
export type TesterTestResult = 'Ok' | 'Ng' | 'Rejected';

/** Khớp enum `TesterNoTagReason` (US-37) — lý do dòng NG không có mã tem. */
export type TesterNoTagReason = 'FirstRoundNoLabel' | 'SkippedBySupervisor' | 'LinkLostOrReset';

/** Khớp `TesterTestLogDto`. */
export interface TesterTestLog {
  id: number;
  workStationId: number;
  workStationName: string;
  stageId: number;
  lineId: number;
  /** Lần thông điện 1/2 (US-33). */
  testRound: number;
  productionPlanId: number;
  customer: string;
  model: string;
  lot: string;
  revision: string | null;
  operatorNames: string;
  tagCode: string | null;
  result: TesterTestResult;
  /** Lý do — chỉ có khi `result` = 'Rejected'. */
  rejectReason: string | null;
  /** US-37 AC10: lý do NG không có mã tem; `null` với OK/REJECTED/NG có tem/NG cũ ở TĐ2. */
  noTagReason: TesterNoTagReason | null;
  /** US-37 AC6: người duyệt "Bỏ qua quét tem". */
  noTagApprovedByUserName: string | null;
  goldenCrc: string;
  /** NETS đo được; `null` = firmware cũ không gửi (US-34 AC7). */
  nets: string | null;
  /** Chuỗi lỗi HỞ/CHẬP App tính; `null` khi OK/không tính được. */
  defectText: string | null;
  firmwareVersion: string | null;
  testerBootId: string;
  testerSeq: number;
  startedAtUtc: string;
  endedAtUtc: string;
  scanId: number | null;
  /** US-46: hàng mẫu (sợi đầu tiên của kế hoạch) — không tính số lượng, không xoá được. */
  isSample: boolean;
}

/** Khớp `TesterTestLogDetailDto` — kèm mẫu chuẩn để đặt cạnh NETS đo được. */
export interface TesterTestLogDetail extends TesterTestLog {
  /** NETS của mẫu chuẩn theo GM; `null` nếu server chưa có mẫu của GM đó. */
  goldenNets: string | null;
  goldenPins: number | null;
  /** US-46: QC đã xác nhận hàng mẫu; `null` nếu không phải hàng mẫu. */
  qcConfirmedByUserName: string | null;
  qcConfirmedAtUtc: string | null;
}

/** Khớp query string `GET /api/v1/tester/test-logs`. */
export interface TesterTestLogQuery {
  lot?: string;
  model?: string;
  workStationId?: number;
  testRound?: number;
  result?: TesterTestResult;
  tagCode?: string;
  /** Giờ local `YYYY-MM-DDTHH:mm:ss` (không có hậu tố Z). */
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

/** Khớp `DeleteTesterLogsRequest` (US-44) — `POST /api/v1/tester/test-logs/delete`. */
export interface DeleteTesterLogsRequest {
  ids: number[];
  /** Bắt buộc, tối đa 200 ký tự. */
  reason: string;
}

/** Khớp `DeleteTesterLogsResultDto` (US-44). */
export interface DeleteTesterLogsResult {
  batchId: string;
  deletedLogCount: number;
  deletedTagCount: number;
  deletedScanCount: number;
  cancelledGeneratedTagCount: number;
}

/** Khớp `TesterLogDeletionDto` (US-44 AC15) — 1 dòng lịch sử xoá. */
export interface TesterLogDeletion {
  id: number;
  batchId: string;
  testerTestLogId: number;
  deletedAtUtc: string;
  deletedByUserId: number;
  deletedByUserName: string;
  reason: string;
  result: TesterTestResult;
  stageId: number;
  stageName: string;
  lineId: number;
  workStationId: number;
  workStationName: string;
  testRound: number;
  tagCode: string | null;
  model: string;
  lot: string;
  scanId: number | null;
  generatedTagCancelled: boolean;
}

/** Khớp `TesterLogDeletionDetailDto` — kèm snapshot JSON (chuỗi) của dòng log và Scan trước khi xoá. */
export interface TesterLogDeletionDetail extends TesterLogDeletion {
  logSnapshotJson: string;
  scanSnapshotJson: string | null;
}

/** Khớp query string `GET /api/v1/tester/test-log-deletions`. */
export interface TesterLogDeletionQuery {
  lot?: string;
  model?: string;
  tagCode?: string;
  deletedBy?: string;
  /** Giờ local `YYYY-MM-DDTHH:mm:ss` (không có hậu tố Z). */
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}
