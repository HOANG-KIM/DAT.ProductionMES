# US-37: Khoá máy khi NG — Thông điện lần 2 bắt quét tem dây NG, ghi mã tem vào log

**Là** Tổ trưởng / Phòng chất lượng
**Tôi muốn** khi dây NG ở Thông điện lần 2 (TĐ2), máy thông điện bị khoá cho tới khi người vận hành quét tem của sợi dây lỗi, và App ghi mã tem đó vào log thông điện cùng lịch sử scan NG của tem
**Để** biết chính xác tem (sợi dây) nào NG ở TĐ2, truy vết được lỗi HỞ/CHẬP theo từng tem, và không để gắn nhầm tem của sợi sau vào lỗi của sợi trước

**Bối cảnh:** chốt với người giao việc 11/12/2026, bổ sung cho US-33/US-34. Hiện nay (US-34 AC1) khi máy báo NG, App ghi log NG ngay, không khoá máy và không có mã tem — chấp nhận được ở TĐ1 vì dây chưa có tem, nhưng ở TĐ2 dây đã có tem từ TĐ1 nên mất thông tin "tem nào NG". Nếu chỉ yêu cầu quét tem mà máy không khoá, người vận hành có thể rút dây lỗi, cắm sợi khác đo luôn → App gắn nhầm tem.

Giải pháp: firmware mới khoá máy khi NG giống khi OK, cho tới khi App mở khoá. Yêu cầu firmware chi tiết ở `Documents/YC-firmware-khoa-may-khi-NG.md` (nguồn chân lý cho phía firmware: trạng thái `kWaitNgAck`, `HELLO NGLOCK=1`, `PONG ST=WAIT_NG`, `SAVED/DISCARD/RESULT?` áp dụng cho NG, rút dây không `VOID`). Firmware không cần biết TĐ1 hay TĐ2 — App tự quyết định.

Quyết định đã chốt (11/12/2026):
1. Firmware mới khoá khi NG. App đọc `NGLOCK=1` trong `#HELLO`; không có → giữ hành vi cũ US-34 AC1 (tương thích firmware cũ). **Triển khai App trước, nạp firmware sau.**
2. **TĐ1 + NGLOCK:** nhận NG → ghi log NG (không tem) → gửi `#SAVED,SEQ=n` ngay. Người vận hành gần như không thấy khoá.
3. **TĐ2 + NGLOCK:** nhận NG → trạng thái "Chờ quét tem NG" (popup đỏ, hiện lỗi HỞ/CHẬP). Quét tem → kiểm tra tem → lưu NG kèm mã tem → server commit xong mới gửi `#SAVED`. Tem quét lúc này **không** được coi là scan OK.
4. Tổ trưởng "Bỏ qua quét tem" (đăng nhập nâng quyền, ghi người duyệt) → lưu NG không tem → gửi `#DISCARD`.
5. Mất link / máy reset (HELLO mới) khi đang chờ → ghi NG không tem, đánh dấu, thoát chờ. Nhận lại dòng NG qua `#RESULT?` không ghi log trùng (theo SEQ + BOOT).
6. Tem đã NG ở TĐ2 sửa xong đo lại TĐ2 → OK bình thường (nhiều NG, tối đa 1 OK — quy tắc đã có).
7. web-admin `/tester-logs` và Excel US-36: dòng NG TĐ2 hiện mã tem; thêm lọc theo mã tem.
8. Simulator hỗ trợ NGLOCK để test không cần máy thật.

---

## Acceptance Criteria

- **AC1 — Nhận biết firmware có khoá NG**
  - Given máy gửi `#HELLO` có `NGLOCK=1`
  - Then App coi máy là "khoá khi NG" cho tới khi gặp `HELLO` mới; các AC2–AC8 chỉ áp dụng khi máy ở chế độ này.
  - Given `#HELLO` không có `NGLOCK` (firmware cũ)
  - Then App giữ nguyên hành vi US-34 AC1 ở cả TĐ1 và TĐ2: ghi log NG không tem, không gửi `SAVED/DISCARD` cho NG, không có popup chờ quét tem NG. Không hiện banner lỗi thêm.

