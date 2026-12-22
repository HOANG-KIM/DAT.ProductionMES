import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { getTesterLogDeletionDetail, getTesterLogDeletions } from '../../api/testerLogsApi';
import type { TesterLogDeletionQuery } from '../../types/testerLog';

/** `GET /api/v1/tester/test-log-deletions` — lịch sử xoá log thông điện (US-44 AC15). */
export function useTesterLogDeletions(query: TesterLogDeletionQuery) {
  return useQuery({
    queryKey: ['tester-log-deletions', query],
    queryFn: () => getTesterLogDeletions(query),
    placeholderData: keepPreviousData,
  });
}

/** `GET /api/v1/tester/test-log-deletions/{id}` — chi tiết + snapshot; `enabled: false` khi chưa chọn dòng nào. */
export function useTesterLogDeletionDetail(id: number | null) {
  return useQuery({
    queryKey: ['tester-log-deletion-detail', id],
    queryFn: () => getTesterLogDeletionDetail(id as number),
    enabled: id !== null,
  });
}
