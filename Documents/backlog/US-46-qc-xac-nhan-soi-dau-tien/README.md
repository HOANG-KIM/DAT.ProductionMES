# US-46: QC xác nhận sợi đầu tiên tại Thông điện 1, giữ làm hàng mẫu

**Là** Tổ trưởng (QC)
**Tôi muốn** sợi đầu tiên thông điện OK của mỗi kế hoạch phải được tôi kiểm tra và xác nhận thì trạm mới được chạy tiếp, và sợi đó không tính vào số lượng đã chạy
**Để** phát hiện sai mẫu/sai quy cách trước khi chạy hàng loạt, và có 1 sợi lưu làm mẫu mà kế hoạch vẫn đủ số lượng

**Bối cảnh:** chốt với người giao việc 24/12/2026. US-35 mới chỉ xác nhận mẫu chuẩn cài trên máy, chưa có bước kiểm tra sản phẩm thật đầu tiên. Story này bổ sung bước đó, KHÔNG thay US-35.

**Phạm vi:** trạm Thông điện 1 (`UseArduino = true`, `TesterRound = First`), cả khi công tắc máy BẬT và TẮT (Bypass). Thông điện 2 và các công đoạn khác không có bước này. Không sửa firmware.

---

## Acceptance Criteria

### Tạo sợi mẫu

- **AC1 — Khi nào cần sợi mẫu**
  - Given kế hoạch chưa có sợi mẫu được xác nhận OK và chưa có lượt `Scan` OK nào tại công đoạn Thông điện 1
  - Then sợi OK kế tiếp là **sợi mẫu**; Andon hiện banner "SỢI ĐẦU TIÊN CỦA KẾ HOẠCH — HÀNG MẪU" / "Thông điện OK xong phải có QC xác nhận mới được chạy tiếp. Không tính vào số lượng."
  - **1 lần cho mỗi kế hoạch**: tạm dừng/áp dụng lại, khởi động lại App, cài lại mẫu trên máy đều KHÔNG phải làm lại (cài lại mẫu vẫn phải xác nhận mẫu chuẩn theo US-35)
  - Kế hoạch đã có lượt OK trước khi cập nhật phần mềm → không hỏi
- **AC2 — In tem nhưng CHƯA dán, CHƯA quét**
  - Given Tổ trưởng đã xác nhận mẫu chuẩn (US-35)
  - When sợi đầu tiên thông điện OK
  - Then tự in tem QR theo **số thứ tự bình thường của Lot** (Lot mới: mẫu `0001`, hàng từ `0002`); server lưu hàng mẫu **Chờ QC**; App tự cho máy nhả dây (`#DISCARD`) để lấy sợi ra kiểm tra
  - Bypass: tem in tay (US-29/AC17, Tổ trưởng duyệt) cũng là hàng mẫu Chờ QC

### Chờ QC

- **AC3 — Khóa trạm khi Chờ QC**
  - Then banner "CHỜ QC KIỂM TRA SỢI ĐẦU TIÊN — TEM SỐ <số>" / "Lấy sợi ra kiểm tra. CHƯA dán, CHƯA quét tem cho tới khi QC xác nhận OK." với 2 nút **[OK — QC ĐĂNG NHẬP XÁC NHẬN]** và **[NG — LÀM LẠI]**; dòng trạng thái "TẠM KHÓA — CHỜ QC XÁC NHẬN"
  - Không cấp tem mới, không cho quét. Máy vẫn đo được về vật lý: App bỏ qua mọi kết quả, tự nhả máy (kể cả firmware khóa khi NG), không ghi log
  - Server cũng từ chối cấp tem và lưu `Scan` (không chỉ chặn ở App)
