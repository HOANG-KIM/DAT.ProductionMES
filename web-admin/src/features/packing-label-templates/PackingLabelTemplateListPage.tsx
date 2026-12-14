import { Alert, Button, Checkbox, Input, InputNumber, message, Modal, Select, Space, Table, Tabs, Tag, Tooltip, Typography } from 'antd';
import type { ColumnsType } from 'antd/es/table';
import type { AxiosError } from 'axios';
import { useState } from 'react';
import { useAuthStore } from '../../store/authStore';
import { useDocumentTitle } from '../../hooks/useDocumentTitle';
import { PackingLabelDesignerModal } from './PackingLabelDesignerModal';
import {
  useDeactivatePackingLabelTemplate,
  useDuplicatePackingLabelTemplate,
  usePackingLabelCalibrations,
  usePackingLabelTemplates,
  useUpdatePackingLabelCalibration,
  useUpdatePackingLabelTemplate,
} from './usePackingLabelTemplates';
import type { PackingLabelCalibration, PackingLabelTemplate } from '../../types/packingLabelTemplate';

const apiError = (error: unknown, fallback: string) => {
  const e = error as AxiosError<{ title?: string; detail?: string }>;
  return e.response?.data?.detail ?? e.response?.data?.title ?? fallback;
};

const formatUtc = (value: string | null) => (value ? new Date(value.endsWith('Z') ? value : `${value}Z`).toLocaleString('vi-VN') : '—');

/** AC2 (chốt 12/12/2026): ngừng dùng ngay; còn Model dùng thì bắt chọn mẫu thay thế — các Model chuyển sang trong cùng thao tác. */
function DeactivateModal({ template, activeTemplates, onClose }: { template: PackingLabelTemplate | null; activeTemplates: PackingLabelTemplate[]; onClose: () => void }) {
  const [replacementId, setReplacementId] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const mutation = useDeactivatePackingLabelTemplate();
  const inUse = template?.inUseModels ?? [];
  const candidates = activeTemplates.filter((t) => t.id !== template?.id);

  const handleOk = async () => {
    if (!template) return;
    if (inUse.length > 0 && replacementId === null) {
      setError('Chọn mẫu thay thế cho các Model đang dùng mẫu này.');
      return;
    }
    try {
      await mutation.mutateAsync({ id: template.id, replacementTemplateId: inUse.length > 0 ? replacementId : null });
      void message.success(inUse.length > 0 ? `Đã ngừng dùng mẫu và chuyển ${inUse.length} Model sang mẫu thay thế` : 'Đã ngừng dùng mẫu');
      onClose();
    } catch (e) {
      setError(apiError(e, 'Ngừng dùng mẫu thất bại, vui lòng thử lại'));
    }
  };

  return (
    <Modal
      title={`Ngừng dùng mẫu: ${template?.name ?? ''}`}
      open={template !== null}
      onCancel={onClose}
      onOk={handleOk}
      okText="Ngừng dùng"
      okButtonProps={{ danger: true }}
      confirmLoading={mutation.isPending}
      destroyOnHidden
      afterOpenChange={(open) => {
        if (open) {
          setReplacementId(null);
          setError(null);
        }
      }}
    >
      {inUse.length === 0 ? (
        <Typography.Paragraph>Không có Model nào đang dùng mẫu này — mẫu sẽ ngừng dùng ngay (vẫn xem và kích hoạt lại được).</Typography.Paragraph>
      ) : (
        <>
          <Typography.Paragraph>
            Mẫu đang dùng cho <b>{inUse.length}</b> Model: {inUse.join(', ')}. Chọn mẫu thay thế — các Model này chuyển sang mẫu mới ngay, lần in
            tem thùng kế tiếp dùng mẫu thay thế.
          </Typography.Paragraph>
          <Select
            placeholder="Chọn mẫu thay thế"
            style={{ width: '100%' }}
            value={replacementId}
            onChange={setReplacementId}
            options={candidates.map((t) => ({ value: t.id, label: `${t.name} (${t.labelWidthMm} × ${t.labelHeightMm} mm)` }))}
            notFoundContent="Chưa có mẫu Thiết kế nào khác đang dùng — tạo hoặc nhân bản 1 mẫu trước."
          />
        </>
      )}
      {error && <Alert type="error" showIcon message={error} style={{ marginTop: 12 }} />}
    </Modal>
  );
}

