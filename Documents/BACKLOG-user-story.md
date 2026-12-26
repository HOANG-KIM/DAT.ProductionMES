# BACKLOG USER STORY — Hệ thống Quản lý Kế hoạch Sản xuất (DAT.ProductionMES)

**Nguồn căn cứ:** `Documents/SRS-he-thong-quan-ly-ke-hoach-san-xuat.md` (FR-01 → FR-26, mục 6 quy tắc chốt, mục 7 AC, mục 8.2 điểm còn mở), `Documents/ADR-001-lua-chon-wpf-hay-winforms.md`.
**Ngày lập:** 11/08/2026
**Cập nhật:** 13/08/2026 — (1) bổ sung AC cho US-09 để đồng bộ với FR-09a (khung giờ nghỉ theo Line) được thêm vào SRS ngày 13/08/2026, sau thời điểm backlog được lập lần đầu; (2) tách 2 khoảng trống phát sinh sau khi story gốc đã code xong thành story riêng — **US-01a** (khung giờ nghỉ theo Line, do FR-01/FR-09a bổ sung sau khi US-01 code xong) và **US-04a** (API Key theo trạm, do ADR-005 chốt sau khi US-04 code xong) — cả 2 đều là điều kiện tiên quyết bắt buộc trước khi triển khai US-07/US-08/US-09, đã cập nhật vào lộ trình triển khai đề xuất; (3) cập nhật **US-05** theo FR-05 mới (Khách hàng/Model/Lot/Revision, bỏ ca làm việc) và bổ sung 2 story mới — **US-05a** (vòng đời trạng thái kế hoạch `Draft/Running/Paused/Completed/Cancelled` theo từng cặp (Line, Công đoạn), tạm dừng/chạy lại/đóng độc lập, tính tiến độ động — FR-05a) và **US-05b** (màn hình "Chọn kế hoạch": chọn Công đoạn + Kế hoạch, hiển thị tiến độ, Áp dụng) — phát sinh từ phân tích UI kế hoạch sản xuất ngày 13/08/2026, đã cập nhật vào lộ trình triển khai đề xuất. **Cập nhật 14/08/2026** — (4) bổ sung US-05/AC6 (khóa tuyệt đối Khách hàng/Model/Lot/Revision khi kế hoạch đã có scan) và US-10/AC4 (snapshot bất biến 6 field trong lịch sử scan) — xử lý gap phát hiện khi rà soát US-10: sửa kế hoạch sau khi đã scan làm lịch sử scan cũ hiển thị sai nếu chỉ tra cứu qua join động tới `ProductionPlan` hiện tại; đã đồng bộ vào SRS mục 6 quy tắc 14, mục 8.1.
**Ghi chú chung:** Backlog này là đầu vào để dev implement dần theo thứ tự đề xuất ở cuối tài liệu. Xem tiến độ thực tế ở bảng "TRẠNG THÁI TRIỂN KHAI" ngay bên dưới.
**Cập nhật 24/08/2026** — (8) tách toàn bộ nội dung chi tiết từng story (mô tả, Acceptance Criteria, ghi chú lịch sử triển khai) từ file gộp này sang file riêng theo quy ước `Documents/backlog/US-XX-ten-tinh-nang/README.md` (1 story = 1 folder), theo yêu cầu người giao việc để dễ theo dõi/diff hơn khi số lượng story tăng lên; quy ước đặt tên đã đồng bộ vào `CLAUDE.md` mục "Theo dõi tiến độ backlog". File này từ nay chỉ còn giữ vai trò mục lục: bảng trạng thái tổng quan (link sang từng file), nhóm chức năng (link sang từng file), thứ tự triển khai đề xuất, và ghi chú chung về điểm còn mở — không còn chứa nội dung chi tiết story.
**Cập nhật 26/08/2026** — (10) phân tích cơ chế insert data vào template in tem (US-24/US-25) theo yêu cầu người giao việc: xác nhận cơ chế token `{{...}}` (`PackingLabelGenerator.cs`) đã hoạt động đúng — vị trí cột/hàng do Admin tự quyết định lúc thiết kế file `.xlsx`, không phải hardcode trong code — nhưng phát hiện gap "token sai/thiếu bị bỏ qua im lặng, không cảnh báo". Người giao việc chốt: (a) bổ sung **US-24/AC10** (cảnh báo token không hợp lệ khi upload template) — US-24 chuyển lại **🟡 Một phần**; (b) xác nhận có nhu cầu barcode/QR trên tem — tách story mới **US-28** (dự thảo, còn điểm mở về loại mã/nội dung mã hoá/thư viện, cần chốt thêm trước khi dev implement).
**Cập nhật 25/08/2026** — (9) bổ sung story mới **US-27** (Xác nhận Tổ trưởng trước khi lưu lịch sử scan bị từ chối) — đảo ngược 1 phần quy tắc nghiệp vụ nền tảng "mọi lượt scan kể cả bị từ chối đều tự động lưu lịch sử" (SRS FR-10/mục 6 quy tắc 6), theo yêu cầu người giao việc, do agent `ba` phân tích qua 2 vòng làm rõ (xác nhận rõ US-18 Chế độ Scan NG KHÔNG thuộc phạm vi, giữ nguyên 100%; đối tượng thực sự là banner lỗi scan bình thường DuplicateTag/PreviousStageNotPassed/WaitingReworkUnlock và mọi lỗi tương lai). **Supersede US-25/AC8** (tem trùng tại "Đóng thùng" nay dùng chung cơ chế Lưu/Thoát của US-27 thay vì cơ chế audit riêng cũ). Đồng bộ SRS: FR-07 (mục 3.3), FR-27 mới, mục 6 quy tắc 6/16 sửa lại, mục 7 AC-31 sửa lại + AC-37 mới, mục 8.1/8.2.
**Cập nhật 20/08/2026** — (5) bổ sung 3 story mới **US-24/US-25/US-26** (mục 3.8 "Đóng thùng") — tính năng port lại từ 1 app WinForms cũ độc lập (`PrintLabel`, DB `line_andon_history1`) vào đúng kiến trúc MES hiện tại, do agent `ba` viết theo yêu cầu người dùng (đã đảo ngược quyết định "Đóng thùng ngoài phạm vi SRS" — xem SRS mục 1.2/8.1); đồng bộ SRS FR-24/FR-25/FR-26, mục 6 quy tắc 16, mục 7 AC-29→AC-32, mục 8.2 (5 điểm mở mới). **Cùng ngày, vòng 2** — (6) người giao việc chốt trực tiếp cả 5 điểm mở phát sinh ở (5): Model khớp `ProductionPlan.Model` không phân biệt hoa/thường + tự trim + autocomplete (US-24/AC9), Supervisor xác nhận tem trùng KHÔNG cộng thêm số lượng chỉ audit (US-25/AC8, đảo ngược giả định ban đầu của `ba`), sửa Quy cách đóng gói không hồi tố cho thùng đang dở — snapshot lúc mở thùng (US-25/AC12), lỗi in KHÔNG chặn đóng thùng kế tiếp — luôn có In lại thủ công (US-25/AC13), tiến độ theo Lot không cần trạng thái riêng — dùng lại %/nhãn Đủ-Chưa đủ của US-21/US-21a (US-26/AC2) — đồng bộ SRS mục 6 quy tắc 17-20, mục 7 AC-33→AC-35, mục 8.2 (không còn điểm mở nào cho US-24/25/26). **Vòng 3** — (7) làm rõ US-25/AC14 + SRS AC-36: các chức năng đóng thùng (bộ đếm, tự in tem, Supervisor xác nhận-đã-biết khi trùng tem) CHỈ áp dụng cho trạm cấu hình đúng công đoạn "Đóng thùng" — trạm khác vẫn chạy nguyên luồng scan tiêu chuẩn US-07/US-08, không thay đổi gì.
**Cập nhật 12/10/2026** — (11) viết lại nhóm **3.4 Giao tiếp máy thông điện** (US-11 → US-14) theo 2 spec mới `Documents/spec-firmware-app-link.md` (giao thức, firmware ESP32 đã code xong) và `Documents/spec-app-wpf-station.md`, theo yêu cầu người giao việc: đảo ngược luồng cũ "scan tem trước → chờ Arduino gửi OK → timeout 45s suy luận NG → Tổ trưởng xác nhận NG" thành **"thông điện TRƯỚC, quét QR SAU"** (BIND → lưu → SAVED), 2 cờ (`UseArduino` + công tắc runtime lưu server, Bypass lưu `Result = Ok` + `TesterMode = Bypass`), heartbeat PING 1s / timeout 5s. **US-13 chuyển ⛔ Hủy** (thay bằng heartbeat ở US-14); US-11/US-12/US-14 viết lại, giữ ⬜ Chưa làm. Bỏ `ArduinoTimeoutSeconds`, bảng `LichSuLenhArduino`; trạm có máy thông điện không dùng hàng đợi offline (ngoại lệ của US-16); không có vai trò "Kỹ thuật". Đồng bộ SRS: FR-11 → FR-14 (FR-13 hủy), mục 5.1, mục 6 quy tắc 10, mục 7 AC-17 → AC-20e, mục 8.1/8.2. Để sau: kiểm tra `PINS` theo Model.
**Cập nhật 05/11/2026** — (12) bổ sung 2 story mới theo yêu cầu người giao việc (chốt qua 5 vòng trao đổi 04–05/11/2026): **US-29** (in tem QR SELIM tại trạm Thông điện sau khi thông điện OK, quét xác nhận đúng mã vừa in — thêm trạng thái `Printing`, tem chờ dán dùng lại không bỏ số, in tay ở Bypass cần Tổ trưởng duyệt từng tem, `TagCode` nâng lên 150 ký tự; không sửa firmware) và **US-30** (ghi nhớ takt time theo Model, tự điền khi nhập Model). Đồng bộ SRS: FR-29/FR-30 mới (FR-28 dành cho US-28), ghi chú FR-12, mục 6 quy tắc 22, mục 7 AC-38 → AC-44, mục 8.1/8.2.
**Cập nhật 11/12/2026** — (13) bổ sung 4 story mới theo yêu cầu khách SELIM "Double Inspection" + "Circuit Test LOG DATA" (chốt với người giao việc qua 6 vòng trao đổi 11/12/2026): **US-33** (trạm Thông điện lần 2 — công đoạn riêng sau TĐ1, không in tem, quét lại tem TĐ1; từ chối không lưu lịch sử + tự DISCARD; không dùng Scan NG/Rework ở trạm thông điện), **US-34** (firmware gửi cả NG + chi tiết nối dây `NETS`, mẫu chuẩn `#GOLDEN`; App ghi 1 dòng log/kết quả máy OK/NG/REJECTED kèm nhân viên — **đảo ngược D5** "chỉ OK mới gửi"), **US-35** (Tổ trưởng xác nhận mẫu chuẩn khi áp dụng kế hoạch, xác nhận lại khi GM đổi), **US-36** (xuất Excel tiếng Anh theo Lot gửi khách: Summary + Test Log, không gồm REJECTED/Bypass). Đồng bộ SRS: FR-33 → FR-36, ghi chú FR-12, mục 6 quy tắc 25–27, mục 7 AC-52 → AC-59, mục 8.1; spec firmware `spec-firmware-app-link.md` (D5 sửa, D12–D14, lệnh `#GOLDEN?`/`#GOLDEN`, `NETS`).