- **AC4 — OK: QC đăng nhập, rồi mới dán và quét**
  - When bấm OK → **luôn** mở hộp đăng nhập "QC XÁC NHẬN SỢI ĐẦU TIÊN OK" (nút "XÁC NHẬN"), không dùng lại phiên trước
  - Then cần permission `FirstArticle.Confirm` (seed Supervisor/Admin/Manager; QC = Tổ trưởng); người áp dụng kế hoạch được tự xác nhận; lưu người + thời điểm
  - Màn hình đổi thành "DÁN TEM SỐ <số> VÀ QUÉT MÃ QR", vẫn khóa tới khi quét đúng tem; quét tem khác → "SAI TEM"
  - Quét đúng → lưu hàng mẫu (KHÔNG tạo `Scan`), báo "ĐÃ LƯU HÀNG MẪU <số> — không tính vào số lượng. Sợi tiếp theo là <số+1>."
- **AC5 — NG: làm lại, không cần đăng nhập, không cần lý do**
  - When bấm "NG — LÀM LẠI" → banner "SỢI ĐẦU TIÊN NG — THÔNG ĐIỆN LẠI", nhắc "Bỏ tem <số> cũ — thông điện OK sẽ in tem <số> mới"; chỉ ghi thời điểm + số lần NG
  - Sợi OK kế tiếp (sửa lại sợi cũ hoặc sợi khác) **tự in lại tem cùng số**, mã QR mới theo thời gian đo mới; tem cũ quét báo "SAI TEM"
  - QC phải kiểm tra lại; lặp không giới hạn tới khi OK
- **AC6 — Hủy hộp đăng nhập/sai tài khoản/thiếu quyền**
  - Then không đổi gì, trạm vẫn Chờ QC
- **AC6a — Tem hỏng: nút [IN LẠI]**
  - In lại đúng mã cũ, dùng được trước và sau khi QC OK, không đổi bước đang chờ
  - Lần in đầu bị lỗi máy in → không cần duyệt; đã in được 1 lần → Tổ trưởng đăng nhập duyệt (`TesterLabel.Reprint`)
- **AC7 — Trạng thái nằm trên server**
  - Tắt/mở lại App, đổi sang kế hoạch khác rồi quay lại → vẫn Chờ QC đúng sợi đó
  - Mất kết nối server khi xác nhận → báo lỗi, vẫn khóa, cho bấm lại; bấm lặp không tạo 2 lần xác nhận
  - Nhiều trạm Thông điện 1 cùng chạy 1 kế hoạch → dùng chung 1 sợi mẫu, mọi trạm cùng chờ; không bao giờ có 2 sợi mẫu Chờ QC cho 1 kế hoạch

### Không tính số lượng

- **AC8 — Sợi mẫu không tính vào sản lượng**
  - Then không tính vào ACTUAL Andon, "đã chạy/còn lại", tự động Completed, báo cáo Line/Lot, tiến độ đóng thùng
  - Kế hoạch 100: chạy đủ 100 sợi KHÔNG kể sợi mẫu mới Completed (Lot mới; NG làm lại vẫn dùng số `0001`; không hủy tem nào: số cuối `0101`)
- **AC9 — Sợi mẫu không đi tiếp**
  - When quét tem sợi mẫu ở bất kỳ công đoạn nào (kể cả quét lại ở Thông điện 1)
  - Then từ chối với lý do "Tem hàng mẫu — không đưa vào sản xuất"
- **AC10 — Log thông điện**
  - Log nội bộ (web-admin + Excel nội bộ) có dòng của sợi mẫu, ghi rõ "Hàng mẫu"; không tính vào số OK của sheet Summary
  - Excel gửi khách SELIM KHÔNG có dòng sợi mẫu, không tính vào Summary
- **AC11 — Tra cứu**
  - Lưu cho mỗi kế hoạch: trạm, mã tem, trạng thái (Chờ QC/NG/OK/Đã lưu), số lần NG, người xác nhận, thời điểm
  - Log thông điện trên web-admin ghi thẻ "Hàng mẫu"; chi tiết dòng hiện người QC xác nhận + thời điểm
- **AC12 — Chức năng liên quan**
  - "Xoá mã tem lỗi" (US-44) không áp dụng cho hàng mẫu, báo rõ lý do
  - "In lại tem QR" (US-45) dùng được cho tem hàng mẫu **sau khi đã lưu** (tem mẫu cũng có thể bị mất chữ)

