# US-33: Trạm Thông điện lần 2 — không in tem, quét lại tem đã in ở lần 1

**Là** Tổ trưởng / Operator
**Tôi muốn** có thêm công đoạn "Thông điện 2" (TĐ2) sau "Thông điện 1" (TĐ1): máy thông điện OK thì quét lại tem đã in ở TĐ1, không in tem mới
**Để** đáp ứng yêu cầu Double Inspection của khách hàng SELIM: mọi dây phải thông điện 2 lần trước khi xuất hàng, và hệ thống chặn được dây chưa thông điện đủ 2 lần

**Bối cảnh:** chốt với người giao việc 11/12/2026, qua 6 vòng trao đổi. Yêu cầu gốc của khách SELIM:
> 1. Double Inspection (Circuit Test & Visual Inspection): products must undergo two inspections for both circuit testing and visual inspection before shipment; determine and clearly mark the inspection locations for the second inspection.
> 2. Circuit Test LOG DATA: collect and share the LOG DATA recorded by the circuit testing monitor with the Selim Quality Team every week upon shipment.

Phần (2) thuộc US-34 (ghi log) và US-36 (xuất Excel). US-35 bổ sung bước xác nhận mẫu chuẩn cho cả TĐ1 và TĐ2.

Quyết định đã chốt (11/12/2026):
1. TĐ2 là **công đoạn riêng, trạm riêng, máy thông điện riêng**, đứng ngay sau TĐ1 trong trình tự công đoạn của Line. **Không** thông điện lại trên chính trạm TĐ1, vì quy tắc chống trùng `(TagCode, Stage)` sẽ chặn.
2. Tại TĐ2 **không in tem**. Máy OK thì người vận hành quét tem đã dán từ TĐ1.
3. Tem chưa có bản ghi OK ở TĐ1 thì bị từ chối bằng quy tắc "đã qua công đoạn liền trước" sẵn có (FR-08), không thêm kiểm tra mới. Thông báo ghi rõ **"CHƯA THÔNG ĐIỆN LẦN 1"**.
4. Lượt quét bị từ chối tại TĐ2 **không lưu lịch sử scan**, **không** qua banner Lưu/Thoát của US-27. App tự gửi `#DISCARD` để máy mở khóa cho người vận hành rút dây mang về TĐ1. Kết quả máy được ghi `REJECTED` trong log thông điện (US-34).
5. Bypass (tắt công tắc máy) vẫn cho phép ở TĐ2, giữ đúng cơ chế US-11: Tổ trưởng đăng nhập + lý do + lịch sử, xác nhận **1 lần khi tắt**. Áp dụng cho cả TĐ1 và TĐ2.
6. **Không** kiểm tra TĐ2 phải dùng máy khác máy TĐ1.
7. Ngoại quan lần 2: không cần code. Khách chỉ cần đánh dấu vật lý vị trí kiểm lần 2. Nếu cần quét, người giao việc tự thêm 1 công đoạn quét thường phía sau (cấu hình US-02/US-03).
8. Dây đã thông điện lúc máy mất kết nối với App thì không có bản ghi. Dây này đến công đoạn sau (vd Ngoại quan) bị chặn "chưa qua công đoạn liền trước", phải mang về TĐ2 thông điện + quét lại. Không cần xử lý gì mới.

---

## Acceptance Criteria

- **AC1 — Cấu hình vai trò trạm thông điện**
  - Given Admin sửa trạm làm việc có "Trạm có máy thông điện" (`UseArduino = true`)
  - Then có thêm lựa chọn **"Lần thông điện"**: `Lần 1 — in tem` (mặc định, giữ hành vi US-29 cho trạm hiện có) hoặc `Lần 2 — quét tem có sẵn`.
  - Trạm `UseArduino = false` không hiện lựa chọn này.
  - Lần thông điện lưu trên server, ghi vào mỗi dòng log thông điện (US-34) để báo cáo/xuất Excel biết lượt đó là lần 1 hay lần 2.

- **AC2 — Trạm Lần 2 không in tem**
  - Given trạm Lần 2, công tắc BẬT, máy gửi `#RESULT,...,R=OK`
  - Then App **không** cấp số tem, **không** in, chuyển thẳng sang chờ quét với chữ lớn **"THÔNG ĐIỆN LẦN 2 OK — QUÉT TEM TRÊN DÂY"**.
  - Màn hình Chọn kế hoạch tại trạm Lần 2 **không** yêu cầu chọn template tem (US-29 AC9 chỉ áp dụng trạm Lần 1). Các nút In lại / Hủy tem / In tay Bypass của US-29 **không hiện** ở trạm Lần 2.