---

## TRẠNG THÁI TRIỂN KHAI

Quy ước cập nhật bảng này nằm ở `CLAUDE.md` (mục "Theo dõi tiến độ backlog") — agent `ba`/`dev` đọc trước khi làm việc và PHẢI tự cập nhật dòng tương ứng khi xong việc, không chờ người khác cập nhật hộ.

**Chú giải trạng thái:** ⬜ Chưa làm · 🔵 Đang làm · 🟡 Một phần (xem Ghi chú) · ✅ Xong · ⛔ Hủy (không áp dụng nữa, xem Ghi chú)

| US-ID | Tên | Trạng thái | Ghi chú | Cập nhật |
|---|---|---|---|---|
| [US-01](./backlog/US-01-quan-ly-danh-muc-line/README.md) | Quản lý danh mục Line | ✅ Xong | — | 2026-08-14 |
| [US-01a](./backlog/US-01a-cau-hinh-khung-gio-nghi-theo-line/README.md) | Khung giờ nghỉ theo Line | ✅ Xong | — | 2026-08-14 |
| [US-02](./backlog/US-02-quan-ly-danh-muc-cong-doan/README.md) | Quản lý danh mục Công đoạn | ✅ Xong | — | 2026-08-14 |
| [US-03](./backlog/US-03-cau-hinh-trinh-tu-cong-doan-cho-line/README.md) | Cấu hình trình tự công đoạn cho Line | ✅ Xong | — | 2026-08-17 |
| [US-04](./backlog/US-04-quan-ly-tram-lam-viec/README.md) | Quản lý trạm làm việc | ✅ Xong | — | 2026-08-14 |
| [US-04a](./backlog/US-04a-quan-ly-api-key-theo-tram/README.md) | Quản lý API Key theo trạm | ✅ Xong | — | 2026-08-14 |
| [US-05](./backlog/US-05-tao-cap-nhat-ke-hoach-san-xuat/README.md) | Tạo/cập nhật kế hoạch sản xuất | ✅ Xong | — | 2026-08-19 |
| [US-05a](./backlog/US-05a-vong-doi-trang-thai-ke-hoach/README.md) | Vòng đời trạng thái kế hoạch theo công đoạn | ✅ Xong | — | 2026-08-17 |
| [US-05b](./backlog/US-05b-chon-ap-dung-ke-hoach/README.md) | Chọn & áp dụng kế hoạch tại trạm | ✅ Xong | Bổ sung 14/12/2026 AC6: bấm Áp dụng khi công đoạn đang chạy kế hoạch khác thì hỏi xác nhận, tự Tạm dừng kế hoạch cũ (cần cả quyền Tạm dừng). Người giao việc đã test OK 14/12/2026 | 2026-12-14 |
| [US-06](./backlog/US-06-san-luong-chuan-theo-gio/README.md) | Tính sản lượng chuẩn theo giờ | ✅ Xong | — | 2026-08-14 |
| [US-07](./backlog/US-07-scan-tem-tai-tram/README.md) | Scan tem tại trạm (luồng cơ bản) | ✅ Xong | — | 2026-08-26 |
| [US-08](./backlog/US-08-kiem-tra-hop-le-khi-scan/README.md) | Kiểm tra hợp lệ khi scan | ✅ Xong | — | 2026-08-14 |
| [US-09](./backlog/US-09-hien-thi-so-luong-chi-so-am-duong/README.md) | Hiển thị số lượng & chỉ số +/- tại trạm | 🟡 Một phần | — | 2026-08-17 |
| [US-10](./backlog/US-10-luu-tra-cuu-lich-su-scan/README.md) | Lưu & tra cứu lịch sử scan | ✅ Xong | — | 2026-08-19 |
| [US-11](./backlog/US-11-cau-hinh-bat-tat-arduino/README.md) | Trạm có máy thông điện & công tắc "Đang sử dụng máy" (Bypass) | 🟡 Một phần | Code + test xong 12/10/2026 (commit f990cd2, 102cb15); chưa kiểm tra UI trực quan đầy đủ, chưa nghiệm thu với máy thật | 2026-10-12 |
| [US-12](./backlog/US-12-luong-scan-cho-ket-qua-arduino/README.md) | Luồng thông điện trước → quét QR sau (BIND/SAVED) | 🟡 Một phần | Code + test xong 12/10/2026 (commit 86fdfb3, 90df2ad, 102cb15); chưa nghiệm thu S1–S15 với máy thật | 2026-10-12 |
| [US-13](./backlog/US-13-timeout-kiem-tra-arduino/README.md) | ~~Timeout xác định kết quả Arduino~~ | ⛔ Hủy | Không áp dụng từ 12/10/2026 — thay bằng heartbeat ở US-14 | 2026-10-12 |
| [US-14](./backlog/US-14-ket-noi-phuc-hoi-com-arduino/README.md) | Kết nối COM, heartbeat & đồng bộ lại máy thông điện | 🟡 Một phần | Code + test xong 12/10/2026 (commit 3b4713b, 90df2ad, 102cb15); chưa chạy với COM thật | 2026-10-12 |
| [US-15](./backlog/US-15-khoi-phuc-trang-thai-phien-lam-viec/README.md) | Khôi phục trạng thái phiên khi mở lại | ⬜ Chưa làm | — | 2026-08-14 |
| [US-16](./backlog/US-16-hang-doi-cuc-bo-chong-mat-scan/README.md) | Hàng đợi cục bộ chống mất lượt scan | ⬜ Chưa làm | — | 2026-08-14 |
| [US-17](./backlog/US-17-hien-thi-trang-thai-dong-bo/README.md) | Hiển thị trạng thái đồng bộ trên UI | ⬜ Chưa làm | — | 2026-08-14 |
| [US-18](./backlog/US-18-scan-xac-nhan-san-pham-ng/README.md) | Scan xác nhận sản phẩm NG | 🟡 Một phần | — | 2026-08-18 |
| [US-19](./backlog/US-19-quy-trinh-rework/README.md) | Quy trình Rework | ✅ Xong | — | 2026-08-19 |
| [US-20](./backlog/US-20-bao-cao-ty-le-loi-nguyen-nhan/README.md) | Báo cáo tỷ lệ lỗi & nguyên nhân | ⬜ Chưa làm | — | 2026-08-14 |
| [US-21](./backlog/US-21-bao-cao-theo-lot/README.md) | Báo cáo theo Lot (tra cứu vòng đời sản xuất của 1 Lot) | 🟡 Một phần | — | 2026-08-19 |
| [US-21a](./backlog/US-21a-tong-so-luong-lot-nhap-tay/README.md) | "Tổng số lượng Lot" — nhập tay, không phải SUM | ✅ Xong | — | 2026-08-20 |
| [US-22](./backlog/US-22-quan-ly-nguoi-dung-phan-quyen/README.md) | Quản lý người dùng & phân quyền | ✅ Xong | — | 2026-08-14 |
| [US-23](./backlog/US-23-xuat-bao-cao-excel/README.md) | Xuất báo cáo Excel | 🟡 Một phần | — | 2026-08-19 |
| [US-24](./backlog/US-24-cau-hinh-quy-cach-dong-goi-theo-model/README.md) | Cấu hình Quy cách đóng gói theo Model (Đóng thùng) | ✅ Xong | AC10 đã code xong (backend + web-admin + Station.Wpf) | 2026-08-26 |
| [US-25](./backlog/US-25-quet-tem-dong-thung/README.md) | Quét tem đóng thùng — đếm số lượng, tự động in tem thùng | 🟡 Một phần | AC15-AC17 số thùng theo (Model, Lot), chuyển Line quét tiếp, giới hạn số tem theo Tổng SL Lot; in qua Excel/LibreOffice (US-28); chưa test máy in thật | 2026-10-09 |
| [US-26](./backlog/US-26-theo-doi-tien-do-dong-thung/README.md) | Theo dõi tiến độ đóng thùng ở mức quản lý | ✅ Xong | — | 2026-12-24 (sửa lỗi tra Lot cũ, đã deploy API) |
| [BUG-01](./backlog/BUG-01-lech-gio-utc-vn/README.md) | Lệch giờ 7 tiếng (UTC/VN) khi hiển thị trên web-admin | ✅ Xong | — | 2026-08-19 |
| [US-27](./backlog/US-27-xac-nhan-to-truong-truoc-khi-luu-scan-bi-tu-choi/README.md) | Xác nhận Tổ trưởng trước khi lưu lịch sử scan bị từ chối | ✅ Xong | Supersede US-25/AC8 | 2026-08-26 |
| [US-28](./backlog/US-28-barcode-qr-tren-tem-dong-thung/README.md) | Barcode/QR trên tem đóng thùng | 🟡 Một phần | Đã code QR + token mới + in Excel/LibreOffice; Week theo mã Lot (đã deploy 22/12/2026); chưa in thử trên máy in tem thật | 2026-12-22 |
| [US-29](./backlog/US-29-in-tem-qr-tai-tram-thong-dien/README.md) | In tem QR tại trạm thông điện sau khi thông điện OK | 🟡 Một phần | Code xong BE/Tester/WPF/web-admin, test pass; in lại cần Tổ trưởng mọi lần (06/11); chưa test máy in USB + máy thông điện thật | 2026-11-06 |
| [US-30](./backlog/US-30-ghi-nho-takt-time-theo-model/README.md) | Ghi nhớ takt time theo Model | 🟡 Một phần | Backend + Station.Wpf code xong, test Application pass; chưa chạy migration lên DB thật, chưa test tay UI WPF | 2026-11-05 |
| [US-31](./backlog/US-31-thiet-ke-bo-cuc-tem-qr-thong-dien/README.md) | Thiết kế bố cục tem QR thông điện trong phần mềm + in trực tiếp | 🟡 Một phần | Code + build + test xong; in chọn khổ có sẵn trong driver (06/11); chưa in thử lại trên máy BIXOLON thật | 2026-11-06 |
| [US-32](./backlog/US-32-revision-bat-buoc-hien-thi-andon-in-tem/README.md) | Revision bắt buộc, hiển thị Andon, in nối sau Model trên tem QR | 🟡 Một phần | Code BE/WPF/web-admin + test pass (522); chưa chạy migration DB thật, chưa test tay WPF/in thật | 2026-12-05 |
| [US-33](./backlog/US-33-tram-thong-dien-lan-2-khong-in-tem/README.md) | Trạm Thông điện lần 2 — không in tem, quét lại tem lần 1 | 🟡 Một phần | Đã làm Server + Station.Tester + Station.Wpf + web-admin + test; chưa test máy/firmware thật, migration chưa chạy DB thật, chưa test tay UI | 2026-12-11 |
| [US-34](./backlog/US-34-ket-qua-ng-chi-tiet-pin-va-log-thong-dien/README.md) | Máy gửi NG + chi tiết pin, App ghi log mọi lượt thông điện | 🟡 Một phần | Đã làm App + Server + web-admin + simulator; chưa test với firmware mới/máy thật, migration chưa chạy DB thật, chưa test tay UI WPF | 2026-12-11 |
| [US-35](./backlog/US-35-xac-nhan-mau-chuan-khi-ap-dung-ke-hoach/README.md) | Xác nhận mẫu chuẩn khi áp dụng kế hoạch | 🟡 Một phần | Đã làm App + Server + test; chưa test firmware/máy thật, migration chưa chạy DB thật, chưa test tay UI WPF | 2026-12-11 |
| [US-36](./backlog/US-36-xuat-log-thong-dien-gui-khach-hang/README.md) | Xuất log thông điện gửi khách hàng (Excel, theo Lot) | 🟡 Một phần | Đã làm Server + web-admin + test (20.000 dòng < 30s); 18/12/2026 tách nút "Xuất Excel nội bộ" (đủ cột) và "Xuất file gửi khách" (bỏ Measured Nets/Defect/Reference Nets/First Seen); chưa test tay UI | 2026-12-18 |
| [US-37](./backlog/US-37-khoa-may-khi-ng-quet-tem-ng-tai-thong-dien-2/README.md) | Khoá máy khi NG — TĐ2 bắt quét tem dây NG, ghi mã tem vào log | 🟡 Một phần | Đã làm App (Station.Tester + Station.Wpf popup/nút Tổ trưởng), Server, web-admin, Excel, simulator + test; chưa test máy thật (firmware NGLOCK chưa nạp), chưa test tay UI WPF, migration `AddTesterNgNoTagReason` chưa chạy lên DB | 2026-12-11 |
| [US-38](./backlog/US-38-thiet-ke-tem-dong-thung-tren-phan-mem/README.md) | Thiết kế mẫu tem đóng thùng trong phần mềm + in trực tiếp | 🟡 Một phần | Code BE/WPF/web-admin + test pass (670 + 353); chưa chạy migration DB thật, chưa in thử máy in thật | 2026-12-12 |
| [US-39](./backlog/US-39-nguoi-van-hanh-theo-cong-doan/README.md) | Người vận hành theo từng công đoạn của kế hoạch (không dùng chung cả kế hoạch) | 🟡 Một phần | Bổ sung 14/12/2026: sửa lỗi sửa người vận hành ở 1 trạm làm đổi cả công đoạn khác; chuyển `OperatorNames` xuống `ProductionPlanStage` + migration copy dữ liệu. Backend + Station.Wpf + test xong; chưa chạy migration trên DB thật, chưa nghiệm thu trên trạm | 2026-12-14 |
| [US-40](./backlog/US-40-loc-sap-xep-danh-sach-ke-hoach/README.md) | Lọc, sắp xếp, tìm kiếm danh sách kế hoạch (tab Cài đặt + Chọn kế hoạch) | ✅ Xong | Bổ sung 14/12/2026: ẩn kế hoạch đã kết thúc tại công đoạn trạm, Running/Paused lên đầu rồi mới nhất, ô tìm kiếm, cột trạng thái có màu. Người giao việc đã test OK 14/12/2026 | 2026-12-14 |
| [US-41](./backlog/US-41-in-lai-tem-thung-khi-khong-con-ke-hoach-running/README.md) | In lại tem thùng vừa đóng khi trạm không còn kế hoạch Running (kế hoạch đã Completed/Paused, mở lại app) | ✅ Xong | Bổ sung 15/12/2026 sau sự cố Lot 900 (tem thùng cuối in lỗi, kế hoạch đã tự Completed, mở lại app mất nút In lại). Người giao việc đã test OK 18/12/2026 | 2026-12-18 |
| [US-42](./backlog/US-42-man-hinh-in-lai-tem-thung-cho-to-truong/README.md) | Trang "In lại tem thùng" ở màn hình chính (trạm Đóng thùng): nhập Model + Lot + Số thùng có gợi ý, tìm thùng khớp, xem trước rồi in lại, có log | ✅ Xong | Bổ sung 15/12/2026; 21/12/2026 chuyển lối vào sang MainWindow + gợi ý nhập, có migration `AddPackingLabelReprintLog`. Người giao việc đã deploy + test OK 21/12/2026 | 2026-12-21 |
| [US-43](./backlog/US-43-chon-cong-com-may-thong-dien-tai-tram/README.md) | Chọn cổng COM máy thông điện ngay trên Trang chủ (cắm sẵn nhiều máy, đổi máy không sửa file/không khởi động lại) | ✅ Xong | Station.Tester + Station.Wpf + test xong (361 + 703 pass). Người giao việc đã test OK 18/12/2026 | 2026-12-18 |
| [US-44](./backlog/US-44-xoa-ma-tem-loi-in-khoi-log-thong-dien/README.md) | Xoá mã tem lỗi in khỏi log thông điện trên web-admin (OK + NG, cần quyền `TesterLog.Delete`, có lý do, lưu snapshot, không tính vào số lượng/Excel) | 🟡 Một phần | Bổ sung 21/12/2026: thay việc xoá tay `TesterTestLog` + `Scan` trong MySQL; có migration bảng lưu trữ + seed permission. Dev 21/12/2026: backend + web-admin + test xong, chưa chạy migration/E2E trên MySQL thật; điểm mở tem Cancelled bị quét lại | 2026-12-21 |
| [US-45](./backlog/US-45-in-lai-tem-qr-da-xac-nhan/README.md) | Trang "In lại tem QR" ở Trang chủ mọi trạm: quét tem đã dán bị mất chữ, chọn khổ giấy, in lại đúng mã cũ, bắt buộc quét kiểm tra tem mới, có log | ✅ Xong | Server + Station.Wpf + test xong 23/12/2026, không migration; đã deploy, người giao việc xác nhận chạy OK trên production 24/12/2026 | 2026-12-24 |
| [US-46](./backlog/US-46-qc-xac-nhan-soi-dau-tien/README.md) | QC (Tổ trưởng) xác nhận sợi đầu tiên tại Thông điện 1 mới được chạy tiếp; sợi đó giữ làm hàng mẫu, không tính vào số lượng | 🟡 Một phần | Server + web-admin + Station.Wpf + test xong 24/12/2026; có migration `AddFirstArticle` + permission `FirstArticle.Confirm`; API + web-admin đã deploy 25/12/2026; App trạm Thông điện 1 chưa cập nhật, chưa thử với máy thật | 2026-12-25 |
| [US-47](./backlog/US-47-chan-quet-tem-sai-model/README.md) | Chặn quét tem SELIM sai Model so với kế hoạch đang chạy, ở mọi công đoạn | 🟡 Một phần | API + test xong 26/12/2026, không migration, không cần cập nhật App trạm; đã deploy API, chưa thử tại trạm | 2026-12-26 |

