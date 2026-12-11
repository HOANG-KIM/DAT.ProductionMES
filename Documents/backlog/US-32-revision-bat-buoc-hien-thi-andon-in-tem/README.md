# US-32: Revision bắt buộc, hiển thị trên Andon và in nối sau Model trên tem QR thông điện

**Là** Tổ trưởng / Operator
**Tôi muốn** Revision của kế hoạch là thông tin bắt buộc, hiện ngay trên bảng Andon và in kèm sau Model trên tem QR thông điện
**Để** công nhân nhìn là biết đang sản xuất đúng Model + Revision, và tem dán trên dây thể hiện đúng Revision mà không làm đổi mã QR

**Bối cảnh:** chốt với người giao việc 05/12/2026. Trước đó ô Revision ở màn "Cài đặt kế hoạch" (`Station.Wpf`) là **không bắt buộc** (US-05 AC2), không hiển thị trên Andon và không xuất hiện trên tem. Story này **thay thế US-05 AC2** và bổ sung vào cách in chữ Model của US-29/US-31; **không đổi** nội dung QR (`TagCode`), cách sinh mã, cấp số theo Lot hay luồng quét đối chiếu của US-29.

Quyết định đã chốt (05/12/2026):
1. Chữ Model trên tem = mã sản phẩm + Revision **ghép liền**, không dấu phân cách (vd `DA9601506C` + `B` → `DA9601506CB`).
2. Andon hiển thị Revision **chung dòng MODEL** (vd `DA96-01506C / REV: B`).
3. Kế hoạch cũ đang trống Revision **phải bổ sung trước khi chạy tiếp**.
4. In lại tem dùng Revision **tại thời điểm cấp tem lần đầu** (snapshot cùng tem), để tem in lại giống hệt tem gốc.
5. "In thử" ở trang Canh tem QR **có thêm Revision mẫu**.

---

## Acceptance Criteria

- **AC1 — Revision bắt buộc khi tạo/sửa kế hoạch** *(thay US-05 AC2)*
  - Given Tổ trưởng đang tạo mới hoặc sửa kế hoạch ở màn "Cài đặt kế hoạch"
  - When để trống ô Revision (hoặc chỉ nhập khoảng trắng) rồi bấm Lưu
  - Then không cho lưu, báo "Vui lòng nhập Revision (bắt buộc)." — chặn ngay ở client, server vẫn kiểm tra lại (validator Create/Update), tối đa 50 ký tự; giá trị lưu đã cắt khoảng trắng đầu/cuối.

- **AC2 — Nhãn ô nhập**
  - Ô Revision ghi rõ là bắt buộc và sẽ in nối sau Model trên tem.

- **AC3 — Kế hoạch cũ trống Revision phải bổ sung trước khi chạy tiếp**
  - Given kế hoạch tạo trước khi có story này, Revision đang trống
  - When Tổ trưởng **Áp dụng** kế hoạch tại 1 công đoạn (kể cả kế hoạch đang Running/Paused)
  - Then bị chặn, báo "Kế hoạch Lot … chưa có Revision — vào Cài đặt kế hoạch bổ sung Revision trước khi Áp dụng."
  - When trạm Thông điện cần cấp tem mới (máy báo OK hoặc In tay Bypass) cho kế hoạch đó đang Running
  - Then không cấp tem, không bỏ số, báo Tổ trưởng bổ sung Revision.
  - **Ngoại lệ của US-05 AC6** (khóa Khách hàng/Model/Lot/Revision khi đã có scan): kế hoạch đang **trống** Revision được **bổ sung** Revision dù đã có scan (scan cũ giữ snapshot Revision trống như lúc scan). Kế hoạch **đã có** Revision thì vẫn khóa tuyệt đối như cũ.
  - Lượt scan thường tại các trạm khác **không** bị chặn bởi AC này (chỉ chặn Áp dụng và cấp tem).

- **AC4 — Hiển thị Revision trên Andon, chung dòng MODEL**
  - Given trạm có kế hoạch đang Running
  - Then dòng MODEL hiện `<Model>  / REV: <Revision>` (phần REV nhỏ hơn, màu vàng nhãn).
  - Kế hoạch cũ chưa nhập Revision → hiện `/ REV: chưa nhập` màu đỏ để Tổ trưởng biết phải bổ sung.

