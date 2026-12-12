import { ArrowDownOutlined, ArrowUpOutlined, CopyOutlined, DeleteOutlined, PlusOutlined } from '@ant-design/icons';
import { Alert, Button, Checkbox, Collapse, Dropdown, Input, InputNumber, List, message, Modal, Select, Space, Table, Tabs, Typography } from 'antd';
import type { AxiosError } from 'axios';
import { useEffect, useMemo, useState } from 'react';
import { z } from 'zod';
import { FONT_FAMILIES } from '../qr-label-config/labelDesign';
import { usePackingTemplateTokens } from '../packing-model-configs/usePackingModelConfigs';
import { PackingLabelCanvas } from './PackingLabelCanvas';
import { computeWarnings, createDefaultDraft, createElement, ELEMENT_LABELS, mergeTokens, sampleReplacements } from './packingLabelDesign';
import { useCreatePackingLabelTemplate, usePackingLabelTemplateRevisions, useUpdatePackingLabelTemplate } from './usePackingLabelTemplates';
import type {
  PackingLabelElement,
  PackingLabelElementKind,
  PackingLabelTemplate,
  SavePackingLabelTemplateRequest,
} from '../../types/packingLabelTemplate';

/** Đối chiếu `PackingLabelLayoutHelper.Validate` (backend). Cảnh báo tràn/QR nhỏ/token sai KHÔNG chặn lưu. */
const draftSchema = z
  .object({
    name: z.string().trim().min(1, 'Phải nhập tên mẫu tem').max(200, 'Tên tối đa 200 ký tự'),
    labelWidthMm: z.number().min(10, 'Khổ tem rộng 10–200 mm').max(200, 'Khổ tem rộng 10–200 mm'),
    labelHeightMm: z.number().min(10, 'Khổ tem cao 10–200 mm').max(200, 'Khổ tem cao 10–200 mm'),
    layout: z.object({ elements: z.array(z.any()).min(1, 'Mẫu tem phải có ít nhất 1 phần tử').max(100, 'Tối đa 100 phần tử') }),
  })
  .superRefine((value, ctx) => {
    (value.layout.elements as PackingLabelElement[]).forEach((e, i) => {
      const label = `${ELEMENT_LABELS[e.kind]} #${i + 1}`;
      if (e.kind === 'Text') {
        if (!e.text) ctx.addIssue({ code: 'custom', message: `${label}: nội dung chữ không được để trống` });
        if (!e.fontFamily) ctx.addIssue({ code: 'custom', message: `${label}: phải chọn font` });
        if (e.fontSizePt == null || e.fontSizePt < 1 || e.fontSizePt > 200) ctx.addIssue({ code: 'custom', message: `${label}: cỡ chữ 1–200 pt` });
        if ((e.widthMm ?? 0) < 0.5 || (e.heightMm ?? 0) < 0.5) ctx.addIssue({ code: 'custom', message: `${label}: hộp chữ tối thiểu 0,5 mm` });
      }
      if (e.kind === 'QrCode' && ((e.sizeMm ?? 0) < 3 || (e.sizeMm ?? 0) > 150)) ctx.addIssue({ code: 'custom', message: `${label}: cạnh QR 3–150 mm` });
      if ((e.kind === 'Line' || e.kind === 'Rectangle') && ((e.thicknessMm ?? 0) < 0.1 || (e.thicknessMm ?? 0) > 10)) {
        ctx.addIssue({ code: 'custom', message: `${label}: độ dày nét 0,1–10 mm` });
      }
    });
  });

const apiError = (error: unknown, fallback: string) => {
  const e = error as AxiosError<{ title?: string; detail?: string }>;
  return e.response?.data?.detail ?? e.response?.data?.title ?? fallback;
};

function toDraft(template: PackingLabelTemplate | null): SavePackingLabelTemplateRequest {
  if (!template) return createDefaultDraft();
  return {
    name: template.name,
    isActive: template.isActive,
    labelWidthMm: template.labelWidthMm,
    labelHeightMm: template.labelHeightMm,
    layout: { elements: template.layout.elements.map((e) => ({ ...e })) },
  };
}