*(Chi tiết đầy đủ từng story — mô tả, Acceptance Criteria, ghi chú lịch sử triển khai — đã tách sang file riêng trong `Documents/backlog/US-XX-ten-tinh-nang/README.md`, xem quy ước tại `CLAUDE.md` mục "Theo dõi tiến độ backlog". Bảng trên chỉ giữ trạng thái tổng quan.)*

---

## 3.1 Nhóm chức năng: Quản lý danh mục Line & Công đoạn

- **US-01** — Quản lý danh mục Line (✅ Xong) → [chi tiết](./backlog/US-01-quan-ly-danh-muc-line/README.md)
- **US-01a** — Khung giờ nghỉ theo Line (✅ Xong) → [chi tiết](./backlog/US-01a-cau-hinh-khung-gio-nghi-theo-line/README.md)
- **US-02** — Quản lý danh mục Công đoạn (✅ Xong) → [chi tiết](./backlog/US-02-quan-ly-danh-muc-cong-doan/README.md)
- **US-03** — Cấu hình trình tự công đoạn cho Line (✅ Xong) → [chi tiết](./backlog/US-03-cau-hinh-trinh-tu-cong-doan-cho-line/README.md)
- **US-04** — Quản lý trạm làm việc (✅ Xong) → [chi tiết](./backlog/US-04-quan-ly-tram-lam-viec/README.md)
- **US-04a** — Quản lý API Key theo trạm (✅ Xong) → [chi tiết](./backlog/US-04a-quan-ly-api-key-theo-tram/README.md)

