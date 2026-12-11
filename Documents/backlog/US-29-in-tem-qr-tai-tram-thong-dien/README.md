# US-29: In tem QR tại trạm thông điện sau khi thông điện OK

**Là** Operator tại trạm Thông điện (công đoạn đầu tiên của Line)
**Tôi muốn** khi máy thông điện báo OK, phần mềm tự sinh mã và in tem QR theo đúng format SELIM, tôi dán tem lên dây rồi quét xác nhận
**Để** mỗi dây OK có đúng 1 tem QR gắn với kết quả thông điện thật, không cần in tem trước từ nơi khác, và không dán nhầm tem

**Bối cảnh:** chốt với người giao việc qua 5 vòng trao đổi 04/11/2026 → 05/11/2026. Thay đổi luồng US-12 từ "thông điện → OK → quét QR **có sẵn** trên dây" thành "thông điện → OK → **phần mềm in tem** → dán → quét xác nhận". Thông điện là **công đoạn đầu tiên** nên tem QR sinh ra tại đây. Giao thức serial với ESP32 **giữ nguyên, không sửa firmware** (máy vẫn khóa dây từ `RESULT OK` tới `SAVED`).

Format mã QR: `Documents/QR_template_SELIM_tieng_Viet.md`. Ví dụ: `LQDA9601506CSK86L330131QRINLPF113001/20260303013345/20260303013423/A165-00001-00005-00001/0000000000/`

**Phạm vi trạm:** trạm `UseArduino = true` (trạm Thông điện). Trạm khác không đổi.

---

## Acceptance Criteria

### Nội dung mã QR

- **AC1 — Cấu trúc mã**
  - Given trạm cần sinh mã tem cho 1 dây OK
  - When server sinh mã
  - Then mã ghép đúng thứ tự: `Ngành hàng` + `Mã sản phẩm` + `Mã NCC` + `Mã ngày` + `Số thứ tự` + `Phân loại` + `Nơi sản xuất` + `Mã Line` + `Số hiệu thiết bị` + `Số hạng mục` + `/` + `Bắt đầu` + `/` + `Kết thúc` + `/` + `Mã hạng mục`-`Giá trị đo`-`Giới hạn trên`-`Giới hạn dưới` + `/` + `Rework` + `/`
- **AC2 — Nguồn từng trường**
  - `Mã sản phẩm` = `ProductionPlan.Model` bỏ dấu `-` (và khoảng trắng đầu/cuối). Vd `DA96-01506C` → `DA9601506C`.
  - `Mã Line` lấy từ bảng Line → Mã Line, `Số hiệu thiết bị` lấy từ bảng Trạm → Số hiệu thiết bị, đều trong màn hình "Cấu hình tem QR" (AC4).
  - Các trường còn lại là **hằng số chung cho mọi Model** lấy từ "Cấu hình tem QR": `LQ`, `SK86`, `QR`, `IN`, `01`, `A165`, `00001`, `00005`, `00001`, `0000000000`. Giá trị đo **cố định**, không phải số đo thật. Rework **luôn là hằng số**, không tăng khi dây rework.
- **AC3 — Mã ngày** (theo **ngày dương lịch** của thời điểm kết thúc kiểm tra, không theo ngày ca)
  - Năm: `A` = 2015, đếm liền đủ 26 chữ cái: … J = 2024, K = 2025, `L` = 2026, `M` = 2027, `N` = 2028, `O` = 2029 (sửa 05/11/2026, xem quyết định 13 và 17; người giao việc có thể đổi bảng sau).
  - Tháng: `1`–`9`, `A` = 10, `B` = 11, `C` = 12.
  - Ngày: `1`–`9`, `A` = 10, … `V` = 31.
  - Vd 03/03/2026 → `L33`.
