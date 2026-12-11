# US-34: Máy thông điện gửi kết quả NG + chi tiết pin, App ghi log mọi lượt thông điện

**Là** Tổ trưởng / Phòng chất lượng
**Tôi muốn** máy thông điện gửi về App **mọi** kết quả (OK và NG) kèm chi tiết nối dây đo được, và App ghi mỗi kết quả thành 1 dòng log thông điện
**Để** có dữ liệu "LOG DATA" của máy thông điện gửi khách SELIM hàng tuần (US-36), biết ngay dây NG lỗi ở pin nào để sửa, và truy vết ai đã thông điện

**Bối cảnh:** chốt với người giao việc 11/12/2026, cùng đợt với US-33/US-35/US-36. **Thay đổi quyết định D5 của `spec-firmware-app-link.md`** (trước: chỉ OK mới gửi, NG không gửi gì). Người giao việc **tự sửa firmware** theo giao thức mới ở `Documents/spec-firmware-app-link.md` mục 4 (nguồn chân lý).

Quyết định đã chốt (11/12/2026):
1. Máy chỉ đo **thông / không thông** giữa các pin. Dây **không có linh kiện** (diode, điện trở, LED), nên quan hệ thông mạch có tính bắc cầu. Kết quả đo được mô tả bằng **danh sách nhóm pin thông nhau** (net): `NETS=1-2-5;3-4;6-9`. Pin không xuất hiện = đứng riêng. Mỗi pin xuất hiện tối đa 1 lần, nên dây 64 pin vẫn vừa giới hạn 256 byte/dòng, không cần chia dòng.
2. Gửi chi tiết **cả khi OK và NG**: kết quả đo thực tế (`NETS` trong `#RESULT`) **và** mẫu chuẩn (`#GOLDEN`). Mẫu chuẩn chỉ lưu **1 lần cho mỗi mã GM**.
3. **GM** = CRC-16 của ma trận mẫu chuẩn trên máy (4 ký tự hex). Mẫu khác nhau → GM khác nhau. `0000` = chưa có mẫu.
4. App **tự tính lỗi** bằng cách so mẫu chuẩn với thực tế: **HỞ** (2 pin cùng nhóm trong mẫu nhưng khác nhóm khi đo) và **CHẬP** (2 nhóm khác nhau trong mẫu bị dính thành 1 khi đo).
5. **NG**: App lưu log, hiện lỗi, **không cho quét**, không BIND/SAVED. Sửa xong cắm lại thông điện OK là quét được ngay. **Không** dùng Scan NG (US-18) / Rework (US-19) ở trạm thông điện (xem US-33 AC8).
6. **Mỗi kết quả máy gửi về = đúng 1 dòng log**, kết quả cuối cùng là 1 trong 3 giá trị:
   - `OK`: máy OK, quét và lưu thành công. Có mã tem.
   - `NG`: máy báo NG. **Không** có mã tem (đã chấp nhận: khách không biết lượt NG thuộc sợi dây nào).
   - `REJECTED`: máy OK nhưng không lưu được: tem bị từ chối (US-33 AC4/AC5), rút dây trước khi quét (`VOID,REASON=REMOVED`), Tổ trưởng hủy (`DISCARD`), mẫu chưa xác nhận / sai mẫu (US-35), máy reset/mất kết nối khi đang chờ. Có mã tem nếu đã quét, kèm lý do.
7. Log có cột **nhân viên** = snapshot danh sách nhân viên vận hành của kế hoạch (cùng cách `Scan.OperatorNames`).
8. Máy **mất kết nối** với App vẫn thông điện bình thường (dùng độc lập cho mã hàng khác), lượt đó **không có log**. Không yêu cầu firmware lưu tạm gửi bù.
9. Lượt Bypass **không** ghi vào log thông điện (không có kết quả máy).

**Dữ liệu mẫu đã duyệt (11/12/2026):** dây 8 pin, mẫu `GM=3A7F`, `NETS=1-2;3-4;5-6;7-8`.