## 3.2 Nhóm chức năng: Kế hoạch sản xuất

- **US-05** — Tạo/cập nhật kế hoạch sản xuất (✅ Xong) → [chi tiết](./backlog/US-05-tao-cap-nhat-ke-hoach-san-xuat/README.md)
- **US-05a** — Vòng đời trạng thái kế hoạch theo công đoạn (✅ Xong) → [chi tiết](./backlog/US-05a-vong-doi-trang-thai-ke-hoach/README.md)
- **US-05b** — Chọn & áp dụng kế hoạch tại trạm (✅ Xong) → [chi tiết](./backlog/US-05b-chon-ap-dung-ke-hoach/README.md)
- **US-06** — Tính sản lượng chuẩn theo giờ (✅ Xong) → [chi tiết](./backlog/US-06-san-luong-chuan-theo-gio/README.md)
- **US-30** — Ghi nhớ takt time theo Model (🟡 Một phần) → [chi tiết](./backlog/US-30-ghi-nho-takt-time-theo-model/README.md)
- **US-39** — Người vận hành theo từng công đoạn của kế hoạch (🟡 Một phần) → [chi tiết](./backlog/US-39-nguoi-van-hanh-theo-cong-doan/README.md)
- **US-40** — Lọc, sắp xếp, tìm kiếm danh sách kế hoạch (✅ Xong) → [chi tiết](./backlog/US-40-loc-sap-xep-danh-sach-ke-hoach/README.md)