function CalibrationTab({ canCalibrate }: { canCalibrate: boolean }) {
  const query = usePackingLabelCalibrations();
  const mutation = useUpdatePackingLabelCalibration();
  const [edits, setEdits] = useState<Record<number, PackingLabelCalibration>>({});

  const current = (row: PackingLabelCalibration) => edits[row.workStationId] ?? row;
  const patch = (row: PackingLabelCalibration, value: Partial<PackingLabelCalibration>) =>
    setEdits((e) => ({ ...e, [row.workStationId]: { ...current(row), ...value } }));

  const save = async (row: PackingLabelCalibration) => {
    const value = current(row);
    try {
      await mutation.mutateAsync({
        workStationId: row.workStationId,
        request: { offsetXMm: value.offsetXMm, offsetYMm: value.offsetYMm, rotate180: value.rotate180 },
      });
      setEdits((e) => {
        const next = { ...e };
        delete next[row.workStationId];
        return next;
      });
      void message.success(`Đã lưu lệch in cho trạm ${row.workStationName}`);
    } catch (e) {
      void message.error(apiError(e, 'Lưu lệch in thất bại'));
    }
  };

  return (
    <>
      <Typography.Paragraph type="secondary">
        Lệch in theo từng trạm Đóng thùng (áp dụng khi in mẫu Thiết kế, không đổi mẫu). Tổ trưởng thường chỉnh tại trạm (trang "Canh tem thùng" có
        In thử); ở đây xem và sửa nhanh.
      </Typography.Paragraph>
      <Table
        size="small"
        rowKey="workStationId"
        loading={query.isLoading}
        dataSource={query.data ?? []}
        pagination={false}
        locale={{ emptyText: 'Chưa có trạm nào thuộc công đoạn Đóng thùng' }}
        columns={[
          { title: 'Trạm', dataIndex: 'workStationName' },
          {
            title: 'Lệch X (mm)',
            render: (_: unknown, row: PackingLabelCalibration) => (
              <InputNumber value={current(row).offsetXMm} step={0.1} min={-20} max={20} disabled={!canCalibrate} onChange={(v) => patch(row, { offsetXMm: v ?? 0 })} />
            ),
          },
          {
            title: 'Lệch Y (mm)',
            render: (_: unknown, row: PackingLabelCalibration) => (
              <InputNumber value={current(row).offsetYMm} step={0.1} min={-20} max={20} disabled={!canCalibrate} onChange={(v) => patch(row, { offsetYMm: v ?? 0 })} />
            ),
          },
          {
            title: 'Xoay 180°',
            render: (_: unknown, row: PackingLabelCalibration) => (
              <Checkbox checked={current(row).rotate180} disabled={!canCalibrate} onChange={(e) => patch(row, { rotate180: e.target.checked })} />
            ),
          },
          {
            title: 'Sửa lần cuối',
            render: (_: unknown, row: PackingLabelCalibration) => (row.updatedAtUtc ? `${formatUtc(row.updatedAtUtc)} — ${row.updatedByUserName ?? '?'}` : '—'),
          },
          {
            title: '',
            render: (_: unknown, row: PackingLabelCalibration) =>
              canCalibrate && edits[row.workStationId] ? (
                <Button size="small" type="primary" loading={mutation.isPending} onClick={() => void save(row)}>
                  Lưu
                </Button>
              ) : null,
          },
        ]}
      />
    </>
  );
}

/**
 * Thư viện "Mẫu tem đóng thùng" (US-38/AC2): danh sách mẫu Thiết kế dùng chung, thiết kế/sửa/nhân bản/ngừng dùng (kèm mẫu thay thế), kích
 * hoạt lại; tab lệch in theo trạm (AC7). Model chọn mẫu ở màn "Cấu hình đóng gói theo Model".
 */