- **AC4 — Số thứ tự trong Lot**
  - Đếm theo **Lot trên toàn hệ thống** (1 Lot chạy nhiều Line vẫn dùng chung 1 dãy số, không bao giờ trùng), **tăng liên tục xuyên ngày**, chỉ cấp cho dây OK.
  - Cấp nguyên tử phía server (nhiều trạm in cùng lúc không trùng số).
  - Định dạng tối thiểu 4 chữ số (`0001`); vượt 9999 thì in đúng số thật (`10000`, `10001`…).
- **AC5 — Thời gian kiểm tra** (định dạng `yyyyMMddHHmmss`, giờ local)
  - Kết thúc = thời điểm App nhận `RESULT OK`.
  - Bắt đầu = thời điểm App thấy máy chuyển sang `TESTING` qua PONG (không sửa firmware).
  - Không bắt được `TESTING` (vd App vừa kết nối lại giữa lúc máy đang thông điện) → Bắt đầu = Kết thúc − takt time của kế hoạch đang chạy, ghi log.
- **AC6 — Mã tem = toàn bộ chuỗi QR**
  - `TagCode` lưu nguyên chuỗi QR, các trạm sau quét tem này dùng nguyên chuỗi làm mã tem.
  - Nâng giới hạn `TagCode` từ 100 → **150 ký tự** cho bảng `Scans`, `ReworkUnlocks`, `TesterEventLogs` và 7 validator liên quan (1 migration, dữ liệu cũ không ảnh hưởng). Kiểm tra lại hiển thị mã dài trên Andon và báo cáo/Excel.

### Cấu hình

- **AC7 — Màn hình "Cấu hình tem QR" (web-admin, gom 1 chỗ, chỉ Admin sửa)**
  - Gồm: bộ hằng số chung (AC2), bảng Line → Mã Line (vd SELIM1 → `LPF`), bảng Trạm → Số hiệu thiết bị (vd SELIM1-ASSEMBLY → `1130`).
  - Thiếu Mã Line hoặc Số hiệu thiết bị của trạm đang in → không sinh được mã, App hiện lỗi rõ ràng "Chưa cấu hình Mã Line / Số hiệu thiết bị cho trạm …", máy vẫn khóa dây.
- **AC8 — Template tem (thư viện chung, không gắn Model)**
  - Admin upload nhiều template `.xlsx` lên web-admin, không phân biệt Model.
  - Template có 3 dòng: `SELIM ELEC.` (chữ cố định nằm sẵn trong file), tên Model (token `{{Model}}`, **bỏ dấu `-`**), ảnh QR (token `{{QrCode}}`).
  - In bằng cơ chế sẵn có của đóng thùng (US-28: Excel/LibreOffice, máy in mặc định của Windows, máy in USB).
- **AC9 — Chọn template khi chọn kế hoạch**
  - Given Tổ trưởng chọn kế hoạch để chạy tại trạm Thông điện (US-05b)
  - When xác nhận áp dụng kế hoạch
  - Then **bắt buộc chọn template**, chưa chọn thì không cho áp dụng. Lựa chọn lưu trên server, khởi động lại App vẫn giữ.
  - (Lot và takt time đã bắt buộc khi tạo kế hoạch — không cần kiểm tra thêm lúc in.)

### Luồng in tem khi công tắc máy BẬT

State machine thêm trạng thái `Printing` giữa `Ready` và `WaitScan`:

```
Ready ─RESULT OK─▶ Printing ─in xong─▶ WaitScan ─quét đúng mã─▶ Binding ─BIND_OK─▶ Saving ─commit─▶ SAVED ─UNLOCKED─▶ Ready
```

- **AC10 — In tem khi nhận RESULT OK**
  - Given trạm đang `Ready`, không có tem chờ dán (AC14)
  - When máy gửi `RESULT OK`
  - Then App gọi server xin mã mới, gửi kèm `(TesterBootId, TesterSeq)`, thời gian bắt đầu/kết thúc → server cấp số thứ tự, sinh mã, lưu tem trạng thái **Chờ dán** → App in tem (Andon hiện "ĐANG IN TEM…") → sang `WaitScan`, Andon hiện "DÁN TEM SỐ 0131 VÀ QUÉT MÃ QR".
  - Gọi lại với cùng `(TesterBootId, TesterSeq)` → server trả **đúng mã cũ**, không cấp số mới (retry an toàn).