## 3.3 Nhóm chức năng: Scan tem & theo dõi sản xuất

- **US-07** — Scan tem tại trạm (luồng cơ bản) (✅ Xong) → [chi tiết](./backlog/US-07-scan-tem-tai-tram/README.md)
- **US-08** — Kiểm tra hợp lệ khi scan (✅ Xong) → [chi tiết](./backlog/US-08-kiem-tra-hop-le-khi-scan/README.md)
- **US-09** — Hiển thị số lượng & chỉ số +/- tại trạm (🟡 Một phần) → [chi tiết](./backlog/US-09-hien-thi-so-luong-chi-so-am-duong/README.md)
- **US-10** — Lưu & tra cứu lịch sử scan (✅ Xong) → [chi tiết](./backlog/US-10-luu-tra-cuu-lich-su-scan/README.md)
- **US-27** — Xác nhận Tổ trưởng trước khi lưu lịch sử scan bị từ chối (✅ Xong) → [chi tiết](./backlog/US-27-xac-nhan-to-truong-truoc-khi-luu-scan-bi-tu-choi/README.md)

## 3.4 Nhóm chức năng: Giao tiếp máy thông điện ESP32 (kiểm tra tự động) — viết lại 12/10/2026

Luồng mới: **thông điện TRƯỚC, quét QR SAU** (spec: `Documents/spec-firmware-app-link.md`, `Documents/spec-app-wpf-station.md`).

- **US-11** — Trạm có máy thông điện & công tắc "Đang sử dụng máy" (Bypass) (🟡 Một phần) → [chi tiết](./backlog/US-11-cau-hinh-bat-tat-arduino/README.md)
- **US-12** — Luồng thông điện trước → quét QR sau (BIND/SAVED) (🟡 Một phần) → [chi tiết](./backlog/US-12-luong-scan-cho-ket-qua-arduino/README.md)
- **US-13** — ~~Timeout xác định kết quả Arduino~~ (⛔ Hủy — thay bằng heartbeat ở US-14) → [chi tiết](./backlog/US-13-timeout-kiem-tra-arduino/README.md)
- **US-14** — Kết nối COM, heartbeat & đồng bộ lại máy thông điện (🟡 Một phần) → [chi tiết](./backlog/US-14-ket-noi-phuc-hoi-com-arduino/README.md)
- **US-29** — In tem QR tại trạm thông điện sau khi thông điện OK (🟡 Một phần) → [chi tiết](./backlog/US-29-in-tem-qr-tai-tram-thong-dien/README.md)
- **US-31** — Thiết kế bố cục tem QR thông điện trong phần mềm + in trực tiếp (🟡 Một phần) → [chi tiết](./backlog/US-31-thiet-ke-bo-cuc-tem-qr-thong-dien/README.md)
- **US-32** — Revision bắt buộc, hiển thị Andon, in nối sau Model trên tem QR (🟡 Một phần) → [chi tiết](./backlog/US-32-revision-bat-buoc-hien-thi-andon-in-tem/README.md)
- **US-33** — Trạm Thông điện lần 2 — không in tem, quét lại tem lần 1 (🟡 Một phần) → [chi tiết](./backlog/US-33-tram-thong-dien-lan-2-khong-in-tem/README.md)
- **US-34** — Máy gửi NG + chi tiết pin, App ghi log mọi lượt thông điện (🟡 Một phần) → [chi tiết](./backlog/US-34-ket-qua-ng-chi-tiet-pin-va-log-thong-dien/README.md)
- **US-35** — Xác nhận mẫu chuẩn khi áp dụng kế hoạch (🟡 Một phần) → [chi tiết](./backlog/US-35-xac-nhan-mau-chuan-khi-ap-dung-ke-hoach/README.md)
- **US-36** — Xuất log thông điện gửi khách hàng (Excel, theo Lot) (🟡 Một phần) → [chi tiết](./backlog/US-36-xuat-log-thong-dien-gui-khach-hang/README.md)
- **US-37** — Khoá máy khi NG — TĐ2 bắt quét tem dây NG, ghi mã tem vào log (🟡 Một phần) → [chi tiết](./backlog/US-37-khoa-may-khi-ng-quet-tem-ng-tai-thong-dien-2/README.md)
- **US-43** — Chọn cổng COM máy thông điện ngay trên Trang chủ (✅ Xong) → [chi tiết](./backlog/US-43-chon-cong-com-may-thong-dien-tai-tram/README.md)
- **US-44** — Xoá mã tem lỗi in khỏi log thông điện trên web-admin (🟡 Một phần) → [chi tiết](./backlog/US-44-xoa-ma-tem-loi-in-khoi-log-thong-dien/README.md)
- **US-45** — Trang "In lại tem QR" cho Tổ trưởng, tem đã dán bị mất chữ (✅ Xong) → [chi tiết](./backlog/US-45-in-lai-tem-qr-da-xac-nhan/README.md)
- **US-46** — QC xác nhận sợi đầu tiên tại Thông điện 1, giữ làm hàng mẫu (🟡 Một phần) → [chi tiết](./backlog/US-46-qc-xac-nhan-soi-dau-tien/README.md)

