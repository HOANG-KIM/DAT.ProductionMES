import { httpClient } from './httpClient';
import type {
  PackingLabelCalibration,
  PackingLabelTemplate,
  PackingLabelTemplateRevision,
  SavePackingLabelTemplateRequest,
  UpdatePackingLabelCalibrationRequest,
} from '../types/packingLabelTemplate';

const BASE_PATH = '/api/v1/packing-label-templates';

/** `GET /api/v1/packing-label-templates?includeInactive=` (US-38/AC2). */
export async function getAll(includeInactive: boolean): Promise<PackingLabelTemplate[]> {
  const response = await httpClient.get<PackingLabelTemplate[]>(BASE_PATH, { params: { includeInactive } });
  return response.data;
}

/** `POST /api/v1/packing-label-templates` — cần `PackingLabelTemplate.Design`. */
export async function create(request: SavePackingLabelTemplateRequest): Promise<PackingLabelTemplate> {
  const response = await httpClient.post<PackingLabelTemplate>(BASE_PATH, request);
  return response.data;
}

/** `PUT /api/v1/packing-label-templates/{id}` — sửa/kích hoạt lại (ngừng dùng mẫu đang có Model chọn phải qua `deactivate`). */
export async function update(id: number, request: SavePackingLabelTemplateRequest): Promise<PackingLabelTemplate> {
  const response = await httpClient.put<PackingLabelTemplate>(`${BASE_PATH}/${id}`, request);
  return response.data;
}

/** `POST /api/v1/packing-label-templates/{id}/duplicate`. */
export async function duplicate(id: number, name: string): Promise<PackingLabelTemplate> {
  const response = await httpClient.post<PackingLabelTemplate>(`${BASE_PATH}/${id}/duplicate`, { name });
  return response.data;
}

/** `POST /api/v1/packing-label-templates/{id}/deactivate` (AC2) — ngừng dùng ngay, Model đang dùng chuyển sang mẫu thay thế. */
export async function deactivate(id: number, replacementTemplateId: number | null): Promise<PackingLabelTemplate> {
  const response = await httpClient.post<PackingLabelTemplate>(`${BASE_PATH}/${id}/deactivate`, { replacementTemplateId });
  return response.data;
}

/** `GET /api/v1/packing-label-templates/{id}/revisions` (AC5). */
export async function getRevisions(id: number): Promise<PackingLabelTemplateRevision[]> {
  const response = await httpClient.get<PackingLabelTemplateRevision[]>(`${BASE_PATH}/${id}/revisions`);
  return response.data;
}

/** `GET /api/v1/packing-label-templates/calibrations` (AC7) — lệch in của các trạm Đóng thùng. */
export async function getCalibrations(): Promise<PackingLabelCalibration[]> {
  const response = await httpClient.get<PackingLabelCalibration[]>(`${BASE_PATH}/calibrations`);
  return response.data;
}

/** `PUT /api/v1/packing-label-templates/calibrations/{workStationId}` — cần `PackingLabel.Calibrate`. */
export async function updateCalibration(workStationId: number, request: UpdatePackingLabelCalibrationRequest): Promise<PackingLabelCalibration> {
  const response = await httpClient.put<PackingLabelCalibration>(`${BASE_PATH}/calibrations/${workStationId}`, request);
  return response.data;
}
