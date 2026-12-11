import { httpClient } from './httpClient';
import type { PagedResult } from '../types/scanHistory';
import type { TesterTestLog, TesterTestLogDetail, TesterTestLogQuery } from '../types/testerLog';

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
