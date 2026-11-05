import { httpClient } from './httpClient';
import type {
  QrLabelConfig,
  TesterLabelTemplate,
  UpdateQrLabelConfigRequest,
  UpdateTesterLabelTemplateRequest,
  UploadTesterLabelTemplateResult,
} from '../types/qrLabelConfig';

const BASE_PATH = '/api/v1/qr-label-config';

/** `GET /api/v1/qr-label-config` (AC7) — hằng số chung + Mã Line + Số hiệu thiết bị của trạm. */
export async function getConfig(): Promise<QrLabelConfig> {
  const response = await httpClient.get<QrLabelConfig>(BASE_PATH);
  return response.data;
}

/** `PUT /api/v1/qr-label-config` (AC7, chỉ Admin). Mã rỗng = xoá cấu hình của Line/trạm đó. */
export async function updateConfig(request: UpdateQrLabelConfigRequest): Promise<QrLabelConfig> {
  const response = await httpClient.put<QrLabelConfig>(BASE_PATH, request);
  return response.data;
}

/** `GET /api/v1/qr-label-config/templates` (AC8) — `includeInactive` cho màn quản lý. */
export async function getTemplates(includeInactive: boolean): Promise<TesterLabelTemplate[]> {
  const response = await httpClient.get<TesterLabelTemplate[]>(`${BASE_PATH}/templates`, { params: { includeInactive } });
  return response.data;
}

/** `POST /api/v1/qr-label-config/templates` (AC8) — `multipart/form-data` gồm `name` + `file` (.xlsx). */
export async function createTemplate(name: string, file: File): Promise<UploadTesterLabelTemplateResult> {
  const formData = new FormData();
  formData.append('name', name);
  formData.append('file', file);
  const response = await httpClient.post<UploadTesterLabelTemplateResult>(`${BASE_PATH}/templates`, formData);
  return response.data;
}

/** `PUT /api/v1/qr-label-config/templates/{id}` — đổi tên / ngừng dùng. */
export async function updateTemplate(id: number, request: UpdateTesterLabelTemplateRequest): Promise<TesterLabelTemplate> {
  const response = await httpClient.put<TesterLabelTemplate>(`${BASE_PATH}/templates/${id}`, request);
  return response.data;
}

/** `POST /api/v1/qr-label-config/templates/{id}/file` — thay file của template đã có. */
export async function replaceTemplateFile(id: number, file: File): Promise<UploadTesterLabelTemplateResult> {
  const formData = new FormData();
  formData.append('file', file);
  const response = await httpClient.post<UploadTesterLabelTemplateResult>(`${BASE_PATH}/templates/${id}/file`, formData);
  return response.data;
}

/** `GET /api/v1/qr-label-config/templates/{id}/file` — tải file template, `responseType: 'blob'`. */
export async function downloadTemplate(id: number): Promise<Blob> {
  const response = await httpClient.get<Blob>(`${BASE_PATH}/templates/${id}/file`, { responseType: 'blob' });
  return response.data;
}
