# US-42: Màn hình "In lại tem thùng" cho Tổ trưởng

**Là** Tổ trưởng (Supervisor) tại trạm Đóng thùng
**Tôi muốn** nhập Model + Lot + Số thùng để hệ thống tìm đúng thùng đã đóng rồi in lại tem, kể cả thùng của kế hoạch đã Completed
**Để** in bù tem bị lỗi/mất/hỏng/dán nhầm mà không phụ thuộc kế hoạch đang chạy, và vẫn truy vết được ai đã in lại thùng nào, khi nào

**Nguyên tắc:** chỉ in lại thùng ĐÃ CÓ THẬT trong dữ liệu (`PackingBox`), dữ liệu in lấy từ snapshot của thùng. KHÔNG cho nhập tay số lượng/ngày/Week để in tem tự do (tránh tạo tem không khớp thực tế). (Model, Lot, Số thùng) xác định duy nhất 1 thùng vì số thùng không trùng trong cùng (Model, Lot) — `PackingBoxService.EnsureBoxNoNotUsed`. Week KHÔNG cần nhập: tính từ ngày đóng thùng khi in (`{{Week}}`, ISO 8601).

## Acceptance Criteria

- **AC1 — Vào trang từ màn hình chính (sửa 21/12/2026)**
  - Given Tổ trưởng ở Trang chủ của `MainWindow` tại trạm Đóng thùng (tile "In lại tem thùng" CHỈ hiện ở trạm Đóng thùng — `IsPackingStage`)
  - When bấm tile "In lại tem thùng"
  - Then dùng phiên Tổ trưởng dùng chung như các tile khác (chưa có phiên -> đăng nhập; đã có phiên -> vào thẳng, KHÔNG đăng nhập lại khi bấm In); mọi lệnh gọi của trang cần permission `PackingLabel.Reprint` (mặc định Admin + Supervisor, KHÔNG Manager) — tài khoản của phiên thiếu quyền -> trang yêu cầu đăng nhập lại bằng tài khoản có quyền, hủy -> báo rõ, không tìm/không in
- **AC2 — Nhập thông tin tìm thùng**
  - Given đã vào màn hình
  - Then có 3 ô bắt buộc: Model, Lot, Số thùng (số nguyên > 0); Model và Lot điền sẵn theo kế hoạch đang Running của trạm (nếu có), sửa được; thiếu/không hợp lệ -> chặn nút "Tìm", báo lỗi tại ô
- **AC2a — Gợi ý nhập nhanh (bổ sung 21/12/2026)**
  - Ô Model: gõ để lọc, danh sách gợi ý các Model (kế hoạch mới nhất trước, tối đa 30); ↓ / Enter / click để chọn
  - Ô Lot: danh sách Lot của Model đã nhập mà ĐÃ CÓ thùng đóng xong, Lot đóng gần nhất ở trên, mỗi dòng kèm "thùng min → max (n thùng) · đóng gần nhất"; gõ để lọc
  - Ô Số thùng: hiện gợi ý "Đã đóng xong: thùng min → max (n thùng)" theo Lot đã nhập
  - Gợi ý chỉ để nhập nhanh — lỗi tải gợi ý không chặn nhập tay; `Esc` đóng danh sách gợi ý trước (ADR-006)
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

**UI (sửa 21/12/2026):** trang riêng `PackingLabelReprintPage` trong `MainWindow` (vào từ tile ở Trang chủ, chỉ trạm Đóng thùng), giao diện sáng theo ADR-007 — KHÔNG đặt trên `AndonBoardWindow` (Andon chỉ để Operator scan/xem; nút "IN LẠI" nhanh giữ nguyên ở Andon). ~~Popup từ màn hình Andon~~ (phương án cũ 15/12/2026, đã bỏ).

**Phụ thuộc:** US-41 (làm trước), US-25, US-28, US-38 (in snapshot, lệch in), US-18/US-27 (mẫu re-auth), ADR-004, ADR-005, ADR-006

**Nguồn FR:** FR-25; FR-38 (bổ sung 15/12/2026)

**Quyết định đã chốt (người giao việc, 15/12/2026):**
1. Tìm thùng bằng nhập Model + Lot + Số thùng (không dùng màn hình danh sách/bộ lọc); Week không nhập, tự tính (từ 22/12/2026: theo mã Lot, xem US-28).
2. Bắt buộc Tổ trưởng đăng nhập, permission `PackingLabel.Reprint` (Admin + Supervisor).
3. Có ghi log in lại (cả nút nhanh ở Andon); web-admin xem log để bản sau.
4. Số bản mặc định 1, tối đa 5; lý do không bắt buộc.
5. Thùng cũ khi Model đã đổi mẫu tem: bố cục theo mẫu hiện tại, dữ liệu theo snapshot.