---

## Hướng kỹ thuật

- Bảng riêng `FirstArticle` (duy nhất theo kế hoạch + công đoạn), **không** thêm giá trị `ScanResult`/không ghi `Scan`: các nơi đếm `ScanResult.Ok` tự loại hàng mẫu.
- `GeneratedTagStatus.Sample` ngay từ lúc cấp (không bao giờ là `Pending`); `TesterTestLog.IsSample` (`ScanId` null).
- App: `FirstArticleGate` (Station.Tester) giữ quy tắc khóa, dùng chung cho máy BẬT và Bypass. Nếu mẫu chuẩn (US-35) cũng đang chờ thì hiện mẫu chuẩn trước.
- **Thứ tự triển khai:** migration `AddFirstArticle` → server + web-admin → App trạm Thông điện 1 **ngay sau đó**. App bản cũ không đọc được trạng thái tem `Sample` nên sẽ không chạy được kế hoạch mới cho tới khi cập nhật.

## Phụ thuộc

- US-05a, US-05b, US-12, US-22, US-29, US-34, US-35, US-36, US-44, US-45; ADR-004, ADR-005.

---

## Quyết định đã chốt (24/12/2026, người giao việc)

1. QC dùng vai trò Tổ trưởng, không thêm vai trò mới.
2. 1 lần cho mỗi kế hoạch; cài lại mẫu giữa chừng không cần QC xác nhận lại.
3. QC kiểm tra và xác nhận **trước** khi dán + quét tem (đổi so với bản đầu "quét trước, QC sau").
4. NG → không cần đăng nhập/lý do; thông điện lại thì tự in lại tem cùng số.
5. Tem mẫu lấy số thứ tự bình thường của Lot.
6. File log gửi SELIM không có sợi mẫu.

Mockup đã duyệt 24/12/2026.

---

## Lịch sử triển khai

#### 2026-12-24 (dev, code đủ server + web-admin + trạm, chờ chạy thử trên máy thật)
- **Domain:** `FirstArticle`, `FirstArticleStatus`, `GeneratedTagStatus.Sample`, `TesterTestLog.IsSample`, 3 loại sự kiện máy, `PermissionResource.FirstArticle`
- **Application:** `FirstArticleService`; `TesterLabelService` cấp tem hàng mẫu/in lại cùng số; `ScanService` từ chối tem mẫu ở mọi công đoạn và chặn khi chưa có QC; xuất Excel, xoá log, chi tiết log nhận biết hàng mẫu
- **Infrastructure:** migration `AddFirstArticle`; seed `FirstArticle.Confirm` cho Admin/Supervisor/Manager
- **Api:** `GET tester/first-article`, `POST tester/first-article/{confirm|ng|save}`
- **web-admin:** thẻ "Hàng mẫu", người QC xác nhận ở chi tiết log, tên quyền mới; ẩn nút "Xoá cả tem" ở dòng hàng mẫu
- **Station.Wpf / Station.Tester:** `FirstArticleGate`, banner + nút OK/NG/IN LẠI, hộp đăng nhập đổi được tiêu đề
- **Test:** 791 test Application + 375 test Station.Tester pass; chạy thật qua HTTP trên MySQL (database tạm) đủ luồng Chờ QC → NG → in lại 0001 → OK → lưu → 0002 → Completed
- **Build:** `dotnet build ProductionMES.sln` 0 warning; `npm run build` + `npm run lint` pass
- **Còn thiếu / lý do giữ 🟡:** chưa chạy với máy thông điện + máy in thật, chưa deploy

#### 2026-12-25 (dev, deploy server)
- **Api + web-admin:** đã deploy production (`0ef94ad-dirty`), `/health` Healthy, endpoint `tester/first-article` có mặt; migration do người giao việc chạy
- **Còn thiếu / lý do giữ 🟡:** App trạm Thông điện 1 chưa cập nhật (`productionmes-station-us46-20261225.zip`), chưa thử với máy thật
