import type { TesterTestLog, TesterTestResult } from '../../types/testerLog';

export const RESULT_LABEL: Record<TesterTestResult, string> = {
  Ok: 'OK',
  Ng: 'NG',
  Rejected: 'REJECTED',
};

export const RESULT_COLOR: Record<TesterTestResult, string> = {
  Ok: 'green',
  Ng: 'red',
  Rejected: 'orange',
};

/**
 * US-37 AC10: lý do dòng NG KHÔNG có mã tem — "TĐ1 — không in tem", "Bỏ qua quét tem — <người duyệt>", "Mất kết nối/máy reset".
 * Trả `null` khi dòng có mã tem hoặc không phải NG. Dòng NG cũ (trước US-37) ở TĐ1 chưa có `noTagReason` vẫn hiện "TĐ1 — không in tem".
 */
export function noTagReasonText(
  log: Pick<TesterTestLog, 'result' | 'tagCode' | 'noTagReason' | 'noTagApprovedByUserName' | 'testRound'>,
): string | null {
  if (log.result !== 'Ng' || log.tagCode) {
    return null;
  }

  switch (log.noTagReason) {
    case 'FirstRoundNoLabel':
      return 'TĐ1 — không in tem';
    case 'SkippedBySupervisor':
      return log.noTagApprovedByUserName ? `Bỏ qua quét tem — ${log.noTagApprovedByUserName}` : 'Bỏ qua quét tem';
    case 'LinkLostOrReset':
      return 'Mất kết nối/máy reset';
    default:
      return log.testRound === 1 ? 'TĐ1 — không in tem' : null;
  }
}
