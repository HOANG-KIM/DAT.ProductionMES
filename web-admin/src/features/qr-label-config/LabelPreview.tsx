import type { SaveDesignedTesterLabelTemplateRequest, TesterLabelElement } from '../../types/qrLabelConfig';
import { computeBox, elementText, getSampleQrMatrix } from './labelDesign';

/** 1 mm = 8 px trên màn hình (tem 70 mm -> 560 px). Xem trước theo tỉ lệ thật của tem, gần đúng — "In thử" tại trạm là kết quả chuẩn. */
const PIXELS_PER_MM = 8;
const MM_PER_INCH = 25.4;

function QrElement({ element }: { element: TesterLabelElement }) {
  const matrix = getSampleQrMatrix();
  const box = computeBox(element);
  const side = box.width;
  const moduleMm = side / matrix.count;
  const cells: string[] = [];
  for (let row = 0; row < matrix.count; row += 1) {
    for (let col = 0; col < matrix.count; col += 1) {
      if (matrix.isDark(row, col)) {
        cells.push(`M${(col * moduleMm).toFixed(4)} ${(row * moduleMm).toFixed(4)}h${moduleMm.toFixed(4)}v${moduleMm.toFixed(4)}h${(-moduleMm).toFixed(4)}z`);
      }
    }
  }
  const cx = box.boxX + box.boxWidth / 2;
  const cy = box.boxY + box.boxHeight / 2;
  return (
    <g transform={`translate(${cx} ${cy}) rotate(${element.rotation}) translate(${-side / 2} ${-side / 2})`}>
      <path d={cells.join('')} fill="#000" shapeRendering="crispEdges" />
    </g>
  );
}

function TextElement({ element }: { element: TesterLabelElement }) {
  const box = computeBox(element);
  const fontSizeMm = (((element.fontSizePt ?? 6) * MM_PER_INCH) / 72);
  const cx = box.boxX + box.boxWidth / 2;
  const cy = box.boxY + box.boxHeight / 2;
  return (
    <g transform={`translate(${cx} ${cy}) rotate(${element.rotation})`}>
      <text
        x={-box.width / 2}
        y={-box.height / 2}
        fontFamily={`"${element.fontFamily ?? 'Tahoma'}", sans-serif`}
        fontSize={fontSizeMm}
        fontWeight={element.bold ? 'bold' : 'normal'}
        dominantBaseline="text-before-edge"
        fill="#000"
        style={{ whiteSpace: 'pre' }}
      >
        {elementText(element)}
      </text>
    </g>
  );
}

/** Ảnh xem trước tem theo tỉ lệ thật (SVG theo mm) với dữ liệu mẫu; viền nét đứt = khổ tem. */
export function LabelPreview({ draft }: { draft: SaveDesignedTesterLabelTemplateRequest }) {
  const { labelWidthMm: width, labelHeightMm: height } = draft;
  return (
    <svg
      role="img"
      aria-label="Xem trước tem"
      width={width * PIXELS_PER_MM}
      height={height * PIXELS_PER_MM}
      viewBox={`0 0 ${width} ${height}`}
      style={{ background: '#fff', border: '1px dashed #888', maxWidth: '100%' }}
    >
      {draft.layout.elements.map((element) =>
        element.kind === 'QrCode' ? <QrElement key={element.kind} element={element} /> : <TextElement key={element.kind} element={element} />,
      )}
    </svg>
  );
}
