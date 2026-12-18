# US-42: Màn hình "In lại tem thùng" cho Tổ trưởng

**Là** Tổ trưởng (Supervisor) tại trạm Đóng thùng
**Tôi muốn** nhập Model + Lot + Số thùng để hệ thống tìm đúng thùng đã đóng rồi in lại tem, kể cả thùng của kế hoạch đã Completed
**Để** in bù tem bị lỗi/mất/hỏng/dán nhầm mà không phụ thuộc kế hoạch đang chạy, và vẫn truy vết được ai đã in lại thùng nào, khi nào

**Nguyên tắc:** chỉ in lại thùng ĐÃ CÓ THẬT trong dữ liệu (`PackingBox`), dữ liệu in lấy từ snapshot của thùng. KHÔNG cho nhập tay số lượng/ngày/Week để in tem tự do (tránh tạo tem không khớp thực tế). (Model, Lot, Số thùng) xác định duy nhất 1 thùng vì số thùng không trùng trong cùng (Model, Lot) — `PackingBoxService.EnsureBoxNoNotUsed`. Week KHÔNG cần nhập: tính từ ngày đóng thùng khi in (`{{Week}}`, ISO 8601).

## Acceptance Criteria

- **AC1 — Vào màn hình cần Tổ trưởng đăng nhập nâng quyền**
  - Given Operator đang ở màn hình Andon tại trạm Đóng thùng
  - When bấm "In lại tem thùng"
  - Then hệ thống yêu cầu đăng nhập Tổ trưởng (re-auth như US-18/US-27, ADR-005: Bearer + Refresh Token); chỉ tài khoản có permission `PackingLabel.Reprint` (mặc định Admin + Supervisor, KHÔNG Manager) mới vào được; thiếu quyền -> báo rõ, không mở màn hình
- **AC2 — Nhập thông tin tìm thùng**
  - Given đã vào màn hình
  - Then có 3 ô bắt buộc: Model, Lot, Số thùng (số nguyên > 0); Model và Lot điền sẵn theo kế hoạch đang Running của trạm (nếu có), sửa được; thiếu/không hợp lệ -> chặn nút "Tìm", báo lỗi tại ô
- **AC3 — Tìm thùng khớp**
  - When bấm "Tìm"
  - Then server tìm thùng có (Model, Lot, Số thùng) khớp — so khớp Model/Lot không phân biệt hoa/thường, bỏ khoảng trắng 2 đầu (cùng quy tắc `GetBoxesInSameModelLotAsync`), không giới hạn theo Line/trạm/kế hoạch hay trạng thái kế hoạch (Running/Paused/Completed/Cancelled)
- **AC4 — Xem trước trước khi in**
  - Given tìm thấy thùng Completed
  - Then hiện thông tin xem trước (chỉ đọc): Model, Part name, Lot, Số thùng, Số lượng trong thùng, Ngày đóng, Week, Line/Trạm đã đóng, Kế hoạch (kèm trạng thái), Số lần đã in lại; nút "In" mới bật
- **AC5 — Không tìm thấy / thùng chưa đóng xong**
  - Given không có thùng khớp -> báo "Không tìm thấy thùng số X của Model Y / Lot Z"
  - Given thùng khớp đang mở (chưa đủ số lượng) -> báo "Thùng số X đang đóng dở (a/b), chưa có tem để in lại"
  - Then nút "In" không bật
- **AC6 — In lại theo snapshot**
  - When bấm "In"
  - Then in đúng nội dung theo snapshot của thùng (US-28, US-38 AC6), KHÔNG tính lại từ cấu hình Model hiện tại; không sinh thêm thùng, không đổi số thùng/số lượng/trạng thái kế hoạch
- **AC7 — Dùng lệch in và máy in của trạm đang in**
  - Then dùng lệch in (US-38 `PackingLabel.Calibrate`) + máy in của TRẠM ĐANG THAO TÁC (không phải trạm đã đóng thùng); loại mẫu (Excel/Thiết kế) và bố cục theo mẫu hiện tại của Model, dữ liệu theo snapshot
