import { Alert, Button, Checkbox, Input, InputNumber, message, Modal, Select, Table, Tabs, Typography } from 'antd';
import type { AxiosError } from 'axios';
import { useEffect, useMemo, useState } from 'react';
import { z } from 'zod';
import { LabelPreview } from './LabelPreview';
import { computeWarnings, createDefaultDraft, ELEMENT_LABELS, FONT_FAMILIES } from './labelDesign';
import { useCreateDesignedTemplate, useTemplateRevisions, useUpdateDesignedTemplate } from './useQrLabelConfig';
import type { SaveDesignedTesterLabelTemplateRequest, TesterLabelElement, TesterLabelTemplate } from '../../types/qrLabelConfig';

/** Đối chiếu `TesterLabelLayoutHelper.Validate` (backend): đúng 3 thông số, xoay 0/90/180/270, khoảng giá trị. */
const elementSchema = z.object({
  kind: z.enum(['StaticText', 'Model', 'QrCode']),
  xMm: z.number().min(0, 'Vị trí X từ 0 đến 500 mm').max(500, 'Vị trí X từ 0 đến 500 mm'),
  yMm: z.number().min(0, 'Vị trí Y từ 0 đến 500 mm').max(500, 'Vị trí Y từ 0 đến 500 mm'),
  rotation: z.number().refine((v) => [0, 90, 180, 270].includes(v), 'Góc xoay chỉ 0/90/180/270'),
  fontFamily: z.string().nullish(),
  fontSizePt: z.number().nullish(),
  bold: z.boolean(),
  text: z.string().nullish(),
  sizeMm: z.number().nullish(),
});

const draftSchema = z
  .object({
    name: z.string().trim().min(1, 'Phải nhập tên template').max(200, 'Tên tối đa 200 ký tự'),
    isActive: z.boolean(),
    labelWidthMm: z.number().min(10, 'Rộng 10–200 mm').max(200, 'Rộng 10–200 mm'),
    labelHeightMm: z.number().min(5, 'Cao 5–200 mm').max(200, 'Cao 5–200 mm'),
    layout: z.object({ elements: z.array(elementSchema).length(3) }),
  })
  .superRefine((value, ctx) => {
    for (const element of value.layout.elements) {
      if (element.kind === 'QrCode') {
        if (element.sizeMm == null || element.sizeMm < 3 || element.sizeMm > 100) {
          ctx.addIssue({ code: 'custom', message: 'Cạnh QR từ 3 đến 100 mm' });
        }
        continue;
      }
      if (!element.fontFamily) ctx.addIssue({ code: 'custom', message: `Chọn font cho ${ELEMENT_LABELS[element.kind]}` });
      if (element.fontSizePt == null || element.fontSizePt < 1 || element.fontSizePt > 100) {
        ctx.addIssue({ code: 'custom', message: `Cỡ chữ của ${ELEMENT_LABELS[element.kind]} từ 1 đến 100 pt` });
      }
      if (element.kind === 'StaticText' && (!element.text?.trim() || element.text.length > 100)) {
        ctx.addIssue({ code: 'custom', message: 'Chữ cố định không được để trống (tối đa 100 ký tự)' });
      }
    }
  });

const apiError = (error: unknown, fallback: string) => {
  const e = error as AxiosError<{ title?: string; detail?: string }>;
  return e.response?.data?.detail ?? e.response?.data?.title ?? fallback;
};

function toDraft(template: TesterLabelTemplate | null): SaveDesignedTesterLabelTemplateRequest {
  if (!template) return createDefaultDraft();
  return {
    name: template.name,
    isActive: template.isActive,
    labelWidthMm: template.labelWidthMm,
    labelHeightMm: template.labelHeightMm,
    layout: { elements: (template.layout?.elements ?? createDefaultDraft().layout.elements).map((e) => ({ ...e })) },
  };
}