function RevisionHistory({ templateId }: { templateId: number }) {
  const query = usePackingLabelTemplateRevisions(templateId);
  return (
    <Table
      size="small"
      rowKey="id"
      loading={query.isLoading}
      dataSource={query.data ?? []}
      pagination={{ pageSize: 8 }}
      expandable={{
        expandedRowRender: (revision) => (
          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
            <div>
              <Typography.Text strong>Trước</Typography.Text>
              <pre style={{ whiteSpace: 'pre-wrap', fontSize: 11, maxHeight: 320, overflow: 'auto' }}>
                {revision.beforeJson ? JSON.stringify(JSON.parse(revision.beforeJson), null, 1) : '—'}
              </pre>
            </div>
            <div>
              <Typography.Text strong>Sau</Typography.Text>
              <pre style={{ whiteSpace: 'pre-wrap', fontSize: 11, maxHeight: 320, overflow: 'auto' }}>{JSON.stringify(JSON.parse(revision.afterJson), null, 1)}</pre>
            </div>
          </div>
        ),
      }}
      columns={[
        { title: 'Thời điểm', dataIndex: 'changedAtUtc', render: (v: string) => new Date(v.endsWith('Z') ? v : `${v}Z`).toLocaleString('vi-VN') },
        { title: 'Người sửa', dataIndex: 'changedByUserName', render: (v: string | null) => v ?? '—' },
        { title: 'Hành động', dataIndex: 'action' },
      ]}
    />
  );
}

interface Props {
  open: boolean;
  /** null = tạo mới. */
  template: PackingLabelTemplate | null;
  /** Không có quyền `PackingLabelTemplate.Design` -> chỉ xem. */
  readOnly: boolean;
  onClose: () => void;
}

const num = (value: number | null | undefined, onChange: (v: number) => void, opts?: { min?: number; max?: number; step?: number; width?: number; disabled?: boolean }) => (
  <InputNumber
    value={value ?? null}
    onChange={(v) => onChange(v ?? 0)}
    step={opts?.step ?? 0.1}
    min={opts?.min}
    max={opts?.max}
    disabled={opts?.disabled}
    style={{ width: opts?.width ?? 90 }}
  />
);

function summary(element: PackingLabelElement): string {
  switch (element.kind) {
    case 'Text':
      return element.text ?? '';
    case 'Line':
      return `${element.orientation === 'Vertical' ? 'Dọc' : 'Ngang'} ${element.lengthMm ?? 0} mm`;
    case 'Rectangle':
      return `${element.widthMm ?? 0} × ${element.heightMm ?? 0} mm`;
    default:
      return `Cạnh ${element.sizeMm ?? 0} mm`;
  }
}

/**
 * Màn hình thiết kế mẫu tem đóng thùng (US-38/AC3–AC5): canvas kéo thả theo tỉ lệ thật (dữ liệu mẫu) + danh sách phần tử + form số
 * cho phần tử đang chọn (đồng bộ 2 chiều với kéo thả), cảnh báo không chặn lưu, tab lịch sử sửa, xác nhận khi mẫu đang dùng cho N Model.
 */