- **AC11 — Lỗi lệnh in**
  - Lệnh in lỗi (thiếu Excel/LibreOffice, quá thời gian, lỗi template) → Andon hiện "IN LỖI — bấm In lại", máy vẫn khóa, mã đã cấp giữ nguyên. Nút "In lại" ở trường hợp này **không tính lượt in lại** (AC13).
  - Lỗi server khi xin mã → báo lỗi, có nút "Thử lại", máy vẫn khóa, không có hàng đợi offline (giữ nguyên nguyên tắc US-12/AC14).
- **AC12 — Quét xác nhận**
  - Quét **đúng mã vừa in** → `BIND` → `BIND_OK` → lưu `Scan` (`Result = Ok`, `TesterMode = Tester`) → server commit → `SAVED` → `UNLOCKED` → tem chuyển **Đã xác nhận**, Andon "ĐÃ LƯU", về `Ready`. Bỏ bước `POST api/v1/scans/check` (FR-08) ở trạm này vì mã mới sinh không thể trùng và đây là công đoạn đầu; server vẫn kiểm tra FR-08 khi lưu như lớp bảo vệ.
  - Quét **mã khác** → "SAI TEM — quét tem số 0131 vừa in", không `BIND`, không lưu `Scan`, máy vẫn khóa; ghi event log `LABEL_MISMATCH`.
- **AC13 — In lại tem chủ động** (tem hỏng, kẹt giấy)
  - Luôn in lại **đúng mã cũ**, không sinh mã/số mới.
  - **Mọi lần in lại** đều cần Tổ trưởng đăng nhập xác nhận (permission `TesterLabel.Reprint`) — *sửa 06/11/2026, bản cũ: lần 1 Operator tự bấm, từ lần 2 mới cần Tổ trưởng*. Ngoại lệ không cần duyệt: tem **in lần đầu bị lỗi** (chưa ra giấy, chưa tính là in lại), và lần in lại đã duyệt nhưng lệnh in lỗi thì bấm In lại tiếp không phải duyệt lại (vẫn là lượt đã duyệt đó).
  - Mọi lần in lại ghi log (ai in, lần thứ mấy, người duyệt nếu có) và tăng `PrintCount` của tem.

### Tem đã in nhưng chưa quét xác nhận

- **AC14 — Tem chờ dán được dùng lại, không bỏ số**
  - Given tem đã in nhưng kết quả trên máy bị hủy trước khi quét xong, do 1 trong các trường hợp: rút dây (`VOID REMOVED`), Tổ trưởng "Hủy kết quả" (`VOID DISCARD`), máy khởi động lại, mất kết nối quá 5 giây, `BIND_FAIL REMOVED`
  - When máy gửi `RESULT OK` lần tiếp theo tại trạm đó
  - Then App **không in tem mới**, gắn tem chờ dán sang `(TesterBootId, TesterSeq)` mới, Andon hiện "DÙNG TEM ĐÃ IN SỐ 0131 — DÁN VÀ QUÉT" (tem hỏng thì dùng In lại, AC13). Thời gian kiểm tra trong mã giữ nguyên của lần in (tem đã in ra giấy, không đổi được nội dung).
  - Mỗi trạm có **tối đa 1 tem chờ dán** tại 1 thời điểm.
- **AC15 — Khởi động lại App không mất tem chờ dán**
  - Tem chờ dán lưu trên server theo trạm. App khởi động lại → đọc lại tem chờ dán; nếu máy vẫn giữ kết quả OK thì về đúng `WaitScan` với tem đó.
