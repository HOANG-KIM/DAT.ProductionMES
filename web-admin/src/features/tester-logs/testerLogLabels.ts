import type { TesterTestResult } from '../../types/testerLog';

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