- **AC2 — TĐ1: NG ghi log rồi mở khoá ngay**
  - Given trạm Lần 1 (`TesterRound = First`), máy NGLOCK, công tắc BẬT, mẫu đã xác nhận (US-35), có kế hoạch Running
  - When máy gửi `#RESULT,SEQ=n,R=NG,...`
  - Then App ghi 1 dòng log `NG` không mã tem (như US-34), hiện banner đỏ "DÂY NG — <lỗi>", rồi gửi `#SAVED,SEQ=n` ngay sau khi ghi log. Máy trả `#UNLOCKED,SEQ=n`.
  - Không hiện popup chờ quét tem NG. Ghi log thất bại → App vẫn gửi `#SAVED` để không kẹt máy (log NG TĐ1 không có tem nên không phải bằng chứng bắt buộc), ghi event log lỗi.

- **AC3 — TĐ2: vào trạng thái "Chờ quét tem NG"**
  - Given trạm Lần 2 (`TesterRound = Second`), máy NGLOCK, công tắc BẬT, mẫu đã xác nhận, có kế hoạch Running
  - When máy gửi `#RESULT,SEQ=n,R=NG,...`
  - Then App **chưa** ghi log, **chưa** gửi `SAVED/DISCARD`; hiện popup đỏ "DÂY NG — QUÉT TEM CỦA SỢI DÂY LỖI" kèm danh sách lỗi HỞ/CHẬP (tính theo US-34) và nút "Bỏ qua quét tem" (chỉ Tổ trưởng).
  - Trong lúc chờ, ô quét chỉ nhận tem cho mục đích này; mã vạch/nút Scan NG (US-18) vẫn ẩn như US-33.
  - Máy vẫn khoá dù người vận hành rút dây ra hoặc cắm sợi khác vào (do firmware). App không gửi `BIND` cho kết quả NG.

- **AC4 — TĐ2: quét tem hợp lệ → lưu NG kèm mã tem**
  - Given App đang ở "Chờ quét tem NG" cho SEQ n
  - When Operator quét tem đã có bản ghi OK tại công đoạn liền trước (TĐ1), đúng Model/kế hoạch đang chạy (kiểm tra tem theo FR-08 ở chế độ chỉ kiểm tra, không lưu)
  - Then App lưu **trong 1 giao dịch** server: (a) dòng log thông điện `NG` có `TagCode`, lỗi HỞ/CHẬP, NETS, GM, SEQ, BOOT; (b) bản ghi lịch sử scan của tem đó tại công đoạn TĐ2 với `Result = Ng`, các trường máy như US-12.
  - Chỉ sau khi server commit thành công App mới gửi `#SAVED,SEQ=n` → máy trả `#UNLOCKED`; hiện "ĐÃ LƯU NG <tem>" rồi đóng popup.
  - Tem quét lúc này **không** được tính là scan OK: không tạo bản ghi `Result = Ok`, tem vẫn **chưa** qua TĐ2 và vẫn bị chặn ở công đoạn sau cho tới khi đo lại OK.

- **AC5 — TĐ2: tem không hợp lệ → báo lỗi, vẫn chờ**
  - Given App đang ở "Chờ quét tem NG"
  - When tem quét sai Model/kế hoạch, hoặc chưa có OK tại TĐ1 (hiện "CHƯA THÔNG ĐIỆN LẦN 1"), hoặc đã có OK tại TĐ2 (tem đã qua TĐ2 thì không thể là dây NG lần này), hoặc tem đang khoá rework, hoặc mã không đọc được
  - Then banner đỏ nêu đúng lý do, **không** lưu log/scan, **không** gửi `SAVED/DISCARD`, **không** hiện banner Lưu/Thoát US-27; popup giữ nguyên chờ quét lại. Không giới hạn số lần quét lại; lối thoát là AC6/AC7.
  - Mỗi lần quét sai ghi 1 event log (không phải lịch sử scan) để truy vết.