- **AC16 — Đổi kế hoạch/Lot khi còn tem chờ dán**
  - Given trạm còn tem chờ dán (thuộc Lot đang chạy)
  - When Tổ trưởng đổi sang kế hoạch/Lot khác
  - Then **chặn đổi**, báo "Còn tem chờ dán số 0131 — thông điện thêm 1 dây OK để dùng tem này, hoặc Hủy tem".
  - "Hủy tem" cần Tổ trưởng (permission động, vd `TesterLabel.Cancel`): tem chuyển **Đã hủy**, số thứ tự đó **bị bỏ trống** (ngoại lệ duy nhất), ghi log người hủy + lý do. Sau đó mới đổi được kế hoạch.

### In tay khi công tắc máy TẮT (Bypass)

- **AC17 — In tem bằng tay cần Tổ trưởng duyệt từng tem**
  - Given trạm có máy, công tắc TẮT (Bypass), không có tem chờ dán
  - When Operator bấm "In tem"
  - Then yêu cầu Tổ trưởng đăng nhập (permission động, vd `TesterLabel.ManualPrint`) **cho từng tem**; sai tài khoản/thiếu quyền/Hủy → không in, không cấp số.
  - Thời gian tự tính: Kết thúc = lúc in, Bắt đầu = Kết thúc − takt time. Các trường khác lấy theo cấu hình (Số hiệu thiết bị vẫn lấy của trạm).
  - Trên tem **không có ký hiệu phân biệt** in tay, nhưng server lưu cờ **In tay** + người duyệt trên bản ghi tem.
- **AC18 — Quét xác nhận ở Bypass**
  - Quét đúng mã vừa in → lưu `Scan` `Result = Ok`, `TesterMode = Bypass` → tem **Đã xác nhận**. Quét mã khác → "SAI TEM", không lưu.
  - Có tem chờ dán → bấm "In tem" không cấp mã mới mà yêu cầu dán/quét tem đó (In lại theo AC13). AC16 áp dụng y hệt.

### Lưu trữ

- **AC19 — Bản ghi tem đã cấp** (entity mới, vd `GeneratedTag`; không FK theo quy ước DB)
  - Lưu: `TagCode`, `Lot`, `Model`, `SequenceNumber`, `ProductionPlanId`, `LineId`, `WorkStationId`, `TemplateId`, `Status` (`Pending`/`Confirmed`/`Cancelled`), `IsManualPrint`, `ManualPrintApprovedBy`, `TesterBootId`/`TesterSeq` gần nhất, `TestStartedAt`, `TestEndedAt`, `TestStartEstimated` (true khi bắt đầu tính theo takt), `PrintCount`, thời điểm tạo/xác nhận/hủy, người hủy + lý do.
  - Bộ đếm số thứ tự theo Lot lưu bảng riêng, cấp nguyên tử.
  - Event log máy bổ sung loại: `LABEL_PRINTED`, `LABEL_REPRINTED`, `LABEL_MISMATCH`, `LABEL_CANCELLED`, `LABEL_MANUAL_PRINT`.

---

**Quyết định đã chốt (04–05/11/2026, người giao việc):**
1. Thông điện là công đoạn đầu tiên; tem QR sinh ra tại trạm này.
2. Lưu `Scan` OK **sau khi quét xác nhận**, không lưu lúc in. Giữ bước quét xác nhận.
3. Mã ngày theo ngày dương lịch; bảng năm A = 2015 … L = 2026, đếm liền (tạm thời, có thể đổi — xem quyết định 17).
4. Số thứ tự theo Lot toàn hệ thống, chỉ đếm OK, xuyên ngày, vượt 9999 in số thật.
5. Thời gian bắt đầu: không sửa firmware (phương án B) — theo `TESTING` qua PONG, không bắt được thì Kết thúc − takt time. Giá trị đo cố định như mẫu.
6. Hằng số cấu hình chung mọi Model; gom toàn bộ cấu hình tem QR (hằng số + Mã Line + Số hiệu thiết bị) về **1 màn hình**.
7. In tay ở Bypass: Tổ trưởng duyệt **từng tem**; thời gian tính theo takt time; không đánh dấu trên tem nhưng lưu cờ In tay.
8. Rework trên mã luôn là hằng số `0000000000`.
9. Template thư viện chung, chọn khi chọn kế hoạch; 3 dòng `SELIM ELEC.` / Model bỏ dấu `-` / QR. Máy in USB như đóng thùng.
10. Tem đã in bắt buộc dùng: tem chờ dán dùng lại cho dây OK kế tiếp; đổi kế hoạch thì chặn tới khi dùng hết hoặc Tổ trưởng hủy tem.
11. In lại: luôn cùng mã. *(Quy tắc duyệt đã đổi ở quyết định 18.)*
12. `TagCode` = toàn bộ chuỗi QR, nâng lên 150 ký tự.