| Máy gửi | Kết quả log | Lỗi App tính |
|---|---|---|
| `#RESULT,SEQ=1,R=NG,GM=3A7F,NETS=1-2;3-4;7-8` | NG | HỞ: 5-6 |
| `#RESULT,SEQ=2,R=NG,GM=3A7F,NETS=1-2-3-4;5-6;7-8` | NG | CHẬP: (1-2)↔(3-4) |
| `#RESULT,SEQ=3,R=NG,GM=3A7F,NETS=1-2;3-4;5-6-7` (pin 8 đứng riêng) | NG | HỞ: 7-8 · CHẬP: 7↔(5-6) |
| `#RESULT,SEQ=4,R=OK,GM=3A7F,NETS=1-2;3-4;5-6;7-8` + quét + lưu | OK | — |

---

## Acceptance Criteria

- **AC1 — Nhận kết quả NG từ máy**
  - Given trạm có máy, công tắc BẬT, mẫu đã xác nhận (US-35), máy gửi `#RESULT,SEQ=n,R=NG,GM=..,NETS=..`
  - Then App ghi ngay 1 dòng log `NG` (không mã tem), tính lỗi theo quyết định 4, hiện banner đỏ **"DÂY NG — <danh sách lỗi>"** (vd "DÂY NG — HỞ: 5-6"). Ô quét bị khóa cho tới kết quả kế tiếp.
  - App **không** gửi BIND/SAVED/DISCARD cho kết quả NG. Máy không khóa (rút dây được ngay).
  - Operator vẫn quét QR khi dây NG còn trên jig → giữ hành vi US-12 (`#BIND,SEQ=0` → `BIND_FAIL,REASON=NG`), đổi thông báo thành "DÂY NG — sửa xong thông điện lại", không lưu gì thêm.

- **AC2 — Kết quả OK có chi tiết**
  - `#RESULT,...,R=OK,...,NETS=..` giữ luồng US-12/US-29/US-33. Mỗi kết quả OK chỉ ghi **1** dòng log, ghi khi biết kết quả cuối cùng: `OK` (sau khi server lưu `Scan`, trước `#SAVED`) hoặc `REJECTED` (khi VOID/DISCARD/từ chối).
  - `NETS` của lượt OK lưu đầy đủ (bằng chứng "đo ra đúng như mẫu"). Nếu `NETS` khác mẫu chuẩn dù máy báo OK → vẫn lưu, ghi cảnh báo vào event log (`NETS_MISMATCH`) để kiểm tra firmware, **không** chặn.

- **AC3 — Lấy và lưu mẫu chuẩn**
  - Given App nhận `HELLO`/`RESULT`/`#GOLDEN` có GM chưa có trong DB
  - Then App gửi `#GOLDEN?,GM=<gm>`, nhận `#GOLDEN,GM=..,PINS=..,NETS=..` và lưu bảng mẫu chuẩn (GM, PINS, NETS, lần đầu thấy, máy BOOT/FW). Mỗi GM lưu 1 lần, dùng chung mọi trạm.
  - Máy tự gửi `#GOLDEN` ngay sau khi Learn + Lưu mẫu mới (firmware). App xử lý giống trên và kích hoạt xác nhận lại mẫu (US-35 AC4).
  - Không lấy được mẫu (không phản hồi trong `CommandTimeoutMs`, thử lại 2 lần) → banner "Không đọc được mẫu chuẩn từ máy", khóa quét, tự thử lại khi có `HELLO`/`RESULT` kế tiếp.

- **AC4 — Nội dung 1 dòng log thông điện**
  - Thời điểm bắt đầu (lúc thấy `ST=TESTING` qua PONG; không có thì = kết thúc − takt time, như US-29) và kết thúc (lúc nhận `#RESULT`).
  - Công đoạn, Trạm, **Lần thông điện** (1/2 — US-33 AC1), Nhân viên (snapshot), Customer, Model, Lot, Revision (snapshot từ kế hoạch đang chạy), Kế hoạch.
  - Mã tem (nếu có), Kết quả (`OK`/`NG`/`REJECTED`), Lý do (với `REJECTED`).
  - GM, NETS đo được, Lỗi (chuỗi HỞ/CHẬP App tính, trống khi OK), FW, BOOT, SEQ.
  - Chống ghi trùng khi retry: unique `(WorkStationId, TesterBootId, TesterSeq)`.

