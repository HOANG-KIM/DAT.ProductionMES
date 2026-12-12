import { useRef } from 'react';
import type { KeyboardEvent, PointerEvent } from 'react';
import type { PackingLabelElement, SavePackingLabelTemplateRequest } from '../../types/packingLabelTemplate';
import {
  elementBounds,
  getSampleQrMatrix,
  measureTextWidthMm,
  mergeTokens,
  ptToMm,
  qrModuleDots,
  round1,
  snap,
  textLineHeightMm,
  PRINTER_DPI,
} from './packingLabelDesign';

/** 1 mm = 10 px trên màn hình (tem 80 mm -> 800 px). */
const PIXELS_PER_MM = 10;
const MM_PER_INCH = 25.4;
/** Cạnh ô kéo đổi kích thước (mm). */
const HANDLE_MM = 1.6;

type DragMode = 'move' | 'resize';

interface DragState {
  mode: DragMode;
  index: number;
  startX: number;
  startY: number;
  original: PackingLabelElement;
}

interface Props {
  draft: SavePackingLabelTemplateRequest;
  replacements: Record<string, string>;
  selectedIndex: number | null;
  readOnly: boolean;
  onSelect: (index: number | null) => void;
  onChange: (index: number, element: PackingLabelElement) => void;
}

function TextShape({ element, replacements }: { element: PackingLabelElement; replacements: Record<string, string> }) {
  const text = mergeTokens(element.text ?? '', replacements);
  const width = element.widthMm ?? 0;
  const height = element.heightMm ?? 0;
  const swap = element.rotation === 90 || element.rotation === 270;
  const localWidth = swap ? height : width;
  const localHeight = swap ? width : height;
  const family = element.fontFamily ?? 'Tahoma';
  let sizePt = element.fontSizePt ?? 9;
  let textWidth = measureTextWidthMm(text, family, sizePt, element.bold);
  // AC3: chữ dài hơn hộp -> tự co cỡ chữ cho vừa (giống trạm in).
  if (textWidth > localWidth && textWidth > 0 && localWidth > 0) {
    sizePt = Math.max(1, sizePt * (localWidth / textWidth) * 0.98);
    textWidth = measureTextWidthMm(text, family, sizePt, element.bold);
  }
  const textHeight = textLineHeightMm(sizePt);
  const offsetX = element.horizontalAlign === 'Center' ? (localWidth - textWidth) / 2 : element.horizontalAlign === 'Right' ? localWidth - textWidth : 0;
  const offsetY = element.verticalAlign === 'Top' ? 0 : element.verticalAlign === 'Bottom' ? localHeight - textHeight : (localHeight - textHeight) / 2;
  const cx = element.xMm + width / 2;
  const cy = element.yMm + height / 2;
  return (
    <g transform={`translate(${cx} ${cy}) rotate(${element.rotation})`}>
      <text
        x={-localWidth / 2 + offsetX}
        y={-localHeight / 2 + offsetY + (textHeight - ptToMm(sizePt)) / 2}
        fontFamily={`"${family}", sans-serif`}
        fontSize={ptToMm(sizePt)}
        fontWeight={element.bold ? 'bold' : 'normal'}
        dominantBaseline="text-before-edge"
        fill="#000"
        style={{ whiteSpace: 'pre', userSelect: 'none' }}
      >
        {text}
      </text>
    </g>
  );
}

function QrShape({ element }: { element: PackingLabelElement }) {
  const matrix = getSampleQrMatrix();
  const dots = Math.max(1, qrModuleDots(element.sizeMm ?? 0, matrix.count));
  const moduleMm = (dots / PRINTER_DPI) * MM_PER_INCH;
  const cells: string[] = [];
  for (let row = 0; row < matrix.count; row += 1) {
    for (let col = 0; col < matrix.count; col += 1) {
      if (matrix.isDark(row, col)) {
        cells.push(`M${(element.xMm + col * moduleMm).toFixed(3)} ${(element.yMm + row * moduleMm).toFixed(3)}h${moduleMm.toFixed(3)}v${moduleMm.toFixed(3)}h${(-moduleMm).toFixed(3)}z`);
      }
    }
  }
  return <path d={cells.join('')} fill="#000" shapeRendering="crispEdges" />;
}

function Shape({ element, replacements }: { element: PackingLabelElement; replacements: Record<string, string> }) {
  switch (element.kind) {
    case 'Line': {
      const b = elementBounds(element);
      return <rect x={b.x} y={b.y} width={b.width} height={b.height} fill="#000" shapeRendering="crispEdges" />;
    }
    case 'Rectangle': {
      const t = element.thicknessMm ?? 0.3;
      const w = element.widthMm ?? 0;
      const h = element.heightMm ?? 0;
      // Viền vẽ phía trong hình chữ nhật (giống trạm in).
      return <rect x={element.xMm + t / 2} y={element.yMm + t / 2} width={Math.max(0, w - t)} height={Math.max(0, h - t)} fill="none" stroke="#000" strokeWidth={t} />;
    }
    case 'QrCode':
      return <QrShape element={element} />;
    default:
      return <TextShape element={element} replacements={replacements} />;
  }
}

/** Kéo góc dưới-phải: chữ/khung đổi rộng-cao, QR đổi cạnh (luôn vuông), đường kẻ đổi chiều dài. */
function resizeElement(original: PackingLabelElement, dx: number, dy: number, snapOn: boolean): PackingLabelElement {
  switch (original.kind) {
    case 'Line':
      return original.orientation === 'Vertical'
        ? { ...original, lengthMm: Math.max(0.5, snap((original.lengthMm ?? 0) + dy, snapOn)) }
        : { ...original, lengthMm: Math.max(0.5, snap((original.lengthMm ?? 0) + dx, snapOn)) };
    case 'QrCode':
      return { ...original, sizeMm: Math.max(3, snap((original.sizeMm ?? 0) + Math.max(dx, dy), snapOn)) };
    default:
      return {
        ...original,
        widthMm: Math.max(0.5, snap((original.widthMm ?? 0) + dx, snapOn)),
        heightMm: Math.max(0.5, snap((original.heightMm ?? 0) + dy, snapOn)),
      };
  }
}