export function PackingLabelTemplateListPage() {
  useDocumentTitle('Mẫu tem đóng thùng');
  const hasPermission = useAuthStore((state) => state.hasPermission);
  const canDesign = hasPermission('PackingLabelTemplate.Design');
  const canCalibrate = hasPermission('PackingLabel.Calibrate');
  const [showInactive, setShowInactive] = useState(false);
  const [designer, setDesigner] = useState<{ open: boolean; template: PackingLabelTemplate | null }>({ open: false, template: null });
  const [deactivating, setDeactivating] = useState<PackingLabelTemplate | null>(null);
  const [duplicating, setDuplicating] = useState<PackingLabelTemplate | null>(null);
  const [duplicateName, setDuplicateName] = useState('');
  const query = usePackingLabelTemplates(true);
  const updateMutation = useUpdatePackingLabelTemplate();
  const duplicateMutation = useDuplicatePackingLabelTemplate();

  const all = query.data ?? [];
  const activeTemplates = all.filter((t) => t.isActive);
  const rows = showInactive ? all : activeTemplates;

  const reactivate = async (template: PackingLabelTemplate) => {
    try {
      await updateMutation.mutateAsync({
        id: template.id,
        request: { name: template.name, isActive: true, labelWidthMm: template.labelWidthMm, labelHeightMm: template.labelHeightMm, layout: template.layout },
      });
      void message.success('Đã kích hoạt lại mẫu');
    } catch (e) {
      void message.error(apiError(e, 'Kích hoạt lại thất bại'));
    }
  };

  const handleDuplicate = async () => {
    if (!duplicating || !duplicateName.trim()) return;
    try {
      await duplicateMutation.mutateAsync({ id: duplicating.id, name: duplicateName.trim() });
      void message.success('Đã nhân bản mẫu');
      setDuplicating(null);
    } catch (e) {
      void message.error(apiError(e, 'Nhân bản thất bại'));
    }
  };

  const columns: ColumnsType<PackingLabelTemplate> = [
    { title: 'Tên mẫu', dataIndex: 'name' },
    { title: 'Khổ tem (mm)', render: (_, t) => `${t.labelWidthMm} × ${t.labelHeightMm}` },
    { title: 'Số phần tử', render: (_, t) => t.layout.elements.length },
    {
      title: 'Model đang dùng',
      render: (_, t) =>
        t.inUseModels.length === 0 ? (
          <Typography.Text type="secondary">—</Typography.Text>
        ) : (
          <Tooltip title={t.inUseModels.join(', ')}>
            <Tag color="blue">{t.inUseModels.length} Model</Tag>
          </Tooltip>
        ),
    },
    { title: 'Trạng thái', render: (_, t) => <Tag color={t.isActive ? 'green' : 'default'}>{t.isActive ? 'Đang dùng' : 'Ngừng dùng'}</Tag> },
    { title: 'Cập nhật', render: (_, t) => `${formatUtc(t.updatedAtUtc)} — ${t.updatedByUserName ?? '?'}` },
    {
      title: 'Thao tác',
      render: (_, t) => (
        <Space wrap>
          <Button size="small" onClick={() => setDesigner({ open: true, template: t })}>
            {canDesign ? 'Thiết kế' : 'Xem'}
          </Button>
          {canDesign && (
            <Button
              size="small"
              onClick={() => {
                setDuplicating(t);
                setDuplicateName(`${t.name} (bản sao)`);
              }}
            >
              Nhân bản
            </Button>
          )}
          {canDesign && t.isActive && (
            <Button size="small" danger onClick={() => setDeactivating(t)}>
              Ngừng dùng
            </Button>
          )}
          {canDesign && !t.isActive && (
            <Button size="small" onClick={() => void reactivate(t)} loading={updateMutation.isPending}>
              Kích hoạt lại
            </Button>
          )}
        </Space>
      ),
    },
  ];

  const templatesTab = (
    <>
      <Space style={{ marginBottom: 12 }}>
        {canDesign && (
          <Button type="primary" onClick={() => setDesigner({ open: true, template: null })}>
            Thiết kế mẫu mới
          </Button>
        )}
        <Checkbox checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)}>
          Hiện cả mẫu đã ngừng dùng
        </Checkbox>
      </Space>
      <Table rowKey="id" size="middle" loading={query.isLoading} dataSource={rows} columns={columns} pagination={false} />
    </>
  );

  return (
    <div>
      <Typography.Title level={3}>Mẫu tem đóng thùng</Typography.Title>
      <Typography.Paragraph type="secondary">
        Mẫu tem Thiết kế dùng chung cho nhiều Model — trạm Đóng thùng tự vẽ và in thẳng ra máy in nhãn (không qua Excel). Chọn mẫu cho từng Model
        ở "Cấu hình đóng gói theo Model".
      </Typography.Paragraph>
      <Tabs
        items={[
          { key: 'templates', label: 'Mẫu tem', children: templatesTab },
          { key: 'calibrations', label: 'Lệch in theo trạm', children: <CalibrationTab canCalibrate={canCalibrate} /> },
        ]}
      />

      <PackingLabelDesignerModal
        open={designer.open}
        template={designer.template}
        readOnly={!canDesign}
        onClose={() => setDesigner({ open: false, template: null })}
      />
      <DeactivateModal template={deactivating} activeTemplates={activeTemplates} onClose={() => setDeactivating(null)} />
      <Modal
        title={`Nhân bản mẫu: ${duplicating?.name ?? ''}`}
        open={duplicating !== null}
        onCancel={() => setDuplicating(null)}
        onOk={() => void handleDuplicate()}
        okText="Nhân bản"
        okButtonProps={{ disabled: !duplicateName.trim() }}
        confirmLoading={duplicateMutation.isPending}
        destroyOnHidden
      >
        <Input value={duplicateName} maxLength={200} onChange={(e) => setDuplicateName(e.target.value)} placeholder="Tên mẫu mới" />
      </Modal>
    </div>
  );
}
