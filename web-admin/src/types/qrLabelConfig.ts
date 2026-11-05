/**
 * Type khớp DTO cấu hình tem QR trạm thông điện backend (`ProductionMES.Application/DTOs/QrLabels/`, US-29/FR-29).
 */

/** Khớp `QrLabelSettingsDto` — hằng số chung của mã QR cho mọi Model (AC2). */
export interface QrLabelSettings {
  industryCode: string;
  supplierCode: string;
  classificationCode: string;
  productionPlaceCode: string;
  itemCount: string;
  inspectionItemCode: string;
  measuredValue: string;
  upperLimit: string;
  lowerLimit: string;
  reworkHistory: string;
  /** Năm ứng với ký tự `A` của mã năm (mặc định 2015, đếm liền đủ 26 chữ cái). */
  yearCodeBaseYear: number;
}

/** Khớp `QrLabelLineCodeDto`. */
export interface QrLabelLineCode {
  lineId: number;
  lineName: string;
  /** null/rỗng = chưa cấu hình. */
  code: string | null;
}

/** Khớp `QrLabelStationCodeDto`. */
export interface QrLabelStationCode {
  workStationId: number;
  workStationName: string;
  lineId: number;
  useArduino: boolean;
  /** Số hiệu thiết bị; null/rỗng = chưa cấu hình. */
  code: string | null;
  /** US-31/AC6: chỉnh lệch in tem thiết kế của trạm (mm, có thể âm). */
  offsetXMm: number;
  offsetYMm: number;
  rotate180: boolean;
}

/** Khớp `QrLabelConfigDto`. */
export interface QrLabelConfig {
  settings: QrLabelSettings;
  lineCodes: QrLabelLineCode[];
  stationCodes: QrLabelStationCode[];
}

/** Khớp `QrLabelCodeEntryRequest` — `id` là LineId hoặc WorkStationId tuỳ danh sách; rỗng = xoá cấu hình. */
export interface QrLabelCodeEntryRequest {
  id: number;
  code: string | null;
}

/** Khớp `UpdateQrLabelConfigRequest`. */
export interface UpdateQrLabelConfigRequest {
  settings: QrLabelSettings;
  lineCodes: QrLabelCodeEntryRequest[];
  stationCodes: QrLabelCodeEntryRequest[];
}

/** Khớp `TesterLabelTemplateDto` (AC8). */
export interface TesterLabelTemplate {
  id: number;
  name: string;
  fileName: string;
  isActive: boolean;
  updatedAtUtc: string;
  updatedByUserName: string | null;
  /** US-31/AC1. */
  templateType: TesterLabelTemplateType;
  labelWidthMm: number;
  labelHeightMm: number;
  /** Bố cục (chỉ loại Designed). */
  layout: TesterLabelLayout | null;
  /** Số trạm thông điện đang chạy kế hoạch dùng template này (AC3). */
  inUseStationCount: number;
}

/** Khớp `UpdateTesterLabelTemplateRequest`. */
export interface UpdateTesterLabelTemplateRequest {
  name: string;
  isActive: boolean;
}

/** Khớp `UploadTesterLabelTemplateResultDto` — `warnings` KHÔNG chặn lưu. */
export interface UploadTesterLabelTemplateResult {
  template: TesterLabelTemplate;
  warnings: string[];
}

/** Khớp enum `TesterLabelTemplateType` (US-31/AC1), serialize dạng chuỗi. */
export type TesterLabelTemplateType = 'Excel' | 'Designed';

/** Khớp enum `TesterLabelElementKind` (US-31/AC2). */
export type TesterLabelElementKind = 'StaticText' | 'Model' | 'QrCode';

/** Khớp `TesterLabelElementDto` — (xMm, yMm) là góc trên-trái hình chữ nhật bao phần tử SAU khi xoay. */
export interface TesterLabelElement {
  kind: TesterLabelElementKind;
  xMm: number;
  yMm: number;
  /** 0 / 90 / 180 / 270. */
  rotation: number;
  fontFamily?: string | null;
  fontSizePt?: number | null;
  bold: boolean;
  text?: string | null;
  /** Cạnh QR (mm, không tính viền trắng). */
  sizeMm?: number | null;
}

/** Khớp `TesterLabelLayoutDto`. */
export interface TesterLabelLayout {
  elements: TesterLabelElement[];
}

/** Khớp `SaveDesignedTesterLabelTemplateRequest`. */
export interface SaveDesignedTesterLabelTemplateRequest {
  name: string;
  isActive: boolean;
  labelWidthMm: number;
  labelHeightMm: number;
  layout: TesterLabelLayout;
}

/** Khớp `TesterLabelTemplateRevisionDto` (AC3). */
export interface TesterLabelTemplateRevision {
  id: number;
  templateId: number;
  changedAtUtc: string;
  changedByUserName: string | null;
  action: string;
  beforeJson: string | null;
  afterJson: string;
}

/** Khớp `UpdateTesterLabelCalibrationRequest` (AC6). */
export interface UpdateTesterLabelCalibrationRequest {
  offsetXMm: number;
  offsetYMm: number;
  rotate180: boolean;
}
