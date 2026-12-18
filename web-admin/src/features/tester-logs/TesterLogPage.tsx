import { Button, DatePicker, Form, Input, InputNumber, Select, Space, Table, Tag, Typography } from 'antd';
import type { ColumnsType, TablePaginationConfig } from 'antd/es/table';
import dayjs from 'dayjs';
import type { Dayjs } from 'dayjs';
import { useState } from 'react';
import { useDocumentTitle } from '../../hooks/useDocumentTitle';
import type { TesterLogExportVariant } from '../../api/testerLogsApi';
import type { TesterTestLog, TesterTestLogQuery, TesterTestResult } from '../../types/testerLog';
import { useAuthStore } from '../../store/authStore';
import { TesterLogDetailDrawer } from './TesterLogDetailDrawer';
import { TesterLogExportModal } from './TesterLogExportModal';
import { noTagReasonText, RESULT_COLOR, RESULT_LABEL } from './testerLogLabels';
import { useTesterLogs } from './useTesterLogs';

const DATE_FORMAT = 'DD/MM/YYYY HH:mm:ss';
const DEFAULT_PAGE_SIZE = 20;

interface FilterValues {
  lot?: string;
  model?: string;
  workStationId?: number;
  testRound?: number;
  result?: TesterTestResult;
  tagCode?: string;
  range?: [Dayjs, Dayjs];
}

/**
 * US-34 AC6 — trang "Log thông điện" (permission `TesterLog.View`): mỗi dòng = 1 kết quả máy thông điện (OK/NG/REJECTED).
 * Lọc theo Lot, Model, khoảng ngày, trạm, lần thông điện, kết quả, mã tem; phân trang theo API-Conventions mục 9. Bấm 1 dòng để
 * xem chi tiết (NETS mẫu chuẩn và đo được đặt cạnh nhau, danh sách lỗi).
 */
export function TesterLogPage() {
  useDocumentTitle('Log thông điện');

  const [form] = Form.useForm<FilterValues>();
  const [filters, setFilters] = useState<TesterTestLogQuery>({});
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [exportVariant, setExportVariant] = useState<TesterLogExportVariant | null>(null);
  const canExport = useAuthStore((state) => state.hasPermission('TesterLog.Export'));

  const logsQuery = useTesterLogs({ ...filters, page, pageSize });

  const handleSearch = (values: FilterValues) => {
    // Giờ local nhà máy, KHÔNG quy đổi UTC (không dùng toISOString) — khớp quy ước thời gian của hệ thống.
    setFilters({
      lot: values.lot?.trim() || undefined,
      model: values.model?.trim() || undefined,
      workStationId: values.workStationId ?? undefined,
      testRound: values.testRound ?? undefined,
      result: values.result,
      tagCode: values.tagCode?.trim() || undefined,
      from: values.range ? values.range[0].startOf('day').format('YYYY-MM-DDTHH:mm:ss') : undefined,
      to: values.range ? values.range[1].endOf('day').format('YYYY-MM-DDTHH:mm:ss') : undefined,
    });
    setPage(1);
  };

  const handleReset = () => {
    form.resetFields();
    setFilters({});
    setPage(1);
  };

  const columns: ColumnsType<TesterTestLog> = [
    { title: 'Kết thúc', dataIndex: 'endedAtUtc', width: 160, render: (value: string) => dayjs(value).format(DATE_FORMAT) },
    { title: 'Trạm', dataIndex: 'workStationName', width: 140 },
    { title: 'Lần', dataIndex: 'testRound', width: 60, align: 'center' },
    { title: 'Model', dataIndex: 'model', width: 140 },
    { title: 'Lot', dataIndex: 'lot', width: 120 },
    { title: 'Rev', dataIndex: 'revision', width: 70, render: (value: string | null) => value ?? '—' },
    { title: 'Mã tem', dataIndex: 'tagCode', width: 200, render: (value: string | null) => value ?? '—' },
    {
      title: 'Kết quả',
      dataIndex: 'result',
      width: 110,
      render: (value: TesterTestResult) => <Tag color={RESULT_COLOR[value]}>{RESULT_LABEL[value]}</Tag>,
    },
    {
      title: 'Lỗi / Lý do',
      key: 'detail',
      render: (_, record) => {
        const noTag = noTagReasonText(record);
        const parts = [record.defectText ?? record.rejectReason, noTag].filter((part): part is string => Boolean(part));
        return parts.length > 0 ? parts.join(' · ') : '—';
      },
    },
  ];

  const handleTableChange = (pagination: TablePaginationConfig) => {
    setPage(pagination.current ?? 1);
    setPageSize(pagination.pageSize ?? DEFAULT_PAGE_SIZE);
  };

  return (
    <div>
      <Typography.Title level={3} style={{ marginTop: 0, marginBottom: 16 }}>
        Log thông điện
      </Typography.Title>

      <Form form={form} layout="inline" onFinish={handleSearch} style={{ rowGap: 12, marginBottom: 16 }}>
        <Form.Item name="lot" label="Lot">
          <Input allowClear style={{ width: 140 }} />
        </Form.Item>
        <Form.Item name="model" label="Model">
          <Input allowClear style={{ width: 160 }} />
        </Form.Item>
        <Form.Item name="range" label="Ngày">
          <DatePicker.RangePicker format="DD/MM/YYYY" />
        </Form.Item>
        <Form.Item name="workStationId" label="Id trạm">
          <InputNumber min={1} style={{ width: 100 }} />
        </Form.Item>
        <Form.Item name="testRound" label="Lần thông điện">
          <Select allowClear style={{ width: 90 }} options={[{ value: 1, label: '1' }, { value: 2, label: '2' }]} />
        </Form.Item>
        <Form.Item name="result" label="Kết quả">
          <Select
            allowClear
            style={{ width: 130 }}
            options={(['Ok', 'Ng', 'Rejected'] as TesterTestResult[]).map((value) => ({ value, label: RESULT_LABEL[value] }))}
          />
        </Form.Item>
        <Form.Item name="tagCode" label="Mã tem">
          <Input allowClear style={{ width: 220 }} />
        </Form.Item>
        <Form.Item>
          <Space>
            <Button type="primary" htmlType="submit">
              Tìm
            </Button>
            <Button onClick={handleReset}>Xóa lọc</Button>
            {canExport && <Button onClick={() => setExportVariant('Internal')}>Xuất Excel nội bộ</Button>}
            {canExport && <Button onClick={() => setExportVariant('Customer')}>Xuất file gửi khách</Button>}
          </Space>
        </Form.Item>
      </Form>

      <Table<TesterTestLog>
        rowKey="id"
        size="small"
        columns={columns}
        dataSource={logsQuery.data?.items ?? []}
        loading={logsQuery.isLoading || logsQuery.isFetching}
        onChange={handleTableChange}
        pagination={{
          current: page,
          pageSize,
          total: logsQuery.data?.totalCount ?? 0,
          showSizeChanger: true,
          showTotal: (total) => `${total} dòng`,
        }}
        onRow={(record) => ({ onClick: () => setSelectedId(record.id), style: { cursor: 'pointer' } })}
        locale={{ emptyText: logsQuery.isError ? 'Không tải được log thông điện.' : 'Không có dữ liệu.' }}
        scroll={{ x: 1100 }}
      />

      <TesterLogExportModal
        open={exportVariant !== null}
        variant={exportVariant ?? 'Customer'}
        onClose={() => setExportVariant(null)}
      />
      <TesterLogDetailDrawer logId={selectedId} onClose={() => setSelectedId(null)} />
    </div>
  );
}