**Quyết định bổ sung sau khi dev bàn giao (05/11/2026, người giao việc):**
13. **Bảng mã năm** giữ đúng như người giao việc đưa ra: L = 2026, M = 2027, N = 2028, O = 2029. Code hiện tại (bỏ chữ `I`: … H = 2023, J = 2024, K = 2025, L = 2026) khớp bảng này. Công thức `'A' + (năm − 2016)` ghi ở AC3 là sai (cho K = 2026), không áp dụng. Khi SELIM gửi bảng mã năm chính thức thì cập nhật lại. *(Cách diễn đạt "bỏ chữ `I`" đã thay bằng quyết định 17.)*
14. **Bypass vẫn phải quét xác nhận** tem vừa in tay, và bản ghi phải phân biệt được với thông điện: `Scan.TesterMode = Bypass` (khác `Tester`) + `GeneratedTag.IsManualPrint` + người duyệt — code hiện tại đã đáp ứng. Không cho quét tem in sẵn từ nơi khác ở Bypass (mọi tem đều sinh tại trạm này).
15. **Quy trình xưởng: tem in ra là dán ngay lên dây và quét**, nên trong vận hành bình thường không có tem chờ dán. Giữ nguyên cơ chế "tem chờ dán" (AC14/AC15) và "Hủy tem" (AC16) chỉ như lưới an toàn cho sự cố kỹ thuật (rút dây/mất điện/mất kết nối đúng lúc giữa dán và quét) — dây mang tem được cắm lại thông điện và dùng lại đúng tem đó. Không sửa code.
16. **Phân quyền mặc định** đồng ý như dev seed: `TesterLabel.Reprint`/`Cancel`/`ManualPrint` cho Supervisor, Admin, Manager; `QrLabelConfig.View` cho Admin, Supervisor; `QrLabelConfig.Update` chỉ Admin.
17. **Bảng mã năm diễn đạt lại (05/11/2026)**: đổi từ "A = 2016, bỏ chữ `I`" sang **"A = 2015, đếm liền đủ 26 chữ cái"** cho dễ hiểu, tránh nhầm lẫn. Kết quả in ra giống hệt cho mọi năm từ 2024 đến 2040 (chỉ khác các năm ≤ 2023, không bao giờ in). Cấu hình `YearCodeBaseYear` mặc định 2015; migration `YearCodeBaseYear2015` đổi dòng cấu hình đang giữ 2016 thành 2015.
18. **In lại cần Tổ trưởng xác nhận MỌI lần (06/11/2026)** — thay quyết định 11 cũ "lần 1 tự do". Áp dụng cả In lại khi công tắc BẬT lẫn In lại tem in tay ở Bypass. Tem in lần đầu bị lỗi vẫn để Operator tự in lại (chưa có tem nào ra giấy).

**Rủi ro cần đo khi triển khai:** in qua Excel/LibreOffice mất vài giây mỗi tem (đủ cho đóng thùng, chưa chắc đủ cho từng dây). Đo trên máy in thật; nếu chậm hơn nhịp sản xuất thì chuyển sang gửi lệnh in trực tiếp (TSPL/ZPL) — cần story/ADR riêng.

