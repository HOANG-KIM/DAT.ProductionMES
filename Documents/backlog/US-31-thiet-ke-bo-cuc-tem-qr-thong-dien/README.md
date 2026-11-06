# US-31: Thiết kế bố cục tem QR thông điện trong phần mềm + in trực tiếp

**Là** Admin / Tổ trưởng
**Tôi muốn** chỉnh vị trí, kích thước, góc xoay của từng thông số trên tem QR thông điện ngay trong phần mềm, và trạm in tem thẳng ra máy in nhãn
**Để** canh tem đúng từng mm mà không phải sửa file Excel rồi tải lên lại, QR in ra luôn sắc nét và quét được, và tốc độ in không phụ thuộc Excel

**Bối cảnh:** chốt với người giao việc 05/11/2026, sau khi in thử template SELIM (`templates/SELIM HAN QUOC/`) trên máy **BIXOLON SLP-TX403** (300 dpi, tem **70 × 15 mm**):
- Chỉnh vị trí bằng độ rộng cột/chiều cao hàng Excel + tỉ lệ in 74% rất khó canh; tem in ra nằm bên phải (máy in xoay 180° so với hướng tem chạy ra) phải đảo bố cục trong file mới đúng.
- QR sinh theo cách của US-28 (chế độ byte, ECC M, có vẽ viền 4 ô) ra phiên bản 6 (41 × 41), mỗi ô ~0,31 mm sau khi Excel co ảnh → **không quét được**. Bản thử v2 (chế độ chữ-số, ECC L, không vẽ viền trong ảnh → phiên bản 4, 33 × 33, ~0,46 mm/ô) **quét được** — người giao việc xác nhận.
- Mở Excel mỗi lần in chậm (rủi ro tốc độ in mở ở SRS 8.2).

Story này **bổ sung** một loại template mới ("Thiết kế") bên cạnh template Excel của US-29 — **không thay** luồng sinh mã, cấp số theo Lot, quét đối chiếu, In lại, Hủy tem, In tay Bypass của US-29.

---

## Acceptance Criteria

- **AC1 — Hai loại template, chạy song song**
  - Mỗi template tem thông điện có **Loại**: `Excel` (US-29, giữ nguyên) hoặc `Thiết kế` (mới).
  - Danh sách chọn template khi áp dụng kế hoạch tại trạm Thông điện hiện cả 2 loại (kèm nhãn loại). Trạm in theo đúng loại của template đã chọn.
  - Không chuyển đổi tự động giữa 2 loại; muốn quay về Excel thì chọn lại template Excel.

- **AC2 — Màn hình thiết kế tem (web-admin, trong "Cấu hình tem QR")**
  - Tạo / sửa / nhân bản / ngừng dùng template loại `Thiết kế`: nhập **Tên**, **khổ tem** (rộng × cao, mm; mặc định 70 × 15).
  - Bố cục gồm **3 thông số** (bắt buộc đủ, không thêm/bớt ở bản này):
    - **Chữ cố định** — nội dung tự nhập, mặc định `SELIM ELEC.`
    - **Model** — Model của kế hoạch, bỏ dấu `-` (cùng quy tắc mã sản phẩm US-29/AC3).
    - **QR** — toàn bộ chuỗi `TagCode`.
  - Mỗi thông số chỉnh bằng **form nhập số** (không kéo-thả ở bản này):
    - Vị trí X, Y (mm, bước 0,1) — tính từ **góc trên-trái của tem khi nhìn đúng chiều** (đã dán lên dây).
    - Góc xoay: 0 / 90 / 180 / 270°.
    - Chữ: font (chọn trong danh sách font có sẵn trên Windows, mặc định Tahoma), cỡ chữ (pt), in đậm.
    - QR: cạnh (mm, không tính viền trắng).
  - Bên cạnh form là **ảnh xem trước** tem theo tỉ lệ thật, dùng dữ liệu mẫu (Model `DA9601506C`, chuỗi QR mẫu 101 ký tự), **cập nhật ngay khi gõ số**; hiện viền khổ tem để thấy thông số nào tràn ra ngoài.
  - Cảnh báo (không chặn lưu) khi: thông số tràn khỏi khổ tem; các thông số chồng lên nhau; QR nhỏ hơn mức tối thiểu ở AC5 (cảnh báo "QR quá nhỏ — có thể không quét được").

