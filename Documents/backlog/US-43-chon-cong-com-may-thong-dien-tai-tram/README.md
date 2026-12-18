# US-43: Chọn cổng COM máy thông điện ngay trên Trang chủ (đổi máy không phải sửa file)

**Là** Tổ trưởng tại trạm Thông điện
**Tôi muốn** cắm sẵn nhiều máy thông điện (vd máy ESP32 64 pin + bộ chuyển đổi Arduino của máy thương mại 256 pin) vào máy tính trạm và chọn máy nào đang dùng ngay trên ứng dụng
**Để** khi đổi model phải đổi máy thông điện thì không phải sửa tay `appsettings.json` và khởi động lại ứng dụng

**Bối cảnh (15/12/2026):** model > 64 pin dùng máy thông điện thương mại qua bộ chuyển đổi Arduino (`spec-firmware-arduino-tin-hieu-led-ok.md`), cùng giao thức serial với máy ESP32. Mỗi board USB-Serial nhận 1 số COM khác nhau; App chỉ mở đúng `Tester.PortName` trong `appsettings.json`, nên mỗi lần đổi máy phải sửa file. Người giao việc chốt: cắm sẵn cả 2 board, chọn cổng COM trên ứng dụng, đặt ở `MainWindow`, không đặt ở Andon. Cập nhật 15/12/2026: chuyển ra ngay Trang chủ (dải TRẠM/LINE/CÔNG ĐOẠN), không phải vào trang Cấu hình trạm.

## Acceptance Criteria

- **AC1 — Danh sách cổng để chọn**
  - Given trạm có máy thông điện (`UseArduino`), mở Trang chủ của MainWindow (chưa cần đăng nhập để xem)
  - When xem ô "MÁY THÔNG ĐIỆN" cạnh dải TRẠM/LINE/CÔNG ĐOẠN và mở danh sách
  - Then thấy danh sách gồm: các cổng COM đang có trên máy tính + các cổng đã khai trong `Tester.Ports` (kể cả đang không cắm); mỗi dòng hiện số COM, tên đã đặt (nếu có, vd "COM10 — Máy thương mại 256 pin") và đánh dấu "(không thấy)" nếu cổng không có trên máy tính; cổng đang dùng được chọn sẵn; danh sách tự làm mới mỗi lần mở
- **AC2 — Đặt tên cổng trong cấu hình**
  - Given `appsettings.json` có `"Tester": { "Ports": [ { "Port": "COM10", "Name": "Máy thương mại 256 pin" } ] }`
  - Then danh sách hiện tên đó cạnh số COM. Không khai `Ports` thì chỉ hiện số COM (tương thích cấu hình cũ)
- **AC3 — Áp dụng ngay, không khởi động lại**
  - Given trạm không giữ kết quả nào của máy (xem AC4)
  - When chọn cổng khác, bấm "Áp dụng" và đăng nhập Tổ trưởng (nếu chưa có phiên)
  - Then App đóng cổng cũ, mở cổng mới ngay (cùng cơ chế tắt/bật công tắc máy thông điện), xóa thông tin máy cũ (FW/PINS/GM/BOOT) để không hiển thị nhầm, chờ HELLO + PONG của máy mới; KHÔNG hiện hộp thoại khởi động lại
  - And nếu công tắc máy đang TẮT (Bypass) hoặc trạm không có máy thông điện thì chỉ ghi nhận cổng, dùng khi bật lại
- **AC4 — Chặn đổi khi đang giữ kết quả**
  - Given App đang giữ kết quả của máy (chờ in/quét tem, đang BIND/lưu/hủy, chờ quét tem NG) hoặc đang gửi lệnh chờ phản hồi
  - When bấm "Áp dụng"
  - Then không đổi, hiện lý do "Trạm đang xử lý kết quả thông điện — quét tem hoặc hủy kết quả trước khi đổi máy"
- **AC5 — Nhớ cổng đã chọn**
  - When áp dụng thành công
  - Then ghi `Tester.PortName` xuống `appsettings.json` (và `appsettings.local.json` nếu file này đang đè `Tester.PortName`), giữ nguyên mọi key khác; mở lại App vẫn dùng cổng đã chọn
- **AC6 — Andon hiện máy đang dùng (chỉ hiển thị)**
  - Then dòng thông tin máy trên Andon thêm cổng + tên: "Máy: KẾT NỐI · COM10 (Máy thương mại 256 pin) · FW … · GM … · 256 pin"; mất kết nối: "Máy: MẤT KẾT NỐI · COM10 (…)". Andon KHÔNG có nút chọn cổng
- **AC7 — An toàn khi chọn nhầm**
  - Chọn nhầm cổng của máy không dùng: App không nhận được kết quả (máy kia không được PING nên không gửi RESULT); đổi sang máy có GM khác thì US-35 tự yêu cầu Tổ trưởng xác nhận mẫu chuẩn trước khi cho quét. Story này không thêm kiểm tra nào khác

