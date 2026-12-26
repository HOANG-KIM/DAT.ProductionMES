import { Alert, Col, Descriptions, Drawer, Row, Spin, Tag, Typography } from 'antd';
import dayjs from 'dayjs';
import { useTesterLogDetail } from './useTesterLogs';
import { noTagReasonText, RESULT_COLOR, RESULT_LABEL } from './testerLogLabels';

const DATE_FORMAT = 'DD/MM/YYYY HH:mm:ss';

interface TesterLogDetailDrawerProps {
  /** `null` = đóng. */
  logId: number | null;
  onClose: () => void;
}

/** Hiển thị `NETS` dạng từng net 1 dòng cho dễ so sánh (mỗi net = 1 nhóm pin thông nhau). */
function NetsBlock({ title, nets, emptyText }: { title: string; nets: string | null | undefined; emptyText: string }) {
  const lines = nets ? nets.split(';').filter((n) => n.length > 0) : [];
  return (
    <div>
      <Typography.Text strong>{title}</Typography.Text>
      <div style={{ marginTop: 8, fontFamily: 'monospace' }}>
        {nets === null || nets === undefined ? (
          <Typography.Text type="secondary">{emptyText}</Typography.Text>
        ) : lines.length === 0 ? (
          <Typography.Text type="secondary">(không pin nào thông nhau)</Typography.Text>
        ) : (
          lines.map((net) => <div key={net}>{net}</div>)
        )}
      </div>
    </div>
  );
}

/**
 * US-34 AC6 — chi tiết 1 dòng log thông điện: NETS mẫu chuẩn và NETS đo được đặt cạnh nhau, danh sách lỗi HỞ/CHẬP, kèm
 * thông tin snapshot (kế hoạch, nhân viên) và định danh máy (FW/BOOT/SEQ/GM).
 */
export function TesterLogDetailDrawer({ logId, onClose }: TesterLogDetailDrawerProps) {
  const detailQuery = useTesterLogDetail(logId);
  const log = detailQuery.data;

  return (
    <Drawer title="Chi tiết log thông điện" open={logId !== null} onClose={onClose} width={720} destroyOnClose>
      {detailQuery.isLoading && <Spin />}
      {detailQuery.isError && <Alert type="error" showIcon message="Không tải được chi tiết log thông điện." />}
      {log && (
        <>
          <Descriptions bordered size="small" column={2}>
            <Descriptions.Item label="Kết quả">
              <Tag color={RESULT_COLOR[log.result]}>{RESULT_LABEL[log.result]}</Tag>
              {log.isSample && <Tag color="gold">Hàng mẫu</Tag>}
            </Descriptions.Item>
            <Descriptions.Item label="Lần thông điện">{log.testRound}</Descriptions.Item>
            <Descriptions.Item label="Trạm">{log.workStationName}</Descriptions.Item>
            <Descriptions.Item label="Mã tem">{log.tagCode ?? '—'}</Descriptions.Item>
            <Descriptions.Item label="Bắt đầu">{dayjs(log.startedAtUtc).format(DATE_FORMAT)}</Descriptions.Item>
            <Descriptions.Item label="Kết thúc">{dayjs(log.endedAtUtc).format(DATE_FORMAT)}</Descriptions.Item>
            <Descriptions.Item label="Khách hàng">{log.customer}</Descriptions.Item>
            <Descriptions.Item label="Model / Rev">
              {log.model}
              {log.revision ? ` / ${log.revision}` : ''}
            </Descriptions.Item>
            <Descriptions.Item label="Lot">{log.lot}</Descriptions.Item>
            <Descriptions.Item label="Nhân viên">{log.operatorNames || '—'}</Descriptions.Item>
            {log.isSample && (
              <Descriptions.Item label="QC xác nhận" span={2}>
                {log.qcConfirmedByUserName
                  ? `OK — ${log.qcConfirmedByUserName}${log.qcConfirmedAtUtc ? ` · ${dayjs(log.qcConfirmedAtUtc).format(DATE_FORMAT)}` : ''}`
                  : '—'}
              </Descriptions.Item>
            )}
            {noTagReasonText(log) && (
              <Descriptions.Item label="Không có mã tem" span={2}>
                {noTagReasonText(log)}
              </Descriptions.Item>
            )}
            {log.result === 'Rejected' && (
              <Descriptions.Item label="Lý do" span={2}>
                {log.rejectReason ?? '—'}
              </Descriptions.Item>
            )}
            <Descriptions.Item label="FW">{log.firmwareVersion ?? '—'}</Descriptions.Item>
            <Descriptions.Item label="GM / BOOT / SEQ">
              {log.goldenCrc} / {log.testerBootId} / {log.testerSeq}
            </Descriptions.Item>
          </Descriptions>

          <Typography.Title level={5} style={{ marginTop: 24 }}>
            Lỗi
          </Typography.Title>
          {log.defectText ? (
            <Alert type="error" showIcon message={log.defectText} />
          ) : (
            <Typography.Text type="secondary">
              {log.result === 'Ng' ? 'Không tính được lỗi (chưa có mẫu chuẩn hoặc firmware chưa gửi NETS).' : '—'}
            </Typography.Text>
          )}

          <Typography.Title level={5} style={{ marginTop: 24 }}>
            So sánh NETS
          </Typography.Title>
          <Row gutter={24}>
            <Col span={12}>
              <NetsBlock
                title={`Mẫu chuẩn (GM ${log.goldenCrc}${log.goldenPins ? `, ${log.goldenPins} pin` : ''})`}
                nets={log.goldenNets}
                emptyText="Server chưa có mẫu chuẩn của GM này"
              />
            </Col>
            <Col span={12}>
              <NetsBlock title="Đo được" nets={log.nets} emptyText="Firmware cũ — không có chi tiết pin" />
            </Col>
          </Row>
        </>
      )}
    </Drawer>
  );
}