- **AC6 — TĐ2: Tổ trưởng "Bỏ qua quét tem"**
  - Given App đang ở "Chờ quét tem NG" (tem hỏng/mất/không đọc được)
  - When Tổ trưởng bấm "Bỏ qua quét tem" và đăng nhập nâng quyền (ADR-005, cùng cơ chế duyệt US-08/US-27)
  - Then App lưu dòng log `NG` **không** mã tem, ghi người duyệt và ghi chú "Bỏ qua quét tem NG", rồi gửi `#DISCARD,SEQ=n` → máy trả `#VOID,SEQ=n,REASON=DISCARD`, mở khoá. Không tạo bản ghi lịch sử scan (không có tem).
  - Operator không có quyền thì không dùng được nút này; đăng nhập sai/huỷ → quay lại popup chờ, máy vẫn khoá.
  - VOID do chính DISCARD này không được ghi thêm dòng log hay event "Tổ trưởng huỷ kết quả" trùng (xem sửa lỗi tự huỷ ở US-33).

- **AC7 — TĐ2: mất link / máy reset khi đang chờ**
  - Given App đang ở "Chờ quét tem NG" cho SEQ n
  - When mất link (quá `LINK_TIMEOUT_MS`) hoặc nhận `#HELLO` mới (máy reset/BOOT đổi)
  - Then App ghi dòng log `NG` **không** mã tem, đánh dấu rõ lý do "Mất kết nối/máy reset khi chờ quét tem NG" (hiển thị được ở web-admin và Excel), đóng popup, không gửi lệnh nào (firmware tự mở khoá khi mất link). Tem nhập dở (nếu có) bỏ.
  - App khởi động lại / mở lại kết nối khi máy đang `PONG ST=WAIT_NG,SEQ=n`: App gửi `#RESULT?` để nhận lại dòng NG rồi xử lý như AC3 (TĐ1 thì AC2).

- **AC8 — Chống ghi trùng khi nhận lại NG**
  - Given đã có dòng log cho `(WorkStationId, TesterBootId, TesterSeq)` của kết quả NG
  - When máy gửi lại cùng dòng `#RESULT` NG (do `#RESULT?`, retry, `PONG ST=WAIT_NG` rồi hỏi lại)
  - Then App **không** ghi log/scan thứ hai, **không** mở lại popup; nếu máy vẫn đang khoá thì chỉ gửi lại `#SAVED` (hoặc `#DISCARD` nếu lần trước là bỏ qua) để mở khoá.
  - Dòng đã ghi không tem do AC7 rồi nhận lại cùng NG: không bổ sung tem sau, không ghi đè.

- **AC9 — Tem NG ở TĐ2 sửa xong đo lại**
  - Given tem T đã có bản ghi NG tại TĐ2 (AC4)
  - When dây sửa xong, đo lại TĐ2 được OK, quét tem T
  - Then lưu OK bình thường theo US-33: tem có thể có nhiều bản ghi NG và tối đa 1 bản ghi OK tại TĐ2. Log thông điện có dòng NG (tem T) rồi dòng OK (tem T) cho cùng tem.

- **AC10 — Hiển thị mã tem ở web-admin và Excel**
  - Trang "Log thông điện" (`/tester-logs`, US-34): dòng NG có mã tem hiện mã tem trong danh sách và chi tiết; dòng NG không tem hiện lý do ("TĐ1 — không in tem", "Bỏ qua quét tem — <người duyệt>", "Mất kết nối/máy reset"). Thêm lọc theo mã tem (khớp đúng, áp dụng cho mọi kết quả OK/NG/REJECTED); nếu đã có lọc theo mã tem thì giữ.
  - Excel US-36: dòng NG TĐ2 hiện mã tem (sheet Test Log); dòng NG không tem để trống mã tem và hiện lý do. Summary không đổi cách tính.