- **AC5 — Không có kế hoạch đang chạy**
  - Máy gửi `#RESULT` khi trạm không có kế hoạch `Running` → không ghi log, App tự `#DISCARD` nếu là OK, banner "Chưa áp dụng kế hoạch" (giữ hành vi chặn hiện có).

- **AC6 — Tra cứu log nội bộ (web-admin)**
  - Trang "Log thông điện" (permission `TesterLog.View`, seed Admin/Manager/Supervisor): lọc theo Lot, Model, khoảng ngày, trạm, lần thông điện, kết quả (`OK`/`NG`/`REJECTED`), mã tem. Phân trang theo API-Conventions.
  - Xem chi tiết 1 dòng: NETS mẫu chuẩn và thực tế đặt cạnh nhau, danh sách lỗi.

- **AC7 — Tương thích firmware cũ**
  - Máy chạy firmware cũ (không có `NETS`, không gửi NG): App vẫn chạy luồng OK như trước, log ghi OK/REJECTED với `NETS` trống. Banner vàng trên Andon "Firmware chưa hỗ trợ log chi tiết (FW x.y.z)" để Tổ trưởng biết cần nạp firmware mới.

---

## Phụ thuộc

- Firmware sửa theo `spec-firmware-app-link.md` (D5 mới, D12–D14, lệnh `#GOLDEN?`/`#GOLDEN`, `NETS`) — người giao việc tự làm.
- US-12/US-14 (state machine, event log), US-29 (thời điểm bắt đầu/kết thúc), US-33 (lần thông điện, REJECTED tại TĐ2), US-35 (chỉ ghi log khi mẫu đã xác nhận), US-36 (xuất Excel).

---

## Lịch sử triển khai