- **AC3 — Phân quyền và lịch sử sửa**
  - Tạo/sửa/nhân bản/ngừng dùng template `Thiết kế` cần permission mới **`QrLabelConfig.Design`**, mặc định cấp cho **Admin và Tổ trưởng** (Admin thu hồi được qua màn hình phân quyền, ADR-004).
  - Mỗi lần lưu ghi lại: người sửa, thời điểm, bố cục **trước và sau**. Màn hình thiết kế có xem được lịch sử sửa của template.
  - Template dùng chung mọi Line: sửa template đang được kế hoạch nào đó dùng → hiện xác nhận "Template đang dùng ở N trạm — thay đổi áp dụng ngay cho lần in kế tiếp".

- **AC4 — Trạm vẽ và in trực tiếp (Station.Wpf)**
  - Với template `Thiết kế`, trạm tự vẽ tem theo bố cục và in thẳng ra **máy in mặc định của Windows**, khổ giấy = khổ tem của template — **không** dùng Excel/LibreOffice.
  - Vẽ ở **đúng độ phân giải của máy in** (vd 300 dpi); QR không bị co giãn mờ (xem AC5).
  - Áp dụng cho mọi lần in của US-29: in sau `RESULT OK`, dùng lại tem chờ dán, In lại, In tay Bypass — nội dung QR và quy tắc nghiệp vụ không đổi.
  - Lỗi in (không có máy in mặc định, driver báo lỗi, quá thời gian) báo giống US-29 (nút "In lại").
  - In lại dùng **bố cục hiện tại** của template (mã giữ nguyên).

- **AC5 — Quy tắc sinh QR cho tem thông điện (áp dụng cho CẢ 2 loại template)**
  - Mã hóa **chế độ chữ-số** (chuỗi SELIM chỉ gồm A–Z, 0–9, `/`; nếu chuỗi có ký tự ngoài bộ chữ-số thì tự rơi về chế độ byte), mức sửa lỗi **L**.
  - Template `Excel`: ảnh QR **không vẽ viền trắng** trong ảnh (lề ô làm viền) — đúng cách bản thử v2 đã quét được.
  - Template `Thiết kế`: mỗi ô vuông QR = **số nguyên chấm in** (làm tròn xuống để không vượt cạnh đã đặt), giữ viền trắng **≥ 2 ô** quanh QR (nếu sát mép tem thì cảnh báo ở AC2). Mức tối thiểu cảnh báo: ô < 0,33 mm (4 chấm ở 300 dpi).
  - **Không** đổi cách sinh QR của tem đóng thùng (US-28).

- **AC6 — Chỉnh lệch theo từng trạm (Tổ trưởng, tại Station.Wpf)**
  - Mỗi trạm Thông điện có: **Lệch X, Lệch Y** (mm, có thể âm, bước 0,1) và **Xoay cả tem 180°** (bật/tắt) — áp dụng khi in template `Thiết kế` tại trạm đó, không ảnh hưởng trạm khác và không sửa template.
  - Tổ trưởng chỉnh tại Station.Wpf (đăng nhập Tổ trưởng, permission mới **`TesterLabel.Calibrate`**, mặc định Admin + Tổ trưởng). Giá trị **lưu trên server theo trạm** (không mất khi cài lại máy), web-admin xem/sửa được ở "Cấu hình tem QR" (cùng chỗ Số hiệu thiết bị). Mỗi lần đổi có log (người, thời điểm, giá trị cũ → mới).
  - **Vị trí giao diện (sửa 05/11/2026):** chỉnh lệch là trang **"Canh tem QR" trong `MainWindow`** (khu vực trang Tổ trưởng, ADR-006, giao diện sáng ADR-007), dùng phiên đăng nhập Tổ trưởng như các trang khác — **KHÔNG** đặt nút/hộp thoại trên `AndonBoardWindow` (Andon chỉ giữ thao tác vận hành tem thật: In lại, Hủy tem, In tem Bypass). Trang chỉ hiện ở trạm có máy thông điện; hiển thị template đang dùng, Lệch X/Y, Xoay 180°, In thử, Lưu, lịch sử chỉnh gần nhất. In thử bị chặn khi trạm giữ kết quả OK/chờ quét thì báo rõ lý do trên trang.
  - Có nút **"In thử"**: in 1 tem với dữ liệu mẫu theo template đang chọn + lệch hiện tại; **không** cấp số, **không** sinh bản ghi tem, **không** đụng máy thông điện. Không cho In thử khi trạm đang giữ kết quả OK / đang chờ quét (tránh nhầm với tem thật).

