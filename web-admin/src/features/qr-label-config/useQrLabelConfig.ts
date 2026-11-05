import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  createTemplate,
  downloadTemplate,
  getConfig,
  getTemplates,
  replaceTemplateFile,
  updateConfig,
  updateTemplate,
} from '../../api/qrLabelConfigApi';
import type { UpdateQrLabelConfigRequest, UpdateTesterLabelTemplateRequest } from '../../types/qrLabelConfig';

const QR_LABEL_CONFIG_QUERY_KEY = ['qr-label-config'];
const QR_LABEL_TEMPLATES_QUERY_KEY = ['qr-label-config', 'templates'];

/** `GET /api/v1/qr-label-config` (US-29 AC7) */
export function useQrLabelConfig() {
  return useQuery({ queryKey: QR_LABEL_CONFIG_QUERY_KEY, queryFn: getConfig });
}

/** `PUT /api/v1/qr-label-config` (US-29 AC7) */
export function useUpdateQrLabelConfig() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateQrLabelConfigRequest) => updateConfig(request),
    onSuccess: (data) => {
      queryClient.setQueryData(QR_LABEL_CONFIG_QUERY_KEY, data);
    },
  });
}

/** `GET /api/v1/qr-label-config/templates?includeInactive=true` (US-29 AC8) */
export function useQrLabelTemplates() {
  return useQuery({ queryKey: QR_LABEL_TEMPLATES_QUERY_KEY, queryFn: () => getTemplates(true) });
}

/** `POST /api/v1/qr-label-config/templates` (US-29 AC8) */
export function useCreateQrLabelTemplate() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ name, file }: { name: string; file: File }) => createTemplate(name, file),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: QR_LABEL_TEMPLATES_QUERY_KEY });
    },
  });
}

/** `PUT /api/v1/qr-label-config/templates/{id}` */
export function useUpdateQrLabelTemplate() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, request }: { id: number; request: UpdateTesterLabelTemplateRequest }) => updateTemplate(id, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: QR_LABEL_TEMPLATES_QUERY_KEY });
    },
  });
}

/** `POST /api/v1/qr-label-config/templates/{id}/file` */
export function useReplaceQrLabelTemplateFile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, file }: { id: number; file: File }) => replaceTemplateFile(id, file),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: QR_LABEL_TEMPLATES_QUERY_KEY });
    },
  });
}

/** `GET /api/v1/qr-label-config/templates/{id}/file` — trả `Blob`, caller tự tạo link tải xuống. */
export function useDownloadQrLabelTemplate() {
  return useMutation({ mutationFn: (id: number) => downloadTemplate(id) });
}
