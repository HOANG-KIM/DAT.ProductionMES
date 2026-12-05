import qrcode from 'qrcode-generator';
import type { SaveDesignedTesterLabelTemplateRequest, TesterLabelElement, TesterLabelElementKind } from '../../types/qrLabelConfig';

/** Dữ liệu mẫu xem trước — khớp `TesterLabelSamples` (backend, US-31 AC2). */
/** US-32: chữ Model mẫu = Model + Revision mẫu ghép liền (khớp `TesterLabelSamples.ModelText`, vd DA9601506C + B). */
export const SAMPLE_MODEL = 'DA9601506CB';
export const SAMPLE_QR = 'LQDA9601506CSK86L330131QRINLPF113001/20260303013345/20260303013423/A165-00001-00005-00001/0000000000/';

/** Độ phân giải máy in dùng để mô phỏng cỡ ô QR (BIXOLON SLP-TX403 = 300 dpi). */
export const PRINTER_DPI = 300;
/** Ô QR nhỏ hơn mức này (4 chấm ở 300 dpi) thì cảnh báo — khớp AC5. */
export const MIN_MODULE_DOTS = 4;
/** Viền trắng tối thiểu quanh QR (theo ô) — AC5. */
export const QUIET_ZONE_MODULES = 2;

const MM_PER_INCH = 25.4;
/** Chiều cao dòng ≈ 1,2 lần cỡ chữ (Tahoma ~1,207). Xem trước chỉ gần đúng — "In thử" tại trạm là chuẩn. */
const LINE_HEIGHT_FACTOR = 1.2;

export const ELEMENT_LABELS: Record<TesterLabelElementKind, string> = {
  StaticText: 'Chữ cố định',
  Model: 'Model',
  QrCode: 'QR',
};

/** Font thường có trên Windows (người dùng chọn trong danh sách — AC2). */
export const FONT_FAMILIES = [
  'Tahoma',
  'Arial',
  'Arial Narrow',
  'Calibri',
  'Segoe UI',
  'Verdana',
  'Microsoft Sans Serif',
  'Times New Roman',
  'Consolas',
  'Courier New',
  'Lucida Console',
];

export function createDefaultDraft(): SaveDesignedTesterLabelTemplateRequest {
  return {
    name: '',
    isActive: true,
    labelWidthMm: 70,
    labelHeightMm: 15,
    layout: {
      elements: [
        { kind: 'StaticText', xMm: 1, yMm: 1, rotation: 0, fontFamily: 'Tahoma', fontSizePt: 6, bold: true, text: 'SELIM ELEC.' },
        { kind: 'Model', xMm: 1, yMm: 6, rotation: 0, fontFamily: 'Tahoma', fontSizePt: 7, bold: false },
        { kind: 'QrCode', xMm: 44, yMm: 1.5, rotation: 0, bold: false, sizeMm: 12 },
      ],
    },
  };
}

/** Số ô mỗi cạnh của QR mẫu — chế độ chữ-số, ECC L (nếu có ký tự ngoài bộ chữ-số thì rơi về byte). */
export function buildQrMatrix(content: string): { count: number; isDark: (row: number, col: number) => boolean } {
  const qr = qrcode(0, 'L');
  try {
    qr.addData(content, 'Alphanumeric');
    qr.make();
  } catch {
    const fallback = qrcode(0, 'L');
    fallback.addData(content, 'Byte');
    fallback.make();
    return { count: fallback.getModuleCount(), isDark: (r, c) => fallback.isDark(r, c) };
  }
  return { count: qr.getModuleCount(), isDark: (r, c) => qr.isDark(r, c) };
}

let cachedMatrix: ReturnType<typeof buildQrMatrix> | null = null;
export function getSampleQrMatrix() {
  cachedMatrix ??= buildQrMatrix(SAMPLE_QR);
  return cachedMatrix;
}

let measureCanvas: HTMLCanvasElement | null = null;

/** Bề rộng chữ (mm) đo bằng canvas với font thật của trình duyệt. */
export function measureTextWidthMm(text: string, fontFamily: string, fontSizePt: number, bold: boolean): number {
  measureCanvas ??= document.createElement('canvas');
  const context = measureCanvas.getContext('2d');
  const fontSizeMm = (fontSizePt * MM_PER_INCH) / 72;
  if (!context) return text.length * fontSizeMm * 0.55;
  const reference = 100;
  context.font = `${bold ? 'bold ' : ''}${reference}px "${fontFamily}", sans-serif`;
  return (context.measureText(text).width / reference) * fontSizeMm;
}