- **AC7 — Không hồi tố, không đổi dữ liệu**
  - Đổi bố cục / lệch trạm không đổi `TagCode`, số thứ tự, bản ghi tem, `Scan` đã có.
  - Template Excel và luồng US-29 hiện tại chạy như cũ, ngoại trừ cách sinh ảnh QR ở AC5.

---

**Quyết định đã chốt (05/11/2026, người giao việc):**
1. Admin **và** Tổ trưởng đều được sửa bố cục tem (qua permission, Admin thu hồi được).
2. Tem hiện chỉ có **3 thông số**: chữ cố định, Model, QR.
3. Template Excel **giữ song song** trong giai đoạn chuyển đổi; dự kiến bỏ Excel cho tem thông điện sau khi template `Thiết kế` chạy ổn định trên line **2–4 tuần** (sẽ chốt lại khi đó, chưa làm trong story này). Tem đóng thùng vẫn dùng Excel.
4. Chỉnh bằng **form nhập mm + xem trước cập nhật ngay** (nhanh hơn kéo-thả); bố cục lưu theo cấu trúc dữ liệu đủ để sau này thêm kéo-thả mà không phải làm lại.
5. QR chế độ chữ-số + ECC L (bản thử v2 đã quét được trên BIXOLON SLP-TX403).
6. Lệch X/Y + xoay 180° theo trạm do Tổ trưởng chỉnh tại trạm, lưu trên server.
7. (05/11/2026, sau bàn giao lần 1) Canh tem QR chuyển từ màn Andon sang **trang riêng trong MainWindow** của Tổ trưởng — Andon chỉ giữ thao tác vận hành tem thật.
8. (06/11/2026) Chỉnh lệch in **giữ lưu theo trạm** (1 bộ X/Y/Xoay 180° cho mọi khổ tem), KHÔNG tách theo khổ tem. Khi trạm đổi sang khổ tem khác (vd 70×15 → 20×15), Tổ trưởng vào trang Canh tem QR chỉnh lại rồi In thử trước khi chạy.

**Gợi ý kỹ thuật (không bắt buộc):**
- `TesterLabelTemplate` thêm `TemplateType` (`Excel`/`Designed`), `LabelWidthMm`, `LabelHeightMm`, `LayoutJson` (danh sách phần tử: `Kind` = `StaticText`/`Model`/`QrCode`, `XMm`, `YMm`, `Rotation`, `FontFamily`, `FontSizePt`, `Bold`, `Text`, `SizeMm`); bảng lịch sử sửa riêng (before/after JSON). Bảng hoặc cột riêng cho lệch theo trạm (`OffsetXMm`, `OffsetYMm`, `Rotate180`) — có thể gộp cùng `QrLabelEquipmentCode`.
- API Station.Wpf: trả về bố cục + loại template trong dữ liệu tem (hoặc endpoint riêng) để trạm tự vẽ; với `Designed` không gọi API render .xlsx.
- Station.Wpf: vẽ bằng WPF `DrawingVisual` hoặc GDI+ `PrintDocument` theo DPI của máy in, đặt khổ giấy tùy chỉnh theo mm; QR vẽ từ ma trận ô (`QRCodeData.ModuleMatrix`) thành hình chữ nhật đặc, không dùng ảnh co giãn. Dùng chung `ILabelFilePrinter`-style semaphore để in tuần tự.
- Xem trước web-admin: SVG theo mm (1 mm = n px), QR vẽ từ thư viện JS chữ-số/ECC L tương đương — xem trước là gần đúng, **"In thử" tại trạm là kết quả chuẩn**.

**Nguồn FR:** SRS FR-31 (bổ sung 05/11/2026); mục 6 quy tắc 23; mục 7 AC-45 → AC-48
**Phụ thuộc:** US-29 (sinh mã, template, luồng in), US-28 (cơ chế in Excel giữ cho loại `Excel`)

---

## Trạng thái triển khai

- **Trạng thái:** 🟡 Một phần (code + build + test xong, chưa in thử trên máy in thật)
- **Cập nhật:** 2026-11-06

## Lịch sử triển khai (ghi chú backlog)

