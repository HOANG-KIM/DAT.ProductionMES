# US-45: Trang "In lại tem QR" cho Tổ trưởng (tem đã dán bị mất chữ)

**Là** Tổ trưởng (Supervisor)
**Tôi muốn** quét tem QR sản phẩm bị mất chữ/mờ/rách để in lại đúng tem đó, ở trạm nào cũng được và chọn được khổ giấy
**Để** thay tem hỏng phát hiện muộn (thường là lúc quét ở Đóng thùng) mà không đổi mã, không ảnh hưởng sản lượng và vẫn truy vết được

**Bối cảnh:** US-29/AC13 chỉ in lại được tem đang **Chờ dán**, tại đúng trạm đã cấp tem. Tem tới Đóng thùng đã ở trạng thái **Đã xác nhận** nên hiện không in lại được. Story này KHÔNG thay US-29/AC13 và US-42 (tem thùng).

## Acceptance Criteria

- **AC1 — Lối vào ở mọi trạm**
  - Then Trang chủ của `MainWindow` có ô "In lại tem QR" ở MỌI trạm (không phụ thuộc `HasTesterMachine`/`IsPackingStage`); không đặt trên Andon, không gộp vào "Canh tem QR"
- **AC2 — Đăng nhập một lần**
  - Given chưa có phiên Tổ trưởng -> đăng nhập; đã có phiên -> vào thẳng, KHÔNG đăng nhập lại cho từng tem
  - Then mọi thao tác cần permission `TesterLabel.Reprint` (đã có); phiên thiếu quyền/hết hạn -> yêu cầu đăng nhập lại, không in, không mất thông tin đang nhập
  - Quy định "Tổ trưởng duyệt MỌI lần" của US-29 (quyết định 18) trên Andon giữ nguyên
- **AC3 — Tìm tem bằng cách quét**
  - When quét (hoặc dán) đủ mã QR của tem cũ vào ô "Mã tem"
  - Then server tìm tem đã cấp (`GeneratedTag`) khớp nguyên mã trên toàn hệ thống, kể cả tem do trạm/Line khác cấp và kế hoạch đã Completed
  - Quét ở trang này KHÔNG tạo `Scan`, không ghi lượt từ chối
- **AC4 — Xem trước**
  - Then hiện (chỉ đọc): Model, Revision, Lot, số thứ tự, thời điểm cấp, trạm cấp, số lần đã in, khổ tem của mẫu
- **AC5 — Trường hợp không cho in**
  - Không tìm thấy mã -> "Không tìm thấy tem này trong hệ thống"
  - Tem Chờ dán -> báo dùng nút "IN LẠI" trên Andon của trạm đã cấp (US-29/AC13)
  - Tem Đã hủy (gồm tem bị xoá log theo US-44) -> báo tem đã hủy, không in
  - QR hỏng không quét được -> không có cách tìm khác: mẫu tem chỉ có trường chữ Model, không có số thứ tự, nên không xác định chắc được sản phẩm
- **AC6 — Máy in (sửa 23/12/2026: bỏ chọn máy in)**
  - Then luôn in ra máy in mặc định của Windows như mọi chức năng in khác; trang chỉ hiện tên máy in để biết tem ra ở đâu
- **AC7 — Chọn khổ giấy**
  - Then có danh sách khổ giấy lấy từ driver của máy in mặc định; tự chọn sẵn khổ khớp khổ tem của mẫu
  - Không có khổ khớp -> không chọn sẵn, nhắc tạo khổ trong driver hoặc tự chọn
  - Tổ trưởng chọn khổ KHÔNG khớp khổ tem -> cảnh báo có thể in lệch/ra giấy trắng, phải xác nhận mới in
  - Nhắc "Kiểm tra cuộn tem trong máy in đúng khổ đã chọn" — phần mềm không biết được cuộn giấy thực tế
- **AC8 — Lệch in tại trạm đang in**
  - Then có ô Lệch X / Lệch Y / Xoay 180° ngay trên trang: lần đầu lấy theo "Canh tem QR" của trạm đang in (chưa có thì 0/0/không xoay)
  - Giá trị đã dùng cùng máy in + khổ giấy được nhớ cục bộ tại máy trạm, KHÔNG ghi đè cấu hình "Canh tem QR"
  - Có nút "In thử" bằng dữ liệu mẫu, không ghi log, không tăng số lần in
- **AC9 — In lại**
  - Given đã chọn lý do (bắt buộc: mất chữ / mờ / rách / khác — "khác" phải nhập nội dung)
  - When bấm "In lại"
  - Then in 1 bản, giữ nguyên mã QR và Model + Revision theo snapshot của tem; bố cục theo mẫu hiện tại
  - KHÔNG cấp số mới; KHÔNG đổi trạng thái tem, `Scan`, sản lượng, log thông điện, số lượng trong thùng
- **AC10 — Mẫu loại Excel**
  - Then vẫn in lại được qua Excel/LibreOffice như US-29, ra máy in mặc định và khổ giấy đặt trong file; phần chọn khổ giấy, lệch in ẩn kèm giải thích, không In thử được
- **AC11 — Không lẫn với tem thật**
  - Given trạm đang in có máy thông điện và đang in/chờ quét/đang lưu, hoặc còn tem chờ dán
  - Then chặn "In lại" và "In thử", báo lý do
