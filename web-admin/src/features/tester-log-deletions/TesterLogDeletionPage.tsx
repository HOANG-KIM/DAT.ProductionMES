import { Button, DatePicker, Descriptions, Drawer, Form, Input, Space, Spin, Table, Tag, Typography } from 'antd';
import type { ColumnsType, TablePaginationConfig } from 'antd/es/table';
import dayjs from 'dayjs';
import type { Dayjs } from 'dayjs';
import { useState } from 'react';
import { useDocumentTitle } from '../../hooks/useDocumentTitle';
import type { TesterLogDeletion, TesterLogDeletionQuery, TesterTestResult } from '../../types/testerLog';
import { RESULT_COLOR, RESULT_LABEL } from '../tester-logs/testerLogLabels';
import { useTesterLogDeletionDetail, useTesterLogDeletions } from './useTesterLogDeletions';

const DATE_FORMAT = 'DD/MM/YYYY HH:mm:ss';
const DEFAULT_PAGE_SIZE = 20;

interface FilterValues {
  lot?: string;
  model?: string;
  tagCode?: string;
  deletedBy?: string;
  range?: [Dayjs, Dayjs];
}

/** Hiển thị snapshot JSON đẹp (nếu parse được) trong khối đọc-chỉ. */
function SnapshotBlock({ title, json }: { title: string; json: string | null | undefined }) {
  let text = '';
  if (json) {
    try {
      text = JSON.stringify(JSON.parse(json), null, 2);
    } catch {
      text = json;
    }
  }
  return (
    <div style={{ marginTop: 16 }}>
      <Typography.Text strong>{title}</Typography.Text>
      <pre style={{ marginTop: 8, maxHeight: 320, overflow: 'auto', background: '#fafafa', padding: 8, fontSize: 12 }}>
        {json ? text : '(không có — dòng này không có Scan liên kết)'}
      </pre>
    </div>
  );
}

/**
 * US-44 AC15 — mục riêng "Lịch sử xoá log thông điện" (permission `TesterLogDeletion.View`, mặc định chỉ Admin). Trang CHỈ ĐỌC: lọc theo Lot, Model,
 * mã tem, người xoá, khoảng ngày; xem snapshot chi tiết của dòng đã xoá. Không có thao tác khôi phục (AC13).
 */
