import qrcode from 'qrcode-generator';
import type {
  PackingLabelElement,
  PackingLabelElementKind,
  SavePackingLabelTemplateRequest,
} from '../../types/packingLabelTemplate';

/** Độ phân giải máy in nhãn (BIXOLON SLP-TX403 = 300 dpi) — mô phỏng cỡ ô QR. */
export const PRINTER_DPI = 300;
/** Ô QR nhỏ hơn 4 chấm (~0,33 mm ở 300 dpi) thì cảnh báo — cùng ngưỡng tem thông điện (US-31). */
export const MIN_MODULE_DOTS = 4;
/** Lưới bắt khi kéo thả (US-38/AC4, quyết định 8). Giữ Alt để tắt. */
export const SNAP_MM = 0.5;

const MM_PER_INCH = 25.4;
/** Chiều cao dòng ≈ 1,2 lần cỡ chữ (khớp `Font.GetHeight` của GDI+ với Tahoma ~1,207). */
const LINE_HEIGHT_FACTOR = 1.2;

export const ELEMENT_LABELS: Record<PackingLabelElementKind, string> = {
  Text: 'Chữ',
  Line: 'Đường kẻ',
  Rectangle: 'Khung',
  QrCode: 'QR',
};

/** Dữ liệu mẫu xem trước — khớp `PackingLabelLayoutHelper.SampleData` (backend). */
export const SAMPLE_DATA = {
  model: 'DA9601506C',
  partName: 'ASSY WIRE HARNESS',
  manufacturer: 'DAT',
  packingQuantity: 100,
  grossWeight: 5.2,
  boxNo: 1,
  lineName: 'SELIM1',
  workStationName: 'PACKING',
  customer: 'SELIM',
  lot: 'LOT-SAMPLE',
  operatorNames: 'Nguyen Van A',
};

const pad = (value: number) => String(value).padStart(2, '0');

/** Số tuần ISO 8601 (tuần bắt đầu thứ 2) — khớp `ISOWeek.GetWeekOfYear` của token `{{Week}}`. */
export function isoWeek(date: Date): number {
  const d = new Date(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()));
  const day = d.getUTCDay() || 7;
  d.setUTCDate(d.getUTCDate() + 4 - day);
  const yearStart = new Date(Date.UTC(d.getUTCFullYear(), 0, 1));
  return Math.ceil(((d.getTime() - yearStart.getTime()) / 86400000 + 1) / 7);
}

/** Giá trị thay cho từng token (khớp `PackingLabelGenerator.BuildReplacements`). */
export function sampleReplacements(now: Date = new Date()): Record<string, string> {
  const date = `${pad(now.getDate())}/${pad(now.getMonth() + 1)}/${now.getFullYear()}`;
  return {
    '{{Model}}': SAMPLE_DATA.model,
    '{{PartName}}': SAMPLE_DATA.partName,
    '{{Manufacturer}}': SAMPLE_DATA.manufacturer,
    '{{PackingQuantity}}': String(SAMPLE_DATA.packingQuantity),
    '{{GrossWeight}}': String(SAMPLE_DATA.grossWeight),
    '{{BoxNo}}': String(SAMPLE_DATA.boxNo),
    '{{PackedAt}}': `${date} ${pad(now.getHours())}:${pad(now.getMinutes())}`,
    '{{PackedDate}}': date,
    '{{Week}}': String(isoWeek(now)),
    '{{LineName}}': SAMPLE_DATA.lineName,
    '{{WorkStationName}}': SAMPLE_DATA.workStationName,
    '{{Customer}}': SAMPLE_DATA.customer,
    '{{Lot}}': SAMPLE_DATA.lot,
    '{{OperatorNames}}': SAMPLE_DATA.operatorNames,
  };
}

const TOKEN_PATTERN = /\{\{[^{}]*\}\}/g;

export function mergeTokens(text: string, replacements: Record<string, string>): string {
  return text.replace(TOKEN_PATTERN, (token) => replacements[token] ?? token);
}

