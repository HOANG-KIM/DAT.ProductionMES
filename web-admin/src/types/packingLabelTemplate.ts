/** Type khớp DTO mẫu tem đóng thùng Thiết kế (`ProductionMES.Application/DTOs/PackingLabelTemplates/`, US-38). */

export type PackingLabelTemplateType = 'Excel' | 'Designed';

export type PackingLabelElementKind = 'Text' | 'Line' | 'Rectangle' | 'QrCode';

export type PackingLabelHorizontalAlign = 'Left' | 'Center' | 'Right';

export type PackingLabelVerticalAlign = 'Top' | 'Middle' | 'Bottom';

export type PackingLabelLineOrientation = 'Horizontal' | 'Vertical';

/**
 * Khớp `PackingLabelElementDto` — toạ độ mm từ góc trên-trái tem. Text: x/y/width/height + chữ; Line: x/y (TÂM nét) + length +
 * orientation + thickness; Rectangle: x/y/width/height + thickness (viền vẽ phía trong); QrCode: x/y + sizeMm.
 */
export interface PackingLabelElement {
  kind: PackingLabelElementKind;
  xMm: number;
  yMm: number;
  widthMm?: number | null;
  heightMm?: number | null;
  lengthMm?: number | null;
  orientation?: PackingLabelLineOrientation | null;
  thicknessMm?: number | null;
  sizeMm?: number | null;
  text?: string | null;
  fontFamily?: string | null;
  fontSizePt?: number | null;
  bold: boolean;
  horizontalAlign?: PackingLabelHorizontalAlign | null;
  verticalAlign?: PackingLabelVerticalAlign | null;
  rotation: number;
}

export interface PackingLabelLayout {
  elements: PackingLabelElement[];
}

/** Khớp `PackingLabelTemplateDto`. */
export interface PackingLabelTemplate {
  id: number;
  name: string;
  isActive: boolean;
  labelWidthMm: number;
  labelHeightMm: number;
  layout: PackingLabelLayout;
  updatedAtUtc: string;
  updatedByUserName: string | null;
  inUseModels: string[];
}

/** Khớp `SavePackingLabelTemplateRequest`. */
export interface SavePackingLabelTemplateRequest {
  name: string;
  isActive: boolean;
  labelWidthMm: number;
  labelHeightMm: number;
  layout: PackingLabelLayout;
}

/** Khớp `PackingLabelTemplateRevisionDto`. */
export interface PackingLabelTemplateRevision {
  id: number;
  templateId: number;
  changedAtUtc: string;
  changedByUserName: string | null;
  action: string;
  beforeJson: string | null;
  afterJson: string;
}

/** Khớp `PackingLabelCalibrationDto`. */
export interface PackingLabelCalibration {
  workStationId: number;
  workStationName: string;
  offsetXMm: number;
  offsetYMm: number;
  rotate180: boolean;
  updatedAtUtc: string | null;
  updatedByUserName: string | null;
}

/** Khớp `UpdatePackingLabelCalibrationRequest`. */
export interface UpdatePackingLabelCalibrationRequest {
  offsetXMm: number;
  offsetYMm: number;
  rotate180: boolean;
}