export interface ElementBox {
  /** Kích thước chưa xoay (mm). */
  width: number;
  height: number;
  /** Góc trên-trái hình chữ nhật bao SAU khi xoay (mm) = (xMm, yMm). */
  boxX: number;
  boxY: number;
  boxWidth: number;
  boxHeight: number;
  /** Chỉ QR: cạnh thực vẽ (mm) khi mỗi ô là số nguyên chấm in, và cỡ ô (chấm). */
  moduleDots?: number;
}

export function elementText(element: TesterLabelElement): string {
  return element.kind === 'Model' ? SAMPLE_MODEL : (element.text ?? '');
}

export function computeBox(element: TesterLabelElement): ElementBox {
  let width: number;
  let height: number;
  let moduleDots: number | undefined;
  if (element.kind === 'QrCode') {
    const count = getSampleQrMatrix().count;
    moduleDots = Math.floor(((element.sizeMm ?? 0) / MM_PER_INCH) * PRINTER_DPI / count + 1e-9);
    const drawnDots = Math.max(1, moduleDots) * count;
    width = (drawnDots / PRINTER_DPI) * MM_PER_INCH;
    height = width;
  } else {
    const sizePt = element.fontSizePt ?? 6;
    width = measureTextWidthMm(elementText(element), element.fontFamily ?? 'Tahoma', sizePt, element.bold);
    height = ((sizePt * MM_PER_INCH) / 72) * LINE_HEIGHT_FACTOR;
  }
  const swap = element.rotation === 90 || element.rotation === 270;
  return {
    width,
    height,
    boxX: element.xMm,
    boxY: element.yMm,
    boxWidth: swap ? height : width,
    boxHeight: swap ? width : height,
    moduleDots,
  };
}

export interface DesignWarning {
  key: string;
  message: string;
}

/** Cảnh báo (KHÔNG chặn lưu — AC2): tràn khỏi khổ tem, chồng nhau, QR quá nhỏ / sát mép. */
export function computeWarnings(draft: SaveDesignedTesterLabelTemplateRequest): DesignWarning[] {
  const warnings: DesignWarning[] = [];
  const boxes = draft.layout.elements.map((e) => ({ element: e, box: computeBox(e) }));
  const epsilon = 0.01;

  for (const { element, box } of boxes) {
    const label = ELEMENT_LABELS[element.kind];
    if (
      box.boxX < -epsilon ||
      box.boxY < -epsilon ||
      box.boxX + box.boxWidth > draft.labelWidthMm + epsilon ||
      box.boxY + box.boxHeight > draft.labelHeightMm + epsilon
    ) {
      warnings.push({ key: `overflow-${element.kind}`, message: `${label} tràn ra ngoài khổ tem.` });
    }

    if (element.kind === 'QrCode' && box.moduleDots !== undefined) {
      if (box.moduleDots < MIN_MODULE_DOTS) {
        warnings.push({ key: 'qr-small', message: 'QR quá nhỏ — có thể không quét được (mỗi ô nhỏ hơn 0,33 mm).' });
      }
      const margin = (QUIET_ZONE_MODULES * Math.max(1, box.moduleDots) * MM_PER_INCH) / PRINTER_DPI;
      if (
        box.boxX < margin - epsilon ||
        box.boxY < margin - epsilon ||
        box.boxX + box.boxWidth + margin > draft.labelWidthMm + epsilon ||
        box.boxY + box.boxHeight + margin > draft.labelHeightMm + epsilon
      ) {
        warnings.push({ key: 'qr-quiet', message: 'QR sát mép tem — viền trắng quanh QR chưa đủ 2 ô, có thể khó quét.' });
      }
    }
  }

  for (let i = 0; i < boxes.length; i += 1) {
    for (let j = i + 1; j < boxes.length; j += 1) {
      const a = boxes[i].box;
      const b = boxes[j].box;
      const overlap =
        a.boxX < b.boxX + b.boxWidth - epsilon &&
        b.boxX < a.boxX + a.boxWidth - epsilon &&
        a.boxY < b.boxY + b.boxHeight - epsilon &&
        b.boxY < a.boxY + a.boxHeight - epsilon;
      if (overlap) {
        warnings.push({
          key: `overlap-${boxes[i].element.kind}-${boxes[j].element.kind}`,
          message: `${ELEMENT_LABELS[boxes[i].element.kind]} và ${ELEMENT_LABELS[boxes[j].element.kind]} chồng lên nhau.`,
        });
      }
    }
  }

  return warnings;
}