**Quyết định bổ sung (người giao việc, 21/12/2026):**
6. Lối vào đặt ở màn hình chính (`MainWindow` → Trang chủ), KHÔNG ở Andon; chỉ hiện ở trạm Đóng thùng.
7. Đã có phiên Tổ trưởng thì không đăng nhập lại khi bấm In — chỉ kiểm tra quyền `PackingLabel.Reprint` của phiên.
8. Có gợi ý khi nhập Model / Lot / Số thùng (AC2a).

---

## Trạng thái triển khai
- **Trạng thái:** ✅ Xong (người giao việc đã deploy + test OK 21/12/2026)
- **Cập nhật:** 2026-12-21

## Lịch sử triển khai

#### 2026-12-21 (dev, trang In lại tem thùng ở MainWindow + gợi ý nhập + log in lại)
- **Domain:** entity `PackingLabelReprintLog` (chỉ thêm: thùng, trạm in, nguồn `QuickReprint`/`Lookup`, số bản, lý do, người in, thời điểm) + enum `PackingLabelReprintSource`.
- **Application:** `PackingLabelReprintService` — gợi ý Model (`GetModelSuggestionsAsync`), gợi ý Lot kèm khoảng số thùng (`GetLotSuggestionsAsync`), tìm thùng (`FindBoxAsync`: 404 không có / 409 đang đóng dở, so khớp Model/Lot bỏ hoa thường + khoảng trắng qua mọi kế hoạch), ghi log (`RecordLookupReprintAsync` kiểm tra số bản 1..5, lý do ≤ 200; `RecordQuickReprintAsync` cho nút nhanh). Week = ISO 8601 theo ngày đóng.
- **Infrastructure:** bảng `PackingLabelReprintLog` (index `PackingBoxId`, không khoá ngoại), migration `AddPackingLabelReprintLog`; seed permission `PackingLabel.Reprint` (Admin + Supervisor, cấp 1 lần khi tạo).
- **Api:** `PackingLabelReprintsController` (`api/v1/packing-label-reprints`: `GET model-suggestions`, `GET lot-suggestions`, `GET box`, `POST` ghi log) — Bearer + policy `PackingLabel.Reprint`, người in lấy từ claim JWT; `POST api/v1/packing-boxes/{id}/quick-reprints` (StationApiKey) ghi log nút nhanh. Nội dung tem vẫn qua `print-spec`/`label` hiện có (snapshot thùng, lệch của trạm đang in).
- **Station.Wpf:** tile "🖨 In lại tem thùng" ở Trang chủ (chỉ trạm Đóng thùng) → `PackingLabelReprintPage`/`PackingLabelReprintViewModel`: 3 ô có gợi ý (TextBox + Popup, ↓/Enter/Esc), điền sẵn Model/Lot theo kế hoạch Running, xem trước, số bản + lý do (chọn nhanh/nhập tự do), In -> kiểm tra lại quyền/thùng -> in từng bản qua `IPackingLabelPrintService` -> ghi log (lỗi in: không ghi log, chỉ ghi số bản đã in được); hết phiên/thiếu quyền -> đăng nhập lại đúng quyền, giữ nguyên thông tin. Nút "IN LẠI" nhanh ở Andon: in thành công thì gọi `quick-reprints` (lỗi ghi log bỏ qua).
- **web-admin:** không đổi — permission mới tự hiện ở trang Phân quyền (nhãn "Tem thùng tại trạm" / "In lại tem" đã có).
- **Test:** `PackingLabelReprintServiceTests` 17 test mới; toàn bộ `ProductionMES.Application.Tests` 723/723 pass, `ProductionMES.Station.Tester.Tests` 361/361 pass.
- **Build:** `dotnet build ProductionMES.sln` thành công.
- **Còn thiếu / lý do giữ 🟡:** chưa chạy migration trên DB thật (nhớ bỏ BOM khi xuất script SQL); chưa test giao diện thực tế tại trạm (gợi ý, in nhiều bản, mẫu Excel/Thiết kế).

#### 2026-12-21 (dev, chốt Xong sau deploy)
- **Deploy:** đã chạy migration `AddPackingLabelReprintLog` (`migrate-delta-us42-20261221.sql`), cập nhật API (`productionmes-api-us42-20261221.tar.gz`) + Station.Wpf (`productionmes-station-us42-20261221.zip`).
- **Test:** người giao việc test thực tế tại trạm Đóng thùng OK 21/12/2026 -> chuyển ✅.