**Nguồn FR:** SRS FR-29 (bổ sung 05/11/2026), sửa FR-12; mục 6 quy tắc 22; mục 7 AC-38 → AC-43
**Phụ thuộc:** US-12, US-14 (state machine máy thông điện), US-11 (công tắc/Bypass), US-05b (chọn kế hoạch), US-28 (cơ chế template + in Excel/LibreOffice + QRCoder), US-30 (takt time luôn có giá trị — đã bắt buộc > 0 sẵn)

---

## Trạng thái triển khai

- **Trạng thái:** 🟡 Một phần
- **Cập nhật:** 2026-11-06

## Lịch sử triển khai (ghi chú backlog)

#### 2026-11-05 (ba, tạo story mới)
- Phát sinh từ yêu cầu người giao việc 04/11/2026: in tem QR tại trạm thông điện sau khi OK, quét xác nhận.
- Chốt toàn bộ điểm mở qua 5 vòng trao đổi (xem mục "Quyết định đã chốt").
- Đồng bộ SRS: FR-29 mới, ghi chú tại FR-12, mục 6 quy tắc 22, mục 7 AC-38 → AC-43, mục 8.1, mục 8.2 (rủi ro tốc độ in).

#### 2026-11-05 (dev, implement backend + Station.Tester + Station.Wpf + web-admin)
- **Domain:** entity `GeneratedTag`, `LotTagCounter`, `QrLabelSettings`, `QrLabelLineCode`, `QrLabelEquipmentCode`, `TesterLabelTemplate`; enum `GeneratedTagStatus`; `ProductionPlanStage.TesterLabelTemplateId`; `TesterEventType` +5 loại LABEL_*; permission `TesterLabel.{Reprint,Cancel,ManualPrint}`, `QrLabelConfig.{View,Update}`.
- **Application:** `TesterTagCodeBuilder` (AC1-AC4), `TesterLabelService` (cấp tem idempotent theo (trạm, BootId, Seq), tem chờ dán dùng lại, in lại, hủy, in tay, xác nhận khi lưu Scan), `QrLabelConfigService` (cấu hình + thư viện template), `IUnitOfWork.ExecuteInTransactionAsync`, `ILotTagSequenceGenerator`; `ProductionPlanStageService.ApplyAsync` bắt buộc template (AC9) + chặn đổi kế hoạch khi còn tem chờ dán (AC16); `PackingLabelGenerator.GenerateFromTokens` dùng chung với tem đóng thùng; `TagCode` 100 -> 150 (7 validator).
- **Infrastructure:** cấu hình EF các bảng mới, `LotTagSequenceGenerator` (`INSERT ... ON DUPLICATE KEY UPDATE`, unique `LotKey`), `TesterLabelTemplateFileStorage`, seed permission; 2 migration `TagCodeMaxLength150`, `AddTesterLabelTables` (CHƯA `database update`).
- **Api:** `TesterLabelsController` (`api/v1/tester/labels`: cấp tem, pending, file, printed, reprint, reprint-approved, cancel, manual), `QrLabelConfigController` (`api/v1/qr-label-config` + templates), `Apply` nhận body `testerLabelTemplateId`.
- **Station.Tester:** trạng thái `Printing`, `ITesterLabelGateway`, so mã quét == mã đã in (bỏ `CheckTagAsync` ở chế độ tem), `LabelMismatch`, thời gian bắt đầu theo PONG `TESTING`, đồng bộ lại sau reconnect/restart/VOID. Không sửa giao thức/firmware.
- **Station.Wpf:** `TesterLabelGateway`/`TesterLabelApiClient`, `LabelFilePrinter` (tách từ `PackingLabelPrintService`, dùng chung Excel/LibreOffice), Andon: Printing, Thử lại xin mã, In lại (lần 2 cần LoginDialog `TesterLabel.Reprint`), Hủy tem (+lý do), Bypass: IN TEM (Tổ trưởng duyệt từng tem), đối chiếu mã quét; chọn template ở màn Chọn kế hoạch.
- **web-admin:** màn "Cấu hình tem QR" (hằng số, Mã Line, Số hiệu thiết bị, thư viện template), nhãn permission mới.
- **Test:** Application.Tests 475 pass (thêm TesterTagCodeBuilder, TesterLabelService, ProductionPlanStage template/AC16, GenerateFromTokens); Station.Tester.Tests 178 pass (18 test luồng tem). Chưa có test cho `LotTagSequenceGenerator` (cần MySQL thật).
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi/0 cảnh báo; `npm run build` OK.
- **Còn thiếu / lý do giữ 🟡:** chưa test với máy in USB và máy thông điện thật; chưa chạy migration/đo tốc độ in Excel/LibreOffice (rủi ro đã nêu); chưa test tay UI WPF/web-admin. Điểm cần chốt: (1) AC3 mâu thuẫn công thức `'A'+(năm−2016)` và bảng L=2026 -> đã làm theo bảng (bỏ chữ I); (2) Bypass chưa có tem chờ dán mà quét -> hiện đang chặn "Chưa có tem — bấm IN TEM"; (3) Hủy tem chỉ cho khi không giữ kết quả OK (Ready/Bypass).

