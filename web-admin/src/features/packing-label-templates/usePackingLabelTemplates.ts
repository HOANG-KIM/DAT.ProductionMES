import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  create,
  deactivate,
  duplicate,
  getAll,
  getCalibrations,
  getRevisions,
  update,
  updateCalibration,
} from '../../api/packingLabelTemplatesApi';
import type { SavePackingLabelTemplateRequest, UpdatePackingLabelCalibrationRequest } from '../../types/packingLabelTemplate';

const TEMPLATES_KEY = ['packing-label-templates'];
const CALIBRATIONS_KEY = ['packing-label-calibrations'];
/** Đổi mẫu / ngừng dùng có thể chuyển Model sang mẫu khác -> làm mới danh sách Quy cách đóng gói. */
const PACKING_MODEL_CONFIGS_KEY = ['packing-model-configs'];

export function usePackingLabelTemplates(includeInactive: boolean) {
  return useQuery({ queryKey: [...TEMPLATES_KEY, includeInactive], queryFn: () => getAll(includeInactive) });
}

function useInvalidateTemplates() {
  const queryClient = useQueryClient();
  return () => {
    void queryClient.invalidateQueries({ queryKey: TEMPLATES_KEY });
    void queryClient.invalidateQueries({ queryKey: PACKING_MODEL_CONFIGS_KEY });
  };
}

export function useCreatePackingLabelTemplate() {
  const invalidate = useInvalidateTemplates();
  return useMutation({ mutationFn: (request: SavePackingLabelTemplateRequest) => create(request), onSuccess: invalidate });
}

export function useUpdatePackingLabelTemplate() {
  const invalidate = useInvalidateTemplates();
  return useMutation({
    mutationFn: ({ id, request }: { id: number; request: SavePackingLabelTemplateRequest }) => update(id, request),
    onSuccess: invalidate,
  });
}

export function useDuplicatePackingLabelTemplate() {
  const invalidate = useInvalidateTemplates();
  return useMutation({ mutationFn: ({ id, name }: { id: number; name: string }) => duplicate(id, name), onSuccess: invalidate });
}

export function useDeactivatePackingLabelTemplate() {
  const invalidate = useInvalidateTemplates();
  return useMutation({
    mutationFn: ({ id, replacementTemplateId }: { id: number; replacementTemplateId: number | null }) => deactivate(id, replacementTemplateId),
    onSuccess: invalidate,
  });
}

export function usePackingLabelTemplateRevisions(id: number) {
  return useQuery({ queryKey: [...TEMPLATES_KEY, id, 'revisions'], queryFn: () => getRevisions(id) });
}

export function usePackingLabelCalibrations() {
  return useQuery({ queryKey: CALIBRATIONS_KEY, queryFn: getCalibrations });
}

export function useUpdatePackingLabelCalibration() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ workStationId, request }: { workStationId: number; request: UpdatePackingLabelCalibrationRequest }) =>
      updateCalibration(workStationId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: CALIBRATIONS_KEY });
    },
  });
}