#### 2026-12-11 (dev, App + Server + web-admin + simulator cho giao thức v2 — commit `138d7fb` trên nhánh `feature/thong-dien-2-lan-log`)
- **Shared:** `TesterNetlist` (`ProductionMES.Shared/Testers`) — parse/chuẩn hóa `NETS` (spec 4.5), so mẫu ↔ đo ra lỗi HỞ/CHẬP (`NetlistDiff.ToText`, tiếng Việt `HỞ: 5-6`, `CHẬP: (1-2)↔(3-4)`, `HỞ: 7-8 · CHẬP: 7↔(5-6)`; tiếng Anh `OPEN/SHORT` cho Excel US-36). Đặt ở Shared để trạm và server dùng chung 1 bản cài đặt.
- **Station.Tester:** `ResultMessage` thêm `Nets` (null = firmware cũ) + `Kind` (Ok/Ng); `GoldenMessage` cho `#GOLDEN`; lệnh `#GOLDEN?[,GM=..]`. `TesterStationController`: nhận `RESULT NG` -> ghi log NG, banner `DÂY NG — <lỗi>`, ở lại Ready (không BIND/SAVED/DISCARD); gặp GM chưa biết (HELLO/RESULT) -> `#GOLDEN?` (độc lập `_pending`, thử đủ 3 lần gửi = gửi đầu + 2 lần lại) -> đẩy mẫu lên server 1 lần/GM, không lấy được -> `GoldenUnavailable` khóa quét + tự thử lại ở HELLO/RESULT kế tiếp; mỗi kết quả OK không lưu được -> đúng 1 dòng `REJECTED` (rút dây, hủy, máy reset, mất kết nối, BIND_FAIL REMOVED, lưu lỗi, tắt máy); OK lưu thì `Nets` + `StartedAt` đi theo `TesterScanSave`; chưa có kế hoạch Running (`HasRunningPlan`) -> OK tự `#DISCARD` + không log; firmware cũ (RESULT không NETS hoặc `ERR,BAD_CMD` cho `#GOLDEN?`) -> `FirmwareLacksDetail`; thông báo quét QR khi dây NG đổi thành "DÂY NG — sửa xong thông điện lại".
- **Domain:** entity `TesterGoldenSample` (GM unique), `TesterTestLog` (unique `WorkStationId+TesterBootId+TesterSeq`, index Lot/EndedAtUtc), enum `TesterTestResult` (Ok/Ng/Rejected), `TesterEventType.NetsMismatch`, `PermissionResource.TesterLog`.
- **Application:** `ITesterLogService`/`TesterLogService` (lưu mẫu, ghi log NG/REJECTED idempotent, snapshot kế hoạch Running + nhân viên, tự tính `DefectText` từ mẫu trong DB, danh sách lọc + phân trang, chi tiết kèm mẫu chuẩn); `ScanService.CreateTesterScanAsync` ghi dòng log OK trong cùng transaction với `Scan` (`ExecuteInTransactionAsync`), nâng dòng REJECTED cùng khóa lên OK nếu có, ghi event `NetsMismatch` khi NETS khác mẫu (không chặn); `CreateTesterScanRequest` thêm `Nets`, `StartedAt`; `IRepository.FindPagedAsync` (WHERE + ORDER BY + LIMIT ngay tại DB).
- **Infrastructure:** `DbSet` + cấu hình 2 bảng mới, migration `AddTesterTestLog` (chỉ tạo 2 bảng, chưa chạy DB thật), seed `TesterLog.View` cho Admin/Supervisor/Manager.
- **Api:** `POST api/v1/tester/golden` và `POST api/v1/tester/test-logs` (StationApiKey); `GET api/v1/tester/test-logs`, `GET api/v1/tester/test-logs/{id}` (policy `TesterLog.View`).
- **Station.Wpf:** API client + adapter gửi mẫu/log; Andon: banner đỏ `DÂY NG — <lỗi>`, banner đỏ "Không đọc được mẫu chuẩn từ máy", banner vàng "Firmware chưa hỗ trợ log chi tiết (FW x.y.z)", probe `HasRunningPlan`; ẩn nút "NG" (Chế độ Scan NG) ở trạm có máy thông điện (bật và tắt công tắc), mã vạch "NG" bị từ chối kèm thông báo.
- **Simulator:** giao thức v2 — `RESULT` kèm `NETS` cho OK/NG, `#GOLDEN?`, `LearnAndSave` (tự gửi `#GOLDEN`), chế độ firmware cũ (`SupportsNets = false`); phím `l`, `o`.
- **web-admin:** trang "Log thông điện" (`/tester-logs`, permission `TesterLog.View`, menu Báo cáo): lọc Lot/Model/khoảng ngày/trạm/lần/kết quả/mã tem, phân trang, Drawer chi tiết (NETS mẫu và đo cạnh nhau, lỗi); thêm nhãn permission.
- **Test:** +108 test mới — `ProductionMES.Application.Tests` 563/563 pass (+41: `TesterLogServiceTests` 25, `TesterLogValidatorTests` 7, `ScanServiceTesterModeTests` +9); `ProductionMES.Station.Tester.Tests` 268/268 pass (+67: `TesterNetlistTests`, `ProtocolParserV2Tests`, `TesterLogFlowTests` 26, 3 test tích hợp simulator v2/Learn/firmware cũ). Cập nhật test cũ: thông báo `WireNg`, harness trả `#GOLDEN`.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi 0 cảnh báo; `npm run build` + `npm run lint` (web-admin) OK.
- **Còn thiếu / lý do giữ 🟡:** chưa test với firmware mới/máy thật (chỉ simulator + unit test); migration `AddTesterTestLog` chưa chạy lên DB thật; chưa test tay UI WPF (banner Andon, ẩn nút NG) và trang web-admin trên trình duyệt; cột `TestRound` đang mặc định 1 (chờ US-33); REJECTED do "tem bị từ chối ở TĐ2" thuộc US-33; "chỉ ghi log khi mẫu đã xác nhận" đã làm ở US-35 (trạm không ghi log khi chờ xác nhận); log chưa gửi bù khi mất mạng quá 3 lần thử (ngoài phạm vi — không có hàng đợi offline).