function RevisionHistory({ templateId }: { templateId: number }) {
  const query = useTemplateRevisions(templateId);
  return (
    <Table
      size="small"
      rowKey="id"
      loading={query.isLoading}
      dataSource={query.data ?? []}
      pagination={{ pageSize: 5 }}
      expandable={{
        expandedRowRender: (revision) => (
          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
            <div>
              <Typography.Text strong>Trước</Typography.Text>
              <pre style={{ whiteSpace: 'pre-wrap', fontSize: 12 }}>{revision.beforeJson ? JSON.stringify(JSON.parse(revision.beforeJson), null, 1) : '—'}</pre>
            </div>
            <div>
              <Typography.Text strong>Sau</Typography.Text>
              <pre style={{ whiteSpace: 'pre-wrap', fontSize: 12 }}>{JSON.stringify(JSON.parse(revision.afterJson), null, 1)}</pre>
            </div>
          </div>
        ),
      }}
      columns={[
        { title: 'Thời điểm', dataIndex: 'changedAtUtc', render: (v: string) => new Date(v).toLocaleString('vi-VN') },
        { title: 'Người sửa', dataIndex: 'changedByUserName', render: (v: string | null) => v ?? '—' },
        { title: 'Hành động', dataIndex: 'action' },
      ]}
    />
  );
}

interface Props {
  open: boolean;
  /** null = tạo mới; có giá trị = sửa template đó. */
  template: TesterLabelTemplate | null;
  onClose: () => void;
}

/**
 * Màn hình thiết kế tem (US-31 AC2/AC3): form nhập số bên trái, xem trước theo tỉ lệ thật cập nhật ngay khi gõ bên phải, cảnh báo
 * (không chặn lưu) tràn/chồng/QR nhỏ, tab lịch sử sửa. Template đang dùng ở N trạm -> xác nhận trước khi lưu.
 */
