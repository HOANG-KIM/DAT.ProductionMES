import { DatePicker, Form, Modal, Select, message } from 'antd';
import type { Dayjs } from 'dayjs';
import { useState } from 'react';
import { searchLots } from '../../api/lotReportsApi';
import { exportTesterLogs, type TesterLogExportVariant } from '../../api/testerLogsApi';

interface TesterLogExportModalProps {
  open: boolean;
  /** `Internal` = "Xuất Excel nội bộ" (đủ cột); `Customer` = "Xuất file gửi khách" (bỏ Measured Nets/Defect/Reference Nets/First Seen). */
  variant: TesterLogExportVariant;
  onClose: () => void;
}

/**
 * US-36 AC1 — "Xuất Excel nội bộ" / "Xuất file gửi khách" (cùng form, khác `variant`): chọn Lot (1 hoặc nhiều, autocomplete qua `searchLots` của báo cáo Lot) và/hoặc khoảng ngày. Không
 * chọn Lot thì bắt buộc khoảng ngày. File gồm sheet `Summary` + `Test Log` + `Legend` (chỉ OK/NG), tên `CircuitTestLog_<Lot hoặc yyyyMMdd-yyyyMMdd>.xlsx` (nội bộ thêm `_Internal`).
 */
export function TesterLogExportModal({ open, variant, onClose }: TesterLogExportModalProps) {
  const [lots, setLots] = useState<string[]>([]);
  const [range, setRange] = useState<[Dayjs, Dayjs] | null>(null);
  const [options, setOptions] = useState<{ value: string }[]>([]);
  const [isExporting, setIsExporting] = useState(false);

  const handleSearch = async (text: string) => {
    if (!text.trim()) {
      setOptions([]);
      return;
    }
    try {
      const items = await searchLots(text.trim());
      setOptions(items.map((item) => ({ value: item.lot })));
    } catch {
      setOptions([]);
    }
  };

  const canExport = lots.length > 0 || range !== null;

  const handleOk = async () => {
    if (!canExport) {
      void message.warning('Chọn ít nhất 1 Lot, hoặc nhập khoảng ngày.');
      return;
    }
    setIsExporting(true);
    try {
      // Giờ local nhà máy, KHÔNG quy đổi UTC.
      const { blob, fileName } = await exportTesterLogs({
        lots,
        from: range ? range[0].startOf('day').format('YYYY-MM-DDTHH:mm:ss') : undefined,
        to: range ? range[1].endOf('day').format('YYYY-MM-DDTHH:mm:ss') : undefined,
        variant,
      });
      const url = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = fileName;
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
      void message.success('Đã xuất file log thông điện');
      onClose();
    } catch {
      void message.error('Xuất file thất bại, vui lòng thử lại');
    } finally {
      setIsExporting(false);
    }
  };

  return (
    <Modal
      title={variant === 'Customer' ? 'Xuất file gửi khách (Circuit Test LOG DATA)' : 'Xuất Excel nội bộ (Circuit Test LOG DATA — đủ cột)'}
      open={open}
      onCancel={onClose}
      onOk={handleOk}
      okText="Xuất Excel"
      cancelText="Hủy"
      confirmLoading={isExporting}
      okButtonProps={{ disabled: !canExport }}
      destroyOnClose
    >
      <Form layout="vertical">
        <Form.Item label="Lot" extra="Chọn 1 hoặc nhiều Lot (gõ để tìm). Không chọn Lot thì bắt buộc nhập khoảng ngày.">
          <Select
            mode="multiple"
            value={lots}
            onChange={setLots}
            onSearch={handleSearch}
            options={options}
            filterOption={false}
            placeholder="Gõ mã Lot"
          />
        </Form.Item>
        <Form.Item label="Khoảng ngày (tùy chọn khi đã chọn Lot)">
          <DatePicker.RangePicker value={range} onChange={(value) => setRange(value as [Dayjs, Dayjs] | null)} format="DD/MM/YYYY" />
        </Form.Item>
      </Form>
    </Modal>
  );
}