- **AC11 — Simulator hỗ trợ NGLOCK**
  - Simulator có tuỳ chọn bật `NGLOCK=1` trong `#HELLO`: sau NG vào `WAIT_NG` (`PONG ST=WAIT_NG,SEQ=n`), rút dây không VOID, cắm sợi khác không đo, trả `#UNLOCKED` / `#VOID,REASON=DISCARD` / `#BIND_FAIL,REASON=NG` / `#RESULT?` gửi lại dòng NG cũ, tự mở khoá khi mất link — theo mục 2–3 file YC firmware. Mặc định tắt (mô phỏng firmware cũ) để test tương thích AC1.

---

## Phụ thuộc

- `Documents/YC-firmware-khoa-may-khi-NG.md` (firmware — người giao việc tự làm). Triển khai App trước, firmware sau; App mới phải chạy được với firmware cũ (AC1).
- US-33 (`TesterRound` First/Second), US-34 (log thông điện, `TagCode`, NG từ firmware), US-35 (mẫu chuẩn), US-36 (Excel), US-12/US-14 (state machine, mất link/HELLO), US-18 (cấu trúc lịch sử scan NG; không dùng chế độ Scan NG), US-27 (không áp dụng Lưu/Thoát ở AC5), ADR-005 (Supervisor nâng quyền tại trạm).

## Ngoài phạm vi

- Trạm không có máy thông điện hoặc công tắc TẮT (Bypass): không đổi.
- Bắt quét tem NG ở TĐ1 (dây chưa có tem).
- Lệnh giao thức mới ngoài `SAVED/DISCARD/RESULT?`.
- Bổ sung tem vào log sau mất link/bỏ qua quét tem.
- Hàng đợi offline cho log/scan NG: trạm thông điện đang BẬT công tắc lưu thẳng server (CLAUDE.md, ngoại lệ 12/10/2026); lưu lỗi → không `SAVED`, popup ở lại, báo lỗi để quét lại.

## Câu hỏi mở (đã đặt mặc định)

- Lưu NG thất bại do server/mạng (AC4): mặc định giữ popup, báo lỗi, người vận hành quét lại; mất link thì AC7.
- Lý do không có tem: mặc định có trường lý do dạng chuỗi/enum nhỏ trong log để lọc và xuất Excel.

---

## Lịch sử triển khai