export function TesterLogDeletionPage() {
  useDocumentTitle('Lịch sử xoá log thông điện');

  const [form] = Form.useForm<FilterValues>();
  const [filters, setFilters] = useState<TesterLogDeletionQuery>({});
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE);
  const [selectedId, setSelectedId] = useState<number | null>(null);

  const query = useTesterLogDeletions({ ...filters, page, pageSize });
  const detailQuery = useTesterLogDeletionDetail(selectedId);
  const detail = detailQuery.data;

  const handleSearch = (values: FilterValues) => {
    // Giờ local nhà máy, KHÔNG quy đổi UTC.
    setFilters({
      lot: values.lot?.trim() || undefined,
      model: values.model?.trim() || undefined,
      tagCode: values.tagCode?.trim() || undefined,
      deletedBy: values.deletedBy?.trim() || undefined,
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

  const columns: ColumnsType<TesterLogDeletion> = [
    { title: 'Thời điểm xoá', dataIndex: 'deletedAtUtc', width: 160, render: (value: string) => dayjs(value).format(DATE_FORMAT) },
    { title: 'Người xoá', dataIndex: 'deletedByUserName', width: 130 },
    { title: 'Lý do', dataIndex: 'reason', width: 220 },
    {
      title: 'Kết quả',
      dataIndex: 'result',
      width: 100,
      render: (value: TesterTestResult) => <Tag color={RESULT_COLOR[value]}>{RESULT_LABEL[value]}</Tag>,
    },
    { title: 'Công đoạn', dataIndex: 'stageName', width: 130 },
    { title: 'Line / Trạm', key: 'station', width: 150, render: (_, record) => `Line ${record.lineId} / ${record.workStationName}` },
    { title: 'Mã tem', dataIndex: 'tagCode', width: 200, render: (value: string | null) => value ?? '—' },
    { title: 'Model', dataIndex: 'model', width: 130 },
    { title: 'Lot', dataIndex: 'lot', width: 110 },
  ];

  const handleTableChange = (pagination: TablePaginationConfig) => {
    setPage(pagination.current ?? 1);
    setPageSize(pagination.pageSize ?? DEFAULT_PAGE_SIZE);
  };

  return (
    <div>
      <Typography.Title level={3} style={{ marginTop: 0, marginBottom: 16 }}>
        Lịch sử xoá log thông điện
      </Typography.Title>

      <Form form={form} layout="inline" onFinish={handleSearch} style={{ rowGap: 12, marginBottom: 16 }}>
        <Form.Item name="lot" label="Lot">
          <Input allowClear style={{ width: 140 }} />
        </Form.Item>
        <Form.Item name="model" label="Model">
          <Input allowClear style={{ width: 160 }} />
        </Form.Item>
        <Form.Item name="tagCode" label="Mã tem">
          <Input allowClear style={{ width: 220 }} />
        </Form.Item>
        <Form.Item name="deletedBy" label="Người xoá">
          <Input allowClear style={{ width: 150 }} />
        </Form.Item>
        <Form.Item name="range" label="Ngày xoá">
          <DatePicker.RangePicker format="DD/MM/YYYY" />
        </Form.Item>
        <Form.Item>
          <Space>
            <Button type="primary" htmlType="submit">
              Tìm
            </Button>
            <Button onClick={handleReset}>Xóa lọc</Button>
          </Space>
        </Form.Item>
      </Form>

      <Table<TesterLogDeletion>
        rowKey="id"
        size="small"
        columns={columns}
        dataSource={query.data?.items ?? []}
        loading={query.isLoading || query.isFetching}
        onChange={handleTableChange}
        pagination={{
          current: page,
          pageSize,
          total: query.data?.totalCount ?? 0,
          showSizeChanger: true,
          showTotal: (total) => `${total} dòng`,
        }}
        onRow={(record) => ({ onClick: () => setSelectedId(record.id), style: { cursor: 'pointer' } })}
        locale={{ emptyText: query.isError ? 'Không tải được lịch sử xoá.' : 'Không có dữ liệu.' }}
        scroll={{ x: 1300 }}
      />

      <Drawer title="Chi tiết bản lưu trữ" width={640} open={selectedId !== null} onClose={() => setSelectedId(null)} destroyOnClose>
        {detailQuery.isLoading && <Spin />}
        {detail && (
          <>
            <Descriptions size="small" column={1} bordered>
              <Descriptions.Item label="Thời điểm xoá">{dayjs(detail.deletedAtUtc).format(DATE_FORMAT)}</Descriptions.Item>
              <Descriptions.Item label="Người xoá">{detail.deletedByUserName}</Descriptions.Item>
              <Descriptions.Item label="Lý do">{detail.reason}</Descriptions.Item>
              <Descriptions.Item label="Mã lần xoá">{detail.batchId}</Descriptions.Item>
              <Descriptions.Item label="Kết quả">
                <Tag color={RESULT_COLOR[detail.result]}>{RESULT_LABEL[detail.result]}</Tag>
              </Descriptions.Item>
              <Descriptions.Item label="Công đoạn / Trạm">
                {detail.stageName} / {detail.workStationName} (lần {detail.testRound})
              </Descriptions.Item>
              <Descriptions.Item label="Mã tem">{detail.tagCode ?? '—'}</Descriptions.Item>
              <Descriptions.Item label="Model / Lot">
                {detail.model} / {detail.lot}
              </Descriptions.Item>
              <Descriptions.Item label="Tem phát hành đã hủy">{detail.generatedTagCancelled ? 'Có' : 'Không'}</Descriptions.Item>
            </Descriptions>
            <SnapshotBlock title="Snapshot dòng log thông điện" json={detail.logSnapshotJson} />
            <SnapshotBlock title="Snapshot Scan" json={detail.scanSnapshotJson} />
          </>
        )}
      </Drawer>
    </div>
  );
}