**Ngoài phạm vi:** nút "Kiểm tra" gửi `#HELLO?` thử từng cổng trước khi chọn; tự dò cổng theo HELLO; mã máy (`ID=`) trong HELLO; ghi event đổi cổng lên server (chỉ ghi log file cục bộ).

**Phụ thuộc:** US-11 (công tắc máy thông điện), US-14 (kết nối COM, cấu hình cục bộ), US-35 (xác nhận mẫu chuẩn), ADR-005/ADR-006 (MainWindow cần Tổ trưởng đăng nhập)

**Quyết định đã chốt (người giao việc, 15/12/2026):**
1. Chọn theo số COM (không nhận máy theo FW/PINS, không sửa firmware).
2. Ô chọn đặt ở MainWindow — ngay Trang chủ (cập nhật 15/12/2026, trước đó ở trang Cấu hình trạm), không đặt ở Andon. Áp dụng cần đăng nhập Tổ trưởng như các tile khác.
3. Đổi cổng có hiệu lực ngay, không khởi động lại App; chặn khi đang giữ kết quả.

---

## Trạng thái triển khai
- **Trạng thái:** ✅ Xong
- **Cập nhật:** 2026-12-18

## Lịch sử triển khai

#### 2026-12-15 (dev, chọn cổng COM ở trang Cấu hình trạm, đổi ngay không khởi động lại)
- **Station.Tester:** `TesterOptions` thêm `Ports` (danh sách `{ Port, Name }`) + `FindPortLabel`; `Serial/TesterPortCatalog` gộp cổng Windows đang thấy + cổng đã đặt tên + cổng đang dùng, sắp theo số COM, đánh dấu "(không thấy)"; `TesterStationController` thêm `PortName`, `PortLabel`, `CanChangePort` (chỉ khi Stopped/Disconnected/Ready và không giữ kết quả, không lệnh chờ, không NG chờ tem, không đang quét), `ChangePort` (đang chạy thì Stop → đổi `PortName` → xóa FW/PINS/GM/BOOT → Start; công tắc TẮT thì chỉ ghi nhận).
- **Station.Wpf:** trang "Cấu hình trạm" thêm mục "Máy thông điện" (cổng đang dùng, combobox chọn cổng + nút Làm mới, nút "Áp dụng máy thông điện" độc lập với nút Lưu, không hiện hộp thoại khởi động lại); áp dụng xong ghi `Tester.PortName` vào `appsettings.json` và `appsettings.local.json` nếu file này đang đè key đó. Andon hiện cổng + tên trong dòng thông tin máy ("Máy: KẾT NỐI · COM10 (…) · FW … · GM … · 256 pin"). `appsettings.json` thêm `Tester.Ports: []` mẫu.
- **Test:** thêm `TesterPortChangeTests` (8 test: đổi khi Ready, máy mới HELLO BOOT khác không báo reset, chặn khi WaitScan, chặn khi mất kết nối còn giữ kết quả, công tắc tắt chỉ ghi nhận, cùng cổng/rỗng, tên cổng, danh sách cổng). Station.Tester.Tests 361/361 pass, Application.Tests 703/703 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi, 0 cảnh báo.
- **Còn thiếu / lý do giữ 🟡:** chưa test tay trên trạm với 2 board cắm cùng lúc (ESP32 + Arduino); ngoài phạm vi: nút "Kiểm tra" HELLO từng cổng, ghi event đổi cổng lên server (chỉ ghi log file cục bộ).

#### 2026-12-15 (dev, chuyển ô chọn cổng ra Trang chủ theo yêu cầu người giao việc)
- **Station.Wpf:** bỏ mục "Máy thông điện" khỏi trang Cấu hình trạm (`StationConfigViewModel`/`StationConfigPage` về như cũ); thêm `ViewModels/TesterPortPickerViewModel` (danh sách cổng, cổng đang dùng, kiểm tra trước khi áp dụng, đổi cổng + ghi `Tester.PortName` vào `appsettings.json`/`appsettings.local.json`); Trang chủ (`HomePage`) thêm ô "MÁY THÔNG ĐIỆN · đang dùng …" + combobox (tự làm mới khi mở) + nút "Áp dụng" (chỉ sáng khi chọn cổng khác) giữa dải TRẠM/LINE/CÔNG ĐOẠN và nút 🔧, chỉ hiện ở trạm có máy thông điện; bấm Áp dụng: báo ngay nếu đang giữ kết quả, còn lại hỏi đăng nhập Tổ trưởng (`RequireAuth`) rồi đổi.
- **Test:** Station.Tester.Tests 361/361 pass (logic đổi cổng không đổi).
- **Build:** `dotnet build src/ProductionMES.Station.Wpf` 0 lỗi (build cả solution bị khóa file do API đang chạy, không liên quan thay đổi).
- **Còn thiếu / lý do giữ 🟡:** chưa test tay trên trạm với 2 board cắm cùng lúc.

#### 2026-12-18 (dev, chốt Xong)
- **Test:** người giao việc xác nhận đã test OK 18/12/2026; Station.Tester.Tests 361/361, Application.Tests 703/703 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi.
