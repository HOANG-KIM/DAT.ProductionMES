# US-38: Thiết kế mẫu tem đóng thùng trong phần mềm + in trực tiếp

**Là** Admin / Tổ trưởng
**Tôi muốn** tạo và sửa bố cục tem dán thùng ngay trên web-admin (kéo thả + nhập mm), và tại trạm Đóng thùng canh lệch tem rồi in thẳng ra máy in nhãn
**Để** không phải sửa file Excel rồi tải lên lại, canh tem đúng từng mm, và tem in ra ổn định, nhanh như tem QR thông điện (US-31)

**Bối cảnh:** chốt với người giao việc 12/12/2026, sau khi làm template Excel `templates/Template_selims_hq.xlsx` (tem "PARTS SPECIFICATION" SELIM Hàn Quốc: Week, Model, Customer, Quantity, Weight, Date production, số thùng, "Made In Viet Nam"; có khung kẻ bảng; không QR):
- Canh tem bằng độ rộng cột / chiều cao hàng / tỉ lệ in (27%) của Excel rất khó, giống vấn đề đã gặp ở tem thông điện trước US-31.
- Máy in tại trạm Đóng thùng: **BIXOLON SLP-TX403** (300 dpi), khổ tem **80 × 45 mm**. Khổ giấy trong driver đang khai báo bằng **inch** — không sao: hệ thống so khổ theo kích thước thật, lệch tối đa 0,03 inch (~0,76 mm), xem AC6.

Story này **bổ sung** loại mẫu tem "Thiết kế" bên cạnh template Excel của US-24/US-28 — **không thay** luồng đếm, đóng thùng, cấp số thùng, In lại của US-25.

---

## Acceptance Criteria

- **AC1 — Hai loại mẫu tem cho mỗi Model, chạy song song**
  - Trong "Quy cách đóng gói" (US-24), mỗi Model chọn **Loại mẫu tem**: `Excel` (file .xlsx tải lên như hiện tại) hoặc `Thiết kế` (chọn 1 mẫu trong thư viện ở AC2).
  - Model đang dùng Excel giữ nguyên, không tự chuyển. Đổi loại chỉ áp dụng từ lần in kế tiếp.
  - Trạm in theo đúng loại mẫu của Model: Excel → luồng US-28 (Excel/LibreOffice) như cũ; Thiết kế → in trực tiếp (AC6).

- **AC2 — Thư viện mẫu tem thiết kế dùng chung (web-admin)**
  - Màn hình mới "Mẫu tem đóng thùng": danh sách mẫu, tạo / sửa / nhân bản / ngừng dùng.
  - Mỗi mẫu: **Tên** (duy nhất), **khổ tem** rộng × cao mm (mặc định **80 × 45**), bố cục (AC3).
  - Nhiều Model chọn chung 1 mẫu; sửa mẫu áp dụng cho mọi Model đang dùng. Màn hình hiện số Model đang dùng mẫu.
  - **Ngừng dùng mẫu đang có Model chọn** (chốt 12/12/2026): cho phép ngừng ngay. Hộp thoại hiện danh sách Model đang dùng mẫu và bắt chọn **mẫu thay thế** (một mẫu Thiết kế khác đang dùng). Xác nhận → mẫu cũ ngừng dùng và các Model đó chuyển sang mẫu thay thế trong **cùng 1 thao tác** (không có khoảnh khắc Model không có mẫu). Mẫu không có Model nào dùng thì ngừng ngay, không hỏi. Mẫu đã ngừng không hiện trong danh sách chọn của Model, nhưng vẫn xem/kích hoạt lại được.
  - Có sẵn 1 mẫu **"SELIM HQ 80×45"** dựng theo bố cục `Template_selims_hq.xlsx` để dùng ngay / làm điểm xuất phát.

- **AC3 — Phần tử trên tem: tự do thêm / bớt**
  - **Chữ**: nội dung gõ tự do, chèn được token dữ liệu ở bất kỳ đâu trong chuỗi (vd `{{PackingQuantity}} EA`, `{{GrossWeight}} kg`) — cùng bộ token với template Excel (`PackingLabelTokens`, gồm cả `{{Week}}`). Thuộc tính: hộp chữ X, Y, rộng, cao (mm); font (danh sách font Windows, mặc định Tahoma); cỡ chữ (pt); đậm; căn trái / giữa / phải (ngang) và trên / giữa / dưới (dọc); góc xoay 0/90/180/270°.
  - **Đường kẻ**: ngang hoặc dọc; X, Y, chiều dài, độ dày (mm).
  - **Khung chữ nhật**: X, Y, rộng, cao, độ dày viền (mm). (Kẻ bảng như mẫu SELIM HQ = khung ngoài + các đường kẻ.)
  - **QR** (không bắt buộc): X, Y, cạnh (mm); nội dung giống QR US-28 (`Model\Lot\Số thùng\Nhân viên\Số lượng\yyyyMMdd`); mỗi ô QR = số nguyên chấm in, giữ viền trắng ≥ 2 ô (cùng quy tắc vẽ US-31/AC5, nhưng giữ ECC/chế độ mã hoá của US-28 để máy quét kho không phải đổi).
  - Token sai (không thuộc danh sách) → cảnh báo ngay ở màn hình thiết kế, giống US-24/AC10.
  - **Chữ dài hơn hộp** (vd Model dài): tự **giảm cỡ chữ** cho vừa chiều rộng hộp, không xuống dòng, không tràn sang ô bên cạnh.