- **AC12 — Bắt buộc kiểm tra tem mới (sửa 23/12/2026)**
  - Given vừa in xong, trang nhắc bóc bỏ tem cũ TRƯỚC, dán tem mới rồi quét tem mới
  - Then so nguyên văn mã vừa quét với mã quét lúc đầu: khớp -> báo xanh; khác -> báo đỏ "SAI TEM", phải quét lại. Không tạo `Scan`
  - Trang hiện chữ Model đúng phải có trên tem; Tổ trưởng so bằng mắt rồi tích "Chữ trên tem rõ và đúng" (quét QR không phát hiện được mất chữ)
  - Đủ CẢ HAI mới bấm được "Hoàn tất" và mới in lại được tem khác; tem mới cũng hỏng -> "In lại lần nữa" (ghi log như một lần in lại)
  - Rời trang giữa chừng -> hỏi xác nhận; log chỉ có dòng `LabelReprinted`, không có `LabelReprintVerified` = chưa kiểm tra
  - Nhắc "Không quét lại ở Đóng thùng" — lượt quét cũ còn hiệu lực, quét lại sẽ bị báo trùng
  - Giới hạn: hai tem cùng mã nên app không phát hiện được nếu quét nhầm lại tem cũ
- **AC13 — Ghi log**
  - Then lệnh in gửi thành công -> tăng `PrintCount` và ghi `TesterEventLog` loại `LabelReprinted`: mã tem, trạm IN, người in (lấy từ token), thời điểm, lý do, lần in thứ mấy
  - In lỗi -> không ghi log, giữ nguyên thông tin để bấm lại
  - In được nhưng ghi log lỗi (mất mạng) -> báo rõ, ghi bù khi "Hoàn tất" hoặc "In lại lần nữa"
  - Hoàn tất kiểm tra (AC12) -> ghi thêm `LabelReprintVerified`

## Ghi chú kỹ thuật
- API mới dùng Bearer + `TesterLabel.Reprint`: tìm theo mã, lấy dữ liệu in/file, ghi nhận đã in lại. Không nới `GetOwnTagAsync`/`ReprintAsync` của luồng US-29; phải bỏ được ràng buộc trạm thông điện cho trạm đang in.
- `DesignedLabelPrinter` nhận thêm máy in + khổ giấy tuỳ chọn; không truyền thì chạy như cũ (in tự động sau OK không đổi).
- `GeneratedTag.TagCode` đã có index. Dự kiến không cần migration.

**Phụ thuộc:** US-29, US-31, US-32, US-44, ADR-004, ADR-005, ADR-006, ADR-007

**Nguồn FR:** FR-39

**Quyết định đã chốt (người giao việc, 23/12/2026):**
1. In được ở trạm nào cũng được, Tổ trưởng tự thay cuộn tem đúng khổ; phải chọn được khổ giấy để in.
2. Tổ trưởng đăng nhập một lần khi vào trang, không đăng nhập lại từng tem.
3. In lại được tem do trạm khác cấp.
4. Không chọn máy in, dùng máy in mặc định.
5. Duyệt: in khổ không khớp sau khi xác nhận, nhớ lệch in riêng + In thử, lý do bắt buộc.
6. Bắt buộc quét tem mới khớp mã ban đầu và xác nhận chữ in bằng mắt mới hoàn tất.

## Lịch sử triển khai

#### 2026-12-23 (claude, tạo story)
- **Tài liệu:** tạo story từ yêu cầu của người giao việc, thêm SRS FR-39, quy tắc 31, AC-64/AC-65; chưa có code.

#### 2026-12-23 (claude, triển khai server + Station.Wpf, nhánh `feature/us-45-in-lai-tem-qr-da-xac-nhan`)
- **Domain:** `TesterEventType.LabelReprintVerified` (lưu dạng chuỗi, không cần migration).
- **Application:** `TesterLabelService` thêm tìm tem Đã xác nhận theo mã, dữ liệu in/file, ghi nhận in lại, ghi nhận kiểm tra — không giới hạn trạm cấp; luồng US-29 giữ nguyên.
- **Api:** `GET tester/labels/confirmed`, `GET .../confirmed/{id}/file`, `POST .../confirmed/{id}/reprints`, `POST .../confirmed/{id}/verifications` (Bearer + `TesterLabel.Reprint`).
- **Station.Wpf:** trang `TesterLabelReprintPage` + ô "In lại tem QR" ở Trang chủ mọi trạm; `DesignedLabelPrinter` nhận khổ giấy tuỳ chọn; lệch in nhớ tại `%LocalAppData%/ProductionMES/reprint-qr-calibration.json`.
- **Test:** thêm test US-45 vào `TesterLabelServiceTests`; Application 770/770, Station.Tester 361/361 pass. Chạy thử trang với server + máy in giả lập: đủ luồng tìm, in, sai tem, khớp, hoàn tất, mẫu Excel.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi, 0 cảnh báo.
- **Còn thiếu / lý do giữ 🟡:** chưa chạy với server + MySQL thật; chưa in tem thật trên máy BIXOLON; chưa quét bằng máy quét thật; chưa deploy (phải deploy API trước khi cập nhật Station.Wpf).

#### 2026-12-24 (claude, deploy API lên VM)
- **Api:** deploy `62bfec8-dirty` (code US-45 chưa commit), không có migration; `/health` Healthy, endpoint `tester/labels/confirmed` trả 401 khi chưa đăng nhập.
- **Còn thiếu / lý do giữ 🟡:** chưa cài app trạm bản US-45; chưa in và quét tem thật.

#### 2026-12-24 (claude, hoàn tất)
- **Kiểm thử thực tế:** người giao việc xác nhận đã test và chạy OK trên production; chuyển trạng thái sang ✅ Xong.