/** Token sai trong các hộp chữ (AC3) — `{{QrCode}}` cũng sai vì QR là phần tử riêng. */
export function findInvalidTokens(elements: PackingLabelElement[], validTokens: string[]): string[] {
  const valid = new Set(validTokens.filter((t) => t !== '{{QrCode}}'));
  const invalid = new Set<string>();
  for (const element of elements) {
    if (element.kind !== 'Text' || !element.text) continue;
    for (const match of element.text.match(TOKEN_PATTERN) ?? []) {
      if (!valid.has(match)) invalid.add(match);
    }
  }
  return Array.from(invalid);
}

/** Nội dung QR mẫu — khớp `PackingLabelGenerator.BuildQrContent` (US-28): Model\Lot\Số thùng\Nhân viên\Số lượng\yyyyMMdd. */
function sampleQrContent(now: Date): string {
  const ymd = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}`;
  return [SAMPLE_DATA.model, SAMPLE_DATA.lot, SAMPLE_DATA.boxNo, SAMPLE_DATA.operatorNames, SAMPLE_DATA.packingQuantity, ymd].join('\\');
}

let cachedQr: { count: number; isDark: (row: number, col: number) => boolean } | null = null;

/** Ma trận QR mẫu — ECC M, chế độ byte (khớp QR tem thùng US-28). */
export function getSampleQrMatrix() {
  if (!cachedQr) {
    const qr = qrcode(0, 'M');
    qr.addData(sampleQrContent(new Date()), 'Byte');
    qr.make();
    cachedQr = { count: qr.getModuleCount(), isDark: (r, c) => qr.isDark(r, c) };
  }
  return cachedQr;
}

/** Cỡ 1 ô QR (chấm in) = floor(cạnh / số ô) — giống trạm vẽ. */
export function qrModuleDots(sizeMm: number, count: number): number {
  return Math.floor(((sizeMm / MM_PER_INCH) * PRINTER_DPI) / count + 1e-9);
}

export const ptToMm = (pt: number) => (pt * MM_PER_INCH) / 72;

export const textLineHeightMm = (pt: number) => ptToMm(pt) * LINE_HEIGHT_FACTOR;

let measureCanvas: HTMLCanvasElement | null = null;

/** Bề rộng chữ (mm) đo bằng canvas với font thật của trình duyệt — gần đúng, "In thử" tại trạm là chuẩn. */
export function measureTextWidthMm(text: string, fontFamily: string, fontSizePt: number, bold: boolean): number {
  const fontSizeMm = ptToMm(fontSizePt);
  measureCanvas ??= document.createElement('canvas');
  const context = measureCanvas.getContext('2d');
  if (!context) return text.length * fontSizeMm * 0.55;
  const reference = 100;
  context.font = `${bold ? 'bold ' : ''}${reference}px "${fontFamily}", sans-serif`;
  return (context.measureText(text).width / reference) * fontSizeMm;
}

export interface Bounds {
  x: number;
  y: number;
  width: number;
  height: number;
}

/** Hình chữ nhật bao phần tử trên tem (mm) — dùng cho chọn/kéo thả và cảnh báo tràn khổ. */
export function elementBounds(element: PackingLabelElement): Bounds {
  switch (element.kind) {
    case 'Line': {
      const length = element.lengthMm ?? 0;
      const t = element.thicknessMm ?? 0.3;
      return element.orientation === 'Vertical'
        ? { x: element.xMm - t / 2, y: element.yMm, width: t, height: length }
        : { x: element.xMm, y: element.yMm - t / 2, width: length, height: t };
    }
    case 'QrCode': {
      const size = element.sizeMm ?? 0;
      return { x: element.xMm, y: element.yMm, width: size, height: size };
    }
    default:
      return { x: element.xMm, y: element.yMm, width: element.widthMm ?? 0, height: element.heightMm ?? 0 };
  }
}

export interface DesignWarning {
  key: string;
  message: string;
}

/** Cảnh báo (KHÔNG chặn lưu — AC4): tràn khổ tem, QR quá nhỏ, token sai, chữ phải tự co nhiều. */
export function computeWarnings(draft: SavePackingLabelTemplateRequest, validTokens: string[], replacements: Record<string, string>): DesignWarning[] {
  const warnings: DesignWarning[] = [];
  const epsilon = 0.05;
  draft.layout.elements.forEach((element, index) => {
    const label = `${ELEMENT_LABELS[element.kind]} #${index + 1}`;
    const b = elementBounds(element);
    if (b.x < -epsilon || b.y < -epsilon || b.x + b.width > draft.labelWidthMm + epsilon || b.y + b.height > draft.labelHeightMm + epsilon) {
      warnings.push({ key: `overflow-${index}`, message: `${label} tràn ra ngoài khổ tem.` });
    }
    if (element.kind === 'QrCode') {
      const dots = qrModuleDots(element.sizeMm ?? 0, getSampleQrMatrix().count);
      if (dots < MIN_MODULE_DOTS) {
        warnings.push({ key: `qr-small-${index}`, message: `${label}: QR quá nhỏ — có thể không quét được (mỗi ô nhỏ hơn 0,33 mm).` });
      }
    }
    if (element.kind === 'Text' && element.text) {
      const sizePt = element.fontSizePt ?? 9;
      const swap = element.rotation === 90 || element.rotation === 270;
      const boxWidth = swap ? (element.heightMm ?? 0) : (element.widthMm ?? 0);
      const textWidth = measureTextWidthMm(mergeTokens(element.text, replacements), element.fontFamily ?? 'Tahoma', sizePt, element.bold);
      if (boxWidth > 0 && textWidth > boxWidth * 1.5) {
        warnings.push({ key: `shrink-${index}`, message: `${label}: chữ dài hơn hộp nhiều, sẽ tự co nhỏ khi in — nới rộng hộp hoặc giảm cỡ chữ.` });
      }
    }
  });
  const invalid = findInvalidTokens(draft.layout.elements, validTokens);
  if (invalid.length > 0) {
    warnings.push({ key: 'tokens', message: `Token không hợp lệ (sẽ in nguyên văn): ${invalid.join(', ')}` });
  }
  return warnings;
}