- **AC4 — Màn hình thiết kế: kéo thả + nhập mm**
  - Xem trước tem theo tỉ lệ thật, dữ liệu mẫu (Model, Lot, số thùng, ngày... mẫu), viền khổ tem rõ ràng.
  - **Kéo thả** để di chuyển phần tử; kéo góc để đổi kích thước (chữ/khung/QR/độ dài đường kẻ); bắt lưới 0,5 mm (tắt được bằng giữ Alt). Phím mũi tên dịch 0,1 mm (Shift + mũi tên: 1 mm).
  - **Form số** cho phần tử đang chọn để canh chính xác bước 0,1 mm; kéo thả và form đồng bộ hai chiều.
  - Danh sách phần tử bên cạnh: chọn, thêm (4 loại AC3), nhân bản, xoá, đưa lên / xuống lớp.
  - Cảnh báo (không chặn lưu): phần tử tràn khổ tem; QR quá nhỏ (ô < 0,33 mm); token sai.
  - Xem trước web là gần đúng (font trình duyệt); **"In thử" tại trạm là kết quả chuẩn**.

- **AC5 — Phân quyền và lịch sử sửa**
  - Permission mới **`PackingLabelTemplate.Design`**: tạo / sửa / nhân bản / ngừng dùng mẫu; mặc định **Admin và Tổ trưởng** (Admin thu hồi được, ADR-004).
  - Mỗi lần lưu ghi: người sửa, thời điểm, bố cục trước và sau; xem lịch sử ngay trên màn hình thiết kế.
  - Sửa mẫu đang được Model dùng → xác nhận "Mẫu đang dùng cho N Model — thay đổi áp dụng ngay cho lần in kế tiếp".

- **AC6 — Trạm vẽ và in trực tiếp (Station.Wpf)**
  - Mẫu `Thiết kế`: trạm tự vẽ tem đúng độ phân giải máy in (300 dpi) và in thẳng ra máy in nhãn của trạm (cùng cấu hình máy in của luồng US-28), **không** dùng Excel/LibreOffice.
  - Khổ giấy: chọn khổ có sẵn trong driver khớp khổ tem, sai lệch ≤ 0,03 inch (~0,76 mm) — khai báo khổ trong driver bằng inch hay mm đều được, miễn đúng kích thước thật (80 × 45 mm ≈ **3,15 × 1,77 inch**). Không có khổ khớp → báo lỗi rõ "Driver máy in … chưa có khổ giấy 80 × 45 mm" (giống US-31).
  - Áp dụng cho mọi lần in của US-25: tự in khi thùng đủ số lượng, In lại. Lỗi in xử lý như US-25/AC13 (không chặn thùng kế tiếp, luôn có In lại).
  - In lại thùng cũ: **dữ liệu** của thùng giữ nguyên (snapshot US-25), **bố cục** theo mẫu hiện tại.

- **AC7 — Canh lệch theo từng trạm (Tổ trưởng, Station.Wpf)**
  - Trang **"Canh tem thùng"** trong `MainWindow` (trang Tổ trưởng, ADR-006, giao diện sáng ADR-007) — chỉ hiện ở trạm Đóng thùng. Không đặt trên `AndonBoardWindow`.
  - Chỉnh **Lệch X, Lệch Y** (mm, âm được, bước 0,1) và **Xoay cả tem 180°**; lưu trên **server theo trạm**; web-admin xem/sửa được; mỗi lần đổi ghi log (người, thời điểm, cũ → mới).
  - Permission mới **`PackingLabel.Calibrate`**, mặc định Admin + Tổ trưởng.
  - Nút **"In thử"**: in 1 tem dữ liệu mẫu theo mẫu tem của Model đang chạy + lệch hiện tại; **không** tạo thùng, **không** cấp số thùng, không ảnh hưởng bộ đếm.
  - Trang hiển thị tên mẫu tem đang dùng, khổ tem, lệch hiện tại, lần sửa gần nhất.
  - Chỉ chỉnh lệch, **không** sửa bố cục tại trạm (sửa bố cục làm trên web-admin).