export function LabelDesignerModal({ open, template, onClose }: Props) {
  const [draft, setDraft] = useState<SaveDesignedTesterLabelTemplateRequest>(createDefaultDraft);
  const [errors, setErrors] = useState<string[]>([]);
  const createMutation = useCreateDesignedTemplate();
  const updateMutation = useUpdateDesignedTemplate();

  useEffect(() => {
    if (open) {
      setDraft(toDraft(template));
      setErrors([]);
    }
  }, [open, template]);

  const warnings = useMemo(() => computeWarnings(draft), [draft]);

  const updateElement = (kind: TesterLabelElement['kind'], patch: Partial<TesterLabelElement>) =>
    setDraft((current) => ({
      ...current,
      layout: { elements: current.layout.elements.map((e) => (e.kind === kind ? { ...e, ...patch } : e)) },
    }));

  const performSave = async () => {
    try {
      if (template) {
        await updateMutation.mutateAsync({ id: template.id, request: draft });
      } else {
        await createMutation.mutateAsync(draft);
      }
      void message.success('Đã lưu template tem thiết kế');
      onClose();
    } catch (error) {
      setErrors([apiError(error, 'Lưu template thất bại, vui lòng thử lại')]);
    }
  };

  const handleSave = () => {
    const result = draftSchema.safeParse(draft);
    if (!result.success) {
      setErrors(Array.from(new Set(result.error.issues.map((i) => i.message))));
      return;
    }
    setErrors([]);
    const inUse = template?.inUseStationCount ?? 0;
    if (inUse > 0) {
      Modal.confirm({
        title: 'Template đang được dùng',
        content: `Template đang dùng ở ${inUse} trạm — thay đổi áp dụng ngay cho lần in kế tiếp.`,
        okText: 'Vẫn lưu',
        cancelText: 'Hủy',
        onOk: performSave,
      });
      return;
    }
    void performSave();
  };

  const numberInput = (value: number | null | undefined, onChange: (v: number) => void, props?: { min?: number; max?: number; step?: number }) => (
    <InputNumber
      value={value ?? null}
      onChange={(v) => onChange(v ?? 0)}
      step={props?.step ?? 0.1}
      min={props?.min}
      max={props?.max}
      style={{ width: 96 }}
    />
  );

  const rotationSelect = (element: TesterLabelElement) => (
    <Select
      value={element.rotation}
      style={{ width: 84 }}
      onChange={(v) => updateElement(element.kind, { rotation: v })}
      options={[0, 90, 180, 270].map((v) => ({ value: v, label: `${v}°` }))}
    />
  );

  const form = (
    <div>
      <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', marginBottom: 12, alignItems: 'center' }}>
        <Input
          placeholder="Tên template"
          maxLength={200}
          style={{ width: 260 }}
          value={draft.name}
          onChange={(e) => setDraft({ ...draft, name: e.target.value })}
        />
        <span>Khổ tem (mm):</span>
        {numberInput(draft.labelWidthMm, (v) => setDraft({ ...draft, labelWidthMm: v }), { min: 10, max: 200, step: 1 })}
        <span>×</span>
        {numberInput(draft.labelHeightMm, (v) => setDraft({ ...draft, labelHeightMm: v }), { min: 5, max: 200, step: 1 })}
        <Checkbox checked={draft.isActive} onChange={(e) => setDraft({ ...draft, isActive: e.target.checked })}>
          Đang dùng
        </Checkbox>
      </div>

      <Table
        size="small"
        pagination={false}
        rowKey="kind"
        dataSource={draft.layout.elements}
        columns={[
          { title: 'Thông số', dataIndex: 'kind', render: (k: TesterLabelElement['kind']) => ELEMENT_LABELS[k] },
          { title: 'X (mm)', render: (_: unknown, e: TesterLabelElement) => numberInput(e.xMm, (v) => updateElement(e.kind, { xMm: v }), { min: 0 }) },
          { title: 'Y (mm)', render: (_: unknown, e: TesterLabelElement) => numberInput(e.yMm, (v) => updateElement(e.kind, { yMm: v }), { min: 0 }) },
          { title: 'Xoay', render: (_: unknown, e: TesterLabelElement) => rotationSelect(e) },
          {
            title: 'Chữ / QR',
            render: (_: unknown, e: TesterLabelElement) =>
              e.kind === 'QrCode' ? (
                <span>
                  Cạnh QR (mm): {numberInput(e.sizeMm, (v) => updateElement(e.kind, { sizeMm: v }), { min: 3, max: 100 })}
                </span>
              ) : (
                <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
                  {e.kind === 'StaticText' && (
                    <Input
                      value={e.text ?? ''}
                      maxLength={100}
                      style={{ width: 140 }}
                      onChange={(ev) => updateElement(e.kind, { text: ev.target.value })}
                    />
                  )}
                  <Select
                    showSearch
                    value={e.fontFamily ?? 'Tahoma'}
                    style={{ width: 150 }}
                    onChange={(v) => updateElement(e.kind, { fontFamily: v })}
                    options={FONT_FAMILIES.map((f) => ({ value: f, label: f }))}
                  />
                  {numberInput(e.fontSizePt, (v) => updateElement(e.kind, { fontSizePt: v }), { min: 1, max: 100, step: 0.5 })}
                  <span>pt</span>
                  <Checkbox checked={e.bold} onChange={(ev) => updateElement(e.kind, { bold: ev.target.checked })}>
                    Đậm
                  </Checkbox>
                </div>
              ),
          },
        ]}
      />

      <Typography.Paragraph type="secondary" style={{ marginTop: 8 }}>
        X/Y tính từ góc trên-trái của tem khi nhìn đúng chiều (đã dán lên dây), là góc trên-trái hình chữ nhật bao phần tử sau khi xoay.
        Model = Model của kế hoạch bỏ dấu "-" + Revision ghép liền (vd DA9601506C + B → DA9601506CB); QR = toàn bộ mã tem (không chứa Revision).
      </Typography.Paragraph>

      <Typography.Title level={5}>Xem trước (tỉ lệ thật, dữ liệu mẫu)</Typography.Title>
      <div style={{ overflowX: 'auto', paddingBottom: 8 }}>
        <LabelPreview draft={draft} />
      </div>
      <Typography.Text type="secondary">
        Xem trước chỉ gần đúng — kết quả chuẩn là tem "In thử" tại trạm (Station.Wpf, nút "CANH TEM QR").
      </Typography.Text>
      {warnings.map((w) => (
        <Alert key={w.key} type="warning" showIcon message={w.message} style={{ marginTop: 8 }} />
      ))}
      {errors.map((m) => (
        <Alert key={m} type="error" showIcon message={m} style={{ marginTop: 8 }} />
      ))}
    </div>
  );

  return (
    <Modal
      title={template ? `Sửa template tem: ${template.name}` : 'Thiết kế template tem mới'}
      open={open}
      onCancel={onClose}
      width={980}
      destroyOnHidden
      footer={
        <>
          <Button onClick={onClose}>Đóng</Button>
          <Button type="primary" loading={createMutation.isPending || updateMutation.isPending} onClick={handleSave}>
            Lưu
          </Button>
        </>
      }
    >
      {template ? (
        <Tabs
          items={[
            { key: 'design', label: 'Thiết kế', children: form },
            { key: 'history', label: 'Lịch sử sửa', children: <RevisionHistory templateId={template.id} /> },
          ]}
        />
      ) : (
        form
      )}
    </Modal>
  );
}