#### 2026-12-11 (dev, triển khai App/Server/web-admin/Excel/simulator — commit `fbc011d`, `a97d3a9`, `78101f2`, `2db9a8d`, `12ff885` trên nhánh `feature/thong-dien-2-lan-log`)
- **Domain:** enum `TesterNoTagReason` (`FirstRoundNoLabel`/`SkippedBySupervisor`/`LinkLostOrReset`); `TesterTestLog.NoTagReason` + `NoTagApprovedByUserId/UserName`; `TesterEventType` thêm `NgTagRejected`/`NgTagSkipped` (lưu chuỗi, không cần migration riêng).
- **Application:** `ScanService.CreateTesterNgScanAsync` — kiểm tra tem bằng đúng lõi FR-08/US-19 (chế độ chỉ kiểm tra) rồi lưu trong 1 giao dịch `Scan Result=Ng` (`TesterMode=Tester`, BOOT/SEQ/GM) + dòng log NG có `TagCode`/`ScanId`; tem không hợp lệ trả DTO khác `Ng` (không lưu); idempotent theo (trạm, BOOT, SEQ), đã có dòng log không tem thì từ chối bổ sung tem sau (AC8). `TesterLogService`: lý do NG không tem (trạm Lần 1 tự suy `FirstRoundNoLabel`), `RecordNgSkippedAsync` (người duyệt từ claim), `LookupAsync`. `ReworkLockCalculator` bỏ qua NG do máy báo (AC9). Excel US-36: thêm cột `Note` (cột 15) ghi lý do NG không tem; Summary không đổi.
- **Infrastructure:** migration `20261211082229_AddTesterNgNoTagReason` (3 cột `NoTagReason`/`NoTagApprovedByUserId`/`NoTagApprovedByUserName` + index `TagCode`) — **CHƯA chạy lên DB**.
- **Api:** `POST api/v1/scans/tester-ng` (StationApiKey), `POST api/v1/tester/test-logs/ng-skip` (Bearer + `Scan.ConfirmReject`), `GET api/v1/tester/test-logs/lookup` (StationApiKey).
- **Station.Tester:** `HELLO` đọc `NGLOCK=1`, `PONG ST=WAIT_NG`, trạng thái `WaitNgTag`; TĐ1: ghi log NG rồi `SAVED` ngay (lỗi ghi log vẫn `SAVED`); TĐ2: popup chờ quét tem, lưu NG kèm tem rồi mới `SAVED`, tem sai báo lỗi + event `NgTagRejected` và ở lại, Tổ trưởng bỏ qua -> `DISCARD` (không log/event "hủy" trùng), mất link/HELLO mới/tắt công tắc -> ghi NG không tem (`LinkLostOrReset`), App mở lại khi máy `WAIT_NG` -> `#RESULT?` + tra server trước khi mở popup, nhận lại NG đã xử lý chỉ gửi lại `SAVED`/`DISCARD`. Firmware cũ (không NGLOCK) giữ nguyên hành vi US-34.
- **Station.Wpf:** popup đỏ "DÂY NG — QUÉT TEM CỦA SỢI DÂY LỖI" (kèm lỗi HỞ/CHẬP, thông báo lỗi tem), nút "BỎ QUA QUÉT TEM (TỔ TRƯỞNG)" đăng nhập nâng quyền (`Scan.ConfirmReject`); API client `tester-ng`/`ng-skip`/`lookup`.
- **web-admin:** `/tester-logs` cột "Lỗi / Lý do" + chi tiết hiện lý do NG không tem ("TĐ1 — không in tem", "Bỏ qua quét tem — <người duyệt>", "Mất kết nối/máy reset"); lọc mã tem đã có từ US-34 (khớp đúng, mọi kết quả).
- **Simulator:** `MachineSimulator.NgLock` (mặc định TẮT = firmware cũ), `--ng-lock`, phím `n`: `WAIT_NG`, rút dây không VOID, cắm sợi khác không đo, `BIND_FAIL REASON=NG`, `RESULT?` gửi lại dòng NG, `UNLOCKED`/`VOID DISCARD`, tự mở khóa khi mất link.
- **Test:** Application.Tests 631/631 pass (+ `ScanServiceTesterNgTests`, mở rộng `TesterLogServiceTests`/`ReworkLockCalculatorTests`/`TesterLogExportServiceTests`); Station.Tester.Tests 339/339 pass (+ `TesterNgLockTests` 30 test AC1–AC8, `TesterNgLockSimulatorTests` 12 test AC11 + E2E qua simulator).
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi 0 cảnh báo; `npm run build` + `npm run lint` OK.
- **Còn thiếu / lý do giữ 🟡:** chưa test với máy thật (firmware NGLOCK chưa nạp) và chưa test tay UI popup/đăng nhập Tổ trưởng trên Station.Wpf (không có test project WPF); migration chưa chạy lên DB thật; chưa kiểm tra thực tế web-admin/Excel với dữ liệu thật. Quyết định ngoài AC: NG do máy báo ở TĐ2 không khóa rework (AC9 "OK bình thường"); thêm cột `Note` vào Excel; dùng permission `Scan.ConfirmReject` (không tạo permission mới) cho "Bỏ qua quét tem"; endpoint `lookup` để thực hiện AC8 khi App khởi động lại.