- **AC8 — Số bản in**
  - Then ô số bản mặc định 1, tối thiểu 1, tối đa 5; ngoài giới hạn -> chặn, báo lý do
- **AC9 — Lý do in lại (không bắt buộc)**
  - Then có ô lý do (chọn nhanh: hết giấy / kẹt giấy / tem hỏng / dán nhầm / khác, hoặc nhập tự do), để trống vẫn in được
- **AC10 — Ghi log lịch sử in lại**
  - Given mỗi lần lệnh in lại được gửi thành công (từ màn hình này VÀ từ nút "IN LẠI" nhanh ở Andon — US-25 AC13/US-41)
  - Then lưu bản ghi chỉ thêm, không sửa/xoá: thùng, người thực hiện (Tổ trưởng đã đăng nhập; với nút nhanh của Operator ghi theo trạm), trạm in, thời điểm, số bản, lý do (nếu có); "Số lần đã in lại" ở AC4 đếm từ log này. Cần migration thêm bảng log
- **AC11 — Lỗi in**
  - Given không kết nối được máy in / thiếu mẫu tem
  - When bấm "In"
  - Then báo lỗi rõ ràng tại màn hình, giữ nguyên thông tin đã nhập để bấm in lại; KHÔNG ghi log cho lần thất bại ở lệnh gọi in (giống US-25 AC13)
- **AC12 — Phiên Tổ trưởng hết hạn**
  - Given token Tổ trưởng hết hạn/bị thu hồi giữa chừng
  - When tìm hoặc in
  - Then yêu cầu đăng nhập lại, không in, không mất thông tin đã nhập
- **AC13 — Nút "IN LẠI" nhanh ở Andon giữ nguyên**
  - Then US-25 AC13 + US-41 không đổi: Operator vẫn in lại thùng vừa đóng bằng nút nhanh, không cần đăng nhập (có ghi log theo AC10); màn hình này dành cho thùng khác/cũ hơn
- **AC14 — Phân quyền**
  - Then permission `PackingLabel.Reprint` (resource `PackingLabel` và action `Reprint` đã có sẵn trong enum, chỉ thêm catalog + seed, mặc định cấp Admin + Supervisor) cấp/thu hồi được qua UI phân quyền (ADR-004); web-admin chưa cần màn hình xem log ở bản đầu

**UI:** popup từ màn hình Andon (form nhỏ 3 ô + xem trước, không cần trang riêng); `Esc` đóng popup theo ADR-006. Popup đặt trên `AndonBoardWindow` nên theo phong cách Andon hiện có (nền tối), không theo Light theme ADR-007.

**Phụ thuộc:** US-41 (làm trước), US-25, US-28, US-38 (in snapshot, lệch in), US-18/US-27 (mẫu re-auth), ADR-004, ADR-005, ADR-006

**Nguồn FR:** FR-25; FR-38 (bổ sung 15/12/2026)

**Quyết định đã chốt (người giao việc, 15/12/2026):**
1. Tìm thùng bằng nhập Model + Lot + Số thùng (không dùng màn hình danh sách/bộ lọc); Week không nhập, tự tính.
2. Bắt buộc Tổ trưởng đăng nhập, permission `PackingLabel.Reprint` (Admin + Supervisor).
3. Có ghi log in lại (cả nút nhanh ở Andon); web-admin xem log để bản sau.
4. Số bản mặc định 1, tối đa 5; lý do không bắt buộc.
5. Thùng cũ khi Model đã đổi mẫu tem: bố cục theo mẫu hiện tại, dữ liệu theo snapshot.

---

## Trạng thái triển khai
- **Trạng thái:** ⬜ Chưa làm
- **Cập nhật:** 2026-12-15

## Lịch sử triển khai