#### 2026-11-06 (claude, in lại cần Tổ trưởng mọi lần — quyết định 18)
- **Application:** `TesterLabelService.ReprintAsync` từ chối mọi lần in lại không có người duyệt (trước: chỉ từ lần 2); tem `PrintCount = 0` (in lần đầu lỗi) vẫn đi đường ghi nhận in lần đầu, không cần duyệt.
- **Api:** bỏ endpoint `POST api/v1/tester/labels/{id}/reprint` (StationApiKey, in lại lần 1 không duyệt); chỉ còn `reprint-approved` (Bearer + `TesterLabel.Reprint`).
- **Station.Tester:** `ReprintNeedsApproval` đúng từ `PrintCount >= 1` (trước `>= 2`); `ITesterLabelGateway.CountReprintAsync` bắt buộc token.
- **Station.Wpf:** `TesterLabelApiClient.CountReprintAsync` bắt buộc token, bỏ nhánh gọi `reprint`; In lại tem Bypass luôn mở LoginDialog `TesterLabel.Reprint`.
- **Test:** sửa `ReprintAsync_MoiLanCanTruongDuyet`, `InLai_MoiLanCanToTruongDuyet`, thêm `InLai_DaDuyetNhungInLoi_InLaiKhongCanDuyetLai`; Application.Tests 504 pass, Station.Tester.Tests 196 pass.
- **Build:** `Station.Wpf` và `Api` build 0 lỗi.
- **Còn thiếu:** chưa test tay trên trạm thật (bấm In lại phải hiện hộp đăng nhập Tổ trưởng ngay lần đầu).

#### 2026-11-06 (claude, sửa nút HỦY TEM hiện nhưng mờ)
- **Lỗi:** máy Ready, có dòng "Còn tem chờ dán số …", nút HỦY TEM hiện ra nhưng mờ không bấm được. `CanCancelPendingLabel` phụ thuộc trạng thái máy; `SyncTesterLabelState` và `PendingLabel` chỉ báo đổi thuộc tính (Visibility cập nhật) mà không báo lại `CanExecute` của command.
- **Station.Wpf:** `PendingLabel` + `SyncTesterLabelState` gọi `NotifyCanExecuteChanged` cho `CancelPendingLabelCommand`, `ManualPrintLabelCommand`, `ReprintBypassLabelCommand` (IN TEM / IN LẠI ở Bypass cùng lỗi tiềm ẩn).
- **Build:** `Station.Wpf` 0 lỗi (build ra thư mục tạm vì app đang chạy khóa bin).
- **Còn thiếu:** chưa bấm thử lại trên trạm.