## 3.5 Nhóm chức năng: Khôi phục trạng thái & chống mất dữ liệu

- **US-15** — Khôi phục trạng thái phiên khi mở lại (⬜ Chưa làm) → [chi tiết](./backlog/US-15-khoi-phuc-trang-thai-phien-lam-viec/README.md)
- **US-16** — Hàng đợi cục bộ chống mất lượt scan (⬜ Chưa làm) → [chi tiết](./backlog/US-16-hang-doi-cuc-bo-chong-mat-scan/README.md)
- **US-17** — Hiển thị trạng thái đồng bộ trên UI (⬜ Chưa làm) → [chi tiết](./backlog/US-17-hien-thi-trang-thai-dong-bo/README.md)

## 3.6 Nhóm chức năng: Scan NG & Quy trình Rework

- **US-18** — Scan xác nhận sản phẩm NG (🟡 Một phần) → [chi tiết](./backlog/US-18-scan-xac-nhan-san-pham-ng/README.md)
- **US-19** — Quy trình Rework (✅ Xong) → [chi tiết](./backlog/US-19-quy-trinh-rework/README.md)
- **US-20** — Báo cáo tỷ lệ lỗi & nguyên nhân (⬜ Chưa làm) → [chi tiết](./backlog/US-20-bao-cao-ty-le-loi-nguyen-nhan/README.md)

## 3.7 Nhóm chức năng: Báo cáo & quản trị

- **US-21** — Báo cáo theo Lot (tra cứu vòng đời sản xuất của 1 Lot) (🟡 Một phần) → [chi tiết](./backlog/US-21-bao-cao-theo-lot/README.md)
- **US-21a** — "Tổng số lượng Lot" — nhập tay, không phải SUM (✅ Xong) → [chi tiết](./backlog/US-21a-tong-so-luong-lot-nhap-tay/README.md)
- **US-22** — Quản lý người dùng & phân quyền (✅ Xong) → [chi tiết](./backlog/US-22-quan-ly-nguoi-dung-phan-quyen/README.md)
- **US-23** — Xuất báo cáo Excel (🟡 Một phần) → [chi tiết](./backlog/US-23-xuat-bao-cao-excel/README.md)

## 3.8 Nhóm chức năng: Đóng thùng

*(Bổ sung 20/08/2026 — do agent `ba` viết theo yêu cầu tích hợp lại nghiệp vụ từ app WinForms cũ `PrintLabel` (DB `line_andon_history1`) vào kiến trúc MES hiện tại. Xem SRS mục 1.2/8.1 (đảo ngược quyết định trước đó), FR-24/FR-25/FR-26, mục 6 quy tắc 16, mục 7 AC-29→AC-32, mục 8.2 (5 điểm mở mới). Phạm vi 3 story được chia tách vì đây là 3 mối quan tâm độc lập (danh mục cấu hình / luồng scan vận hành / báo cáo giám sát), có thể triển khai và kiểm thử riêng lẻ.)*

- **US-24** — Cấu hình Quy cách đóng gói theo Model (Đóng thùng) (✅ Xong) → [chi tiết](./backlog/US-24-cau-hinh-quy-cach-dong-goi-theo-model/README.md)
- **US-25** — Quét tem đóng thùng — đếm số lượng, tự động in tem thùng (🟡 Một phần) → [chi tiết](./backlog/US-25-quet-tem-dong-thung/README.md)
- **US-26** — Theo dõi tiến độ đóng thùng ở mức quản lý (⬜ Chưa làm) → [chi tiết](./backlog/US-26-theo-doi-tien-do-dong-thung/README.md)
- **US-28** — Barcode/QR trên tem đóng thùng (🟡 Một phần — chưa in thử trên máy in tem thật) → [chi tiết](./backlog/US-28-barcode-qr-tren-tem-dong-thung/README.md)
- **US-38** — Thiết kế mẫu tem đóng thùng trong phần mềm + in trực tiếp (🟡 Một phần) → [chi tiết](./backlog/US-38-thiet-ke-tem-dong-thung-tren-phan-mem/README.md)
- **US-41** — In lại tem thùng vừa đóng khi trạm không còn kế hoạch Running (✅ Xong) → [chi tiết](./backlog/US-41-in-lai-tem-thung-khi-khong-con-ke-hoach-running/README.md)
- **US-42** — Trang "In lại tem thùng" ở màn hình chính: nhập Model + Lot + Số thùng rồi in lại (✅ Xong) → [chi tiết](./backlog/US-42-man-hinh-in-lai-tem-thung-cho-to-truong/README.md)
- **US-47** — Chặn quét tem sai Model (mọi công đoạn, gồm Đóng thùng) (🟡 Một phần) → [chi tiết](./backlog/US-47-chan-quet-tem-sai-model/README.md)

---

## THỨ TỰ TRIỂN KHAI ĐỀ XUẤT

**Giai đoạn 1 — Dữ liệu nền tảng (danh mục & cấu hình)**
1. US-01 (Line)
2. US-01a (Khung giờ nghỉ theo Line) — cần US-01 xong trước; là điều kiện tiên quyết cho US-09 AC5/AC6
3. US-02 (Công đoạn master)
4. US-04 (Trạm làm việc) — cần Line + Công đoạn xong trước
5. US-04a (API Key theo trạm) — cần US-04 xong trước; là điều kiện tiên quyết bắt buộc cho US-07/US-08 (`Station.Wpf` không xác thực được nếu thiếu story này)
6. US-05 (Kế hoạch sản xuất — màn hình Cài đặt kế hoạch)
7. US-03 (Cấu hình trình tự công đoạn cho Line) — thực ra chỉ cần US-01/US-02 xong trước (không phụ thuộc US-05 nữa, xem sửa 17/08/2026), đặt sau US-05 trong danh sách này chỉ vì lý do lịch sử triển khai
8. US-05a (Vòng đời trạng thái kế hoạch theo từng công đoạn) — cần US-03 xong trước (cần biết công đoạn nào thuộc trình tự của Line để suy ra các cặp (Kế hoạch, Công đoạn) cần theo dõi)
9. US-05b (Chọn & áp dụng kế hoạch — màn hình Chọn kế hoạch) — cần US-05a xong trước
10. US-06 (Tính sản lượng chuẩn theo giờ)
11. US-22 (Quản lý người dùng & phân quyền)