#### 2026-11-05 (ba, tạo story mới)
- Phát sinh sau khi in thử template SELIM: cần chỉnh vị trí thông số trong phần mềm, QR cũ không quét được.
- Đồng bộ SRS: FR-31 mới, quy tắc 23, AC-45 → AC-48, mục 8.1, cập nhật mục 8.2.

#### 2026-11-05 (dev, triển khai toàn bộ code US-31)
- **Domain:** `TesterLabelTemplate` thêm `TemplateType` (`Excel`/`Designed`), `LabelWidthMm`, `LabelHeightMm`, `LayoutJson`; entity mới `TesterLabelTemplateRevision` (lịch sử sửa trước/sau), `TesterLabelStationCalibration` + `TesterLabelCalibrationLog` (lệch theo trạm + log); enum `TesterLabelTemplateType`, `TesterLabelElementKind`; `PermissionAction.Design`, `Calibrate`.
- **Application:** `TesterLabelLayoutHelper` (validate đúng 3 thông số, xoay 0/90/180/270, khoảng giá trị; serialize JSON camelCase); `QrLabelConfigService` thêm tạo/sửa/ngừng dùng/nhân bản template Thiết kế, lịch sử sửa, đếm số trạm đang chạy template (`InUseStationCount`), lấy/đổi lệch trạm (làm tròn 0,1; ghi log khi có đổi); `TesterLabelService.GetPrintSpecAsync` / `GetTestPrintSpecAsync` (In thử: không cấp số, không tạo tem); `RenderAsync` từ chối template Thiết kế; `QrImageOptions.Tester` (chữ-số, ECC L, không viền) dùng cho tem Excel thông điện, `QrImageOptions.Packing` (US-28) giữ nguyên mặc định.
- **Infrastructure:** migration `20261105065828_AddTesterLabelDesign` (chỉ generate, KHÔNG chạy `database update`): 4 cột mới ở `TesterLabelTemplate` (dòng cũ mặc định `Excel`, 70x15), bảng `TesterLabelTemplateRevision`, `TesterLabelStationCalibration`, `TesterLabelCalibrationLog` (không FK); seed permission `QrLabelConfig.Design`, `TesterLabel.Calibrate` (Admin + Supervisor, chỉ cấp khi permission mới tạo để Admin thu hồi được).
- **Api:** `POST templates/designed`, `PUT templates/{id}/designed`, `POST templates/{id}/duplicate` (policy `QrLabelConfig.Design`), `GET templates/{id}/revisions`, `PUT stations/{id}/calibration` (policy `TesterLabel.Calibrate`); `GET api/v1/tester/labels/{id}/print-spec`, `test-print-spec`, `calibration` (StationApiKey) và `PUT calibration` (Bearer + `TesterLabel.Calibrate`).
- **web-admin:** màn hình thiết kế tem (form nhập số, SVG xem trước theo tỉ lệ thật dùng `qrcode-generator` chữ-số/ECC L, cảnh báo tràn/chồng/QR nhỏ/QR sát mép, tab lịch sử sửa, xác nhận khi template đang chạy ở N trạm, nhân bản, ngừng dùng); bảng chỉnh lệch theo trạm; nhãn quyền mới ở màn phân quyền.
- **Station.Wpf:** `DesignedLabelPrinter` (GDI+ `PrintDocument`, khổ giấy tuỳ chỉnh theo mm, vẽ theo DPI máy in, QR từ ma trận ô thành hình chữ nhật đặc với số nguyên chấm/ô làm tròn xuống, chữ xoay quanh tâm hộp bao, xoay cả tem 180°, in tuần tự qua semaphore); `TesterLabelGateway.PrintAsync` rẽ nhánh theo loại template (áp dụng cho in sau OK, tem chờ dán, In lại, In tay Bypass); nút "CANH TEM QR" (Tổ trưởng đăng nhập `TesterLabel.Calibrate`) với lệch X/Y, xoay 180°, In thử, Lưu; combobox chọn template hiện nhãn loại. Hình học thuần ở `ProductionMES.Station.Tester.Labels.DesignedLabelGeometry`.
- **Test:** Application.Tests 503 pass (28 test mới `TesterLabelDesignTests`: validate bố cục, lịch sử sửa, nhân bản, đếm trạm đang dùng, log lệch trạm, print-spec/In thử không cấp số, tuỳ chọn QR tester vs packing, QR mẫu = 33 ô); Station.Tester.Tests 195 pass (17 test mới `DesignedLabelGeometryTests`).
- **Build:** `dotnet build ProductionMES.sln` OK; `npm run build` (web-admin) OK.
- **Còn thiếu / lý do giữ 🟡:** chưa in thử trên máy BIXOLON SLP-TX403 thật (khổ giấy tuỳ chỉnh 70x15, DPI, vị trí gốc, độ nét QR quét được, canh Rotate180) và chưa chạy migration trên DB thật; xem trước web-admin chỉ gần đúng (đo chữ bằng canvas trình duyệt).

