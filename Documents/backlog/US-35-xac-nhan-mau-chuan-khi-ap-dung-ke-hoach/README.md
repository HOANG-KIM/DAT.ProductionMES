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

#### 2026-12-11 (dev, xác nhận mẫu chuẩn khi áp dụng kế hoạch — commit `9ffb017` trên nhánh `feature/thong-dien-2-lan-log`)
- **Domain:** entity `TesterGoldenConfirmation` (trạm, kế hoạch, Model/Revision snapshot, GM, người xác nhận, thời điểm); `ProductionPlanStage.AppliedAtUtc` (mốc Áp dụng gần nhất); `PermissionResource.TesterGolden` + `PermissionAction.Confirm`; `TesterEventType.GoldenChanged`.
- **Application:** `ITesterGoldenService`/`TesterGoldenService` — `ConfirmAsync` (chỉ trạm có máy, bắt buộc kế hoạch Running, từ chối GM `0000`, người xác nhận từ claim) và `GetStateAsync` (xác nhận còn hiệu lực = lưu SAU lần Áp dụng gần nhất, nên áp dụng lại kế hoạch đã Paused phải xác nhận lại); `ProductionPlanStageService.ApplyAsync` ghi `AppliedAtUtc`; validator.
- **Infrastructure/Api:** migration `AddTesterGoldenConfirmation` (bảng mới + cột `AppliedAtUtc`, chưa chạy DB thật); seed `TesterGolden.Confirm` cho Admin/Supervisor/Manager; `GET api/v1/tester/golden-confirmation` (StationApiKey), `POST api/v1/tester/golden-confirmations` (Bearer + `TesterGolden.Confirm`, token của lần đăng nhập này).
- **Station.Tester:** `TesterStationController` — `AwaitingGoldenConfirmation` (chưa có xác nhận hợp lệ với GM trên máy; chưa đọc được server coi như chưa xác nhận): OK tự `#DISCARD` (và gửi lại khi PONG vẫn WAIT_BIND), NG bỏ qua, không log, không cho quét, chữ "CHỜ TỔ TRƯỞNG XÁC NHẬN MẪU CHUẨN"; GM đổi qua HELLO/RESULT/`#GOLDEN` -> event `GOLDEN_CHANGED` (từ -> đến, mỗi cặp 1 lần) + tự hủy kết quả OK đang giữ; `ConfirmGoldenAsync(token)`; `RefreshGoldenConfirmation()` (Start, đồng bộ lại, Andon gọi; lỗi mạng tự thử lại 5s); Bypass (Stop) không hỏi, bật lại đọc lại từ server. Không ảnh hưởng luật US-34 ngoài việc không ghi log khi chưa xác nhận (đã đúng yêu cầu "chỉ ghi log khi mẫu đã xác nhận").
- **Station.Wpf:** API client/adapter; Andon banner "ĐÃ CÀI MẪU CHUẨN ĐÚNG CHO MODEL <Model> / REV <Revision> CHƯA?" (không hiện GM) + dòng phụ "Mẫu trên máy vừa thay đổi — xác nhận lại" + nút "ĐÃ CÀI ĐÚNG — ĐĂNG NHẬP ĐỂ LƯU" (luôn mở LoginDialog permission `TesterGolden.Confirm`, vô hiệu khi `GM=0000`); đọc lại trạng thái khi kế hoạch đổi hoặc Andon được chọn lại.
- **web-admin:** thêm nhãn permission `TesterGolden.Confirm` ở trang quản lý phân quyền.
- **Test:** +30 test mới — `ProductionMES.Application.Tests` 576/576 pass (+13 `TesterGoldenServiceTests`, +1 assert `AppliedAtUtc`); `ProductionMES.Station.Tester.Tests` 285/285 pass (+17 `TesterGoldenConfirmationTests`).
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi 0 cảnh báo; `npm run build` + `npm run lint` OK.
- **Còn thiếu / lý do giữ 🟡:** chưa test với firmware mới/máy thật; migration chưa chạy lên DB thật; chưa test tay UI WPF (banner, LoginDialog); trạm TĐ2 (US-33) chưa có nhưng logic áp dụng cho mọi trạm có máy nên không cần sửa thêm.

#### 2026-12-11 (dev, sửa lỗi tự hủy ghi như Tổ trưởng hủy + thông báo lặp)
- **Station.Tester:** `HandleVoid` với kết quả do hệ thống tự `#DISCARD` (`AutoDiscardHeld`: TĐ2 từ chối tem, chưa có kế hoạch, chưa xác nhận mẫu, GM đổi) không còn ghi event "Tổ trưởng hủy kết quả" kèm người duyệt mà ghi "Tự hủy: <lý do>" (ApprovedBy null); không phát lại thông báo (đã phát 1 lần ở `AutoDiscardHeld`, nên vẫn thấy dù VOID không về); `ERR NO_PENDING` sau tự hủy không báo thêm "Kết quả đã không còn trên máy". Không có dòng REJECTED thứ 2: dòng đúng lý do (TĐ2) ghi 1 lần trước khi gửi `#DISCARD`, ca tự hủy khác vốn không ghi log. Ca Tổ trưởng hủy thật giữ nguyên.
- **Test:** +5 test hồi quy (`TesterSecondRoundTests` 3, `TesterLogFlowTests` 1, `TesterGoldenConfirmationTests` 1). `ProductionMES.Station.Tester.Tests` 297/297 pass, `ProductionMES.Application.Tests` 606/606 pass; build 0 lỗi 0 cảnh báo. Trạng thái backlog không đổi.