*Lý do*: Đây là toàn bộ dữ liệu master mà mọi luồng nghiệp vụ phía sau (scan, Arduino, rework, báo cáo) đều phụ thuộc trực tiếp. US-01a và US-04a được chèn ngay sau story gốc của chúng (US-01/US-04) vì đây là 2 khoảng trống phát sinh sau khi US-01/US-04 đã code xong (FR-01/FR-09a bổ sung sau; ADR-005 chốt sau) — bắt buộc phải xong trước khi bước vào Giai đoạn 2, nếu không US-07/US-08/US-09 sẽ bị chặn giữa chừng. US-05a/US-05b tương tự được chèn ngay sau US-05/US-03 vì đây là khoảng trống phát sinh sau khi US-05 gốc đã lập (FR-05a bổ sung sau khi phân tích UI 13/08/2026) — US-07 (`Station.Wpf` lấy "kế hoạch active của trạm") cần US-05a đã có khái niệm `Running` theo (Line, Công đoạn) mới hoạt động đúng. Phân quyền (US-22) đặt sớm trong giai đoạn này vì US-11 (đổi công tắc máy thông điện), US-12 (Hủy kết quả đang chờ) và US-19 (mở khóa rework) đều cần cơ chế đăng nhập/phân quyền Tổ trưởng để hoạt động đúng ngay từ khi build luồng lõi.

**Giai đoạn 2 — Luồng scan lõi (happy path)**
12. US-07 (Scan tem tại trạm)
13. US-08 (Kiểm tra hợp lệ khi scan — chống trùng tem, công đoạn liền trước)
14. US-09 (Hiển thị số lượng & chỉ số +/-)
15. US-10 (Lưu & tra cứu lịch sử scan)
16. US-15 (Khôi phục trạng thái phiên khi mở lại bình thường)

*Lý do*: Đây là lõi nghiệp vụ trung tâm của toàn hệ thống (scan → kiểm tra → cập nhật số liệu → lưu lịch sử). Cần hoàn thiện và ổn định trước khi thêm các nhánh phức tạp hơn (Arduino, offline, NG) vì các nhánh đó đều là biến thể/mở rộng của luồng scan cơ bản này.

**Giai đoạn 3 — Chống mất dữ liệu (offline/crash)**
17. US-16 (Hàng đợi cục bộ chống mất lượt scan)
18. US-17 (Hiển thị trạng thái đồng bộ trên UI)

*Lý do*: Đây là lớp bọc thêm quanh luồng scan lõi (ghi trước vào local queue, retry, idempotency) — cần scan lõi hoạt động ổn định trước, sau đó mới bọc thêm cơ chế an toàn dữ liệu này vì nó thay đổi cách trạm gửi/nhận kết quả scan.

**Giai đoạn 4 — Nhánh phụ: Scan NG & Rework**
19. US-18 (Scan xác nhận sản phẩm NG)
20. US-19 (Quy trình Rework — mở khóa & scan lại)
21. US-20 (Báo cáo tỷ lệ lỗi & nguyên nhân)

*Lý do*: NG là nhánh rẽ có điều kiện của luồng scan (không phải mọi lượt scan đều NG), và có ràng buộc dữ liệu phức tạp hơn (nhiều bản ghi tại cùng công đoạn, thay đổi ràng buộc unique) nên làm sau khi luồng OK cơ bản đã vững. Báo cáo tỷ lệ lỗi (US-20) đặt cuối nhóm này vì cần có dữ liệu NG/OK thực tế để thống kê.

**Giai đoạn 5 — Nhánh phụ: Máy thông điện ESP32** *(viết lại 12/10/2026)*
22. US-11 (Trạm có máy thông điện & công tắc chế độ/Bypass)
23. US-14 (Kết nối COM, heartbeat, đồng bộ lại)
24. ~~US-13 (Timeout xác định kết quả kiểm tra)~~ — ⛔ Hủy, thay bằng heartbeat ở US-14
25. US-12 (Luồng thông điện trước → quét QR sau: BIND/SAVED, Hủy kết quả)

*Lý do*: Máy thông điện là nhánh phụ thuộc phần cứng đặc thù, chỉ áp dụng cho trạm Thông điện. Đặt sau NG/Rework vì dây NG dùng lại Chế độ Scan NG + Mở khóa rework (US-18/US-19, Giai đoạn 4) và tem bị từ chối dùng lại banner Lưu/Thoát của US-27; Hủy kết quả và công tắc chế độ dùng permission động của US-22. Nên làm US-11/US-14 (cờ/công tắc, kết nối, heartbeat) trước US-12 (state machine BIND/SAVED) vì đây là điều kiện kỹ thuật cần có trước khi build luồng nghiệp vụ. Trạm có máy thông điện là ngoại lệ không dùng hàng đợi offline của US-16.

**Giai đoạn 6 — Báo cáo tổng hợp & xuất Excel**
26. US-21 (Báo cáo tổng hợp theo Line)
27. US-23 (Xuất báo cáo Excel)