#### 2026-11-05 (dev, chuyển canh tem QR từ Andon sang trang Tổ trưởng trong MainWindow)
- **Station.Wpf:** gỡ nút "CANH TEM QR" + command/`CanCalibrateLabel` khỏi `AndonBoardWindow`/`AndonBoardViewModel` và xóa `TesterLabelCalibrationDialog.cs` (các nút In lại/Hủy tem/In tem Bypass giữ nguyên). Thêm `Views/Pages/TesterLabelCalibrationPage.xaml` + `TesterLabelCalibrationViewModel` (Light theme, ADR-007), điều hướng qua `MainWindow.NavigateToTesterLabelCalibration()`; tile "Canh tem QR" ở Trang chủ chỉ hiện khi trạm có máy thông điện (`HomeViewModel.HasTesterMachine` đọc `station-state.UseArduino`), vào bằng phiên Tổ trưởng dùng chung (`RequireAuth`).
- **Quyền:** nút Lưu dùng token phiên chung; nếu server trả 401/403 thì mở `LoginDialog` với `RequiredPermission = TesterLabel.Calibrate` rồi lưu lại 1 lần; vẫn thiếu quyền thì báo rõ trên trang.
- **In thử:** chặn khi trạm giữ OK/chờ quét/đang in/lưu (máy BẬT chỉ cho khi Ready), khi còn tem chờ dán, hoặc template là Excel; lý do hiện ngay trên trang (cập nhật theo `TesterStationController.Changed`).
- **Build:** `dotnet build src/ProductionMES.Station.Wpf` OK; solution build chỉ lỗi khóa file `ProductionMES.Api/bin` (Visual Studio đang chạy API).
- **Test:** Application.Tests 504 pass; Station.Tester.Tests 195 pass (không thêm test mới — logic ở ViewModel WPF).
- **Còn thiếu / lý do giữ 🟡:** chưa in thử trên máy BIXOLON thật; trang chưa hiện tên template (chỉ loại Excel/Thiết kế, vì chưa có API trả tên template theo trạm) và chưa hiện "sửa lần cuối bởi/lúc" (DTO lệch chưa có trường này; lịch sử sửa xem tại web-admin).

#### 2026-11-06 (claude, in tem chọn khổ giấy có sẵn trong driver)
- **Lỗi:** thêm template 20×15 mm, "In thử" ra giấy trắng. Driver BIXOLON SLP-TX403 bỏ qua khổ giấy do phần mềm tự tạo (`new PaperSize(...)`) và in theo khổ mặc định của driver (70×15) -> nội dung 20 mm (máy in lật 180°) rơi ra ngoài tem.
- **Station.Tester:** `DesignedLabelGeometry.FindPaperSizeIndex` — chọn khổ có sẵn trong driver khớp khổ tem (cùng chiều, lệch ≤ 3/100 inch), ưu tiên khổ đặt tên hơn mục "User defined".
- **Station.Wpf:** `DesignedLabelPrinter` dùng khổ có sẵn của driver thay vì tự tạo; driver chưa có khổ khớp -> báo lỗi rõ "Driver máy in … chưa có khổ giấy W × H mm — tạo khổ trong Printing Preferences". Một trạm in được cả 70×15 lẫn 20×15 không cần đổi khổ mặc định của driver.
- **Test:** +5 test `FindPaperSizeIndex` (dùng danh sách khổ thật của driver trên máy dev); Station.Tester.Tests 201 pass.
- **Build:** `Station.Wpf` 0 lỗi/0 cảnh báo.
- **Còn thiếu:** chưa in thật lại tem 20×15 sau khi sửa. Mỗi trạm phải tạo sẵn trong driver khổ giấy cho từng khổ tem dùng tới.