- **AC8 — Không hồi tố, không đổi dữ liệu**
  - Đổi mẫu / bố cục / lệch không đổi số thùng, bản ghi thùng, Scan đã có.
  - Template Excel và luồng US-25/US-28 chạy như cũ cho Model chọn loại Excel.

---

**Quyết định đã chốt (12/12/2026, người giao việc):**
1. Phần tử tự do thêm/bớt (chữ có token, đường kẻ, khung, QR tuỳ chọn) — dùng được cho khách khác ngoài SELIM.
2. Web chỉnh bằng **kéo thả + form nhập mm**.
3. Station.Wpf chỉ **canh lệch X/Y + xoay 180° + In thử**, giống tem thông điện; bố cục sửa trên web.
4. Template Excel **chạy song song**, bỏ sau khi mẫu Thiết kế chạy ổn định (chốt lại khi đó).
5. Mẫu tem là **thư viện dùng chung**, Model chọn mẫu.
6. Trạm Đóng thùng dùng BIXOLON SLP-TX403, khổ tem 80 × 45 mm.

7. (12/12/2026, duyệt story) Chữ dài hơn hộp tự giảm cỡ chữ cho vừa (AC3), không cắt / xuống dòng.
8. (12/12/2026, duyệt story) Kéo thả bắt lưới 0,5 mm; phím mũi tên 0,1 mm, Shift + mũi tên 1 mm (AC4).
9. (12/12/2026, duyệt story) Ngừng dùng mẫu đang có Model chọn: cho phép ngay, kèm chọn mẫu thay thế để chuyển các Model đó sang trong cùng thao tác (AC2) — thay cho đề xuất ban đầu "chặn ngừng dùng".

**Gợi ý kỹ thuật (không bắt buộc):**
- Entity mới `PackingLabelTemplate` (Name, LabelWidthMm, LabelHeightMm, LayoutJson, IsActive) + `PackingLabelTemplateRevision`; `PackingModelConfig` thêm `LabelTemplateType` (`Excel`/`Designed`) + `PackingLabelTemplateId`; lệch theo trạm: bảng `PackingLabelStationCalibration` + log (hoặc tổng quát hoá bảng lệch của US-31 theo loại tem).
- LayoutJson: danh sách phần tử `Kind` = `Text`/`Line`/`Rectangle`/`QrCode` + thuộc tính hình học (mm) — Text giữ chuỗi chứa token, merge giá trị ở server (dùng lại ánh xạ token của `PackingLabelGenerator`) hoặc ở trạm.
- API trạm trả "print-spec" (khổ, bố cục đã thay token, nội dung QR, lệch trạm) như `TesterLabelService.GetPrintSpecAsync`.
- Station.Wpf: tổng quát hoá `DesignedLabelPrinter` / `DesignedLabelGeometry` (US-31) để vẽ thêm Line/Rectangle, hộp chữ có căn lề + tự co chữ; dùng chung `FindPaperSizeIndex`.
- web-admin: SVG theo mm, kéo thả bằng pointer events (không cần thư viện nặng); dùng lại phần xem trước SVG / `qrcode-generator` của màn thiết kế tem thông điện.

**Nguồn FR:** (chưa bổ sung vào SRS — cần thêm FR mới cho mục Đóng thùng khi duyệt)
**Phụ thuộc:** US-24 (Quy cách đóng gói), US-25 (luồng in khi đủ thùng, In lại), US-28 (token, QR, cấu hình máy in trạm), US-31 (cơ chế in trực tiếp, chọn khổ giấy driver, canh lệch)

---

## Trạng thái triển khai

- **Trạng thái:** 🟡 Một phần (code + build + test xong, chưa chạy migration DB thật, chưa in thử trên máy in thật)
- **Cập nhật:** 2026-12-12

## Lịch sử triển khai (ghi chú backlog)

#### 2026-12-12 (claude, tạo story mới)
- Phát sinh khi chuẩn bị in tem thùng SELIM Hàn Quốc (`Template_selims_hq.xlsx`): người giao việc muốn sửa bố cục trên web và canh lệch tại trạm như tem thông điện.
- Chốt 6 quyết định ở trên; 3 điểm đề xuất của BA chờ xác nhận.

#### 2026-12-12 (claude, người giao việc duyệt story)
- Duyệt 3 điểm đề xuất (quyết định 7–9); điểm ngừng dùng mẫu đổi thành "cho ngừng ngay + chọn mẫu thay thế" (AC2).

