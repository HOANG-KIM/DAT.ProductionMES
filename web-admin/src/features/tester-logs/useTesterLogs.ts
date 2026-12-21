import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { deleteTesterLogs, getTesterLogDetail, getTesterLogs } from '../../api/testerLogsApi';
import type { DeleteTesterLogsRequest, TesterTestLogQuery } from '../../types/testerLog';

/** `GET /api/v1/tester/test-logs` — danh sách log thông điện (US-34 AC6). Giữ dữ liệu trang cũ khi đổi trang/bộ lọc để bảng không nháy. */
export function useTesterLogs(query: TesterTestLogQuery) {
  return useQuery({
    queryKey: ['tester-logs', query],
    queryFn: () => getTesterLogs(query),
    placeholderData: keepPreviousData,
  });
}

/** `GET /api/v1/tester/test-logs/{id}` — chi tiết 1 dòng; `enabled: false` khi chưa chọn dòng nào. */
export function useTesterLogDetail(id: number | null) {
  return useQuery({
    queryKey: ['tester-log-detail', id],
    queryFn: () => getTesterLogDetail(id as number),
    enabled: id !== null,
  });
}

/** `POST /api/v1/tester/test-logs/delete` (US-44) — xoá xong làm mới danh sách log (+ lịch sử xoá). */
export function useDeleteTesterLogs() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: DeleteTesterLogsRequest) => deleteTesterLogs(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['tester-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['tester-log-deletions'] });
    },
  });
}
