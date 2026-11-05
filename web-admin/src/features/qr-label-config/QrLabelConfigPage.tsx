import { zodResolver } from '@hookform/resolvers/zod';
import { UploadOutlined } from '@ant-design/icons';
import { Alert, Button, Form, Input, InputNumber, message, Modal, Switch, Table, Tabs, Tag, Typography, Upload } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import type { AxiosError } from 'axios';
import { useEffect, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import {
  useCreateQrLabelTemplate,
  useDownloadQrLabelTemplate,
  useQrLabelConfig,
  useQrLabelTemplates,
  useReplaceQrLabelTemplateFile,
  useUpdateQrLabelConfig,
  useUpdateQrLabelTemplate,
} from './useQrLabelConfig';
import { useDocumentTitle } from '../../hooks/useDocumentTitle';
import { useAuthStore } from '../../store/authStore';
import type { QrLabelSettings, TesterLabelTemplate } from '../../types/qrLabelConfig';

/** Đối chiếu `UpdateQrLabelConfigRequestValidator` (backend): chỉ chữ/số, tối đa 20 ký tự. */
const code = (label: string) =>
  z.string().min(1, `${label} không được để trống`).max(20, `${label} tối đa 20 ký tự`).regex(/^[A-Za-z0-9]+$/, `${label} chỉ gồm chữ và số`);

const settingsSchema = z.object({
  industryCode: code('Mã ngành hàng'),
  supplierCode: code('Mã nhà cung cấp'),
  classificationCode: code('Mã phân loại'),
  productionPlaceCode: code('Nơi sản xuất'),
  itemCount: code('Số hạng mục'),
  inspectionItemCode: code('Mã hạng mục kiểm tra'),
  measuredValue: code('Giá trị đo'),
  upperLimit: code('Giới hạn trên'),
  lowerLimit: code('Giới hạn dưới'),
  reworkHistory: code('Lịch sử rework'),
  yearCodeBaseYear: z.number().int().min(2000, 'Năm từ 2000').max(2100, 'Năm đến 2100'),
});

const FIELD_LABELS: Array<[keyof QrLabelSettings, string]> = [
  ['industryCode', 'Mã ngành hàng (vd LQ)'],
  ['supplierCode', 'Mã nhà cung cấp (vd SK86)'],
  ['classificationCode', 'Mã phân loại (vd QR)'],
  ['productionPlaceCode', 'Nơi sản xuất (vd IN)'],
  ['itemCount', 'Số hạng mục kiểm tra (vd 01)'],
  ['inspectionItemCode', 'Mã hạng mục kiểm tra (vd A165)'],
  ['measuredValue', 'Giá trị đo cố định (vd 00001)'],
  ['upperLimit', 'Giới hạn trên (vd 00005)'],
  ['lowerLimit', 'Giới hạn dưới (vd 00001)'],
  ['reworkHistory', 'Lịch sử rework (vd 0000000000)'],
];

const apiError = (error: unknown, fallback: string) => {
  const e = error as AxiosError<{ title?: string; detail?: string }>;
  return e.response?.data?.detail ?? e.response?.data?.title ?? fallback;
};

/** Tab hằng số chung + Mã Line + Số hiệu thiết bị (US-29 AC7). Chỉ Admin (QrLabelConfig.Update) mới sửa. */
function ConfigTab({ canEdit }: { canEdit: boolean }) {
  const configQuery = useQrLabelConfig();
  const updateMutation = useUpdateQrLabelConfig();
  const [lineCodes, setLineCodes] = useState<Record<number, string>>({});
  const [stationCodes, setStationCodes] = useState<Record<number, string>>({});
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const { control, handleSubmit, reset, formState: { errors } } = useForm<z.infer<typeof settingsSchema>>({
    resolver: zodResolver(settingsSchema),
  });

  useEffect(() => {
    const data = configQuery.data;
    if (!data) return;
    reset(data.settings);
    setLineCodes(Object.fromEntries(data.lineCodes.map((l) => [l.lineId, l.code ?? ''])));
    setStationCodes(Object.fromEntries(data.stationCodes.map((s) => [s.workStationId, s.code ?? ''])));
  }, [configQuery.data, reset]);

  const onSubmit = handleSubmit(async (settings) => {
    setErrorMessage(null);
    try {
      await updateMutation.mutateAsync({
        settings,
        lineCodes: Object.entries(lineCodes).map(([id, c]) => ({ id: Number(id), code: c.trim() || null })),
        stationCodes: Object.entries(stationCodes).map(([id, c]) => ({ id: Number(id), code: c.trim() || null })),
      });
      void message.success('Đã lưu cấu hình tem QR');
    } catch (error) {
      setErrorMessage(apiError(error, 'Lưu cấu hình thất bại, vui lòng thử lại'));
    }
  });

  const data = configQuery.data;
  return (
    <Form layout="vertical" onFinish={() => void onSubmit()} disabled={!canEdit}>
      {errorMessage && <Alert type="error" message={errorMessage} showIcon style={{ marginBottom: 16 }} />}
      <Typography.Title level={5}>Hằng số chung (mọi Model)</Typography.Title>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(260px, 1fr))', gap: '0 16px' }}>
        {FIELD_LABELS.map(([name, label]) => (
          <Form.Item key={name} label={label} validateStatus={errors[name] ? 'error' : undefined} help={errors[name]?.message}>
            <Controller name={name} control={control} render={({ field }) => <Input {...field} value={String(field.value ?? '')} />} />
          </Form.Item>
        ))}
        <Form.Item
          label="Năm ứng với ký tự A của mã năm (A = 2016, bỏ chữ I)"
          validateStatus={errors.yearCodeBaseYear ? 'error' : undefined}
          help={errors.yearCodeBaseYear?.message}
        >
          <Controller
            name="yearCodeBaseYear"
            control={control}
            render={({ field }) => <InputNumber {...field} value={field.value ?? null} onChange={(v) => field.onChange(v ?? 0)} style={{ width: '100%' }} />}
          />
        </Form.Item>
      </div>

      <Typography.Title level={5}>Line → Mã Line</Typography.Title>
      <Table
        size="small"
        rowKey="lineId"
        pagination={false}
        loading={configQuery.isLoading}
        dataSource={data?.lineCodes ?? []}
        columns={[
          { title: 'Line', dataIndex: 'lineName' },
          {
            title: 'Mã Line (vd LPF)',
            render: (_: unknown, row) => (
              <Input value={lineCodes[row.lineId] ?? ''} maxLength={20} style={{ width: 160 }} onChange={(e) => setLineCodes((p) => ({ ...p, [row.lineId]: e.target.value }))} />
            ),
          },
        ]}
        style={{ marginBottom: 24 }}
      />

      <Typography.Title level={5}>Trạm → Số hiệu thiết bị</Typography.Title>
      <Table
        size="small"
        rowKey="workStationId"
        pagination={false}
        loading={configQuery.isLoading}
        dataSource={data?.stationCodes ?? []}
        columns={[
          { title: 'Trạm', dataIndex: 'workStationName' },
          { title: 'Có máy thông điện', dataIndex: 'useArduino', render: (v: boolean) => <Tag color={v ? 'green' : 'default'}>{v ? 'Có' : 'Không'}</Tag> },
          {
            title: 'Số hiệu thiết bị (vd 1130)',
            render: (_: unknown, row) => (
              <Input value={stationCodes[row.workStationId] ?? ''} maxLength={20} style={{ width: 160 }} onChange={(e) => setStationCodes((p) => ({ ...p, [row.workStationId]: e.target.value }))} />
            ),
          },
        ]}
        style={{ marginBottom: 16 }}
      />
      {canEdit && (
        <Button type="primary" htmlType="submit" loading={updateMutation.isPending}>
          Lưu cấu hình
        </Button>
      )}
    </Form>
  );
}