#### 2026-12-12 (claude, triển khai toàn bộ code US-38 — commit 73e69b7, c0cf5b2, f2bb9c0)
- **Domain:** entity `PackingLabelTemplate` (+ `PackingLabelTemplateRevision`), `PackingLabelStationCalibration` (+ `PackingLabelCalibrationLog`); `PackingModelConfig.LabelTemplateType` (mặc định Excel) + `PackingLabelTemplateId`; enum `PackingLabelTemplateType`, `PackingLabelElementKind`; permission resource `PackingLabelTemplate` (Design), `PackingLabel` (Calibrate).
- **Application:** `PackingLabelLayoutHelper` (validate/chuẩn hoá 0,1 mm, thay token, liệt kê token sai, mẫu dựng sẵn "SELIM HQ 80x45"); `PackingLabelTemplateService` (CRUD, tên duy nhất, nhân bản, ngừng dùng kèm mẫu thay thế trong 1 lần lưu, lịch sử trước/sau, lệch theo trạm + log, In thử theo mẫu chỉ định hoặc mẫu của Model đang chạy); `PackingBoxService.GetPrintSpecAsync` (dữ liệu snapshot thùng, lệch của trạm đang in); Quy cách đóng gói chọn loại mẫu (Update không gửi loại = giữ nguyên, để Station.Wpf cũ không ghi đè); `PackingLabelGenerator.BuildReplacements` public để 2 loại mẫu dùng chung ánh xạ token.
- **Infrastructure:** migration `20261212093325_AddPackingLabelDesign` (chỉ generate, CHƯA chạy `database update`); seed permission (Admin + Tổ trưởng, cấp 1 lần khi tạo) + mẫu "SELIM HQ 80x45" (chỉ khi thư viện trống).
- **Api:** `api/v1/packing-label-templates` (GET/POST/PUT, duplicate, deactivate, revisions, calibrations, station-calibration); `api/v1/packing-boxes/{id}/print-spec`, `test-print-spec`, `label-calibration`, `label-templates` (StationApiKey). `GET .../label` trả lỗi rõ khi Model dùng mẫu Thiết kế.
- **Station.Wpf:** `PackingDesignedLabelPrinter` (GDI+ theo DPI máy in: chữ căn lề/xoay/tự co, đường kẻ tâm nét, khung viền trong, QR số nguyên chấm/ô ECC M UTF-8, xoay cả tem 180°, chọn khổ có sẵn trong driver ±0,03 inch — khai báo inch hay mm đều được); `PackingLabelPrintService` hỏi print-spec trước (Thiết kế in trực tiếp, Excel giữ luồng US-28) cho cả in tự động lẫn In lại; trang "Canh tem thùng" (tile Trang chủ chỉ ở trạm `IsPackingStage`): lệch X/Y, xoay 180°, chọn mẫu In thử, In thử, Lưu (đăng nhập lại khi thiếu `PackingLabel.Calibrate`). Đã render thử bằng chính hàm vẽ ra PNG 300 dpi: mẫu SELIM HQ đúng bố cục, Model dài tự co, xoay 180° đúng.
- **web-admin:** menu "Mẫu tem đóng thùng": bảng mẫu (Model đang dùng, trạng thái), thiết kế kéo thả SVG tỉ lệ thật (bắt lưới 0,5 mm, Alt tắt, mũi tên 0,1/1 mm, kéo góc đổi kích thước, thêm/nhân bản/xoá/đổi lớp, chèn token, cảnh báo tràn khổ/QR nhỏ/token sai/chữ co nhiều), lịch sử sửa, nhân bản, ngừng dùng có chọn mẫu thay thế, kích hoạt lại, tab lệch in theo trạm; form Quy cách đóng gói chọn Excel/Thiết kế + mẫu; nhãn permission mới.
- **Test:** Application.Tests 670 pass (+27: `PackingLabelTemplateServiceTests`, print-spec ở `PackingBoxServiceTests`, chọn loại mẫu ở `PackingModelConfigServiceTests`); Station.Tester.Tests 353 pass (+16 `PackingLabelGeometryTests`, gồm khổ 3,15 × 1,77 inch khớp tem 80 × 45 mm).
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi / 0 cảnh báo; web-admin `npm run build` + `npm run lint` sạch.
- **Còn thiếu / lý do giữ 🟡:**
  - Chưa chạy migration trên DB thật/dev, chưa chạy thử màn web-admin và trang WPF với API thật (cần migration trước).
  - Chưa in thử trên BIXOLON SLP-TX403 thật: cần tạo khổ 80 × 45 mm (≈ 3,15 × 1,77 inch) trong driver, In thử, quét QR (nếu dùng).
  - Xem trước web chỉ gần đúng (font trình duyệt, chiều cao dòng xấp xỉ) — "In thử" tại trạm là chuẩn.
  - Chưa bổ sung FR mới vào SRS cho US-38.