/** Phần tử mới khi bấm "Thêm" — đặt gần góc trên-trái tem. */
export function createElement(kind: PackingLabelElementKind): PackingLabelElement {
  switch (kind) {
    case 'Line':
      return { kind, xMm: 2, yMm: 10, lengthMm: 30, orientation: 'Horizontal', thicknessMm: 0.3, bold: false, rotation: 0 };
    case 'Rectangle':
      return { kind, xMm: 2, yMm: 2, widthMm: 30, heightMm: 15, thicknessMm: 0.3, bold: false, rotation: 0 };
    case 'QrCode':
      return { kind, xMm: 2, yMm: 2, sizeMm: 20, bold: false, rotation: 0 };
    default:
      return {
        kind,
        xMm: 2,
        yMm: 2,
        widthMm: 30,
        heightMm: 6,
        text: 'Chữ mới',
        fontFamily: 'Tahoma',
        fontSizePt: 10,
        bold: false,
        horizontalAlign: 'Left',
        verticalAlign: 'Middle',
        rotation: 0,
      };
  }
}

export function createDefaultDraft(): SavePackingLabelTemplateRequest {
  return {
    name: '',
    isActive: true,
    labelWidthMm: 80,
    labelHeightMm: 45,
    layout: {
      elements: [
        { ...createElement('Rectangle'), xMm: 1, yMm: 1, widthMm: 78, heightMm: 43, thicknessMm: 0.4 },
        { ...createElement('Text'), xMm: 3, yMm: 3, widthMm: 74, heightMm: 8, text: '{{Model}}', fontSizePt: 14, bold: true, horizontalAlign: 'Center' },
      ],
    },
  };
}

/** Làm tròn 0,1 mm (khớp chuẩn hoá ở server). */
export const round1 = (value: number) => Math.round(value * 10) / 10;

export const snap = (value: number, enabled: boolean) => (enabled ? Math.round(value / SNAP_MM) * SNAP_MM : round1(value));