- **AC5 — Chữ Model trên tem = mã sản phẩm + Revision ghép liền; QR không đổi**
  - Given trạm Thông điện in tem (template `Thiết kế` hoặc `Excel` — token `{{Model}}`)
  - Then chữ Model in ra = Model bỏ dấu `-` + Revision ghép liền (vd `DA9601506CB`).
  - Nội dung QR (`TagCode`) **giữ nguyên** quy tắc US-29/US-31, **không chứa** Revision.

- **AC6 — In lại dùng Revision của tem gốc**
  - Revision được lưu snapshot vào bản ghi tem (`GeneratedTag.Revision`) lúc cấp tem; In lại / in tem chờ dán dùng đúng giá trị này.
  - Tem cấp trước story này (không có Revision) in lại chỉ có mã sản phẩm như cũ.

- **AC7 — In thử có Revision mẫu**
  - "In thử" ở trang Canh tem QR in chữ Model mẫu kèm Revision mẫu (`DA9601506C` + `B` → `DA9601506CB`); QR mẫu không đổi. Ảnh xem trước ở màn thiết kế tem (web-admin) dùng cùng dữ liệu mẫu.

---

## Phụ thuộc

- US-05 (Cài đặt kế hoạch — AC2 bị thay, AC6 có ngoại lệ ở AC3), US-05b (Áp dụng kế hoạch), US-07/US-09 (Andon), US-29 (cấp/in/in lại tem), US-31 (template Thiết kế, In thử).

---

## Lịch sử triển khai

#### 2026-12-05 (dev, Revision bắt buộc + Andon + in tem — commit `e415f2c`)
- **Domain:** `GeneratedTag.Revision` (snapshot, nullable — tem cũ không có); cập nhật XML doc `ProductionPlan.Revision`.
- **Application:**
  - `Create/UpdateProductionPlanRequestValidator`: Revision bắt buộc (không rỗng/khoảng trắng), tối đa 50.
  - `ProductionPlanService`: lưu Revision đã Trim; ngoại lệ AC6 — cho bổ sung Revision khi kế hoạch đang trống dù đã có scan.
  - `ProductionPlanStageService.ApplyAsync`: chặn Áp dụng khi kế hoạch trống Revision.
  - `TesterLabelService`: chặn cấp tem khi kế hoạch trống Revision; snapshot Revision vào tem; chữ Model khi in (Thiết kế + Excel `{{Model}}`) dùng `TesterTagCodeBuilder.ToLabelModelText` (mã sản phẩm + Revision ghép liền). `TagCode` không đổi.
  - `TesterLabelSamples.Revision = "B"`, `ModelText` dùng cho In thử.
  - `AndonBoardDto.Revision` + `AndonBoardService` điền từ kế hoạch.
- **Infrastructure:** cột `GeneratedTag.Revision varchar(50) NULL`, migration `20261205054611_AddGeneratedTagRevision`.
- **Station.Wpf:** `PlanSettingsPage` đổi nhãn ô Revision thành bắt buộc, `PlanSettingsViewModel` chặn lưu khi trống; `AndonBoardWindow` hiện `/ REV: …` chung dòng MODEL (đỏ "chưa nhập" khi trống).
- **web-admin:** dữ liệu mẫu xem trước tem đổi thành `DA9601506CB`, cập nhật dòng hướng dẫn thông số Model.
- **Test:** thêm `ProductionPlanRequestValidatorTests` (8), test bổ sung/đổi Revision khi đã có scan (2), chặn Áp dụng (1), snapshot Revision + QR không đổi và chặn cấp tem (3), `ToLabelModelText` (4); thay test cũ "Revision để trống vẫn tạo được" bằng test Trim; sửa fixture kế hoạch có Revision. `dotnet test`: 522/522 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi; `npm run build` (web-admin) OK.
- **Còn thiếu / lý do giữ 🟡:** chưa chạy migration lên DB thật; chưa test tay UI WPF (form, Andon) và in thật trên máy BIXOLON.
