import { Alert, Descriptions, Input, Modal, Typography } from 'antd';
import type { AxiosError } from 'axios';
import { useMemo, useState } from 'react';
import type { TesterTestLog } from '../../types/testerLog';
import { useDeleteTesterLogs } from './useTesterLogs';

const MAX_REASON_LENGTH = 200;

interface TesterLogDeleteModalProps {
  /** Các dòng sẽ bị xoá; rỗng = đóng. */
  logs: TesterTestLog[];
  onClose: () => void;
  /** Gọi khi xoá thành công. */
  onDeleted: (deletedCount: number) => void;
  /** Gọi khi server trả 403 (quyền bị thu hồi giữa phiên) — trang ẩn chức năng xoá. */
  onForbidden: () => void;
}

function errorText(error: unknown): string {
  const e = error as AxiosError<{ title?: string; detail?: string }>;
  const status = e.response?.status;
  if (status === 403) return 'Bạn không còn quyền xoá.';
  if (status === 404) return e.response?.data?.detail ?? 'Dòng log không còn tồn tại, hãy tải lại danh sách.';
  return e.response?.data?.detail ?? e.response?.data?.title ?? 'Xoá thất bại, vui lòng thử lại.';
}

/**
 * US-44 AC5/AC6 — hộp xác nhận xoá dòng log thông điện: hiện số dòng, số tem, số Scan sẽ bị xoá và Lot/Model bị ảnh hưởng; lý do bắt buộc
 * (nhập tự do, tối đa 200 ký tự, không có danh sách chọn nhanh). Lỗi 409 (tem đã qua công đoạn sau / đã vào thùng) hiện nguyên văn từ server.
 */
export function TesterLogDeleteModal({ logs, onClose, onDeleted, onForbidden }: TesterLogDeleteModalProps) {
  const [reason, setReason] = useState('');
  const [reasonError, setReasonError] = useState<string | null>(null);
  const [serverError, setServerError] = useState<string | null>(null);
  const deleteMutation = useDeleteTesterLogs();

  const summary = useMemo(() => {
    const tags = new Set(logs.filter((l) => l.tagCode).map((l) => l.tagCode as string));
    const scans = new Set(logs.filter((l) => l.scanId !== null).map((l) => l.scanId as number));
    const lots = Array.from(new Set(logs.map((l) => l.lot))).join(', ');
    const models = Array.from(new Set(logs.map((l) => l.model))).join(', ');
    return { tagCount: tags.size, scanCount: scans.size, lots, models };
  }, [logs]);

  const handleClose = () => {
    setReason('');
    setReasonError(null);
    setServerError(null);
    onClose();
  };

  const handleOk = async () => {
    const trimmed = reason.trim();
    if (!trimmed) {
      setReasonError('Vui lòng nhập lý do xoá.');
      return;
    }
    setReasonError(null);
    setServerError(null);
    try {
      const result = await deleteMutation.mutateAsync({ ids: logs.map((l) => l.id), reason: trimmed });
      setReason('');
      onDeleted(result.deletedLogCount);
    } catch (error) {
      const status = (error as AxiosError).response?.status;
      setServerError(errorText(error));
      if (status === 403) onForbidden();
    }
  };

  return (
    <Modal
      title="Xoá log thông điện"
      open={logs.length > 0}
      onCancel={handleClose}
      onOk={handleOk}
      okText="Xoá"
      okButtonProps={{ danger: true }}
      cancelText="Hủy"
      confirmLoading={deleteMutation.isPending}
      destroyOnClose
    >
      <Typography.Paragraph>
        Dòng đã xoá không còn tính vào số lượng / Excel của Lot, chỉ còn lưu vết ở mục &quot;Lịch sử xoá log thông điện&quot;. Không thể khôi phục.
      </Typography.Paragraph>
      <Descriptions size="small" column={1} bordered style={{ marginBottom: 12 }}>
        <Descriptions.Item label="Số dòng log">{logs.length}</Descriptions.Item>
        <Descriptions.Item label="Số tem">{summary.tagCount}</Descriptions.Item>
        <Descriptions.Item label="Số Scan sẽ bị xoá">{summary.scanCount}</Descriptions.Item>
        <Descriptions.Item label="Lot">{summary.lots || '—'}</Descriptions.Item>
        <Descriptions.Item label="Model">{summary.models || '—'}</Descriptions.Item>
      </Descriptions>
      <Typography.Text strong>Lý do xoá (bắt buộc)</Typography.Text>
      <Input.TextArea
        value={reason}
        onChange={(event) => setReason(event.target.value)}
        maxLength={MAX_REASON_LENGTH}
        showCount
        rows={3}
        status={reasonError ? 'error' : undefined}
        placeholder="Vd: tem in lệch, đã bỏ"
        style={{ marginTop: 4 }}
      />
      {reasonError && <Typography.Text type="danger">{reasonError}</Typography.Text>}
      {serverError && <Alert type="error" showIcon message={serverError} style={{ marginTop: 12 }} />}
    </Modal>
  );
}