*Lý do*: Báo cáo phụ thuộc vào dữ liệu đã tích lũy đầy đủ từ tất cả các luồng trước (scan OK, chỉ số +/-, trạng thái đồng bộ, dữ liệu NG). Xuất Excel (US-23) làm cuối cùng vì còn phụ thuộc thêm vào việc xác nhận nội dung/mẫu báo cáo cụ thể (điểm mở #4 mục 8.2 — cần hỏi lại stakeholder trước khi code phần này).

**Giai đoạn 7 — Đóng thùng** *(bổ sung 20/08/2026)*
28. US-24 (Cấu hình Quy cách đóng gói theo Model)
29. US-25 (Quét tem đóng thùng — đếm số lượng, tự động in tem thùng) — cần US-24 xong trước (AC11 chặn scan khi chưa có cấu hình)
30. US-26 (Theo dõi tiến độ đóng thùng ở mức quản lý) — cần US-25 xong trước (cần dữ liệu đóng thùng thực tế để tổng hợp), tái dùng `Lot.TotalQuantity` từ US-21a (Giai đoạn 6)

*Lý do*: "Đóng thùng" tái sử dụng gần như toàn bộ nền tảng đã có (danh mục Line/Công đoạn Giai đoạn 1, engine chống trùng + kiểm tra trình tự FR-08 của Giai đoạn 2, cơ chế re-auth Supervisor của US-18 Giai đoạn 4, `Lot.TotalQuantity` của US-21a Giai đoạn 6) nên đặt sau cùng, không chặn các luồng lõi khác. US-24 (danh mục) phải xong trước US-25 (vận hành) vì AC11 chặn cứng khi Model chưa có cấu hình; US-26 (báo cáo) đặt cuối vì cần dữ liệu đóng thùng thực tế mới có gì để tổng hợp.

**Giai đoạn 8 — In tem QR tại trạm Thông điện** *(bổ sung 05/11/2026)*
31. US-30 (Ghi nhớ takt time theo Model) — độc lập, làm trước hoặc song song
32. US-29 (In tem QR tại trạm thông điện sau khi OK) — cần US-11/US-12/US-14 (state machine máy), US-05b (chọn kế hoạch để thêm chọn template), US-28 (cơ chế in Excel/LibreOffice + QRCoder)

33. US-31 (Thiết kế bố cục tem QR thông điện + in trực tiếp) — cần US-29; bổ sung 05/11/2026 sau khi in thử tem SELIM
34. US-32 (Revision bắt buộc, hiển thị Andon, in nối sau Model trên tem QR) — cần US-05/US-05b, US-29, US-31; bổ sung 05/12/2026, thay US-05 AC2
35. US-34 (NG + chi tiết pin + log thông điện) — cần firmware mới theo `spec-firmware-app-link.md`; phần App làm trước được, chạy với firmware cũ theo AC7
36. US-35 (Xác nhận mẫu chuẩn) — cần US-34 (bảng mẫu chuẩn, `#GOLDEN`)
37. US-33 (Trạm Thông điện lần 2) — cần US-34 (REJECTED, NG không dùng Scan NG); song song được với US-35
38. US-36 (Xuất log gửi khách) — cần US-33 + US-34
39. US-37 (Khoá máy khi NG, quét tem NG TĐ2) — cần US-33 + US-34 + US-36; App làm trước, firmware nạp sau theo `YC-firmware-khoa-may-khi-NG.md`
40. US-38 (Thiết kế mẫu tem đóng thùng + in trực tiếp) — cần US-24/US-25/US-28 + US-31 (dùng lại cơ chế in trực tiếp, chọn khổ driver, canh lệch); bổ sung 12/12/2026
41. US-39 (Người vận hành theo công đoạn) — cần US-05/US-05a/US-05b + US-03; đụng Scan snapshot (US-10), Andon, log thông điện (US-34), tem đóng thùng (US-28/US-38); cần backup DB + migration copy dữ liệu; bổ sung 14/12/2026
42. US-40 (Lọc, sắp xếp, tìm kiếm danh sách kế hoạch) — cần US-05/US-05a/US-05b + US-39 (`stageId` ở `GET production-plans`); không đổi schema DB; bổ sung 14/12/2026
43. US-41 (In lại tem thùng khi không còn kế hoạch Running) — cần US-25/US-28/US-38; sửa nhỏ server `GetState` + Station.Wpf; không đổi schema DB; làm TRƯỚC US-42; bổ sung 15/12/2026
44. US-42 (Màn hình In lại tem thùng cho Tổ trưởng) — cần US-41 + US-25/US-28/US-38 + ADR-004/ADR-005/ADR-006; permission `PackingLabel.Reprint` + bảng log (có migration); bổ sung 15/12/2026
45. US-43 (Chọn cổng COM máy thông điện ngay trên Trang chủ) — cần US-11/US-14/US-35; chỉ sửa Station.Tester + Station.Wpf, không đổi server/DB; bổ sung 15/12/2026
46. US-44 (Xoá mã tem lỗi in khỏi log thông điện) — cần US-29/US-33/US-34/US-36/US-38..42 + ADR-004; permission `TesterLog.Delete` + bảng lưu trữ (có migration); sửa API + web-admin, Station.Wpf không đổi UI; bổ sung 21/12/2026
47. US-45 (In lại tem QR đã xác nhận) — cần US-29/US-31/US-32/US-44; sửa API + Station.Wpf, không migration; bổ sung 23/12/2026
48. US-46 (QC xác nhận sợi đầu tiên) — cần US-29/US-34/US-35/US-36/US-44/US-45 + ADR-004/ADR-005; sửa API + web-admin + Station.Tester + Station.Wpf, có migration; bổ sung 24/12/2026
49. US-47 (Chặn quét tem sai Model) — cần US-08/US-25/US-27/US-29; chỉ sửa API, không migration; bổ sung 26/12/2026

*Lý do*: US-29 sửa trực tiếp state machine của US-12 và dùng lại cơ chế in tem đã có của đóng thùng (US-28), nên đặt sau cả 2 nhóm. US-30 nhỏ, không phụ thuộc gì ngoài US-05.

---

## GHI CHÚ CHUNG VỀ CÁC ĐIỂM CÒN MỞ (mục 8.2 SRS)

9 điểm sau đây được gắn cờ cảnh báo tại từng story liên quan ở trên (điểm gạch ngang đã chốt 20/08/2026, xem chi tiết quyết định ngay sau mỗi điểm) — dev cần hỏi lại đúng các điểm CÒN MỞ trước khi triển khai phần liên quan, dù không chặn việc code phần khung/logic chung:

1. **Số lượng Line & danh sách công đoạn cụ thể từng Line** — ảnh hưởng US-01, US-03 (khi cấu hình dữ liệu thật, không ảnh hưởng thiết kế chức năng).
2. **Danh sách công đoạn cụ thể dùng máy thông điện** (hiện chỉ Thông điện) — ảnh hưởng US-02 (gắn cờ), US-04, US-11, US-12 (phạm vi trạm cần triển khai luồng máy thông điện).
3. **Model máy scan có đồng nhất Zebra DS2208 hay không** — ảnh hưởng US-04, US-07 (thiết kế giao tiếp HID có áp dụng chung cho mọi trạm hay cần xử lý riêng cho model khác).
4. **Nội dung cụ thể báo cáo Excel (cột dữ liệu, cách nhóm/tổng hợp)** — ảnh hưởng trực tiếp US-23, cần xác nhận trước khi thiết kế mẫu xuất file.
5. ~~Model trong cấu hình đóng gói (US-24/FR-24) khớp bằng so chuỗi tuyệt đối với `ProductionPlan.Model`~~ — **Đã chốt 20/08/2026: không phân biệt hoa/thường + tự trim + autocomplete**, chỉ áp dụng riêng bước tra cứu cấu hình đóng gói, giữ nguyên free-text (không tách danh mục Model riêng), không đổi cách dùng Model ở nơi khác trong hệ thống.
6. ~~Sau khi Supervisor xác nhận tem trùng tại "Đóng thùng" (US-25/AC8)~~ — **Đã chốt 20/08/2026: KHÔNG cộng thêm số lượng**, chỉ audit (xác nhận đã biết tình huống).
7. ~~Máy in gặp lỗi đúng lúc đủ số lượng để in tem thùng (US-25/AC4)~~ — **Đã chốt 20/08/2026: không chặn** đóng thùng kế tiếp, luôn có nút In lại thủ công (chỉ chặn khi chính lệnh gọi in thất bại, không phát hiện được lỗi vật lý sau khi đã gửi lệnh in).
8. ~~Cấu hình Quy cách đóng gói (US-24) thay đổi khi đang đóng dở 1 thùng~~ — **Đã chốt 20/08/2026: không hồi tố**, thùng đang dở giữ nguyên số lượng mục tiêu đã snapshot lúc mở thùng, quy cách mới chỉ áp dụng cho thùng mở sau.
9. ~~Có cần 1 trạng thái riêng đánh dấu "đã đóng thùng xong toàn bộ Lot"~~ — **Đã chốt 20/08/2026: không cần**, chỉ hiển thị % hoàn thành/nhãn Đủ-Chưa đủ dùng lại từ US-21/US-21a.
10. **Máy thông điện — để sau (12/10/2026)**: kiểm tra số pin (`PINS`) từ `HELLO` so với Model đang chạy và chặn quét khi sai máy/firmware — hiện chỉ đọc để hiển thị/ghi log (US-14). Các điểm phụ của US-11 (lý do gợi ý + tự gõ, không đổi công tắc khi đang có kết quả chờ, mặc định BẬT, chặn quét khi không đọc được công tắc) đã chốt 12/10/2026.