/** Tab thư viện template tem thông điện (US-29 AC8) — dùng chung, không gắn Model. Token: {'{{Model}}'} (bỏ dấu -) và {'{{QrCode}}'}. */
function TemplatesTab({ canEdit }: { canEdit: boolean }) {
  const templatesQuery = useQrLabelTemplates();
  const createMutation = useCreateQrLabelTemplate();
  const updateMutation = useUpdateQrLabelTemplate();
  const replaceMutation = useReplaceQrLabelTemplateFile();
  const downloadMutation = useDownloadQrLabelTemplate();
  const [createOpen, setCreateOpen] = useState(false);
  const [name, setName] = useState('');
  const [file, setFile] = useState<File | null>(null);

  const showResult = (warnings: string[]) =>
    warnings.length > 0
      ? Modal.warning({ title: 'Đã lưu template, nhưng có cảnh báo', content: <ul>{warnings.map((w) => <li key={w}>{w}</li>)}</ul> })
      : void message.success('Đã lưu template');

  const handleCreate = async () => {
    if (!name.trim() || !file) {
      void message.error('Nhập tên template và chọn file .xlsx');
      return;
    }
    try {
      const result = await createMutation.mutateAsync({ name: name.trim(), file });
      setCreateOpen(false);
      setName('');
      setFile(null);
      showResult(result.warnings);
    } catch (error) {
      void message.error(apiError(error, 'Tạo template thất bại'));
    }
  };

  const handleReplace = async (id: number, f: File) => {
    try {
      showResult((await replaceMutation.mutateAsync({ id, file: f })).warnings);
    } catch (error) {
      void message.error(apiError(error, 'Thay file thất bại'));
    }
  };

  const handleDownload = async (t: TesterLabelTemplate) => {
    try {
      const blob = await downloadMutation.mutateAsync(t.id);
      const url = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = t.fileName;
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
    } catch {
      void message.error('Tải template thất bại');
    }
  };

  const columns: ColumnsType<TesterLabelTemplate> = [
    { title: 'Tên template', dataIndex: 'name' },
    { title: 'File', dataIndex: 'fileName' },
    {
      title: 'Đang dùng',
      dataIndex: 'isActive',
      render: (isActive: boolean, t) => (
        <Switch
          checked={isActive}
          disabled={!canEdit}
          onChange={(checked) => void updateMutation.mutateAsync({ id: t.id, request: { name: t.name, isActive: checked } })}
        />
      ),
    },
    { title: 'Cập nhật bởi', dataIndex: 'updatedByUserName', render: (v: string | null) => v ?? '—' },
    {
      title: 'Thao tác',
      render: (_: unknown, t) => (
        <div style={{ display: 'flex', gap: 8 }}>
          <Button size="small" onClick={() => void handleDownload(t)}>Tải file</Button>
          {canEdit && (
            <Upload accept=".xlsx" showUploadList={false} beforeUpload={(f) => { void handleReplace(t.id, f); return false; }}>
              <Button size="small" icon={<UploadOutlined />}>Thay file</Button>
            </Upload>
          )}
        </div>
      ),
    },
  ];

  return (
    <div>
      <Alert
        type="info"
        showIcon
        style={{ marginBottom: 16 }}
        message="Template .xlsx gồm 3 dòng: chữ cố định SELIM ELEC., tên Model (token {{Model}}, tự bỏ dấu -) và ảnh QR (token {{QrCode}})."
      />
      {canEdit && (
        <Button type="primary" style={{ marginBottom: 16 }} onClick={() => setCreateOpen(true)}>
          Thêm template
        </Button>
      )}
      <Table<TesterLabelTemplate> rowKey="id" columns={columns} dataSource={templatesQuery.data ?? []} loading={templatesQuery.isLoading} />
      <Modal title="Thêm template tem QR" open={createOpen} onCancel={() => setCreateOpen(false)} onOk={() => void handleCreate()} confirmLoading={createMutation.isPending} okText="Lưu">
        <Form layout="vertical">
          <Form.Item label="Tên template">
            <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
          </Form.Item>
          <Form.Item label="File .xlsx">
            <Upload accept=".xlsx" maxCount={1} beforeUpload={(f) => { setFile(f); return false; }} onRemove={() => setFile(null)}>
              <Button icon={<UploadOutlined />}>Chọn file</Button>
            </Upload>
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}

/** Màn hình "Cấu hình tem QR" (US-29 AC7/AC8) — gom hằng số chung, Mã Line, Số hiệu thiết bị và thư viện template. */
export function QrLabelConfigPage() {
  useDocumentTitle('Cấu hình tem QR');
  const hasPermission = useAuthStore((state) => state.hasPermission);
  const canEdit = hasPermission('QrLabelConfig.Update');

  return (
    <div>
      <Typography.Title level={3}>Cấu hình tem QR (trạm thông điện)</Typography.Title>
      <Tabs
        items={[
          { key: 'config', label: 'Hằng số & mã Line / thiết bị', children: <ConfigTab canEdit={canEdit} /> },
          { key: 'templates', label: 'Template tem', children: <TemplatesTab canEdit={canEdit} /> },
        ]}
      />
    </div>
  );
}