/**
 * Xem trước tem theo tỉ lệ thật + kéo thả (US-38/AC4): bấm để chọn, kéo để di chuyển, kéo ô vuông góc dưới-phải để đổi kích thước,
 * bắt lưới 0,5 mm (giữ Alt để tắt), phím mũi tên dịch 0,1 mm (Shift: 1 mm), Esc bỏ chọn.
 */
export function PackingLabelCanvas({ draft, replacements, selectedIndex, readOnly, onSelect, onChange }: Props) {
  const svgRef = useRef<SVGSVGElement>(null);
  const dragRef = useRef<DragState | null>(null);
  const { labelWidthMm: width, labelHeightMm: height } = draft;

  const toMm = (event: PointerEvent) => {
    const svg = svgRef.current;
    const matrix = svg?.getScreenCTM();
    if (!svg || !matrix) return { x: 0, y: 0 };
    const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
    return { x: point.x, y: point.y };
  };

  const startDrag = (event: PointerEvent, index: number, mode: DragMode) => {
    event.stopPropagation();
    onSelect(index);
    svgRef.current?.focus();
    if (readOnly) return;
    const p = toMm(event);
    dragRef.current = { mode, index, startX: p.x, startY: p.y, original: { ...draft.layout.elements[index] } };
    (event.target as Element).setPointerCapture?.(event.pointerId);
  };

  const handlePointerMove = (event: PointerEvent) => {
    const drag = dragRef.current;
    if (!drag) return;
    const p = toMm(event);
    const dx = p.x - drag.startX;
    const dy = p.y - drag.startY;
    const snapOn = !event.altKey;
    const next =
      drag.mode === 'move'
        ? { ...drag.original, xMm: snap(drag.original.xMm + dx, snapOn), yMm: snap(drag.original.yMm + dy, snapOn) }
        : resizeElement(drag.original, dx, dy, snapOn);
    onChange(drag.index, next);
  };

  const endDrag = () => {
    dragRef.current = null;
  };

  const handleKeyDown = (event: KeyboardEvent<SVGSVGElement>) => {
    if (event.key === 'Escape') {
      onSelect(null);
      return;
    }
    if (selectedIndex === null || readOnly) return;
    const step = event.shiftKey ? 1 : 0.1;
    const delta: Record<string, [number, number]> = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, -step], ArrowDown: [0, step] };
    const move = delta[event.key];
    if (!move) return;
    event.preventDefault();
    const element = draft.layout.elements[selectedIndex];
    onChange(selectedIndex, { ...element, xMm: round1(element.xMm + move[0]), yMm: round1(element.yMm + move[1]) });
  };

  const selected = selectedIndex !== null ? draft.layout.elements[selectedIndex] : null;
  const selectedBounds = selected ? elementBounds(selected) : null;
  const margin = 3;

  return (
    <svg
      ref={svgRef}
      role="img"
      aria-label="Xem trước tem thùng"
      tabIndex={0}
      width={(width + margin * 2) * PIXELS_PER_MM}
      height={(height + margin * 2) * PIXELS_PER_MM}
      viewBox={`${-margin} ${-margin} ${width + margin * 2} ${height + margin * 2}`}
      style={{ background: '#f0f0f0', outline: 'none', maxWidth: '100%', touchAction: 'none' }}
      onPointerMove={handlePointerMove}
      onPointerUp={endDrag}
      onPointerLeave={endDrag}
      onPointerDown={() => onSelect(null)}
      onKeyDown={handleKeyDown}
    >
      <rect x={0} y={0} width={width} height={height} fill="#fff" stroke="#888" strokeWidth={0.15} strokeDasharray="0.8 0.5" />
      {draft.layout.elements.map((element, index) => {
        const b = elementBounds(element);
        // Vùng bấm tối thiểu 1,5 mm để chọn được đường kẻ mảnh.
        const hitPad = Math.max(0, (1.5 - Math.min(b.width, b.height)) / 2);
        return (
          <g key={index} onPointerDown={(e) => startDrag(e, index, 'move')} style={{ cursor: readOnly ? 'pointer' : 'move' }}>
            <Shape element={element} replacements={replacements} />
            <rect x={b.x - hitPad} y={b.y - hitPad} width={b.width + hitPad * 2} height={b.height + hitPad * 2} fill="transparent" />
          </g>
        );
      })}
      {selected && selectedBounds && (
        <g pointerEvents="none">
          <rect
            x={selectedBounds.x}
            y={selectedBounds.y}
            width={selectedBounds.width}
            height={selectedBounds.height}
            fill="rgba(22,119,255,0.08)"
            stroke="#1677ff"
            strokeWidth={0.2}
            strokeDasharray="0.6 0.4"
          />
        </g>
      )}
      {selected && selectedBounds && !readOnly && (
        <rect
          x={selectedBounds.x + selectedBounds.width - HANDLE_MM / 2}
          y={selectedBounds.y + selectedBounds.height - HANDLE_MM / 2}
          width={HANDLE_MM}
          height={HANDLE_MM}
          fill="#1677ff"
          style={{ cursor: 'nwse-resize' }}
          onPointerDown={(e) => startDrag(e, selectedIndex!, 'resize')}
        />
      )}
    </svg>
  );
}
