import { httpClient } from './httpClient';
import type { PagedResult } from '../types/scanHistory';
import type {
  DeleteTesterLogsRequest,
  DeleteTesterLogsResult,
  TesterLogDeletion,
  TesterLogDeletionDetail,
  TesterLogDeletionQuery,
  TesterTestLog,
  TesterTestLogDetail,
  TesterTestLogQuery,
} from '../types/testerLog';

const BASE_PATH = '/api/v1/tester/test-logs';

/** `GET /api/v1/tester/test-logs` (US-34 AC6) — lọc + phân trang, mới nhất trước. Cần permission `TesterLog.View`. */
export async function getTesterLogs(query: TesterTestLogQuery): Promise<PagedResult<TesterTestLog>> {
  const response = await httpClient.get<PagedResult<TesterTestLog>>(BASE_PATH, { params: query });
  return response.data;
}

/** `GET /api/v1/tester/test-logs/{id}` (US-34 AC6) — chi tiết 1 dòng kèm mẫu chuẩn. */
export async function getTesterLogDetail(id: number): Promise<TesterTestLogDetail> {
  const response = await httpClient.get<TesterTestLogDetail>(`${BASE_PATH}/${id}`);
  return response.data;
}

/** Loại file (khớp enum `TesterLogExportVariant` backend): `Internal` = đủ cột, `Customer` = bỏ Measured Nets/Defect/Reference Nets/First Seen. */
export type TesterLogExportVariant = 'Internal' | 'Customer';

/** Tham số xuất file log thông điện (US-36): chọn Lot (1 hoặc nhiều) và/hoặc khoảng ngày; không chọn Lot thì bắt buộc cả `from` và `to`. */
export interface TesterLogExportQuery {
  lots: string[];
  /** Giờ local `YYYY-MM-DDTHH:mm:ss` (không có hậu tố Z). */
  from?: string;
  to?: string;
  variant: TesterLogExportVariant;
}

/**
 * `GET /api/v1/tester/test-logs/export` (US-36) — tải file .xlsx (Summary + Test Log + Legend). `lot` truyền lặp lại
 * (`lot=A&lot=B`) nên dùng `paramsSerializer` kiểu `repeat`. Trả kèm tên file do server đặt (Content-Disposition).
 */
export async function exportTesterLogs(query: TesterLogExportQuery): Promise<{ blob: Blob; fileName: string }> {
  const params = new URLSearchParams();
  query.lots.forEach((lot) => params.append('lot', lot));
  if (query.from) params.append('from', query.from);
  if (query.to) params.append('to', query.to);
  params.append('variant', query.variant);

  const response = await httpClient.get<Blob>(`${BASE_PATH}/export`, { params, responseType: 'blob' });
  const disposition = String(response.headers['content-disposition'] ?? '');
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
  return { blob: response.data, fileName: match ? decodeURIComponent(match[1]) : 'CircuitTestLog.xlsx' };
}

/** `POST /api/v1/tester/test-logs/delete` (US-44) — xoá 1/nhiều dòng log (+ Scan liên kết) kèm lý do. Cần `TesterLog.Delete`; 409 khi vi phạm thứ tự công đoạn/đã vào thùng. */
export async function deleteTesterLogs(request: DeleteTesterLogsRequest): Promise<DeleteTesterLogsResult> {
  const response = await httpClient.post<DeleteTesterLogsResult>(`${BASE_PATH}/delete`, request);
  return response.data;
}

const DELETIONS_PATH = '/api/v1/tester/test-log-deletions';

/** `GET /api/v1/tester/test-log-deletions` (US-44 AC15) — lịch sử xoá, lọc + phân trang. Cần `TesterLogDeletion.View`. */
export async function getTesterLogDeletions(query: TesterLogDeletionQuery): Promise<PagedResult<TesterLogDeletion>> {
  const response = await httpClient.get<PagedResult<TesterLogDeletion>>(DELETIONS_PATH, { params: query });
  return response.data;
}

/** `GET /api/v1/tester/test-log-deletions/{id}` (US-44 AC15) — chi tiết + snapshot. */
export async function getTesterLogDeletionDetail(id: number): Promise<TesterLogDeletionDetail> {
  const response = await httpClient.get<TesterLogDeletionDetail>(`${DELETIONS_PATH}/${id}`);
  return response.data;
}