- **AC3 — Quét tem hợp lệ tại TĐ2**
  - Given máy đang giữ kết quả OK, Operator quét tem đã có bản ghi OK tại công đoạn liền trước (TĐ1), chưa có OK tại TĐ2
  - Then App kiểm tra tem (FR-08, chỉ kiểm tra không lưu) → `#BIND` → `#BIND_OK` → lưu `Scan` (`Result = Ok`, `TesterMode = Tester`, các trường máy như US-12) → `#SAVED` → hiện "ĐÃ LƯU <tem>".
  - Dòng log thông điện của kết quả này chuyển `OK`, gắn mã tem (US-34).

- **AC4 — Tem chưa qua TĐ1: từ chối, không lưu lịch sử, tự DISCARD**
  - Given máy đang giữ kết quả OK, Operator quét tem **chưa có** bản ghi OK tại TĐ1
  - Then banner đỏ **"CHƯA THÔNG ĐIỆN LẦN 1 — Mang dây về Thông điện 1"**; **không** gửi `BIND`, **không** lưu `Scan`, **không** hiện banner Lưu/Thoát (US-27).
  - App tự gửi `#DISCARD,SEQ=n` (không cần Tổ trưởng duyệt). Máy trả `#VOID,REASON=DISCARD` và mở khóa.
  - Log thông điện ghi `REJECTED`, có mã tem vừa quét, lý do "Chưa thông điện lần 1" (US-34).

- **AC5 — Các lý do từ chối khác tại TĐ2: xử lý giống AC4**
  - Tem đã có OK tại TĐ2 (trùng tem), tem đang khóa rework, hoặc mọi lý do từ chối khác của FR-08 tại trạm Lần 2 đang BẬT công tắc: cùng cách xử lý AC4. Banner hiện đúng lý do, không lưu `Scan`, không Lưu/Thoát, tự `#DISCARD`, log `REJECTED` kèm lý do.
  - Trạm Lần 1 **giữ nguyên** hành vi US-29: quét sai mã vừa in → "SAI TEM", máy vẫn khóa, chờ quét đúng tem, không tự DISCARD.

- **AC6 — Thông báo "chưa thông điện" ở công đoạn sau**
  - Given trình tự Line có TĐ1 → TĐ2 → Ngoại quan
  - When quét tại Ngoại quan một tem chưa có OK tại TĐ2
  - Then thông báo từ chối ghi rõ **"CHƯA THÔNG ĐIỆN LẦN 2"** (thay cho câu chung "chưa qua công đoạn liền trước"). Luồng Lưu/Thoát của US-27 tại trạm thường giữ nguyên.
  - Quy tắc hiển thị: khi công đoạn liền trước là trạm thông điện, thông báo dùng "CHƯA THÔNG ĐIỆN LẦN <n>" theo AC1. Công đoạn liền trước là công đoạn thường thì giữ câu cũ.

- **AC7 — Bypass tại TĐ2**
  - Given Tổ trưởng tắt công tắc máy tại trạm Lần 2 (cơ chế US-11: đăng nhập + lý do + lịch sử)
  - Then trạm chạy luồng quét thường, lưu `Result = Ok`, `TesterMode = Bypass`, vẫn tính là đã qua TĐ2. Không in tem (không có In tay Bypass ở trạm Lần 2).
  - Lượt Bypass **không** ghi vào log thông điện và **không** có trong file gửi khách (US-36). Vẫn tra cứu được trong lịch sử scan qua `TesterMode = Bypass`.

- **AC8 — Không dùng Scan NG / Rework tại trạm thông điện đang BẬT công tắc** *(áp dụng cả trạm Lần 1 và Lần 2)*
  - Nút/mã vạch Chế độ Scan NG (US-18) **ẩn/bị bỏ qua** khi trạm có máy và công tắc BẬT. NG do máy gửi về (US-34): sửa xong thông điện lại OK là quét được ngay, không cần mở khóa rework (US-19).
  - Khi công tắc TẮT (Bypass) cũng không dùng Scan NG (tạm thời, chốt 11/12/2026, sẽ xem lại nếu phát sinh).
  - Trạm không có máy thông điện giữ nguyên US-18/US-19.

---

## Phụ thuộc

- US-03 (trình tự công đoạn — thêm TĐ2 vào trình tự Line), US-04 (cấu hình trạm), US-08 (kiểm tra tem), US-11/US-12/US-14 (state machine máy), US-27 (không áp dụng Lưu/Thoát ở AC4/AC5), US-29 (trạm Lần 1).
- US-34 (log thông điện, kết quả NG từ firmware), US-35 (xác nhận mẫu chuẩn — áp dụng cả TĐ2).

---

## Lịch sử triển khai

*(Chưa triển khai.)*
