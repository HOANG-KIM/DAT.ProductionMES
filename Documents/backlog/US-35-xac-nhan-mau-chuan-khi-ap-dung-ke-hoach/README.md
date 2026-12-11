# US-35: Xác nhận mẫu chuẩn trên máy thông điện khi áp dụng kế hoạch

**Là** Tổ trưởng
**Tôi muốn** khi áp dụng kế hoạch tại trạm thông điện, App hỏi "Đã cài mẫu chuẩn đúng cho Model này chưa?" và chỉ cho ghi kết quả/quét tem sau khi tôi đăng nhập xác nhận
**Để** tránh trường hợp quên cài lại mẫu của Model đang chạy, máy vẫn so theo mẫu của Model khác

**Bối cảnh:** chốt với người giao việc 11/12/2026, cùng đợt US-33/US-34/US-36. Người giao việc **không** muốn đăng ký cố định mẫu ↔ Model. Quyết định:
1. Tổ trưởng xác nhận **mỗi lần Áp dụng kế hoạch**, đối chiếu theo **Model/Revision của kế hoạch** hiển thị trên banner.
2. **Không** hiển thị mã mẫu (GM, vd `3A7F`) hay gợi ý "mẫu lần trước" trên banner — mã hex khó hiểu với Tổ trưởng, không giúp nhận biết Model (phương án gợi ý mẫu lần trước đã cân nhắc và bỏ).
3. Bấm Lưu **luôn bắt buộc đăng nhập** Tổ trưởng, kể cả vừa đăng nhập ở bước Áp dụng — tránh bấm nhầm hoặc công nhân tự ý bấm.
4. Mẫu trên máy bị đổi giữa ca (GM khác lần xác nhận) → phải xác nhận lại.

Áp dụng cho **mọi** trạm có máy thông điện (TĐ1 và TĐ2).

---

## Acceptance Criteria

- **AC1 — Banner xác nhận khi áp dụng kế hoạch**
  - Given trạm có máy (`UseArduino = true`), công tắc BẬT, Tổ trưởng **Áp dụng** kế hoạch (US-05b), kể cả áp dụng lại kế hoạch đang Paused
  - Then sau khi áp dụng, Andon hiện banner chặn:
    > **ĐÃ CÀI MẪU CHUẨN ĐÚNG CHO MODEL <Model> / REV <Revision> CHƯA?**
    > [ĐÃ CÀI ĐÚNG — ĐĂNG NHẬP ĐỂ LƯU]
  - Banner **không** hiện mã mẫu (GM) hay mẫu lần trước.
  - Bấm nút → **luôn** mở hộp đăng nhập Tổ trưởng (permission `TesterGolden.Confirm`, seed Supervisor/Admin/Manager), không dùng lại phiên đăng nhập của bước Áp dụng. Đăng nhập thành công mới lưu xác nhận; hủy đăng nhập → banner giữ nguyên.

- **AC2 — Trước khi xác nhận: không ghi gì, khóa quét**
  - App không ngăn máy thông điện (không có lệnh chặn trong giao thức). Kết quả máy gửi về khi **chưa xác nhận**: OK → App tự `#DISCARD`; NG → bỏ qua. **Không** ghi log thông điện, **không** cho quét.
  - Andon hiện "CHỜ TỔ TRƯỞNG XÁC NHẬN MẪU CHUẨN".
  - Máy chưa có mẫu (`GM=0000`) → giữ banner "Máy chưa có mẫu — cần Learn" của US-12, không cho Lưu.
  - Máy chưa kết nối lúc áp dụng → banner xác nhận hiện khi máy kết nối lần đầu (sau `HELLO`).

- **AC3 — Mẫu đổi giữa ca: phải xác nhận lại**
  - Given đã xác nhận cho (trạm, kế hoạch) khi máy đang có mẫu GM `3A7F` (App tự ghi nhận GM lúc xác nhận, không hiển thị)
  - When App thấy GM trên máy khác `3A7F` (qua `HELLO`, `RESULT` hoặc `#GOLDEN` máy tự gửi sau Learn + Lưu)
  - Then quay về trạng thái AC2 (khóa quét, tự DISCARD kết quả OK đang chờ, ghi event log `GOLDEN_CHANGED` từ/đến), banner AC1 hiện lại với dòng phụ "Mẫu trên máy vừa thay đổi — xác nhận lại".

- **AC4 — Lưu lịch sử xác nhận**
  - Mỗi lần Lưu ghi 1 bản ghi: trạm, kế hoạch, Model, Revision, GM lúc xác nhận, người xác nhận, thời điểm. Dùng cho truy vết và AC3/AC5.
  - Khởi động lại App với cùng kế hoạch Running và GM trên máy không đổi → **không** hỏi lại (đã xác nhận trên server). GM khác → AC3.

- **AC5 — Bypass**
  - Công tắc TẮT → không hỏi xác nhận mẫu. Bật lại công tắc → nếu GM khác lần xác nhận gần nhất của (trạm, kế hoạch) thì hỏi lại theo AC3.

---

## Phụ thuộc

- US-05b (Áp dụng kế hoạch), US-11/US-12/US-14 (state machine, HELLO/GM), US-34 (bảng mẫu chuẩn, `#GOLDEN`), US-22 (permission, đăng nhập nâng quyền).

---

## Lịch sử triển khai

*(Chưa triển khai.)*