export function PackingLabelDesignerModal({ open, template, readOnly, onClose }: Props) {
  const [draft, setDraft] = useState<SavePackingLabelTemplateRequest>(createDefaultDraft);
  const [selectedIndex, setSelectedIndex] = useState<number | null>(null);
  const [errors, setErrors] = useState<string[]>([]);
  const createMutation = useCreatePackingLabelTemplate();
  const updateMutation = useUpdatePackingLabelTemplate();
  const { data: tokens = [] } = usePackingTemplateTokens();
  const replacements = useMemo(() => sampleReplacements(), []);
  const textTokens = useMemo(() => tokens.filter((t) => t.token !== '{{QrCode}}'), [tokens]);

  useEffect(() => {
    if (open) {
      setDraft(toDraft(template));
      setSelectedIndex(null);
      setErrors([]);
    }
  }, [open, template]);

  const warnings = useMemo(() => computeWarnings(draft, tokens.map((t) => t.token), replacements), [draft, tokens, replacements]);

  const elements = draft.layout.elements;
  const selected = selectedIndex !== null ? elements[selectedIndex] : null;

  const setElements = (next: PackingLabelElement[]) => setDraft((d) => ({ ...d, layout: { elements: next } }));
  const changeElement = (index: number, element: PackingLabelElement) => setElements(elements.map((e, i) => (i === index ? element : e)));
  const patchSelected = (patch: Partial<PackingLabelElement>) => {
    if (selectedIndex !== null) changeElement(selectedIndex, { ...elements[selectedIndex], ...patch });
  };

  const addElement = (kind: PackingLabelElementKind) => {
    setElements([...elements, createElement(kind)]);
    setSelectedIndex(elements.length);
  };
  const duplicateSelected = () => {
    if (!selected) return;
    setElements([...elements, { ...selected, xMm: selected.xMm + 2, yMm: selected.yMm + 2 }]);
    setSelectedIndex(elements.length);
  };
  const deleteSelected = () => {
    if (selectedIndex === null) return;
    setElements(elements.filter((_, i) => i !== selectedIndex));
    setSelectedIndex(null);
  };
  const moveLayer = (direction: -1 | 1) => {
    if (selectedIndex === null) return;
    const target = selectedIndex + direction;
    if (target < 0 || target >= elements.length) return;
    const next = [...elements];
    [next[selectedIndex], next[target]] = [next[target], next[selectedIndex]];
    setElements(next);
    setSelectedIndex(target);
  };

  const performSave = async () => {
    try {
      if (template) {
        await updateMutation.mutateAsync({ id: template.id, request: draft });
      } else {
        await createMutation.mutateAsync(draft);
      }
      void message.success('Đã lưu mẫu tem đóng thùng');
      onClose();
    } catch (error) {
      setErrors([apiError(error, 'Lưu mẫu tem thất bại, vui lòng thử lại')]);
    }
  };

  const handleSave = () => {
    const result = draftSchema.safeParse(draft);
    if (!result.success) {
      setErrors(Array.from(new Set(result.error.issues.map((i) => i.message))));
      return;
    }
    setErrors([]);
    const inUse = template?.inUseModels ?? [];
    if (inUse.length > 0) {
      Modal.confirm({
        title: 'Mẫu đang được dùng',
        content: `Mẫu đang dùng cho ${inUse.length} Model (${inUse.join(', ')}) — thay đổi áp dụng ngay cho lần in kế tiếp.`,
        okText: 'Vẫn lưu',
        cancelText: 'Hủy',
        onOk: performSave,
      });
      return;
    }
    void performSave();
  };

  const properties = selected && (
    <Space direction="vertical" size={8} style={{ width: '100%' }}>
      <Typography.Text strong>
        {ELEMENT_LABELS[selected.kind]} #{selectedIndex! + 1}
      </Typography.Text>
      <Space wrap>
        <span>X</span>
        {num(selected.xMm, (v) => patchSelected({ xMm: v }), { disabled: readOnly })}
        <span>Y</span>
        {num(selected.yMm, (v) => patchSelected({ yMm: v }), { disabled: readOnly })}
        <span>mm</span>
      </Space>

      {(selected.kind === 'Text' || selected.kind === 'Rectangle') && (
        <Space wrap>
          <span>Rộng</span>
          {num(selected.widthMm, (v) => patchSelected({ widthMm: v }), { min: 0.5, disabled: readOnly })}
          <span>Cao</span>
          {num(selected.heightMm, (v) => patchSelected({ heightMm: v }), { min: 0.5, disabled: readOnly })}
          <span>mm</span>
        </Space>
      )}

      {selected.kind === 'Line' && (
        <Space wrap>
          <Select
            value={selected.orientation ?? 'Horizontal'}
            style={{ width: 90 }}
            disabled={readOnly}
            onChange={(v) => patchSelected({ orientation: v })}
            options={[
              { value: 'Horizontal', label: 'Ngang' },
              { value: 'Vertical', label: 'Dọc' },
            ]}
          />
          <span>Dài</span>
          {num(selected.lengthMm, (v) => patchSelected({ lengthMm: v }), { min: 0.1, disabled: readOnly })}
          <span>mm</span>
        </Space>
      )}

      {(selected.kind === 'Line' || selected.kind === 'Rectangle') && (
        <Space wrap>
          <span>Độ dày nét</span>
          {num(selected.thicknessMm, (v) => patchSelected({ thicknessMm: v }), { min: 0.1, max: 10, disabled: readOnly })}
          <span>mm</span>
        </Space>
      )}

      {selected.kind === 'QrCode' && (
        <Space wrap>
          <span>Cạnh QR</span>
          {num(selected.sizeMm, (v) => patchSelected({ sizeMm: v }), { min: 3, max: 150, disabled: readOnly })}
          <span>mm</span>
          <Typography.Text type="secondary" style={{ fontSize: 12 }}>
            Nội dung: Model\Lot\Số thùng\Nhân viên\Số lượng\yyyyMMdd (như tem US-28)
          </Typography.Text>
        </Space>
      )}

      {selected.kind === 'Text' && (
        <>
          <Input.TextArea
            value={selected.text ?? ''}
            autoSize={{ minRows: 1, maxRows: 3 }}
            maxLength={500}
            disabled={readOnly}
            onChange={(e) => patchSelected({ text: e.target.value })}
          />
          <Typography.Text type="secondary" style={{ fontSize: 12 }}>
            In ra (mẫu): {mergeTokens(selected.text ?? '', replacements)}
          </Typography.Text>
          <Select
            placeholder="Chèn token vào cuối chữ"
            value={null}
            disabled={readOnly}
            style={{ width: '100%' }}
            onChange={(token: string) => patchSelected({ text: `${selected.text ?? ''}${token}` })}
            options={textTokens.map((t) => ({ value: t.token, label: `${t.token} — ${t.description}` }))}
          />
          <Space wrap>
            <Select
              showSearch
              value={selected.fontFamily ?? 'Tahoma'}
              style={{ width: 160 }}
              disabled={readOnly}
              onChange={(v) => patchSelected({ fontFamily: v })}
              options={FONT_FAMILIES.map((f) => ({ value: f, label: f }))}
            />
            {num(selected.fontSizePt, (v) => patchSelected({ fontSizePt: v }), { min: 1, max: 200, step: 0.5, width: 80, disabled: readOnly })}
            <span>pt</span>
            <Checkbox checked={selected.bold} disabled={readOnly} onChange={(e) => patchSelected({ bold: e.target.checked })}>
              Đậm
            </Checkbox>
          </Space>
          <Space wrap>
            <Select
              value={selected.horizontalAlign ?? 'Left'}
              style={{ width: 100 }}
              disabled={readOnly}
              onChange={(v) => patchSelected({ horizontalAlign: v })}
              options={[
                { value: 'Left', label: 'Trái' },
                { value: 'Center', label: 'Giữa' },
                { value: 'Right', label: 'Phải' },
              ]}
            />
            <Select
              value={selected.verticalAlign ?? 'Middle'}
              style={{ width: 100 }}
              disabled={readOnly}
              onChange={(v) => patchSelected({ verticalAlign: v })}
              options={[
                { value: 'Top', label: 'Trên' },
                { value: 'Middle', label: 'Giữa' },
                { value: 'Bottom', label: 'Dưới' },
              ]}
            />
            <Select
              value={selected.rotation}
              style={{ width: 80 }}
              disabled={readOnly}
              onChange={(v) => patchSelected({ rotation: v })}
              options={[0, 90, 180, 270].map((v) => ({ value: v, label: `${v}°` }))}
            />
          </Space>
        </>
      )}
    </Space>
  );

  const design = (
    <div>
      <Space wrap style={{ marginBottom: 12 }}>
        <Input
          placeholder="Tên mẫu tem"
          maxLength={200}
          style={{ width: 260 }}
          value={draft.name}
          disabled={readOnly}
          onChange={(e) => setDraft({ ...draft, name: e.target.value })}
        />
        <span>Khổ tem (mm):</span>
        {num(draft.labelWidthMm, (v) => setDraft({ ...draft, labelWidthMm: v }), { min: 10, max: 200, step: 1, disabled: readOnly })}
        <span>×</span>
        {num(draft.labelHeightMm, (v) => setDraft({ ...draft, labelHeightMm: v }), { min: 10, max: 200, step: 1, disabled: readOnly })}
        <Typography.Text type="secondary">
          ≈ {(draft.labelWidthMm / 25.4).toFixed(2)} × {(draft.labelHeightMm / 25.4).toFixed(2)} inch (khổ cần tạo trong driver máy in)
        </Typography.Text>
      </Space>

      <div style={{ display: 'flex', gap: 16, alignItems: 'flex-start' }}>
        <div style={{ flex: '1 1 auto', minWidth: 0, overflow: 'auto' }}>
          <PackingLabelCanvas
            draft={draft}
            replacements={replacements}
            selectedIndex={selectedIndex}
            readOnly={readOnly}
            onSelect={setSelectedIndex}
            onChange={changeElement}
          />
          <Typography.Paragraph type="secondary" style={{ fontSize: 12, marginTop: 4 }}>
            Bấm để chọn, kéo để di chuyển, kéo ô vuông xanh ở góc để đổi kích thước — bắt lưới 0,5 mm (giữ Alt để tắt). Phím mũi tên dịch 0,1 mm,
            Shift + mũi tên dịch 1 mm. Xem trước chỉ gần đúng (font trình duyệt) — kết quả chuẩn là "In thử" tại trạm (trang Canh tem thùng).
          </Typography.Paragraph>
        </div>

        <div style={{ flex: '0 0 340px' }}>
          {!readOnly && (
            <Space wrap style={{ marginBottom: 8 }}>
              <Dropdown
                menu={{
                  items: (['Text', 'Line', 'Rectangle', 'QrCode'] as PackingLabelElementKind[]).map((k) => ({ key: k, label: ELEMENT_LABELS[k] })),
                  onClick: ({ key }) => addElement(key as PackingLabelElementKind),
                }}
              >
                <Button icon={<PlusOutlined />}>Thêm</Button>
              </Dropdown>
              <Button icon={<CopyOutlined />} disabled={!selected} onClick={duplicateSelected} title="Nhân bản" />
              <Button icon={<ArrowUpOutlined />} disabled={!selected} onClick={() => moveLayer(1)} title="Đưa lên lớp trên" />
              <Button icon={<ArrowDownOutlined />} disabled={!selected} onClick={() => moveLayer(-1)} title="Đưa xuống lớp dưới" />
              <Button icon={<DeleteOutlined />} danger disabled={!selected} onClick={deleteSelected} title="Xoá" />
            </Space>
          )}
          <List
            size="small"
            bordered
            style={{ maxHeight: 220, overflow: 'auto', marginBottom: 12 }}
            dataSource={elements.map((e, i) => ({ e, i }))}
            renderItem={({ e, i }) => (
              <List.Item
                onClick={() => setSelectedIndex(i)}
                style={{ cursor: 'pointer', background: i === selectedIndex ? '#e6f4ff' : undefined, padding: '4px 8px' }}
              >
                <Typography.Text ellipsis style={{ width: '100%' }}>
                  <b>{ELEMENT_LABELS[e.kind]}</b> — {summary(e)}
                </Typography.Text>
              </List.Item>
            )}
          />
          {properties ?? <Typography.Text type="secondary">Chọn 1 phần tử trên tem hoặc trong danh sách để chỉnh.</Typography.Text>}
        </div>
      </div>

      {warnings.map((w) => (
        <Alert key={w.key} type="warning" showIcon message={w.message} style={{ marginTop: 8 }} />
      ))}
      {errors.map((m) => (
        <Alert key={m} type="error" showIcon message={m} style={{ marginTop: 8 }} />
      ))}

      <Collapse
        size="small"
        style={{ marginTop: 12 }}
        items={[
          {
            key: 'tokens',
            label: 'Danh sách token dùng trong chữ',
            children: (
              <Table
                size="small"
                pagination={false}
                rowKey="token"
                dataSource={textTokens}
                columns={[
                  { title: 'Token', dataIndex: 'token', render: (v: string) => <code>{v}</code> },
                  { title: 'Mô tả', dataIndex: 'description' },
                  { title: 'Giá trị mẫu', dataIndex: 'token', render: (v: string) => replacements[v] ?? '' },
                ]}
              />
            ),
          },
        ]}
      />
    </div>
  );

  return (
    <Modal
      title={template ? `${readOnly ? 'Xem' : 'Sửa'} mẫu tem: ${template.name}` : 'Thiết kế mẫu tem đóng thùng mới'}
      open={open}
      onCancel={onClose}
      width={1280}
      destroyOnHidden
      maskClosable={false}
      footer={
        <>
          <Button onClick={onClose}>Đóng</Button>
          {!readOnly && (
            <Button type="primary" loading={createMutation.isPending || updateMutation.isPending} onClick={handleSave}>
              Lưu
            </Button>
          )}
        </>
      }
    >
      {template ? (
        <Tabs
          items={[
            { key: 'design', label: 'Thiết kế', children: design },
            { key: 'history', label: 'Lịch sử sửa', children: <RevisionHistory templateId={template.id} /> },
          ]}
        />
      ) : (
        design
      )}
    </Modal>
  );
}
