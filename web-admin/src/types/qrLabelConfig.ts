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
  /** Năm ứng với ký tự `A` của mã năm (mặc định 2016). */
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
