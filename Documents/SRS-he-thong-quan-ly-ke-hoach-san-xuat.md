# TÀI LIỆU ĐẶC TẢ YÊU CẦU PHẦN MỀM (SRS)
## Hệ thống Quản lý Kế hoạch Sản xuất (Production MES)

**Phiên bản:** 1.0
**Ngày:** 11/08/2026
**Trạng thái:** Dự thảo — chờ khách hàng xác nhận trước khi triển khai phát triển

---

## 1. GIỚI THIỆU

### 1.1 Mục đích
Tài liệu này đặc tả đầy đủ yêu cầu chức năng và phi chức năng của hệ thống quản lý kế hoạch sản xuất, làm cơ sở để:
- Đội phát triển thiết kế và xây dựng phần mềm.
- Khách hàng xác nhận đúng những gì sẽ được xây dựng trước khi vào giai đoạn code.
- Làm căn cứ nghiệm thu (acceptance criteria) khi bàn giao sản phẩm.

### 1.2 Phạm vi
Hệ thống quản lý việc theo dõi sản xuất tại các công đoạn (lắp ráp, thông điện, ngoại quan, đóng thùng…) trên nhiều Line sản xuất, thông qua việc scan tem sản phẩm tại từng trạm, đối chiếu với kế hoạch sản xuất (takt time, sản lượng mục tiêu), và giao tiếp với thiết bị Arduino qua cổng COM tại một số trạm.

Phạm vi **bao gồm**:
- Web API trung tâm + cơ sở dữ liệu MySQL.
- Ứng dụng WPF tại từng trạm làm việc.
- Giao tiếp Serial (COM port) với Arduino.
- **Công đoạn Đóng thùng** (FR-24/FR-25/FR-26, cập nhật 20/08/2026 — xem mục 8.1): quét tem đóng gói theo quy cách, tự động in tem dán thùng, theo dõi tiến độ — là 1 công đoạn bình thường trong danh mục/trình tự công đoạn, không phải module/ứng dụng tách biệt.

Phạm vi **không bao gồm** (trừ khi có yêu cầu bổ sung riêng):
- Tích hợp ERP/MES cấp cao hơn của nhà máy.
- Ứng dụng di động cho quản lý xem báo cáo từ xa.
- Cấu hình logic bên trong firmware Arduino (chỉ quy định giao thức lệnh gửi/nhận).

### 1.3 Định nghĩa & thuật ngữ

| Thuật ngữ | Giải thích |
|---|---|
| Line / Dây chuyền | Một chuyền sản xuất vật lý, gồm nhiều trạm nối tiếp nhau |
| Công đoạn | Một bước xử lý trên sản phẩm (lắp ráp, thông điện, ngoại quan, đóng thùng…), dùng chung danh mục cho mọi Line |
| Trạm làm việc | Vị trí vật lý (PC + màn hình + máy scan, có thể kèm Arduino) thực hiện 1 công đoạn của 1 Line cụ thể |
| Tem | Mã định danh duy nhất dán trên từng sản phẩm, được scan tại mỗi công đoạn |
| Takt time | Thời gian tiêu chuẩn (giây) để hoàn thành 1 sản phẩm tại 1 công đoạn, dùng làm cơ sở tính sản lượng/giờ |
| Kế hoạch sản xuất | Kế hoạch cho 1 lô/ca sản xuất trên 1 Line cụ thể, gồm sản phẩm, số lượng mục tiêu, takt time |
| Chỉ số âm/dương | Chênh lệch giữa sản lượng thực tế lũy kế và sản lượng kế hoạch lũy kế tại một thời điểm |
| Khung giờ nghỉ | Khoảng thời gian (giờ bắt đầu–giờ kết thúc) không sản xuất, cấu hình theo từng Line (vd nghỉ trưa 12:00–13:00, nghỉ giữa giờ) — dùng để tính đúng sản lượng kế hoạch lũy kế (xem FR-01, FR-09a) |
| Thùng (Box) | 1 đơn vị đóng gói tại công đoạn Đóng thùng, chứa 1 số lượng sản phẩm cố định theo Quy cách đóng gói của Model, đánh số thứ tự tăng dần (BoxNo) theo từng kế hoạch sản xuất (xem FR-25) |
| Quy cách đóng gói | Số lượng sản phẩm tối đa chứa trong 1 thùng, cấu hình theo từng Model (FR-24) — khi số lượng quét đủ, hệ thống tự in tem thùng và chuyển sang thùng kế tiếp |

### 1.4 Tài liệu tham chiếu
Tài liệu thiết kế kiến trúc hệ thống (kèm sơ đồ, schema CSDL, các interface chính) đã được thống nhất trong quá trình trao đổi trước SRS này — dùng làm tài liệu kỹ thuật đi kèm, không lặp lại chi tiết trong SRS.

---

## 2. MÔ TẢ TỔNG QUAN

### 2.1 Bối cảnh hệ thống
Một server trung tâm (Web API + MySQL) phục vụ toàn bộ nhà máy, gồm nhiều Line, mỗi Line có nhiều trạm làm việc. WPF tại mỗi trạm là client, giao tiếp với server qua REST API và SignalR (real-time), một số trạm giao tiếp thêm với Arduino qua cổng COM.

### 2.2 Đối tượng người dùng

| Nhóm người dùng | Vai trò |
|---|---|
| Công nhân vận hành trạm | Scan tem, xem số lượng/chỉ số +/- tại trạm mình phụ trách |
| Tổ trưởng / Quản lý chuyền | Cấu hình kế hoạch sản xuất, công đoạn, trình tự cho Line phụ trách; xem báo cáo, lịch sử |
| Quản trị hệ thống (Admin) | Quản lý danh mục Line, công đoạn, người dùng, cấu hình thiết bị (COM port, Arduino) |
| Ban quản lý / Văn phòng | Xem báo cáo tổng hợp tất cả các Line theo thời gian thực |

### 2.3 Giả định & ràng buộc
- Mỗi sản phẩm có duy nhất 1 tem, tem không được dán lại/tái sử dụng cho sản phẩm khác trong cùng đợt sản xuất.
- Mạng LAN nội bộ nhà máy đã sẵn sàng, ổn định, kết nối được tất cả các trạm về server trung tâm.
- Máy scan tem tại các trạm sử dụng model **Zebra DS2208** — đã xác nhận hỗ trợ chế độ non-keyboard ("IBM Hand-Held USB" / "USB HID POS", ngoài chế độ mặc định "USB Keyboard HID"), cấu hình bằng cách quét mã vạch thiết lập tương ứng trong Quick Start Guide của Zebra. Thiết kế dùng HID library (mục 5.1) khả thi với model này.
- Thiết bị Arduino tại các trạm cần Arduino đã có, hoặc được cung cấp giao thức lệnh (protocol) rõ ràng trước khi phát triển mục 3.4.

---

## 3. YÊU CẦU CHỨC NĂNG

### 3.1 Nhóm chức năng: Quản lý danh mục Line & Công đoạn

**FR-01 — Quản lý danh mục Line**
- Thêm/sửa/vô hiệu hóa Line sản xuất.
- Mỗi Line có tên, mô tả, trạng thái hoạt động.
- Mỗi Line có thể cấu hình **0 hoặc nhiều khung giờ nghỉ** (giờ bắt đầu, giờ kết thúc, ghi chú — vd nghỉ trưa 12:00–13:00, nghỉ giữa giờ 15:00–15:15). Khung giờ nghỉ áp dụng chung cho **mọi kế hoạch sản xuất chạy trên Line đó** (không cấu hình riêng theo từng kế hoạch), dùng làm cơ sở tính sản lượng kế hoạch lũy kế tại FR-09a.

**FR-02 — Quản lý danh mục Công đoạn (master)**
- Thêm/sửa/vô hiệu hóa công đoạn dùng chung cho toàn hệ thống (vd: Lắp ráp, Thông điện, Ngoại quan).
- Công đoạn không gắn cố định với 1 Line — cùng 1 công đoạn có thể được áp dụng ở nhiều Line khác nhau.

**FR-03 — Cấu hình trình tự công đoạn cho từng Line**
- Trình tự công đoạn (Stage nào thuộc Line, theo thứ tự nào) là **cấu hình của Line**, thiết lập 1 lần và dùng chung cho **mọi** kế hoạch sản xuất chạy trên Line đó — **không** cấu hình lại riêng cho từng kế hoạch. Sửa trình tự (thêm/bớt/sắp xếp lại) có hiệu lực **ngay lập tức** cho mọi kế hoạch đang chạy trên Line, không cần deploy lại phần mềm.
- Với mỗi Line, người dùng có quyền (Tổ trưởng/Admin) có thể:
  - Thêm công đoạn từ danh mục master vào trình tự của Line.
  - Bớt (gỡ) công đoạn khỏi trình tự của Line — **chặn hẳn (từ chối)** nếu đang có bất kỳ kế hoạch nào của Line đó ở trạng thái `Running`/`Paused` tại đúng công đoạn sắp gỡ (xem FR-05a); phải Tạm dừng/Đóng kế hoạch tại công đoạn đó trước.
  - Sắp xếp lại **trình tự** các công đoạn (kéo-thả hoặc nhập số thứ tự).
- Hệ thống lưu công đoạn "liền trước" của mỗi công đoạn dựa trên trình tự đã cấu hình **của Line**, dùng cho FR-08.
- **Điều kiện**: không cho lưu nếu trình tự bị trùng số thứ tự hoặc 1 công đoạn xuất hiện quá 1 lần trong trình tự (gây vòng lặp khi suy "liền trước").
- **Mọi kế hoạch sản xuất tạo trên 1 Line đều đi qua đúng và đủ toàn bộ các công đoạn đã cấu hình cho Line đó, theo đúng thứ tự** — không có khái niệm 1 kế hoạch chỉ áp dụng 1 tập con công đoạn của Line.
- **Không hồi tố lịch sử scan**: khi trình tự Line thay đổi lúc đang có kế hoạch chạy dở, các lượt scan **đã ghi nhận trước đó** giữ nguyên bất biến (nhất quán với nguyên tắc snapshot ở FR-10/mục 6 quy tắc 14) — trình tự mới chỉ áp dụng cho việc kiểm tra "công đoạn liền trước" (FR-08) từ thời điểm đổi trở đi.

**FR-04 — Quản lý trạm làm việc**
- Mỗi trạm gắn với đúng 1 Line và 1 công đoạn.
- Đánh dấu trạm có máy thông điện (`UseArduino`). Thông tin cổng COM/baud/timeout của máy **không cấu hình ở server nữa** (từ 12/10/2026) mà đặt ở `appsettings.json` cục bộ tại trạm — xem FR-11, FR-14.

### 3.2 Nhóm chức năng: Kế hoạch sản xuất

**FR-05 — Tạo/cập nhật kế hoạch sản xuất**
- Nhập: Line áp dụng, Khách hàng, Model (thay thế cặp `ProductCode`/`ProductName` cũ — gộp thành 1 cột duy nhất), Lot, Revision (**bắt buộc** từ 05/12/2026 — FR-32; trước đó có thể để trống), số lượng kế hoạch (theo Lot), takt time (giây/sản phẩm), thời gian bắt đầu (ngày + giờ), **người vận hành theo từng công đoạn** (US-39, 14/12/2026): danh sách tên nhân viên phụ trách lô này **tại một công đoạn cụ thể** (có thể nhiều người; không phải người đăng nhập thao tác màn hình cấu hình, vốn đã có audit riêng theo tài khoản). Giá trị này thuộc cặp **(Kế hoạch, Công đoạn)**, không phải thuộc cả kế hoạch. Màn hình Cài đặt kế hoạch tại trạm chỉ đọc/ghi người vận hành của **công đoạn của trạm đó**.
- Khi nhập takt time, hệ thống hiển thị ngay sản lượng chuẩn/giờ tính theo FR-06 để người dùng phát hiện sớm lỗi nhập liệu trước khi lưu.
- **Đơn vị lưu trữ/tính toán khác đơn vị nhập liệu/hiển thị trên UI** (chốt 17/08/2026): `TaktTimeSeconds` và `StartTime` (DateTime đầy đủ ngày+giờ) là đơn vị **lưu trữ và tính toán** ở backend, không phải format bắt buộc trên UI. Trên `Station.Wpf`: Takt time **nhập/hiển thị dạng phút:giây** (`m:ss`, vd "1:30" = 90 giây), hệ thống tự quy đổi sang giây khi gửi API/tính FR-06; Thời gian bắt đầu **nhập/hiển thị đủ Ngày + Giờ:Phút** (24h, `HH:mm`), không chỉ chọn Ngày. Xem chi tiết AC1d/AC1e ở US-05.
- Một cặp **(Line, Công đoạn)** trong một thời điểm chỉ có tối đa 1 kế hoạch ở trạng thái `Running` (xem FR-05a) — tránh nhầm lẫn khi tính sản lượng. **Không** ràng buộc theo cả Line: các công đoạn khác nhau của cùng 1 Line được phép chạy các kế hoạch khác nhau cùng lúc, vì thực tế dây chuyền luôn có WIP (bán thành phẩm tồn) giữa các công đoạn khiến công đoạn sau "đi trễ hơn" công đoạn trước.
- **Khóa tuyệt đối Khách hàng/Model/Lot/Revision khi kế hoạch đã có ít nhất 1 bản ghi scan**: một khi kế hoạch đã phát sinh scan (bất kể kết quả OK/NG/lỗi, bất kể `PlanStatus` của công đoạn đó là `Running`/`Paused`/`Completed`/`Cancelled` — xem FR-05a), hệ thống **không cho sửa Khách hàng/Model/Lot/Revision dưới bất kỳ hình thức nào**, kể cả có xác nhận (Confirm) — khác hẳn với quy tắc áp dụng cho Số lượng/Takt time ở dưới. Nếu nhập sai các trường này sau khi đã có scan, nghiệp vụ đúng là **tạo kế hoạch mới**, không sửa kế hoạch cũ, để không làm sai lệch dữ liệu snapshot đã lưu trong lịch sử scan (FR-10).
- **Số lượng kế hoạch/Takt time vẫn theo quy tắc cũ, không đổi**: khi kế hoạch đã có công đoạn `Running`/`Paused`, sửa Số lượng/Takt time vẫn cho phép nhưng yêu cầu xác nhận (Confirm) trước khi lưu — 2 quy tắc (khóa tuyệt đối Khách hàng/Model/Lot/Revision, và cảnh báo-xác nhận Số lượng/Takt time) là **độc lập nhau**, không dùng chung 1 điều kiện kích hoạt.
- **Người vận hành độc lập theo công đoạn (US-39, 14/12/2026)**: sửa người vận hành ở công đoạn A **không** làm đổi người vận hành của công đoạn B trong cùng kế hoạch (trước đây là 1 trường chung cho cả kế hoạch — lỗi nghiệp vụ đã sửa). Khi cặp đang `Running`/`Paused` và đã có scan, đổi người vận hành cần xác nhận (`Confirm`) tương tự Số lượng/Takt time; các `Scan` đã lưu giữ nguyên tên cũ. Công đoạn chưa khai báo thì để trống, không lấy mặc định từ công đoạn khác. Người vận hành **không** thuộc nhóm bị khóa tuyệt đối.

**FR-05a — Vòng đời trạng thái kế hoạch sản xuất (tạm dừng — chạy lại nhiều lần, đóng độc lập theo từng công đoạn)**
- Phát sinh từ tình huống thực tế: 1 kế hoạch (lot) có thể chạy dở rồi tạm ngưng (đổi Line/trạm sang việc khác), sau đó chạy tiếp lại vào thời điểm khác — cần phân biệt rõ với kế hoạch đã hoàn thành, tránh chạy nhầm lại từ đầu số lượng gốc.
- **Mỗi cặp (Kế hoạch, Công đoạn) có trạng thái riêng độc lập**: `Draft` (chưa từng chạy) → `Running` (đang active) ⇄ `Paused` (tạm dừng, chưa đủ số lượng) → `Completed` (đã đủ số lượng) hoặc `Cancelled` (đóng sớm dù chưa đủ, do quyết định nghiệp vụ) — vì các công đoạn của cùng 1 kế hoạch hoàn thành ở thời điểm khác nhau. Ví dụ: kế hoạch áp dụng cho công đoạn A, B, C — công đoạn A chạy đủ số lượng thì **A tự động đóng `Completed` ngay**, trong khi B, C vẫn tiếp tục `Running`/`Paused` độc lập cho tới khi đủ số lượng riêng của từng công đoạn.
- Tự động chuyển `Completed` khi số lượng đã chạy (tính động) tại đúng công đoạn đó đạt đủ `PlannedQuantity`; **đồng thời** cho phép Tổ trưởng đóng sớm thủ công (`→ Cancelled`) cho 1 công đoạn cụ thể dù chưa đủ số lượng — cả 2 cơ chế cùng tồn tại.
- **"Đã chạy" / "còn lại" luôn tính động** từ lịch sử scan kết quả OK theo cặp (kế hoạch, công đoạn) — không lưu số liệu tĩnh cộng dồn, tránh lệch dữ liệu khi có rework/scan hủy.
- 2 hành động tách riêng khi ngừng chạy 1 công đoạn của kế hoạch: **"Tạm dừng"** (`Running → Paused`, có thể "Áp dụng" lại bất kỳ lúc nào, tiến độ được giữ nguyên vì tính động) và **"Đóng kế hoạch"** (`→ Completed`/`Cancelled`, yêu cầu xác nhận nếu số lượng thực tế còn thấp hơn kế hoạch).
- Màn hình chọn kế hoạch (mục 5.2) hiển thị rõ tiến độ cho từng cặp (Kế hoạch, Công đoạn) đang `Paused` (vd `Đã chạy 400/1000 — còn 600`), mặc định ẩn khỏi danh sách chọn các cặp đã `Completed`/`Cancelled`.
- **Đã chốt phạm vi ràng buộc active**: theo cặp **(Line, Công đoạn)**, không theo cả Line (xem FR-05 đã cập nhật) — công đoạn A của 1 Line có thể đang `Running` kế hoạch mới trong khi công đoạn B, C của cùng Line vẫn `Running`/`Paused` kế hoạch cũ, đúng thực tế dây chuyền có WIP giữa các trạm.
- **Chuyển kế hoạch bằng 1 lần "Áp dụng"** *(bổ sung 14/12/2026, US-05b AC6)*: khi (Line, Công đoạn) đang `Running` kế hoạch khác, bấm "Áp dụng" kế hoạch mới không còn bị chặn bắt phải Tạm dừng trước. Hệ thống hỏi xác nhận (nêu Lot và tiến độ kế hoạch đang chạy), đồng ý thì kế hoạch đang chạy chuyển `Paused` và kế hoạch mới chuyển `Running` **trong cùng 1 lần lưu** (không có lúc 2 kế hoạch cùng chạy hoặc không kế hoạch nào chạy). Chỉ ảnh hưởng đúng (Line, Công đoạn) đó. Mọi điều kiện chặn Áp dụng vẫn giữ (đã `Completed`/`Cancelled`, thiếu Revision, thiếu template tem QR, còn tem chờ dán của kế hoạch khác — FR-29); bị chặn thì kế hoạch cũ vẫn `Running`. Tài khoản phải có **cả** quyền Áp dụng lẫn quyền Tạm dừng (ADR-004), thiếu quyền Tạm dừng thì từ chối (403).

**FR-06 — Tính sản lượng chuẩn theo giờ**
- Hệ thống tự tính: `Sản lượng/giờ = 3600 / Takt time`.
- Hiển thị giá trị này trên màn hình cấu hình kế hoạch và màn hình trạm.

**FR-30 — Ghi nhớ takt time theo Model** *(bổ sung 05/11/2026)*
- Takt time vẫn bắt buộc > 0 khi tạo/sửa kế hoạch. Mỗi lần lưu kế hoạch, hệ thống ghi nhớ (ghi đè) takt time cho **Model** đó (so khớp không phân biệt hoa/thường, tự trim).
- Nhập Model đã có takt time → tự điền, sửa được. Model chưa có → để trống, cảnh báo "Model mới — nhập takt time".
- Không hồi tố: đổi takt time ghi nhớ không đổi kế hoạch đã tạo, không đổi snapshot trong `Scan`.
- Chi tiết AC: `Documents/backlog/US-30-ghi-nho-takt-time-theo-model/README.md`.

### 3.3 Nhóm chức năng: Scan tem & theo dõi sản xuất

**FR-07 — Scan tem tại trạm**
- Người vận hành scan tem sản phẩm; hệ thống ghi nhận thời gian, trạm, công đoạn, Line, kế hoạch tương ứng.
- Sau khi scan hợp lệ, số lượng đã scan tại trạm được cập nhật ngay trên màn hình (real-time).
- Khi scan thành công (kết quả OK), hiển thị **thông báo xác nhận đã lưu** (dạng popup/toast) cho công nhân biết lượt scan đã được ghi nhận, kèm mã tem vừa scan.
  - Thông báo phải **tự động biến mất sau 1–2 giây** (không chặn thao tác), để không làm chậm nhịp scan liên tục trên dây chuyền.
  - Thông báo không được chèn giữa màn hình che số liệu chính (số lượng, chỉ số +/-) — nên hiển thị ở góc màn hình hoặc dạng banner nhỏ.
  - Khi scan lỗi (Trùng tem / Chưa qua công đoạn trước / đang khóa rework / NG chủ động...), thông báo phải có màu sắc và âm thanh khác biệt rõ ràng với thông báo OK.
  - **Sửa lại 25/08/2026 (xem FR-27)**: với lỗi do hệ thống **tự động từ chối** (Trùng tem/Chưa qua công đoạn trước/Đang khóa rework/...), thông báo không còn chỉ "xác nhận đã đọc" đơn thuần — có 2 lựa chọn **"Lưu"** (yêu cầu Tổ trưởng đăng nhập xác nhận mới lưu vào lịch sử) và **"Thoát"**/Esc (đóng ngay, không lưu gì). Riêng lượt Scan NG **chủ động** (người vận hành tự quét ở Chế độ Scan NG, US-18) không thuộc nhóm này — vẫn lưu ngay sau khi xác nhận, không đổi.

**FR-08 — Kiểm tra hợp lệ khi scan (business rule đã chốt)**
Khi nhận 1 lượt scan, hệ thống thực hiện tuần tự:
1. **Kiểm tra trùng tem theo công đoạn — phạm vi toàn hệ thống, không phân biệt Line**: nếu tem đã được scan OK tại **cùng loại công đoạn này** ở bất kỳ Line nào (kể cả Line hiện tại) → từ chối, báo lỗi "Trùng tem tại công đoạn này".
2. **Kiểm tra đã qua công đoạn liền trước hay chưa** (theo trình tự cấu hình **của Line** ở FR-03 — "liền trước" suy ra từ trình tự của đúng Line nơi đang scan), việc tra cứu "đã qua chưa" thì trên toàn hệ thống (không giới hạn theo Line, vì công đoạn trước có thể đã thực hiện ở Line khác) → nếu chưa, từ chối và nêu rõ tên công đoạn còn thiếu.
3. Nếu qua cả 2 bước kiểm tra → ghi nhận lượt scan là hợp lệ (OK).

*(Bổ sung 26/12/2026, US-47)* **Trước bước 1**, kiểm tra đúng Model: tem SELIM (bắt đầu bằng `LQ`) có mã sản phẩm khác Model của kế hoạch đang chạy → từ chối, báo "SAI MODEL". Áp dụng ở mọi công đoạn; tem không bắt đầu bằng `LQ` thì bỏ qua; không kiểm tra Lot.

> **Ví dụ minh họa rule đã thống nhất**: Tem A đã "Lắp ráp" ở Line 1 → không thể "Lắp ráp" lại ở Line 2/3 (kể cả Line 1 lần 2). Nhưng tem A có thể "Thông điện" ở Line 2 hoặc Line 3 bình thường, dù trước đó lắp ráp ở Line 1.

**FR-09 — Hiển thị số lượng và chỉ số âm/dương**
- Màn hình trạm hiển thị: số lượng đã scan OK (lũy kế theo ca/kế hoạch hiện tại), sản lượng kế hoạch lũy kế đến thời điểm hiện tại, và **chênh lệch (Thực tế − Kế hoạch)**.
- Chênh lệch dương → hiển thị màu xanh (vượt tiến độ); âm → hiển thị màu đỏ (trễ tiến độ).
- Giá trị cập nhật ngay khi có lượt scan mới (real-time), không cần thao tác làm mới thủ công.

**FR-09a — Trừ thời gian nghỉ khi tính sản lượng kế hoạch lũy kế**
- Sản lượng kế hoạch lũy kế tại FR-09 = Sản lượng chuẩn/giờ (FR-06, `3600 / Takt time`) × **thời gian làm việc thực tế** đã trôi qua kể từ giờ bắt đầu ca, sau khi **trừ đi phần giao với các khung giờ nghỉ đã cấu hình cho Line** (FR-01) tính đến thời điểm hiện tại.
- Trong lúc đang ở trong 1 khung giờ nghỉ, sản lượng kế hoạch lũy kế **dừng tăng**, giữ nguyên giá trị tại thời điểm bắt đầu khung giờ nghỉ đó; sau khi hết nghỉ, tính tiếp bình thường theo thời gian làm việc thực tế.
- Áp dụng cho cả bảng theo dõi theo mốc giờ tại màn hình trạm: nếu 1 mốc giờ hiển thị rơi vào khung giờ nghỉ, mốc đó **vẫn hiển thị** trên bảng nhưng cột PLAN lũy kế giữ nguyên bằng giá trị tại thời điểm bắt đầu nghỉ (không cộng thêm cho tới khi hết khung giờ nghỉ).
- Quy tắc này **không thay đổi công thức sản lượng chuẩn/giờ gốc tại FR-06** — chỉ ảnh hưởng cách tính lũy kế theo thời gian thực tế đã trôi qua.

**FR-10 — Lưu lịch sử scan**
- Lượt scan OK được lưu lại ngay lập tức: mã tem, thời gian, trạm, công đoạn, Line, kế hoạch, kết quả, người thao tác.
- **Sửa lại 25/08/2026 (xem FR-27)**: lượt scan bị **hệ thống tự động từ chối** (Trùng tem/Chưa qua công đoạn trước/Đang khóa rework/...) **không còn tự động lưu ngay** — chỉ được lưu khi Tổ trưởng/Admin/Manager đăng nhập xác nhận "Lưu" (FR-27). Lượt Scan NG chủ động (US-18) không thuộc thay đổi này, vẫn lưu ngay sau khi xác nhận như cũ.
- **Lưu kèm snapshot thông tin kế hoạch tại đúng thời điểm scan**: Khách hàng, Model, Lot, Revision, số lượng kế hoạch (`PlannedQuantity`), takt time (`TaktTimeSeconds`) — ghi lại đúng giá trị của kế hoạch (`ProductionPlan`) tại thời điểm tạo bản ghi scan, **không suy ra bằng cách tra cứu (join) tới kế hoạch hiện tại**. Mục đích: nếu sau này kế hoạch bị sửa (chỉ có thể xảy ra với Số lượng/Takt time, xem quy tắc khóa tuyệt đối tại FR-05), lịch sử scan cũ vẫn phản ánh đúng thông tin tại thời điểm sản phẩm thực sự đi qua công đoạn — đảm bảo tính bất biến (immutability) của bằng chứng truy vết.
- Cho phép tra cứu lịch sử theo tem, theo trạm, theo khoảng thời gian, theo Line.
- **Bổ sung 19/08/2026, sửa lại 14/12/2026 (US-39) — Snapshot thêm `OperatorNames`**: `Scan` lưu bản sao **người vận hành của cặp (Kế hoạch, Công đoạn) tương ứng với lượt scan** tại đúng thời điểm scan (không còn là giá trị chung của cả kế hoạch). **Lưu ý — đây KHÔNG phải định danh cá nhân theo từng lượt scan**: giá trị là free-text khai báo ở cấp `ProductionPlanStage`; hệ thống vẫn không biết chính xác ai đã bấm scan (ADR-005, mục 8.2). Field này **KHÔNG** thuộc nhóm bị khóa tuyệt đối (mục 6 quy tắc 14). Sửa người vận hành sau này không ảnh hưởng snapshot đã lưu. Tương tự cho `TesterTestLog.OperatorNames` và token `{{OperatorNames}}` trên tem đóng thùng (lấy theo công đoạn của trạm đóng thùng).

### 3.4 Nhóm chức năng: Giao tiếp máy thông điện ESP32 qua cổng COM (trước 12/10/2026 gọi là "Arduino")

**Mô hình nghiệp vụ (viết lại 12/10/2026)**: tại công đoạn Thông điện, **máy thông điện (ESP32, firmware đã hoàn thành) là nguồn xác định kết quả kiểm tra thật**. Quy trình **thông điện TRƯỚC, quét QR SAU**: người vận hành đặt dây lên jig → máy tự thông điện. Nếu **NG**: máy tự báo NG (LCD/LED/còi), cho tháo dây ngay đem đi sửa, **không gửi gì cho App và không khóa**. Nếu **OK** và có App đang kết nối: máy **khóa** và gửi kết quả OK (kèm số thứ tự `SEQ`) cho App → người vận hành quét QR (tem) trên dây → App kiểm tra tem (FR-08) → App gửi `BIND` → máy xác nhận dây vẫn còn trên jig → App lưu lên server → chỉ sau khi server commit App mới gửi `SAVED` để máy mở khóa. Máy **không biết** mã tem; việc đọc/kiểm tra tem là của App. Giao thức serial: `Documents/spec-firmware-app-link.md` mục 4 là nguồn chân lý; phía App: `Documents/spec-app-wpf-station.md`. Mô hình cũ ("scan tem trước → chờ Arduino gửi OK → timeout 45 giây suy luận NG → Tổ trưởng xác nhận NG") **đã bỏ**.

**FR-11 — Hai cờ: "Trạm có máy thông điện" và "Đang sử dụng máy thông điện" (viết lại 12/10/2026)**
- **Cờ 1 — "Trạm có máy thông điện"** = cờ cấu hình `WorkStation.UseArduino` (giữ tên cũ, đã có từ US-04), độc lập theo từng trạm, do Admin cấu hình ở màn hình quản lý trạm. Trạm `UseArduino = false` hoạt động hoàn toàn theo luồng scan thường (FR-07/FR-08/FR-18/FR-27): không mở cổng COM, không PING, không hiện công tắc chế độ; bỏ qua FR-12 đến FR-14.
- **Cờ 2 — "Đang sử dụng máy thông điện"** = **công tắc runtime** chỉ hiển thị ở trạm có máy. Chỉ Tổ trưởng (Supervisor/Admin/Manager có permission động theo ADR-004, vd `TesterMode.Change`) đăng nhập nâng quyền tại trạm mới bật/tắt được; **bắt buộc chọn lý do**; mỗi lần đổi ghi log (trạm, từ/đến, lý do, người duyệt, thời điểm). Trạng thái lưu **trên server**, không nằm trong file cấu hình trạm.
- Công tắc **BẬT**: trạm chạy luồng FR-12. Công tắc **TẮT (Bypass)**: luồng scan thường như trạm không có máy, App đóng cổng COM và không PING (máy tự chạy độc lập sau tối đa 5 giây); khi lưu, lượt scan hợp lệ có `Result = Ok` kèm đánh dấu `TesterMode = Bypass` và **được tính là ĐÃ QUA công đoạn** (công đoạn sau scan tiếp được, tính vào ACTUAL); báo cáo lọc riêng được. **Không** hiển thị banner BYPASS.
- Các trường `ComPort`/`BaudRate`/`CommandProtocol` của trạm trên server **không còn dùng cho kết nối** — cấu hình cổng COM/baud/timeout nằm ở `appsettings.json` cục bộ tại trạm (section `Tester`, xem FR-14). Không có vai trò "Kỹ thuật".

**FR-12 — Luồng "Thông điện trước → quét QR sau → BIND → lưu → SAVED" (khi trạm có máy và công tắc BẬT) — viết lại 12/10/2026**
> **Sửa lại 05/11/2026 (xem FR-29):** tại trạm Thông điện (công đoạn đầu tiên), dây **chưa có tem** khi đến trạm — sau `RESULT OK` App **in tem QR** (trạng thái mới `Printing`) rồi mới sang `WaitScan`; bước 2 bên dưới thay "kiểm tra tem FR-08" bằng "kiểm tra mã quét **trùng mã vừa in**". Các bước BIND → lưu → SAVED, xử lý mất kết nối/hủy/rút dây giữ nguyên.
>
> **Sửa lại 11/12/2026 (xem FR-33 → FR-35):** máy **gửi cả NG** kèm `NETS` — "máy chỉ gửi kết quả OK" bên dưới và bước 5 (NG dùng Scan NG + Rework) **không còn áp dụng** cho trạm có máy đang BẬT công tắc; NG hiện lỗi, khóa quét, sửa xong thông điện lại. Trạm thông điện lần 2 không in tem, từ chối thì tự `DISCARD` thay cho Lưu/Thoát ở bước 2. Mọi kết quả máy được ghi log thông điện; chỉ ghi khi mẫu chuẩn đã được Tổ trưởng xác nhận.

Khi trạm có máy (`UseArduino = true`) và công tắc "Đang sử dụng máy thông điện" = BẬT, App vận hành theo state machine `Disconnected / Ready / WaitScan / Binding / Saving / Discarding` (`spec-app-wpf-station.md` mục 7). **Quy ước đã chốt**: máy **chỉ gửi kết quả OK**; NG máy không gửi gì và không khóa. Tại 1 thời điểm chỉ có tối đa 1 kết quả đang chờ (1 dây trên jig).

1. **`Ready`** — hiển thị "Đặt dây và chờ thông điện". Máy thông điện xong và OK → gửi `#RESULT,SEQ=n` → App sang **`WaitScan`** (chữ lớn "OK — QUÉT MÃ QR TRÊN DÂY"); máy khóa, không tự thông điện lại.
2. **Quét tem ở `WaitScan`** → App thực hiện **kiểm tra tem** theo FR-08 (trùng `(TagCode, Stage)` toàn hệ thống, đã qua công đoạn liền trước, khóa rework) bằng thao tác **chỉ kiểm tra, không lưu**.
   - **Tem bị từ chối** → **không gửi `BIND`**, máy vẫn khóa, App ở lại `WaitScan`; luồng banner Lưu/Thoát của FR-27 áp dụng nguyên vẹn.
   - **Tem hợp lệ** → gửi `#BIND,SEQ=n` → máy xác nhận dây vẫn còn trên jig bằng `#BIND_OK` → App lưu `Scan` lên server (`Result = Ok`, `TesterMode = Tester`, kèm `TesterBootId`, `TesterSeq`, `GoldenCrc`, `FirmwareVersion`, `TestedAtUtc`) → **chỉ sau khi server commit** mới gửi `#SAVED` → máy trả `#UNLOCKED` mở khóa → App hiển thị "ĐÃ LƯU <tem>", về `Ready`.
3. **Rút dây trước khi quét xong** → máy gửi `#VOID,REASON=REMOVED`: không có bản ghi `Scan`, ghi event log `VOID_REMOVED`, báo "Dây đã bị rút — thông điện lại".
4. **Quét QR khi App không giữ kết quả OK** (vd dây NG còn trên jig) → App gửi `#BIND,SEQ=0` **ngay, không gọi server kiểm tra tem trước** (lúc này không có gì để lưu — tránh hiện banner trùng tem/Lưu-Thoát cho dây NG) để máy trả đúng lý do: `NG` → thông báo "DÂY NG — dùng chế độ Scan NG", không lưu, event log `SCAN_ON_NG`; `TESTING` → "Đang thông điện — chờ kết quả rồi quét lại"; `NO_PENDING` → "Chưa thông điện"; `BAD_SEQ` → gửi `#RESULT?` đồng bộ lại; `BUSY` hoặc không phản hồi 2 giây → chờ/gửi lại tối đa 2 lần rồi báo lỗi.
5. **Dây NG** xử lý bằng **Chế độ Scan NG sẵn có (FR-18) + Mở khóa rework (FR-19)**, không có chức năng mới; Chế độ Scan NG **không gửi `BIND`** xuống máy.
6. **Hủy kết quả đang chờ (`DISCARD`)** cần quyền Tổ trưởng (permission động, vd `TesterResult.Discard`), ghi log (`VOID_DISCARD`).
7. **Mất kết nối server khi đang `Saving`**: không gửi `SAVED`, máy vẫn khóa, hiện nút "Thử lại"; Tổ trưởng có thể Hủy. **Trạm có máy thông điện KHÔNG áp dụng hàng đợi offline SQLite (FR-16)** — ngoại lệ có chủ đích, để mọi dây qua trạm đều có bản ghi trên server trước khi máy mở khóa. Chống lưu trùng khi retry bằng unique `(WorkStationId, TesterBootId, TesterSeq)`: retry trùng trả bản ghi cũ như thành công.
8. **Nút Test / Learn / Lưu trên máy** không gửi gì cho App, không ảnh hưởng trạng thái App.
9. **Giao diện tối thiểu** trên `AndonBoardWindow` (giữ mockup nền tối của ADR-007, không âm thanh): chỉ báo kết nối máy + FW + GM; banner đỏ khi mất kết nối và chặn quét; chữ trạng thái lớn; thông báo cho các `BIND_FAIL`; banner "Máy chưa có mẫu — cần Learn" khi `GM=0000` hoặc `ST=NO_SAMPLE`; nút "Hủy kết quả" và công tắc chế độ (cần Tổ trưởng); banner "APP KHÔNG ĐƯỢC CHỌN — KHÔNG NHẬN MÃ QUÉT" khi cửa sổ mất focus.

**FR-13 — [ĐÃ HỦY 12/10/2026] Timeout xác định kết quả kiểm tra**
- Không còn áp dụng: mô hình mới (thông điện trước, quét QR sau — FR-12) không có thời điểm "đã scan tem, đang chờ OK" nên **bỏ timeout 45 giây, bỏ suy luận NG và bỏ cấu hình `ArduinoTimeoutSeconds`**. Việc giám sát đường truyền được thay bằng heartbeat PING/PONG ở FR-14 (PING 1 giây, mất PONG quá 5 giây = mất kết nối).

**FR-14 — Kết nối, heartbeat & phục hồi cổng COM (viết lại 12/10/2026)**
- Với trạm có máy và công tắc BẬT, ứng dụng WPF tự mở cổng COM khi khởi động (DTR/RTS = false để không làm ESP32 reset), gửi `#PING` mỗi 1 giây; không nhận `#PONG` trong 5 giây = **mất kết nối**: hiển thị banner đỏ, **chặn quét**, tự thử mở lại cổng mỗi 2 giây. Khi nối lại, đồng bộ theo `HELLO`/`BOOT`/`PONG` (`spec-app-wpf-station.md` 7.3): máy reset → hủy kết quả chờ (`VOID_REBOOT`); máy đã hủy do mất link → `VOID_LINK_LOST`; còn khớp → tiếp tục `WaitScan`/`Saving`.
- Cấu hình cổng COM, baud, các timeout nằm ở `appsettings.json` **cục bộ tại từng trạm**, section `Tester` (`PortName`, `BaudRate = 115200`, `PingIntervalMs = 1000`, `LinkTimeoutMs = 5000`, `CommandTimeoutMs = 2000`, `ReconnectIntervalMs = 2000`); không có màn hình Cài đặt trong app.
- Log serial vào/ra ghi **file Serilog mức Debug** (không ghi DB, **không còn bảng `LichSuLenhArduino`** vì PING mỗi giây sinh quá nhiều dòng). Các **sự kiện** máy (`VOID_REMOVED`, `VOID_DISCARD`, `VOID_REBOOT`, `VOID_LINK_LOST`, `LINK_LOST`, `LINK_RESTORED`, `BIND_FAIL`, `SCAN_ON_NG`, `DB_ERROR`) ghi vào bảng event log trên server; ghi lỗi thì chỉ ghi file, không chặn thao tác.
- Kiểm tra số pin (`PINS`) theo Model: **để sau** — hiện chỉ đọc `PINS` từ `HELLO` để hiển thị/ghi log.

**FR-29 — In tem QR tại trạm Thông điện sau khi thông điện OK** *(bổ sung 05/11/2026 — FR-28 dành cho US-28)*
- Thông điện là **công đoạn đầu tiên**; tem QR được **sinh và in tại trạm này**. Luồng (công tắc BẬT): `Ready` → `RESULT OK` → server cấp mã → App in tem (`Printing`) → `WaitScan` → Operator dán tem, quét → mã quét **phải trùng mã vừa in** → `BIND` → `BIND_OK` → lưu `Scan` → commit → `SAVED` → `UNLOCKED`. Lưu `Scan` OK **sau khi quét xác nhận**, không lưu lúc in. Quét mã khác → "SAI TEM", không `BIND`, không lưu. Không sửa firmware ESP32.
- **Mã QR** theo format SELIM (`Documents/QR_template_SELIM_tieng_Viet.md`); `TagCode` = toàn bộ chuỗi QR (nâng giới hạn lên 150 ký tự). Mã sản phẩm = Model bỏ dấu `-`. Mã ngày theo **ngày dương lịch** (năm A = 2015 … L = 2026, đếm liền đủ 26 chữ cái; tháng/ngày ≥ 10 dùng chữ A, B, C…). Số thứ tự **theo Lot trên toàn hệ thống**, chỉ đếm OK, xuyên ngày, tối thiểu 4 chữ số, vượt 9999 in số thật. Thời gian kết thúc = lúc App nhận `RESULT OK`; bắt đầu = lúc App thấy máy `TESTING` (PONG), không bắt được thì = kết thúc − takt time. Các trường còn lại (ngành hàng, NCC, phân loại, nơi sản xuất, số hạng mục, mã hạng mục, giá trị đo/giới hạn, rework) là **hằng số chung mọi Model**.
- **Cấu hình** gom 1 màn hình "Cấu hình tem QR" trên web-admin (Admin): hằng số chung, Line → Mã Line, Trạm → Số hiệu thiết bị. **Template** tem là thư viện chung (không gắn Model), 3 dòng `SELIM ELEC.` / Model bỏ dấu `-` / QR; **bắt buộc chọn template khi chọn kế hoạch** tại trạm Thông điện. In bằng cơ chế của đóng thùng (Excel/LibreOffice, máy in USB mặc định).
- **Tem đã in bắt buộc dùng**: kết quả bị hủy trước khi quét xong (rút dây, Hủy kết quả, máy reset, mất kết nối) → tem giữ trạng thái **Chờ dán** tại trạm (tối đa 1), lần `RESULT OK` kế tiếp dùng lại tem đó, không cấp số mới. Đổi kế hoạch khi còn tem chờ dán → chặn, tới khi dùng hết hoặc Tổ trưởng **Hủy tem** (số bị bỏ trống — ngoại lệ duy nhất, có log).
- **In lại** luôn cùng mã: **mọi lần** in lại đều cần Tổ trưởng đăng nhập xác nhận (sửa 06/11/2026; trừ tem in lần đầu bị lỗi chưa ra giấy); mọi lần in lại có log kèm người duyệt.
- **In tay khi công tắc TẮT (Bypass)**: Tổ trưởng duyệt **từng tem**; kết thúc = lúc in, bắt đầu = kết thúc − takt time; tem không có ký hiệu riêng nhưng hệ thống lưu cờ In tay + người duyệt; quét xác nhận xong lưu `Scan` `TesterMode = Bypass`.
- Chi tiết AC: `Documents/backlog/US-29-in-tem-qr-tai-tram-thong-dien/README.md`.
- *Bổ sung 05/11/2026:* ngoài template Excel còn có template loại **Thiết kế** do trạm tự vẽ và in trực tiếp, và quy tắc sinh QR mới cho tem thông điện — xem FR-31.

**FR-31 — Thiết kế bố cục tem QR thông điện trong phần mềm + in trực tiếp** *(bổ sung 05/11/2026)*
- Template tem thông điện có 2 loại chạy song song: **Excel** (FR-29, giữ nguyên) và **Thiết kế**. Template `Thiết kế`: khổ tem (mm, mặc định 70 × 15) + 3 thông số (chữ cố định mặc định `SELIM ELEC.`, Model bỏ dấu `-`, QR), mỗi thông số chỉnh bằng form nhập vị trí X/Y (mm), góc xoay 0/90/180/270°, font/cỡ chữ/đậm hoặc cạnh QR (mm), có ảnh xem trước cập nhật ngay. Sửa template cần permission `QrLabelConfig.Design` (mặc định Admin + Tổ trưởng), mỗi lần sửa lưu lịch sử trước/sau.
- Với template `Thiết kế`, Station.Wpf **tự vẽ tem ở đúng độ phân giải máy in và in thẳng** ra máy in mặc định, không qua Excel/LibreOffice; áp dụng cho mọi lần in của FR-29 (in sau OK, tem chờ dán, In lại, In tay Bypass).
- **QR tem thông điện** (cả 2 loại): chế độ chữ-số, mức sửa lỗi L; Excel không vẽ viền trắng trong ảnh; `Thiết kế` vẽ mỗi ô = số nguyên chấm in, viền trắng ≥ 2 ô. Tem đóng thùng (FR-28/US-28) không đổi.
- **Chỉnh lệch theo trạm**: Lệch X/Y (mm) + Xoay cả tem 180°, Tổ trưởng chỉnh tại Station.Wpf (permission `TesterLabel.Calibrate`), lưu trên server theo trạm, có log; nút **In thử** in dữ liệu mẫu, không cấp số, không sinh bản ghi tem.
- Chi tiết AC: `Documents/backlog/US-31-thiet-ke-bo-cuc-tem-qr-thong-dien/README.md`.

**FR-32 — Revision bắt buộc, hiển thị trên Andon, in nối sau Model trên tem thông điện** *(bổ sung 05/12/2026)*
- Revision của kế hoạch (FR-05) **bắt buộc** khi tạo/sửa kế hoạch. Kế hoạch cũ đang trống Revision bị **chặn Áp dụng** (FR-05a/US-05b) và **chặn cấp tem thông điện** (FR-29) cho tới khi Tổ trưởng bổ sung; riêng việc bổ sung Revision cho kế hoạch đang trống được phép dù đã có scan (ngoại lệ duy nhất của quy tắc 14, scan cũ giữ snapshot trống).
- Andon hiển thị Revision **chung dòng MODEL** (`<Model> / REV: <Revision>`).
- Chữ Model trên tem thông điện (template Excel `{{Model}}` và `Thiết kế`) = mã sản phẩm (Model bỏ `-`) + Revision **ghép liền**, vd `DA9601506C` + `B` → `DA9601506CB`. **Nội dung QR (`TagCode`) không đổi, không chứa Revision.** Revision lưu snapshot cùng tem lúc cấp; In lại dùng đúng giá trị đó. In thử dùng Revision mẫu.
- Chi tiết AC: `Documents/backlog/US-32-revision-bat-buoc-hien-thi-andon-in-tem/README.md`.

> **Bổ sung 11/12/2026 (FR-33 → FR-36) — yêu cầu khách SELIM "Double Inspection" + "Circuit Test LOG DATA".** Các FR dưới đây sửa một phần FR-12: (a) máy thông điện **gửi cả kết quả NG** kèm chi tiết nối dây (đảo ngược quy ước "máy chỉ gửi OK"); NG **không** còn xử lý bằng Chế độ Scan NG (FR-18) + Mở khóa rework (FR-19) ở trạm thông điện mà sửa xong thông điện lại OK là quét được ngay; (b) tại trạm thông điện lần 2, tem bị từ chối **không** lưu lịch sử và không qua FR-27 (App tự `DISCARD`). Các phần còn lại của FR-12 giữ nguyên.

**FR-33 — Trạm Thông điện lần 2 (không in tem)** *(bổ sung 11/12/2026)*
- Công đoạn "Thông điện 2" (TĐ2) là **công đoạn riêng, trạm riêng, máy riêng**, đặt ngay sau TĐ1 trong trình tự Line (FR-03). Trạm có máy được Admin cấu hình **"Lần thông điện"**: `Lần 1 — in tem` (mặc định, FR-29) hoặc `Lần 2 — quét tem có sẵn`.
- Trạm Lần 2: máy OK → **không cấp/in tem**, chờ quét tem đã dán từ TĐ1 → kiểm tra FR-08 → `BIND` → lưu → `SAVED` như FR-12. Không chọn template tem, không có In lại/Hủy tem/In tay Bypass.
- Tem chưa có OK ở TĐ1 bị từ chối bằng quy tắc "đã qua công đoạn liền trước" sẵn có, thông báo **"CHƯA THÔNG ĐIỆN LẦN 1"**. Tại trạm Lần 2 đang BẬT công tắc, mọi lượt quét bị từ chối: **không lưu `Scan`, không qua FR-27**, App tự `DISCARD` để máy mở khóa, log thông điện ghi `REJECTED` (FR-34).
- Công đoạn sau một trạm thông điện báo "CHƯA THÔNG ĐIỆN LẦN <n>" khi tem chưa qua trạm đó.
- Bypass giữ nguyên FR-11 (Tổ trưởng xác nhận 1 lần khi tắt, có lý do + lịch sử), áp dụng cả TĐ1 và TĐ2. Không kiểm tra TĐ2 phải khác máy TĐ1. Ngoại quan lần 2 không cần chức năng mới (đánh dấu vật lý; nếu cần quét thì thêm công đoạn quét thường).
- Chi tiết AC: `Documents/backlog/US-33-tram-thong-dien-lan-2-khong-in-tem/README.md`.

**FR-34 — Kết quả NG + chi tiết nối dây từ máy thông điện, log thông điện** *(bổ sung 11/12/2026)*
- Máy gửi `#RESULT` cho **cả OK và NG**, kèm `NETS` = danh sách nhóm pin thông nhau đo được (dây không linh kiện, thông mạch có tính bắc cầu; vừa 1 dòng 256 byte với 64 pin). Mẫu chuẩn lấy qua `#GOLDEN?`/`#GOLDEN`, lưu 1 lần cho mỗi GM (CRC-16 của ma trận mẫu). Giao thức: `spec-firmware-app-link.md` mục 4.
- App tự tính lỗi **HỞ** / **CHẬP** bằng cách so mẫu với thực tế. NG: hiện lỗi, khóa quét, không BIND/SAVED; sửa xong thông điện lại OK là quét được.
- **Mỗi kết quả máy = đúng 1 dòng log thông điện**: `OK` (lưu thành công, có mã tem), `NG` (không mã tem), `REJECTED` (máy OK nhưng không lưu được: tem bị từ chối, rút dây, hủy, mẫu chưa xác nhận, máy reset/mất kết nối khi đang chờ — có mã tem nếu đã quét, kèm lý do). Log gồm: bắt đầu/kết thúc, công đoạn, trạm, lần thông điện, nhân viên (snapshot), Customer/Model/Lot/Revision (snapshot), mã tem, kết quả, lý do, GM, NETS, lỗi, FW, BOOT, SEQ.
- Máy mất kết nối vẫn thông điện độc lập, lượt đó không có log. Lượt Bypass không ghi log thông điện. Tra cứu log nội bộ trên web-admin.
- Chi tiết AC: `Documents/backlog/US-34-ket-qua-ng-chi-tiet-pin-va-log-thong-dien/README.md`.

**FR-35 — Xác nhận mẫu chuẩn khi áp dụng kế hoạch** *(bổ sung 11/12/2026)*
- Mỗi lần Áp dụng kế hoạch tại trạm có máy (công tắc BẬT), Tổ trưởng phải xác nhận "Đã cài mẫu chuẩn đúng cho Model/Rev này" — đối chiếu theo Model/Revision của kế hoạch; banner **không** hiện mã mẫu (GM) hay mẫu lần trước. Bấm Lưu **luôn bắt buộc đăng nhập** Tổ trưởng (chống bấm nhầm/công nhân tự ý bấm). Không đăng ký cố định mẫu ↔ Model.
- Chưa xác nhận: App không ghi log, khóa quét, tự `DISCARD` kết quả OK. GM trên máy đổi so với lần xác nhận → phải xác nhận lại. Lịch sử xác nhận lưu server.
- Chi tiết AC: `Documents/backlog/US-35-xac-nhan-mau-chuan-khi-ap-dung-ke-hoach/README.md`.

**FR-36 — Xuất log thông điện gửi khách hàng** *(bổ sung 11/12/2026)*
- Web-admin xuất Excel tiếng Anh, lọc chính theo **Lot** (kèm khoảng ngày tùy chọn), xuất tay (không tự gửi email). Sheet `Summary` (Model, Lot, Rev, 1st/2nd Test OK/NG — đếm theo lượt, không có First Pass Yield) và sheet `Test Log` (Label, Start, End, Station, Test Round, Operator bỏ dấu, Model, Lot, Rev, Result, Measured Nets, Defect, Reference Nets, First Seen).
- Chỉ gồm dòng `OK`/`NG`; **không** gồm `REJECTED` và Bypass.
- Chi tiết AC: `Documents/backlog/US-36-xuat-log-thong-dien-gui-khach-hang/README.md`.

### 3.5 Nhóm chức năng: Khôi phục trạng thái & chống mất dữ liệu khi tắt/mở lại

Yêu cầu này phát sinh từ tình huống thực tế: trạm làm việc có thể bị **tắt/mở lại bình thường**, hoặc gặp **mất điện/crash đột ngột**. Hai tình huống cần xử lý khác nhau:

**FR-15 — Khôi phục trạng thái phiên làm việc khi khởi động lại (trường hợp tắt/mở bình thường)**
- Khi WPF trạm khởi động, tự động gọi API lấy lại: kế hoạch sản xuất đang active của trạm, số lượng đã scan lũy kế, chỉ số âm/dương hiện tại — hiển thị đúng ngay, không yêu cầu người dùng chọn lại từ đầu.
- Dữ liệu này vốn đã an toàn vì lưu tại server (MySQL); yêu cầu này chỉ đảm bảo **giao diện trạm phản ánh đúng trạng thái server** ngay khi mở lại.

**FR-16 — Hàng đợi cục bộ chống mất lượt scan khi mất mạng/crash đột ngột (đã rút gọn)**
- Mỗi trạm WPF duy trì một **hàng đợi lưu cục bộ** (local storage nhẹ, ví dụ SQLite) độc lập với server.
- Luồng xử lý 1 lượt scan:
  1. Ngay khi scan, ghi lượt scan vào hàng đợi cục bộ **trước tiên** (trạng thái `Chờ gửi`), kèm 1 mã định danh duy nhất (GUID) sinh tại client.
  2. Đồng thời gửi lượt scan (kèm GUID) lên server để kiểm tra & ghi nhận theo FR-08.
  3. Nếu server phản hồi thành công → cập nhật trạng thái cục bộ thành `Đã đồng bộ`, hiển thị kết quả OK/NG chính thức.
  4. Nếu không gửi được (mất mạng/server tạm ngưng/timeout) → giữ nguyên `Chờ gửi`, hiển thị trạng thái **"Chờ đồng bộ"** (không hiển thị OK/NG cho tới khi có xác nhận từ server) — vì kết quả kiểm tra trùng tem/công đoạn trước phụ thuộc dữ liệu server.
- **Cơ chế thử lại tự động**: một tiến trình nền (background worker) định kỳ (ví dụ mỗi 5 giây) quét các bản ghi `Chờ gửi` trong hàng đợi cục bộ và gửi lại lên server, theo đúng thứ tự thời gian đã scan, cho tới khi thành công.
- **Khi khởi động lại sau crash/mất điện**: app đọc hàng đợi cục bộ, phát hiện các bản ghi còn ở trạng thái `Chờ gửi` (chưa kịp xác nhận trước khi tắt), tự động gửi lại — không cần công nhân scan lại thủ công.
- **Chống gửi trùng (idempotency)**: server lưu kèm GUID của client trong `LichSuScan`. Khi nhận lại 1 lượt gửi có GUID đã tồn tại (do client gửi lặp vì crash giữa lúc chờ phản hồi), server trả về **kết quả đã ghi nhận trước đó** thay vì báo lỗi "trùng tem" — tránh hiểu nhầm giữa "trùng vì gửi lại của chính lượt scan này" với "trùng tem thật do quét 2 lần khác nhau".
- **Phạm vi áp dụng**: cơ chế này áp dụng đồng nhất cho **mọi trạm, mọi công đoạn** trong hệ thống — không phân biệt trạm nào đang là "công đoạn cuối cùng" của chuỗi hay không, vì trình tự công đoạn có thể được cấu hình lại theo từng kế hoạch (FR-03), nên vị trí "cuối chuỗi" không cố định theo trạm. Áp dụng đồng nhất giúp đơn giản hóa triển khai, đồng thời tránh trường hợp công đoạn đang tạm thời là cuối chuỗi bị mất dữ liệu mà không có công đoạn kế tiếp nào phát hiện hộ.
- **Không thiết kế cơ chế cảnh báo theo ngưỡng số bản ghi tồn đọng/thời gian mất kết nối, và không tạo báo cáo đối soát riêng cho giai đoạn mất kết nối** — do hạ tầng mạng LAN nội bộ nhà máy được đánh giá ổn định, rủi ro mất mạng kéo dài diện rộng là thấp (xem quyết định tại mục 8.1); phần retry tự động ở trên đã đủ xử lý các tình huống gián đoạn ngắn hạn (crash, restart server, mất mạng tạm thời).

**FR-17 — Hiển thị rõ ràng trạng thái đồng bộ trên UI**
- Danh sách/số lượng tại màn hình trạm cần phân biệt rõ 3 trạng thái: `Đã xác nhận OK` (xanh), `Đã xác nhận NG` (đỏ), `Chờ đồng bộ` (vàng/xám) — để công nhân/tổ trưởng biết những lượt nào chưa được server xác nhận cuối cùng, tránh nhầm là đã tính vào sản lượng chính thức.

### 3.6 Nhóm chức năng: Scan NG & Quy trình xử lý sản phẩm lỗi (Rework)

Phân biệt rõ 2 loại NG trong hệ thống:
- **NG hệ thống tự phát hiện** (đã có ở FR-08): trùng tem, chưa qua công đoạn trước — do lỗi thao tác/quy trình, không phải lỗi chất lượng sản phẩm.
- **NG chất lượng sản phẩm** (mục này): do người vận hành/Tổ trưởng đánh giá sản phẩm không đạt tại công đoạn đó (vd: lỗi ngoại quan, lỗi thông điện) — cần được **chủ động ghi nhận**, không phải hệ thống tự suy ra.

**FR-18 — Scan xác nhận sản phẩm NG**
- Trạm hoạt động theo 2 chế độ: **"Chế độ Scan OK"** (mặc định, luôn ở trạng thái này khi rảnh) và **"Chế độ Scan NG"** (chỉ kích hoạt tạm thời khi có sản phẩm lỗi cần ghi nhận).
- **Kích hoạt Chế độ Scan NG** — chọn 1 trong 2 cách tùy hạ tầng của trạm (xác nhận theo khảo sát thực tế từng trạm):
  - *Cách 1*: bấm nút **"NG"** hiển thị rõ ràng (màu đỏ, kích thước lớn) trên màn hình — áp dụng cho trạm có màn hình cảm ứng/chuột.
  - *Cách 2*: quét **1 mã vạch "NG" cố định** dán sẵn tại bàn thao tác (không phải tem sản phẩm, chỉ đóng vai trò lệnh chuyển chế độ) — áp dụng cho trạm chỉ có đầu đọc mã vạch, không có chuột/bàn phím.
- Sau khi kích hoạt Chế độ Scan NG: giao diện phải **thay đổi rõ rệt** (đổi nền màu đỏ, hiển thị dòng chữ lớn "ĐANG Ở CHẾ ĐỘ NG — Vui lòng scan tem sản phẩm lỗi") để người vận hành không nhầm lẫn với chế độ scan OK bình thường.
- Người vận hành quét tem sản phẩm lỗi → hệ thống **bắt buộc nhập lý do lỗi dạng tự do (free text)** — Tổ trưởng gõ trực tiếp mô tả lỗi. Hệ thống **gợi ý (autocomplete)** các lý do lỗi đã từng được nhập trước đó cho công đoạn này (dựa trên lịch sử), giúp dần hình thành danh mục lỗi thực tế theo thời gian mà không cần cấu hình trước — có thể chuẩn hóa thành danh mục cố định ở giai đoạn sau khi đã đủ dữ liệu thực tế.
- Ghi nhận vào lịch sử: mã tem, công đoạn, trạm, thời gian, người xác nhận, lý do lỗi, kết quả = NG.
- **Sau khi bị NG, tem đó bị khóa tại công đoạn này**: không được tiếp tục scan sang công đoạn kế tiếp (áp dụng đúng rule FR-08 — "chưa qua công đoạn trước" chỉ được thỏa khi kết quả là OK).
- **Tự động quay về Chế độ Scan OK** sau khi: (a) đã hoàn tất 1 lượt Scan NG, hoặc (b) hết thời gian chờ (timeout mặc định **30 giây, cấu hình được qua file cấu hình cục bộ tại từng trạm**) mà không có tem nào được quét kể từ lúc kích hoạt Chế độ Scan NG — tránh trường hợp công nhân kích hoạt NG rồi quên, khiến lượt scan sản phẩm bình thường tiếp theo bị ghi nhầm thành NG.

**FR-19 — Quy trình Rework (sửa lỗi & scan lại)** *(bổ sung 18/08/2026 — xem Ghi chú cuối mục)*
- Sản phẩm bị NG **không được tự động scan lại** tại công đoạn đó. Cần **Tổ trưởng (vai trò có phân quyền riêng)** thực hiện thao tác **"Mở khóa rework"** cho đúng tem đó tại đúng công đoạn đó, sau khi xác nhận sản phẩm đã được sửa lỗi.
- Thao tác mở khóa được ghi log: ai duyệt, thời điểm, ghi chú (nếu có) — danh tính người đăng nhập thực hiện thao tác này được dùng làm **"Người sửa hàng"** trong báo cáo (FR-21) — xem điều kiện bắt buộc ở Ghi chú.
- **Đăng nhập vào chức năng "Mở khóa rework" chỉ có hiệu lực 1 lần dùng** — mỗi lần vào lại chức năng này (kể cả cùng 1 phiên làm việc tại trạm) đều phải đăng nhập lại, KHÔNG dùng chung phiên đăng nhập Tổ trưởng với các chức năng khác (Cài đặt kế hoạch, Trình tự công đoạn...). Đây là thay đổi so với thiết kế US-19 ban đầu (phiên đăng nhập dùng chung) — bắt buộc để đảm bảo danh tính ghi nhận đúng người thực hiện mỗi lần, không bị "đứng tên hộ" người đăng nhập trước đó.
- Sau khi được mở khóa, người vận hành scan lại tem tại công đoạn đó như bình thường (theo FR-07). Nếu đạt → ghi nhận OK, tem được tiếp tục lưu thông sang công đoạn sau; nếu vẫn không đạt → tiếp tục quy trình NG/mở khóa như trên, không giới hạn số lần lặp lại.
- **Giữ lại toàn bộ lịch sử tất cả các lần scan** (NG lẫn OK) tại cùng 1 công đoạn — không ghi đè — để phục vụ báo cáo tỷ lệ lỗi (PPM), thống kê loại lỗi thường gặp theo FR-20.

**Ghi chú (18/08/2026):** Ban quản lý quyết định dùng danh tính đăng nhập vào chức năng "Mở khóa rework" làm "Người sửa hàng" trong báo cáo Lot-centric (FR-21/US-21 AC11), với điều kiện bắt buộc: phải đăng nhập lại mỗi lần vào chức năng này (không dùng phiên chung). US-19 bản đã code (✅ Xong trước đó) dùng phiên đăng nhập Tổ trưởng DÙNG CHUNG (`ISupervisorSessionService`) — cần sửa lại theo yêu cầu mới này, xem AC bổ sung tại US-19, `Documents/BACKLOG-user-story.md`.

**FR-20 — Báo cáo tỷ lệ lỗi & nguyên nhân**
- Thống kê số lượng/tỷ lệ NG theo công đoạn, theo Line, theo loại lỗi, theo khoảng thời gian — phục vụ phân tích chất lượng (không thuộc phạm vi màn hình trạm, mà ở màn hình báo cáo/Ban quản lý).

> **Lưu ý kỹ thuật quan trọng**: quy tắc này làm thay đổi ràng buộc `UNIQUE (MaTem, CongDoanId)` đã đặt ra trước đó ở tài liệu kiến trúc — vì giờ đây 1 tem có thể có **nhiều bản ghi** tại cùng 1 công đoạn (các lần NG + lần OK cuối). Ràng buộc unique cần đổi thành: **tối đa 1 bản ghi có `KetQua = OK`** cho mỗi `(MaTem, CongDoanId)` (không giới hạn số bản ghi NG). MySQL không hỗ trợ trực tiếp unique index có điều kiện, nên ràng buộc này cần xử lý ở tầng Business Logic (`ScanService`) kết hợp cột trạng thái tem (`Khóa`/`Mở khóa chờ rework`/`Đã qua`) thay vì chỉ dựa vào unique constraint ở DB như thiết kế ban đầu.

### 3.7 Nhóm chức năng: Báo cáo & quản trị

**FR-21 — Báo cáo Lot-centric: tra cứu tổng hợp theo Lot** *(viết lại hoàn toàn 18/08/2026, vòng 3 — đổi trục chính từ Line sang Lot, xem Ghi chú cuối mục)*
- Trục chính của báo cáo là **Lot**: người dùng tìm/chọn 1 Lot cụ thể (autocomplete), hệ thống hiển thị: Model, Khách
  hàng, Revision của Lot đó (cảnh báo nếu không đồng nhất giữa các kế hoạch cùng Lot); danh sách các (Line, Công
  đoạn) mà Lot đã/đang sản xuất kèm số lượng OK/NG mỗi công đoạn.
- Hỗ trợ lọc theo khoảng thời gian (tùy chọn), áp dụng lên số liệu OK/NG của từng (Line, Công đoạn) đang xem trong
  Lot đã chọn.
- **Không bắt buộc hiển thị PLAN/BALANCE trong đợt này** (Ban quản lý xác nhận 18/08/2026 "tạm thời chưa cần") —
  phần tính toán PLAN/BALANCE đã có sẵn từ vòng 2 (group Line→Lot→Công đoạn) được giữ lại làm nền tảng kỹ thuật,
  không bắt buộc hiển thị ở UI chính.
- Từ 1 dòng (Line, Công đoạn) của Lot, cho phép drill-down xem từng lượt scan riêng lẻ — tái sử dụng
  `GET api/v1/scans/history` (FR-10) đã có filter Lot/Model/Customer/Revision/StageId, không xây API tra cứu riêng.
- Mỗi lượt scan chi tiết hiển thị: Trạm làm việc thực hiện (KHÔNG phải tên cá nhân Operator — luồng scan OK không
  có định danh người dùng theo thiết kế đã chốt ở ADR-005, xem mục 8.2); với lượt NG, hiển thị thêm lý do lỗi,
  người xác nhận NG (FR-18), và trạng thái rework suy luận từ `ReworkUnlock` (FR-19): Chưa mở khóa / Đã mở khóa
  chờ scan lại / Đã sửa xong (scan lại OK) / Đã scan lại nhưng vẫn NG — kèm tên người MỞ KHÓA rework (không phải
  người sửa hàng thực tế — xem mục 8.2).
- **Bổ sung 19/08/2026**: mỗi lượt scan chi tiết còn hiển thị thêm **"Nhân viên"** (= "Người vận hành khai báo theo (kế hoạch, công đoạn)") = snapshot `Scan.OperatorNames` (xem FR-10) — hiển thị NGAY CẠNH "Trạm làm việc thực hiện" ở trên, KHÔNG thay thế. Đây là thông tin bổ sung mang tính tham khảo (ai được khai báo phụ trách công đoạn/lô này tại thời điểm scan), **không phải** giải pháp giải quyết điểm mở "định danh Operator theo từng lượt scan" đã nêu ở mục 8.2 — 2 vấn đề khác bản chất (Trạm/OperatorNames trả lời "kế hoạch/vị trí nào", không trả lời "chính xác cá nhân nào bấm scan lượt này"). Không hiển thị field này ở bảng tổng hợp (Line, Công đoạn) mức AC4 — chỉ ở drill-down (AC7), vì 1 dòng tổng hợp có thể gộp nhiều `Scan` thuộc nhiều `ProductionPlan` khác nhau và nhiều người vận hành khác nhau.
- Không bao gồm chức năng xuất Excel trong phạm vi FR-21 — xem riêng FR-23 (không mở rộng theo đợt yêu cầu này).

**Ghi chú (18/08/2026, vòng 3):** FR-21 đã trải qua 2 lần mở rộng trong cùng ngày: vòng 1 (bản gốc, group Line→
Công đoạn, có PLAN/BALANCE), vòng 2 (thêm Lot/NG/filter/drill-down, group Line→Lot→Công đoạn, vẫn giữ PLAN/BALANCE
làm trục phụ). Vòng 3 này đổi hẳn TRỤC CHÍNH sang Lot theo yêu cầu trực tiếp Ban quản lý/Văn phòng — xem AC đầy đủ
tại US-21, `Documents/BACKLOG-user-story.md`. Phần code backend vòng 2 (nhóm/gộp theo Lot, PLAN/BALANCE) phần lớn
tái dùng được làm nền, nhưng UI phải viết lại đáng kể (đổi entrypoint từ bảng nhiều dòng sang tìm/chọn 1 Lot).

**FR-21a — "Tổng số lượng Lot"** *(viết lại hoàn toàn 19/08/2026 — thay thế bản SUM 18/08/2026 do sai bản chất
nghiệp vụ; đã chốt với Ban quản lý)*
- "Tổng số lượng Lot" là **giá trị NHẬP TAY**, không phải giá trị tính toán (SUM) — đại diện cho tổng số lượng của
  CẢ lô hàng (Lot) đã biết trước (vd theo đơn hàng khách hàng), dùng để đối chiếu xem Lot đã sản xuất đủ chưa.
  Lưu ở entity mới `Lot` (`Code`, `TotalQuantity`, `UpdatedAtUtc`, `UpdatedByUserName`), độc lập với
  `ProductionPlan.PlannedQuantity` (vẫn là số lượng riêng của từng kế hoạch/Line/công đoạn, không đổi ý nghĩa).
  `ProductionPlan.Lot` (string) giữ nguyên không đổi — `Lot` là entity nhẹ tra theo `Code`, không có FK (đúng
  convention không dùng khóa ngoại ở DB, xem CLAUDE.md), không đụng vào luồng snapshot `Scan.Lot`/autocomplete/
  GroupBy theo Lot đã ổn định ở nhiều Service.
- Nhập tại màn hình "Cài đặt kế hoạch" (FR-05, `Station.Wpf`, Tổ trưởng/Admin):
  - **Bắt buộc nhập** khi tạo kế hoạch cho 1 Lot HOÀN TOÀN MỚI (Lot chưa từng có `ProductionPlan` nào trước đó) —
    không cho lưu kế hoạch nếu bỏ trống trong trường hợp này.
  - Khi Lot đã tồn tại (đã có `Lot.TotalQuantity` từ trước), giá trị hiển thị lại tự động, KHÔNG bắt nhập lại;
    vẫn sửa được tự do nếu cần (không thuộc nhóm khóa tuyệt đối ở mục 6 quy tắc 14, vd Khách hàng/Model/Revision).
  - Khi SỬA (không phải tạo mới) giá trị `TotalQuantity` xuống thấp hơn số lượng OK lớn nhất đã ghi nhận ở bất kỳ
    (Line, Công đoạn) nào của Lot đó, hệ thống cảnh báo rõ ràng (nêu Line/Công đoạn + số đã chạy vi phạm) và yêu
    cầu xác nhận (Confirm) trước khi lưu — **không chặn cứng tuyệt đối** (khác nhóm khóa Khách hàng/Model/Lot/
    Revision), vì đơn hàng thực tế có thể được điều chỉnh giảm sau khi đã chạy dư.
- Khi Tổ trưởng chọn 1 Lot đã tồn tại tại màn "Cài đặt kế hoạch", hệ thống hiển thị ngay "Tổng SL Lot" hiện có +
  breakdown "đã chạy OK theo từng (Line, Công đoạn)" của Lot đó, hỗ trợ nhập `PlannedQuantity` chính xác cho kế
  hoạch mới.
- Hiển thị "Tổng SL Lot" tại 3 nơi: báo cáo Lot-centric (FR-21), màn "Chọn kế hoạch" (FR-05a/US-05b), Andon board
  (FR-09/US-09) — Lot chưa từng nhập giá trị này (trường hợp dữ liệu cũ trước khi có FR-21a) hiển thị "Chưa xác
  định" (không phải 0, không ẩn hẳn), ở Andon board thì ẩn hẳn ô "TỔNG SL LOT" khi chưa xác định.
- Báo cáo Lot-centric (FR-21) hiển thị thêm, cho MỖI dòng (Line, Công đoạn): "Đã chạy OK / Tổng SL Lot" kèm nhãn
  Đủ/Chưa đủ (so sánh `OkCount` với `Lot.TotalQuantity`) — đã chốt với Ban quản lý: so sánh theo TỪNG dòng riêng
  biệt, KHÔNG gộp thành 1 con số duy nhất cho cả Lot, vì hệ thống không có khái niệm "công đoạn cuối cùng" cố định
  (trình tự công đoạn có thể khác nhau giữa các Line, xem FR-03).

**FR-21b — "Thời gian bắt đầu" của Lot (suy luận từ lịch sử scan)** *(bổ sung 19/08/2026, chốt với Ban quản lý)*
- Bổ sung 1 trường **"Thời gian bắt đầu"** vào khu vực "Thông tin tổng quan" của báo cáo Lot-centric (FR-21), cạnh
  Model/Khách hàng/Revision — KHÔNG PHẢI `ProductionPlan.StartTime` (trường nhập tay hiện có, dùng để tính PLAN/
  BALANCE ở Andon board, có thể bị Tổ trưởng sửa sau) — đây là giá trị SUY LUẬN từ lịch sử `Scan` thực tế, không
  nhập tay, không sửa được.
- Công thức: `MIN(Scan.ScannedAtUtc)` trên **toàn bộ** lượt scan có `Scan.Lot == lot` — **1 giá trị duy nhất cho cả
  Lot** (không phân biệt Line/Công đoạn nào phát sinh lượt scan đầu tiên), KHÔNG tách riêng theo từng dòng (Line,
  Công đoạn) trong bảng breakdown OK/NG hiện có.
- Tính trên **mọi** lượt scan, kể cả bị từ chối (`DuplicateTag`/`PreviousStageNotPassed`/`Ng`/`WaitingReworkUnlock`)
  — trả lời đúng câu hỏi "khi nào Lot này bắt đầu được động đến", khác với cách đếm OK/NG hiện có (chỉ tính
  `Ok`/`Ng`, loại `DuplicateTag`/`PreviousStageNotPassed` vì là lỗi thao tác — 2 mục đích khác nhau, không dùng lại
  cùng 1 truy vấn).
- **Không** bị ảnh hưởng bởi bộ lọc khoảng thời gian (RangePicker) đang áp dụng lên số liệu OK/NG trên màn hình —
  luôn là mốc gốc tuyệt đối, mô tả vòng đời Lot, độc lập với khung giờ đang xem tiến độ.
- Lot chưa từng có lượt scan nào (đã có `ProductionPlan` qua autocomplete nhưng chưa ai scan): hiển thị "Chưa xác
  định" — dùng chung quy ước đã chốt ở FR-21a cho "Tổng số lượng Lot" chưa nhập, không hiển thị rỗng/0.
- DTO backend: `LotSummaryDto.FirstScannedAtUtc` (`DateTime?`) — field bổ sung thuần túy, không đổi hành vi các
  field hiện có (`Models`/`Customers`/`Revisions`/`Rows`/`LotTotalQuantity`/`FromUtc`/`ToUtc`).

**FR-22 — Quản lý người dùng & phân quyền**
- Phân quyền theo nhóm người dùng ở mục 2.2 (Công nhân / Tổ trưởng / Admin / Ban quản lý), bổ sung quyền riêng cho thao tác "Mở khóa rework" (FR-19) — chỉ Tổ trưởng mới thực hiện được.

**FR-23 — Xuất báo cáo Excel**
- Cho phép xuất báo cáo tổng hợp (FR-21) và báo cáo tỷ lệ lỗi (FR-20) ra file Excel (.xlsx), theo bộ lọc đã chọn trên màn hình báo cáo (Line, khoảng thời gian, công đoạn).

**FR-24 — Cấu hình Quy cách đóng gói theo Model** *(bổ sung 20/08/2026 — công đoạn Đóng thùng, xem mục 1.2/8.1)*
- Mỗi Model sản phẩm có 1 bộ cấu hình đóng gói: Quy cách đóng gói (số lượng sản phẩm/thùng), Khối lượng (gross weight), Tên sản phẩm, Nhà sản xuất, và 1 file mẫu tem in (template) dùng khi in tem dán thùng (FR-26).
- Quản lý được (xem/thêm/sửa, tải mẫu tem lên/xuống) từ **cả 2 nơi**: web-admin (Admin) và `Station.Wpf` (Tổ trưởng đăng nhập nâng quyền tại trạm) — cùng 1 dữ liệu dùng chung qua API trung tâm, sửa ở đâu cũng ra kết quả giống nhau, không tách riêng theo từng client.
- "Model" khớp với `ProductionPlan.Model` (free-text hiện có, không tách danh mục riêng) theo kiểu không phân biệt hoa/thường + tự trim khoảng trắng, kèm autocomplete gợi ý Model đã cấu hình — chỉ áp dụng riêng cho bước tra cứu này, không đổi cách `ProductionPlan.Model` dùng ở nơi khác (mục 6 quy tắc 19).
- Chi tiết AC: `Documents/BACKLOG-user-story.md` US-24.

**FR-25 — Quét tem đóng thùng, đếm số lượng, tự động in tem thùng** *(bổ sung 20/08/2026)*
- "Đóng thùng" là 1 công đoạn (Stage) bình thường trong danh mục công đoạn (FR-02) và trình tự công đoạn của Line (FR-03), thường xếp cuối trình tự — mọi lượt scan tại đây tuân thủ đúng FR-08 (chống trùng tem theo (Mã tem, Công đoạn) toàn hệ thống + kiểm tra đã qua công đoạn liền trước) như mọi công đoạn khác, không có luồng/API riêng ngoài quy tắc chung.
- Mỗi lượt scan OK tại công đoạn này cộng dồn vào số lượng đã quét của **thùng hiện tại** (Box) của kế hoạch đang chạy. Khi đủ Quy cách đóng gói (FR-24) → tự động in 1 tem dán thùng (nội dung xem FR-26), số thùng (BoxNo) tự tăng thêm 1, bộ đếm reset về 0 cho thùng kế tiếp.
- Số thùng bắt đầu chỉ cần nhập tay **đúng 1 lần** khi kế hoạch chưa từng đóng thùng nào qua công đoạn này (để nối tiếp số thùng đã đóng trước đó bằng cách khác) — các thùng sau tự động tăng, hệ thống tự nhớ đúng số thùng/số lượng đang dở kể cả khi tắt/mở lại ứng dụng, không yêu cầu nhập lại. Sửa số thùng hiện tại (nhập sai/đóng bù) cần Supervisor xác nhận (đăng nhập nâng quyền, cùng cơ chế re-auth-mỗi-lần của US-18).
- Số lượng mục tiêu của 1 thùng (dùng để so sánh "đủ chưa") được **snapshot đúng giá trị Quy cách đóng gói tại thời điểm mở thùng** — nếu Quy cách đóng gói của Model bị sửa (FR-24) trong lúc thùng đang đóng dở, thùng đó KHÔNG bị ảnh hưởng, quy cách mới chỉ áp dụng từ thùng mở sau đó (mục 6 quy tắc 17).
- Tem trùng tại công đoạn này bị từ chối **đúng theo quy tắc mặc định của FR-08 — không có ngoại lệ ghi đè**. **Sửa lại 25/08/2026 (xem FR-27, mục 6 quy tắc 16 mới)**: việc lưu lịch sử lượt trùng tem này nay dùng chung cơ chế Lưu/Thoát của FR-27 (không còn cơ chế audit riêng "luôn lưu + xác nhận-đã-biết tùy chọn" như bản gốc 20/08/2026) — Supervisor phải đăng nhập bấm "Lưu" thì bản ghi mới được tạo, bấm "Thoát" thì không có bản ghi nào (kể cả audit). Không áp dụng cho bất kỳ công đoạn nào khác ngoài phạm vi chung của FR-27.
- Lượt scan OK tại công đoạn này luôn lưu lịch sử ngay (không đổi). Các lượt bị từ chối (chưa qua công đoạn trước, trùng tem) áp dụng đúng cơ chế Lưu/Thoát chung của FR-27 — không còn tự động lưu.
- Cơ chế in tem cụ thể (công nghệ/thiết bị) là quyết định kỹ thuật, không thuộc phạm vi đặc tả nghiệp vụ này. Khi có lỗi in (kể cả lỗi vật lý không phát hiện được ở tầng code), hệ thống **không chặn** đóng thùng kế tiếp — luôn có thao tác In lại thủ công (mục 6 quy tắc 20).
- Chi tiết AC: `Documents/BACKLOG-user-story.md` US-25.

**FR-26 — Theo dõi tiến độ đóng thùng** *(bổ sung 20/08/2026)*
- Tại trạm: hiển thị số lượng đã quét trong thùng hiện tại / quy cách cần đủ, cập nhật real-time khi có lượt scan mới.
- Ở mức quản lý (Tổ trưởng/Manager): xem tổng quan tiến độ đóng thùng của các kế hoạch đang chạy (số thùng đã đóng, tổng số lượng đã đóng thùng OK), đối chiếu với "Tổng số lượng Lot" (FR-21a) để tính % hoàn thành so với tổng đơn hàng — Lot chưa nhập Tổng số lượng thì hiển thị "Chưa xác định", theo đúng quy ước chung của FR-21a. **Không có trạng thái riêng** cho "đã đóng thùng xong toàn bộ Lot" — chỉ hiển thị %/nhãn Đủ-Chưa đủ, dùng lại đúng quy ước đã có ở US-21/US-21a (mục 6 quy tắc 18).
- Chi tiết AC: `Documents/BACKLOG-user-story.md` US-26.

**FR-37 — In lại tem thùng khi trạm không còn kế hoạch Running** *(bổ sung 15/12/2026)*
- Khi trạm Đóng thùng không có kế hoạch Running (kế hoạch đã tự Completed khi đủ số lượng, đã Paused, hoặc chưa chọn), hệ thống vẫn cung cấp thùng Completed gần nhất do **chính trạm đó** đóng (theo trạm, không theo Line/kế hoạch) để thao tác In lại thủ công (FR-25) vẫn dùng được, kể cả sau khi tắt/mở lại ứng dụng.
- Có kế hoạch Running thì giữ nguyên cách chọn thùng gần nhất theo (Model, Lot) của kế hoạch đó.
- Không đổi vòng đời kế hoạch (FR-05/FR-05a giữ nguyên).
- Chi tiết AC: `Documents/backlog/US-41-in-lai-tem-thung-khi-khong-con-ke-hoach-running/README.md`.

**FR-38 — Tổ trưởng in lại tem thùng bất kỳ theo Model + Lot + Số thùng** *(bổ sung 15/12/2026)*
- Tổ trưởng (đăng nhập nâng quyền, permission `PackingLabel.Reprint`, mặc định Admin + Supervisor) nhập Model + Lot + Số thùng; hệ thống tìm đúng thùng đã đóng xong (không giới hạn Line/trạm/trạng thái kế hoạch), hiện xem trước rồi in lại. Week không nhập, tự lấy theo mã Lot *(sửa 22/12/2026)*: Lot dạng `POSK2651-xxxx` (chữ + 2 số năm + 2 số tuần + `-`) → tuần 51 dù đóng thùng ở tuần khác; Lot không đúng dạng thì lấy tuần ISO 8601 của ngày đóng. Áp dụng như nhau cho tem in lần đầu và in lại; ngày sản xuất trên tem vẫn là ngày đóng thực tế.
- Chỉ in lại thùng đã có trong dữ liệu, nội dung theo snapshot của thùng; không cho nhập tay số lượng/ngày để in tem tự do. Thùng đang đóng dở không in lại được.
- Dùng lệch in + máy in của trạm đang thao tác; số bản 1–5; lý do in lại không bắt buộc.
- Mọi lần in lại thành công lệnh gọi in (kể cả nút In lại nhanh ở trạm) đều ghi log chỉ thêm: thùng, người/trạm thực hiện, trạm in, thời điểm, số bản, lý do.
- Chi tiết AC: `Documents/backlog/US-42-man-hinh-in-lai-tem-thung-cho-to-truong/README.md`.

**FR-27 — Xác nhận Tổ trưởng trước khi lưu lịch sử scan bị từ chối** *(bổ sung 25/08/2026 — đảo ngược 1 phần FR-10/mục 6 quy tắc 6)*
- Lượt scan bị **hệ thống tự động từ chối** (Trùng tem/FR-08, Chưa qua công đoạn liền trước/FR-08, Đang khóa rework/FR-19, và mọi kết quả từ chối tự động phát sinh sau này — kể cả tại công đoạn "Đóng thùng", xem FR-25) **không còn tự động lưu lịch sử ngay lúc scan**. Hệ thống hiển thị thông báo tại trạm kèm 2 lựa chọn **"Lưu"** và **"Thoát"** (hoặc Esc = Thoát).
- Bấm **"Thoát"**: đóng thông báo ngay, **không lưu bất kỳ bản ghi nào** (kể cả bản ghi audit) — nếu quét lại đúng tem đó, hệ thống kiểm tra lại từ đầu như chưa từng có lượt scan nào trước đó.
- Bấm **"Lưu"**: yêu cầu Tổ trưởng/Admin/Manager đăng nhập xác nhận (re-auth mỗi lần, cùng cơ chế đã dùng ở US-18/US-19). Đăng nhập thành công → lưu 1 bản ghi lịch sử scan đúng theo kết quả/lý do đã hiển thị, kèm danh tính người xác nhận, thời gian **gốc lúc scan** (không phải lúc xác nhận) → thông báo "Lưu thành công" tự động biến mất sau 1-2 giây. Đăng nhập sai/thiếu quyền/Hủy → không lưu gì, có thể thử lại hoặc quay về thông báo gốc.
- **Ngoại lệ — không áp dụng cho lượt Scan NG chủ động (US-18, FR-18)**: người vận hành tự quét sản phẩm lỗi ở Chế độ Scan NG vẫn lưu ngay sau khi xác nhận NG như hiện có, không đổi gì (khác bản chất — đây là hành động chủ động, không phải hệ thống tự động từ chối).
- Các bản ghi lưu qua cơ chế này không tính vào tử số/mẫu số %NG chất lượng ở Andon board (chỉ `Ng` chủ động mới tính, giữ nguyên quy tắc US-18).
- Hệ quả cần lưu ý khi triển khai FR-20 (báo cáo tỷ lệ lỗi): số liệu chỉ phản ánh các lượt lỗi **đã được xác nhận lưu**, không phải toàn bộ lượt lỗi thực tế phát sinh tại trạm.
- Chi tiết AC: `Documents/BACKLOG-user-story.md` US-27.

**FR-39 — Tổ trưởng in lại tem QR đã xác nhận** *(bổ sung 23/12/2026)*
- Tại Trang chủ của mọi trạm, Tổ trưởng (permission `TesterLabel.Reprint`, đăng nhập một lần theo phiên) quét tem QR bị mất chữ/mờ/rách để in lại đúng mã cũ, kể cả tem do trạm khác cấp hoặc kế hoạch đã Completed.
- In ra máy in mặc định, chọn được khổ giấy (tự chọn sẵn khổ khớp mẫu tem). In xong bắt buộc quét tem mới khớp mã ban đầu và xác nhận chữ in rõ mới hoàn tất. Không cấp số mới, không đổi `Scan`/sản lượng/thùng; mỗi lần in lại có lý do và ghi log. Chi tiết: US-45.

**FR-40 — QC xác nhận sợi đầu tiên tại Thông điện 1** *(bổ sung 24/12/2026)*
- Mỗi kế hoạch, sợi đầu tiên thông điện OK tại Thông điện 1 được in tem nhưng CHƯA dán/quét; trạm khóa chờ QC kiểm tra. OK: Tổ trưởng (QC) đăng nhập xác nhận, sau đó dán + quét đúng tem để lưu làm **hàng mẫu** rồi mới chạy tiếp. NG: không cần đăng nhập, thông điện lại thì tự in lại tem cùng số với mã QR mới, QC kiểm tra lại.
- Hàng mẫu lấy số thứ tự bình thường của Lot, không tạo `Scan`, không tính sản lượng, không đi tiếp công đoạn sau, không có trong file log gửi khách. Chi tiết: US-46.

---

## 4. YÊU CẦU PHI CHỨC NĂNG

| Hạng mục | Yêu cầu |
|---|---|
| Hiệu năng | Xử lý 1 lượt scan (kiểm tra + ghi nhận + phản hồi UI) trong ≤ 500ms trong điều kiện mạng LAN nội bộ bình thường |
| Real-time | Độ trễ cập nhật số liệu qua SignalR tới các màn hình liên quan ≤ 1 giây kể từ khi có scan mới |
| Độ tin cậy | Không được để mất dữ liệu lượt scan trong mọi tình huống — kể cả mất mạng tạm thời, mất điện, hoặc crash ứng dụng đột ngột — thông qua cơ chế hàng đợi cục bộ ghi trước (write-ahead) tại FR-16. Không cho phép scan "treo" không rõ trạng thái; mọi lượt scan luôn ở 1 trong 3 trạng thái rõ ràng: OK / NG / Chờ đồng bộ |
| Bảo mật | Đăng nhập theo tài khoản/phân quyền; toàn bộ giao tiếp API qua HTTPS |
| Khả năng mở rộng | Thêm Line mới, trạm mới, công đoạn mới chỉ bằng cấu hình, không cần sửa/deploy lại code |
| Khả năng phục hồi | Ứng dụng WPF tự kết nối lại (HTTP, SignalR, COM) sau khi mất kết nối, không cần khởi động lại thủ công |
| Khả năng bảo trì | Tuân thủ 3-layer, SOLID, Unit of Work để dễ viết unit test, dễ thay đổi từng phần độc lập |

---

## 5. YÊU CẦU GIAO DIỆN

### 5.1 Giao diện phần cứng
- **Máy scan tem**: giao tiếp qua **chế độ keyboard-wedge (HID Keyboard giả lập bàn phím)** — **quyết định lại 17/08/2026** (trước đó bản SRS gốc yêu cầu đọc trực tiếp qua thư viện HID theo VendorID/ProductID, xem lý do đổi tại mục 6 quy tắc 7 và mục 8.1 dòng liên quan "trạm gộp nhiều công đoạn"). Vì mọi trạm triển khai đầu đều chỉ có 1 máy scan/1 công đoạn trên 1 PC (không có tình huống nhiều màn hình/nhiều công đoạn tranh nhau focus cửa sổ), keyboard-wedge là lựa chọn đơn giản, không cần thư viện HID riêng, chấp nhận được. **Đánh đổi đã biết và được chấp nhận**: input từ máy quét và input gõ tay/dán từ bàn phím thật là **không thể phân biệt được** ở tầng phần mềm (cùng là sự kiện bàn phím) — xem cơ chế bù trừ ("chế độ nhập tay/test") ngay dưới đây. Nếu về sau phát sinh trạm gộp nhiều công đoạn/nhiều màn hình trên 1 PC (mục 6 quy tắc 7), **phải** chuyển sang đọc trực tiếp HID theo VendorID/ProductID cho đúng tình huống đó.
- **Chế độ nhập tay/test (`EnableManualScanInput`)**: cấu hình cục bộ theo từng trạm (Options pattern, đọc từ `appsettings.json` tại trạm — cùng quy ước với `NgModeTimeoutSeconds` và section `Tester` của máy thông điện, xem CLAUDE.md mục "Cấu hình"), **mặc định `false`** ở mọi trạm. Khi `true`: hiển thị rõ ràng 1 khu vực nhập tay mã tem trên màn hình trạm (khác với ô ẩn bắt input máy quét), kèm banner cảnh báo "ĐANG BẬT CHẾ ĐỘ NHẬP TAY" luôn hiển thị để không ai vô tình quên đang bật — dùng khi kiểm thử/demo mà chưa có máy quét vật lý. Do keyboard-wedge không phân biệt được nguồn input (xem trên), cờ này **không phải cơ chế chặn** gõ tay ở tầng kỹ thuật (máy quét vẫn gửi qua đúng kênh bàn phím dù cờ tắt) — mục đích chính là **giảm rủi ro vô tình lẫn dữ liệu giả vào production** bằng cách bắt buộc thao tác bật rõ ràng + cảnh báo trực quan, không phải bảo mật tuyệt đối. **Tuyệt đối không bật cờ này ở trạm production thật** — chỉ dùng ở môi trường dev/staging tách biệt dữ liệu sản xuất thật.
- **Máy thông điện (ESP32)**: giao tiếp Serial qua cổng UART0 (cổng USB ghi "UART" trên DevKitC-1), 115200 baud 8N1, mở cổng với DTR = RTS = false. Giao thức dòng text `#LỆNH,KEY=VALUE...\n` (`#PING`/`#PONG`, `#RESULT`, `#BIND`/`#BIND_OK`/`#BIND_FAIL`, `#SAVED`/`#UNLOCKED`, `#DISCARD`/`#VOID`, `#HELLO`, `#ERR`) — đặc tả đầy đủ tại `Documents/spec-firmware-app-link.md` mục 4 (nguồn chân lý). Cấu hình cổng/baud/timeout ở `appsettings.json` cục bộ tại từng trạm (section `Tester`). Đầu quét QR: keyboard-wedge (HID bàn phím) như mục trên.

### 5.2 Giao diện phần mềm
- **Màn hình trạm (WPF)**: hiển thị số lượng scan hiện tại, chỉ số âm/dương (màu sắc rõ ràng, chữ lớn, dễ nhìn từ xa), ô nhập/nhận tín hiệu scan, thông báo lỗi khi scan không hợp lệ.
- **Màn hình cấu hình (Admin/Tổ trưởng)**: quản lý danh mục Line, công đoạn, kế hoạch, trình tự công đoạn (kéo-thả).
- **Màn hình báo cáo**: bảng/biểu đồ sản lượng theo Line, theo thời gian.
- **API**: RESTful, trả JSON, có tài liệu Swagger đi kèm.

---

## 6. QUY TẮC NGHIỆP VỤ CHỐT (tổng hợp)

Đây là các quyết định nghiệp vụ đã thống nhất qua quá trình trao đổi, liệt kê lại để tránh hiểu sai:

1. Một server trung tâm phục vụ nhiều Line; mỗi Line có bộ công đoạn và trình tự cấu hình độc lập — **trình tự này thuộc về Line (FR-03), cấu hình 1 lần, dùng chung cho mọi kế hoạch sản xuất chạy trên Line đó, KHÔNG cấu hình lại riêng theo từng kế hoạch** (chốt lại 17/08/2026, sửa hiểu sai trước đó khi FR-03/US-03 bản đầu viết nhầm thành "áp dụng cho từng kế hoạch").
2. Công đoạn là danh mục dùng chung (master) cho toàn hệ thống, không thuộc riêng 1 Line.
3. **Chống trùng tem xét theo `(Mã tem, Công đoạn)` trên toàn hệ thống** — không theo Line/kế hoạch. Cùng 1 công đoạn không được scan 2 lần dù ở Line khác nhau; khác công đoạn thì Line nào cũng được.
4. Kiểm tra "đã qua công đoạn liền trước" cũng tra cứu toàn hệ thống, không giới hạn theo Line.
5. Sản lượng/giờ = `3600 / Takt time`; chỉ số âm/dương = Sản lượng thực tế lũy kế − Sản lượng kế hoạch lũy kế, tính riêng theo từng Line/kế hoạch/công đoạn.
6. Lượt scan OK luôn được lưu lịch sử ngay lập tức. **Sửa lại 25/08/2026 (FR-27, đảo ngược 1 phần)**: lượt scan bị hệ thống **tự động từ chối** (trùng tem/chưa qua công đoạn trước/đang khóa rework/...) chỉ được lưu lịch sử khi Tổ trưởng/Admin/Manager đăng nhập xác nhận "Lưu" — bấm "Thoát" thì không có bản ghi nào, kể cả audit. Lượt Scan NG **chủ động** (US-18, người vận hành tự quét sản phẩm lỗi) không thuộc thay đổi này, vẫn luôn lưu ngay sau khi xác nhận.
7. Với trạm gộp nhiều công đoạn trên 1 PC (nhiều màn hình): bắt buộc mỗi màn hình chạy 1 tiến trình riêng, mỗi công đoạn có máy scan/Arduino riêng biệt. **Cập nhật 17/08/2026**: các trạm triển khai đầu đều chỉ 1 máy scan/1 công đoạn/1 PC nên tạm dùng keyboard-wedge (mục 5.1) — quy tắc "đọc trực tiếp HID theo VendorID/ProductID thay vì keyboard-wedge" ở đây chỉ **bắt buộc áp dụng lại** nếu/khi thực tế phát sinh trạm gộp nhiều công đoạn/nhiều màn hình (lúc đó keyboard-wedge không phụ thuộc được cửa sổ đang active để mỗi process chỉ lắng nghe đúng thiết bị của công đoạn mình, sẽ ghi nhầm dữ liệu giữa các công đoạn).
8. Khi tắt/mở lại ứng dụng (bình thường hoặc do crash/mất điện), phải khôi phục lại đúng trạng thái phiên làm việc (kế hoạch, số lượng, chỉ số +/-) và **không được mất bất kỳ lượt scan nào** đã thực hiện trước khi tắt, kể cả lượt chưa kịp gửi lên server — xử lý bằng hàng đợi cục bộ ghi trước (FR-16), hiển thị rõ trạng thái "Chờ đồng bộ" cho các lượt chưa được server xác nhận.
9. Sản phẩm bị đánh giá NG về chất lượng phải được **chủ động scan NG kèm lý do lỗi** (không phải hệ thống tự suy luận), bị khóa lại tại công đoạn đó, và chỉ được scan lại sau khi **Tổ trưởng xác nhận mở khóa rework** — không giới hạn số lần lặp lại. Toàn bộ lịch sử các lần NG/OK tại cùng công đoạn đều được lưu lại, không ghi đè.
10. Với công đoạn có máy thông điện (cờ `UseArduino` theo trạm) khi công tắc "Đang sử dụng máy thông điện" BẬT (**viết lại 12/10/2026**): **thông điện TRƯỚC, quét QR SAU**. Máy chỉ gửi kết quả OK (NG máy không gửi gì, không khóa); khi OK máy khóa chờ quét tem. Tem phải qua kiểm tra FR-08 (trùng tem toàn hệ thống theo `(TagCode, Stage)`, công đoạn liền trước, khóa rework) **trước khi** gửi `BIND` xuống máy; chỉ sau khi server commit bản ghi `Scan` mới gửi `SAVED` để mở khóa máy. Tem bị từ chối → không `BIND`, máy vẫn khóa, banner Lưu/Thoát của FR-27 áp dụng. Công tắc do Tổ trưởng bật/tắt (bắt buộc lý do, có log), lưu trên server. Công tắc TẮT hoặc trạm không có máy: luồng scan thường; riêng trạm có máy mà công tắc TẮT lưu `Result = Ok` kèm `TesterMode = Bypass`, **tính là đã qua công đoạn**. Dây NG xử lý bằng Chế độ Scan NG + Mở khóa rework (quy tắc 9). Không còn timeout 45 giây, không còn suy luận NG. Trạm có máy thông điện không áp dụng hàng đợi offline (FR-16). Tại 1 thời điểm chỉ có tối đa 1 kết quả đang chờ.
11. Mỗi Line có thể cấu hình **khung giờ nghỉ riêng** (nghỉ trưa, nghỉ giữa giờ…), áp dụng chung cho mọi kế hoạch chạy trên Line đó (FR-01). Sản lượng kế hoạch lũy kế hiển thị tại màn hình trạm **dừng tăng trong lúc nghỉ**, tính tiếp sau khi hết nghỉ (FR-09a) — không ảnh hưởng đến công thức sản lượng chuẩn/giờ gốc (FR-06).
12. Mỗi cặp (Kế hoạch, Công đoạn) có vòng đời trạng thái riêng `Draft/Running/Paused/Completed/Cancelled` (FR-05a) thay vì 1 cờ bật/tắt chung cho cả kế hoạch — cho phép tạm dừng và chạy lại nhiều lần mà không mất/nhầm tiến độ (tính động từ lịch sử scan OK), đồng thời cho phép từng công đoạn của cùng 1 kế hoạch **đóng độc lập** (vd công đoạn A chạy đủ số lượng thì tự đóng `Completed` dù công đoạn B, C của cùng kế hoạch chưa đủ). Ràng buộc "1 kế hoạch `Running` tại 1 thời điểm" (FR-05) áp dụng theo cặp **(Line, Công đoạn)**, không theo cả Line — công đoạn A của 1 Line được phép chuyển sang kế hoạch mới trong khi công đoạn B, C của cùng Line vẫn đang chạy/tạm dừng kế hoạch cũ, đúng thực tế dây chuyền có WIP giữa các trạm.
13. Tổ trưởng có thể cấu hình/áp dụng kế hoạch cho **bất kỳ công đoạn nào cùng Line**, không giới hạn theo công đoạn vật lý của trạm đang thao tác — màn hình "Chọn kế hoạch" (mục 5.2) cho chọn Công đoạn độc lập với công đoạn của trạm hiện tại, phục vụ Tổ trưởng quản lý nhiều công đoạn từ 1 vị trí.
14. Lịch sử scan (`Scan`) lưu **snapshot** Khách hàng/Model/Lot/Revision/Số lượng kế hoạch/Takt time tại đúng thời điểm scan (FR-10), không tra cứu động qua kế hoạch hiện tại. Để snapshot này luôn đúng, khi kế hoạch đã có ít nhất 1 bản ghi scan, hệ thống **khóa tuyệt đối** Khách hàng/Model/Lot/Revision của kế hoạch đó — không cho sửa dưới bất kỳ hình thức nào (kể cả Confirm), khác với Số lượng/Takt time vẫn cho sửa kèm xác nhận (FR-05). Nhập sai các trường bị khóa sau khi đã có scan → tạo kế hoạch mới, không sửa kế hoạch cũ.
15. **"Tổng số lượng Lot" là dữ liệu nhập tay độc lập** (entity `Lot`, field `TotalQuantity`), KHÔNG suy ra bằng
    cách cộng (SUM) `PlannedQuantity` của các `ProductionPlan` cùng Lot — quyết định lại 19/08/2026 (đã chốt với
    Ban quản lý), thay thế hướng SUM đã chốt tạm 18/08/2026 sau khi xác nhận SUM sai bản chất nghiệp vụ. Bắt buộc
    nhập khi tạo kế hoạch cho Lot hoàn toàn mới; sửa giảm xuống dưới số đã chạy thực tế chỉ cảnh báo + xác nhận,
    không chặn cứng (xem FR-21a).
16. Công đoạn **"Đóng thùng"** (FR-24/FR-25/FR-26, bổ sung 20/08/2026) là 1 công đoạn bình thường trong danh mục/trình tự công đoạn — dùng lại nguyên vẹn FR-08 (chống trùng tem + kiểm tra công đoạn liền trước), **không có ngoại lệ ghi đè nào** (đúng quy tắc mặc định "từ chối cứng, không cho ghi đè" ở mục 8.1 — quyết định lại 20/08/2026, đảo ngược thiết kế nháp ban đầu). **Sửa lại 25/08/2026 (FR-27, đảo ngược lần nữa)**: khi tem trùng bị từ chối tại công đoạn này, việc lưu lịch sử dùng chung cơ chế Lưu/Thoát của FR-27 — Supervisor đăng nhập bấm "Lưu" mới tạo bản ghi (kèm danh tính người xác nhận), bấm "Thoát" thì không có bản ghi nào cả, kể cả audit. Không còn cơ chế audit riêng "luôn lưu Scan + xác nhận-đã-biết tùy chọn" như bản gốc 20/08/2026. Không áp dụng cơ chế này cho bất kỳ công đoạn nào khác ngoài phạm vi chung của FR-27.
17. Cấu hình **Quy cách đóng gói** (FR-24, entity cấu hình theo Model) khi bị sửa trong lúc 1 thùng tại "Đóng thùng" đang đóng dở: **không hồi tố** — thùng đang dở tiếp tục dùng đúng số lượng mục tiêu đã snapshot tại thời điểm MỞ thùng đó, quy cách mới chỉ áp dụng cho thùng MỞ SAU thời điểm sửa (quyết định 20/08/2026, cùng tinh thần snapshot đã áp dụng cho `Scan` — mục 6 quy tắc 14).
18. Tiến độ đóng thùng theo Lot (FR-26, US-26) **không có trạng thái riêng** đánh dấu "đã đóng thùng xong toàn bộ Lot" — chỉ hiển thị % hoàn thành và nhãn **Đủ/Chưa đủ**, dùng lại đúng quy ước đã có ở báo cáo Lot-centric (US-21/AC6, US-21a) để nhất quán toàn hệ thống, không phát sinh khái niệm "hoàn thành" mới song song với `PlanStatus.Completed` (vốn tính theo từng cặp Kế hoạch-Công đoạn, không phải theo Lot — quyết định 20/08/2026).
19. Cấu hình Quy cách đóng gói (FR-24) so khớp với `ProductionPlan.Model` theo kiểu **không phân biệt hoa/thường, tự động trim khoảng trắng thừa** (không so chuỗi tuyệt đối như bản nháp ban đầu), kèm gợi ý autocomplete Model đã có cấu hình khi nhập tại US-24 — **chỉ áp dụng riêng cho bước tra cứu cấu hình đóng gói này**, KHÔNG thay đổi cách `ProductionPlan.Model` được lưu/hiển thị/so khớp ở bất kỳ nơi nào khác trong hệ thống (báo cáo, Andon board, US-05...) — vẫn giữ nguyên free-text, không tách thành danh mục Model riêng (quyết định 20/08/2026).
20. Khi máy in gặp lỗi lúc đủ số lượng để in tem thùng (FR-25/FR-26): hệ thống **không chặn** việc tiếp tục đóng thùng kế tiếp — cơ chế in (Excel COM automation) chỉ phát hiện và báo lỗi được ở mức lệnh gọi in (thiếu template/Excel/máy in), không phát hiện được lỗi vật lý (kẹt/hết giấy) sau khi đã gửi lệnh in. Luôn có sẵn thao tác **In lại thủ công** để Operator/Tổ trưởng chủ động in bù khi phát hiện tem chưa ra giấy (quyết định 20/08/2026).
21. Lượt scan bị **hệ thống tự động từ chối** (FR-27, bổ sung 25/08/2026) chỉ được lưu lịch sử khi Tổ trưởng/Admin/Manager đăng nhập xác nhận "Lưu" — bấm "Thoát"/Esc thì không lưu bất kỳ bản ghi nào, kể cả audit; áp dụng đồng nhất cho MỌI loại lỗi tự động (trùng tem, chưa qua công đoạn trước, đang khóa rework, kể cả tại công đoạn "Đóng thùng" — **thay thế hẳn** cơ chế audit riêng cũ của quy tắc 16), không phân biệt theo từng loại. Không áp dụng cho lượt Scan NG chủ động (US-18) — quy tắc 9 giữ nguyên.
22. Tại trạm **Thông điện** (công đoạn đầu tiên, FR-29, bổ sung 05/11/2026): tem QR do hệ thống **sinh và in** sau khi máy báo OK; chỉ lưu `Scan` OK khi mã quét **trùng mã vừa in**. Số thứ tự tem theo **Lot trên toàn hệ thống**, chỉ đếm OK, **không bỏ số** — tem đã in mà chưa quét được giữ "chờ dán" và dùng lại cho dây OK kế tiếp; chỉ khi Tổ trưởng Hủy tem (để đổi kế hoạch) số đó mới bị bỏ trống. In lại luôn cùng mã. In tay ở Bypass cần Tổ trưởng duyệt từng tem và được lưu cờ In tay.
23. Bố cục tem thông điện (FR-31, bổ sung 05/11/2026) và lệch in theo trạm **chỉ ảnh hưởng hình thức bản in** — đổi bố cục/lệch không bao giờ đổi `TagCode`, số thứ tự, bản ghi tem hay `Scan` đã có; In lại dùng bố cục hiện tại nhưng luôn cùng mã. "In thử" không cấp số, không sinh bản ghi tem.
24. Revision của kế hoạch là **bắt buộc** (FR-32, chốt 05/12/2026). Revision chỉ ảnh hưởng **chữ Model in trên tem** (ghép liền sau mã sản phẩm) và hiển thị Andon — **không bao giờ** đưa vào `TagCode`/QR. Tem in lại giữ Revision lúc cấp. Kế hoạch cũ trống Revision phải bổ sung trước khi Áp dụng/cấp tem; đây là trường hợp duy nhất được sửa Revision sau khi kế hoạch đã có scan.
25. **Thông điện 2 lần** (FR-33, chốt 11/12/2026): TĐ1 và TĐ2 là 2 công đoạn riêng liên tiếp; TĐ2 không in tem, chỉ quét tem TĐ1; dây chưa qua TĐ1/TĐ2 bị chặn bằng quy tắc "đã qua công đoạn liền trước" (quy tắc 4). Tại trạm thông điện lần 2 đang dùng máy, quét bị từ chối **không lưu lịch sử scan** (ngoại lệ của quy tắc 6/21) và App tự hủy kết quả máy.
26. **Log thông điện** (FR-34, chốt 11/12/2026) là bảng riêng, độc lập với lịch sử scan: mỗi kết quả máy gửi về = đúng 1 dòng `OK`/`NG`/`REJECTED`; NG không có mã tem; lượt máy mất kết nối và lượt Bypass không có trong log. Tại trạm có máy đang BẬT công tắc, NG **không** dùng Scan NG/Rework — sửa xong thông điện lại OK là quét được (thay quy tắc 9/10 cho các trạm này).
27. **Mẫu chuẩn máy thông điện** (FR-35, chốt 11/12/2026) do Tổ trưởng xác nhận mỗi lần Áp dụng kế hoạch và mỗi khi GM trên máy đổi; không đăng ký cố định mẫu ↔ Model. Chưa xác nhận thì không ghi log, không cho quét.
28. **Người vận hành theo (Kế hoạch, Công đoạn)** (US-39, chốt 14/12/2026): người vận hành là dữ liệu của cặp (Kế hoạch, Công đoạn) — `ProductionPlanStage.OperatorNames`, không phải của cả `ProductionPlan`. Sửa ở công đoạn nào chỉ đổi công đoạn đó. Tại trạm, Tổ trưởng chỉ sửa người vận hành của **công đoạn của trạm đó** (làm rõ quy tắc 13). `Scan.OperatorNames`, `TesterTestLog.OperatorNames`, Andon board, báo cáo Lot, tem đóng thùng đều lấy theo công đoạn của lượt scan/trạm. Lịch sử đã snapshot không bị sửa. Công đoạn chưa khai báo thì trống (cảnh báo khi Áp dụng, không chặn). Đổi giữa chừng khi đã có scan thì cần xác nhận.
29. **In lại tem thùng** (FR-37/FR-38, chốt 15/12/2026): tem thùng luôn in lại được từ snapshot của thùng, không phụ thuộc trạng thái kế hoạch — việc kế hoạch tự Completed khi đủ số lượng không làm mất khả năng in lại. Chỉ in lại thùng đã đóng xong có thật trong dữ liệu (tìm theo Model + Lot + Số thùng), không in tem tự do. Mọi lần in lại đều ghi log.
30. **Xoá log thông điện có kiểm soát** (US-44, chốt 21/12/2026) — **ngoại lệ có kiểm soát** của quy tắc "mọi lượt scan đều lưu lịch sử, không có scan biến mất" (quy tắc 6/21): người có quyền `TesterLog.Delete` (mặc định **chỉ Admin**) được xoá dòng log thông điện (OK/NG, kèm `Scan` liên kết) của tem in lỗi khỏi sản lượng, **bắt buộc có lý do** (tự do, ≤200 ký tự). Không xoá mềm: snapshot dòng log + `Scan` được chép sang bảng lưu trữ `TesterLogDeletion` (kèm người xoá, thời điểm, lý do) rồi xoá khỏi bảng gốc trong cùng 1 giao dịch (all-or-nothing) — nên số OK/NG, Andon, báo cáo, Excel nội bộ + gửi khách đều không còn tính. Bảng lưu trữ chỉ để truy vết (xem ở mục menu riêng "Lịch sử xoá log thông điện", `TesterLogDeletion.View`, mặc định chỉ Admin), không dùng để đếm/xuất, không có API phục hồi. Chặn xoá khi tem đã quét ở công đoạn đứng sau (phải xoá từ công đoạn sau về trước; công đoạn thường đứng sau thông điện chưa hỗ trợ) hoặc đã vào thùng. `GeneratedTag` chuyển `Cancelled`, `LotTagCounter` không giảm (Lot chấp nhận nhảy số). Lot/kế hoạch đã Completed vẫn xoá được.
31. **In lại tem QR đã xác nhận** (FR-39/US-45, chốt 23/12/2026): in ở trạm nào cũng được, luôn cùng mã, chỉ với tem Đã xác nhận có thật trong hệ thống; tem Đã hủy không in lại được. Tổ trưởng đăng nhập một lần theo phiên; quy định duyệt từng lần của FR-29 chỉ áp dụng cho tem Chờ dán trên Andon.
32. **Hàng mẫu sợi đầu tiên** (FR-40/US-46, chốt 24/12/2026): 1 lần cho mỗi kế hoạch, không làm lại khi tạm dừng/chạy lại hay cài lại mẫu trên máy. Chưa được QC (= Tổ trưởng) xác nhận OK thì Thông điện 1 không cấp tem mới, không lưu `Scan`. Hàng mẫu không bao giờ tính vào số lượng đã chạy. NG làm lại vẫn dùng đúng số thứ tự đó (mã QR mới), không bỏ trống số.
33. **Chặn quét tem sai Model** (FR-08/US-47, chốt 26/12/2026): so mã sản phẩm trong tem SELIM với Model của kế hoạch ở mọi công đoạn. Không so Lot, nên 2 Lot cùng Model quét lẫn nhau vẫn không bị phát hiện.

**Bổ sung 19/08/2026**: `Scan` snapshot thêm `OperatorNames` (Tên nhân viên vận hành, free-text — xem mục 8.1 "Trường Tên nhân viên") theo đúng cơ chế snapshot trên, nhưng field này **KHÔNG** thuộc nhóm bị khóa tuyệt đối — Tổ trưởng vẫn sửa người vận hành của từng công đoạn (cặp Kế hoạch-Công đoạn, quy tắc 28), nếu đã có scan thì cần xác nhận, (không phải dữ liệu định danh lô hàng như Customer/Model/Lot/Revision), giống cách Số lượng/Takt time được sửa: việc sửa sau này không ảnh hưởng snapshot đã lưu ở các lượt scan trước đó. Từ 14/12/2026 giá trị này theo từng công đoạn, không còn dùng chung cả kế hoạch.

---

## 7. TIÊU CHÍ NGHIỆM THU (Acceptance Criteria — trích các mục trọng yếu)

| # | Kịch bản kiểm thử | Kết quả mong đợi |
|---|---|---|
| AC-01 | Scan tem A tại công đoạn "Lắp ráp" Line 1, sau đó scan tem A tại công đoạn "Lắp ráp" Line 2 | Lần 2 bị từ chối, báo "Trùng tem tại công đoạn này" |
| AC-02 | Scan tem A tại "Lắp ráp" Line 1, sau đó scan tem A tại "Thông điện" Line 2 | Lần 2 được chấp nhận (khác công đoạn, khác Line hợp lệ) |
| AC-03 | Scan tem B tại "Thông điện" trong khi chưa từng scan "Lắp ráp" ở bất kỳ Line nào | Bị từ chối, báo rõ "Chưa qua công đoạn: Lắp ráp" |
| AC-04 | Nhập takt time = 30 giây | Hệ thống hiển thị sản lượng chuẩn = 120 sản phẩm/giờ |
| AC-05 | Sản lượng thực tế cao hơn kế hoạch lũy kế | Chỉ số hiển thị dương, màu xanh |
| AC-06 | Mất kết nối mạng giữa trạm và server trong lúc scan | Ứng dụng báo lỗi rõ ràng, không ghi nhận lượt scan "treo"; tự kết nối lại khi mạng phục hồi |
| AC-07 | Thêm 1 công đoạn mới vào kế hoạch đang chạy | Trình tự công đoạn cập nhật ngay, không cần deploy lại phần mềm |
| AC-08 | 2 trạm scan gần như đồng thời cho 2 tem khác nhau | Cả 2 được ghi nhận đúng, không lẫn dữ liệu giữa 2 trạm |
| AC-09 | Tắt ứng dụng bình thường rồi mở lại | Hiển thị lại đúng kế hoạch, số lượng, chỉ số +/- như trước khi tắt, không cần chọn lại cấu hình |
| AC-10 | Ngắt mạng/rút điện đột ngột ngay sau khi công nhân scan 1 tem (trước khi có phản hồi từ server), sau đó khởi động lại ứng dụng | Lượt scan đó vẫn còn trong hàng đợi cục bộ ở trạng thái "Chờ đồng bộ", tự động gửi lại lên server khi có mạng, không yêu cầu scan lại tem, và không bị ghi nhận trùng 2 lần trên server |
| AC-11 | Scan tem hợp lệ (kết quả OK) | Hiển thị thông báo xác nhận đã lưu kèm mã tem, tự động biến mất sau 1–2 giây, không che số liệu chính, không chặn thao tác scan tiếp theo |
| AC-12 | Scan tem bị từ chối (trùng tem hoặc chưa qua công đoạn trước) | Hiển thị thông báo lỗi rõ ràng, khác biệt màu sắc/âm thanh so với thông báo OK, yêu cầu người vận hành xác nhận đã đọc trước khi tắt |
| AC-13 | Người vận hành chọn "Scan NG", quét tem, chọn lý do lỗi | Ghi nhận NG kèm lý do; tem bị khóa, không thể scan sang công đoạn kế tiếp |
| AC-13b | Bấm nút NG (hoặc quét mã NG cố định) để kích hoạt Chế độ Scan NG | Giao diện đổi rõ rệt (nền đỏ, thông báo lớn), chờ quét tem sản phẩm lỗi |
| AC-13c | Kích hoạt Chế độ Scan NG nhưng không quét tem nào trong 30 giây | Tự động quay về Chế độ Scan OK mặc định, không ảnh hưởng lượt scan bình thường tiếp theo |
| AC-14 | Công nhân cố gắng tự scan lại tem vừa bị NG (chưa được Tổ trưởng mở khóa) | Hệ thống từ chối, báo "Sản phẩm đang chờ mở khóa rework" |
| AC-15 | Tổ trưởng mở khóa rework cho tem, công nhân scan lại và đạt | Ghi nhận thêm 1 bản ghi OK mới (không ghi đè bản ghi NG cũ), tem được phép sang công đoạn kế tiếp |
| AC-17 | Trạm có máy, công tắc BẬT; dây trên jig thông điện OK (máy gửi `#RESULT`) | Máy khóa; App hiện chữ lớn "OK — QUÉT MÃ QR TRÊN DÂY"; chưa lưu bản ghi nào; máy không tự thông điện lại |
| AC-18 | Đang chờ quét; quét tem hợp lệ | Gửi `BIND` → nhận `BIND_OK` → lưu `Scan` (`Result = Ok`, `TesterMode = Tester`) → chỉ sau khi server commit mới gửi `SAVED` → nhận `UNLOCKED`, về "Sẵn sàng"; retry trùng `(WorkStationId, TesterBootId, TesterSeq)` trả bản ghi cũ, không tạo bản ghi thứ hai |
| AC-19 | Đang chờ quét; quét tem bị từ chối (trùng tem/chưa qua công đoạn trước/khóa rework) | Không gửi `BIND`, máy vẫn khóa, App ở lại trạng thái chờ quét; luồng banner Lưu/Thoát của FR-27 áp dụng (AC-37) |
| AC-19b | Dây NG vẫn còn trên jig, người vận hành quét QR theo luồng thường | Máy trả `BIND_FAIL,REASON=NG`; App hiện "DÂY NG — dùng chế độ Scan NG", không lưu, ghi event log `SCAN_ON_NG`; dây NG xử lý bằng Chế độ Scan NG + Mở khóa rework (AC-13, AC-15) |
| AC-19c | Đang chờ quét; người vận hành rút dây khỏi jig | Máy gửi `VOID,REASON=REMOVED`; không có bản ghi `Scan`; ghi event log `VOID_REMOVED`; báo "Dây đã bị rút — thông điện lại" |
| AC-20 | Trạm không có máy (`UseArduino = false`), hoặc có máy nhưng công tắc TẮT | Luồng scan thường (FR-07/FR-08/FR-18/FR-27), App đóng cổng COM, không PING; riêng trạm có máy mà công tắc TẮT: lưu `Result = Ok` kèm `TesterMode = Bypass`, tính là đã qua công đoạn (công đoạn sau scan tiếp được, tính vào ACTUAL), không banner BYPASS, báo cáo lọc riêng được |
| AC-20b | Mất kết nối máy (mất PONG quá 5 giây / rút cáp) | Banner đỏ "MẤT KẾT NỐI MÁY THÔNG ĐIỆN", chặn quét; tự kết nối lại mỗi 2 giây; nối lại thì đồng bộ theo `HELLO`/`BOOT`/`PONG` (reset → `VOID_REBOOT`; máy đã hủy → `VOID_LINK_LOST`) |
| AC-20c | Tổ trưởng (permission `TesterResult.Discard`) bấm "Hủy kết quả" khi đang chờ quét | Gửi `DISCARD`, máy trả `VOID,REASON=DISCARD`, ghi log `VOID_DISCARD` kèm người duyệt; không có bản ghi `Scan`. Người vận hành thường không hủy được |
| AC-20d | Trạm có máy, mất kết nối server khi đang lưu (sau `BIND_OK`) | Không gửi `SAVED`, máy vẫn khóa; hiện "Thử lại"; Tổ trưởng có thể Hủy; không dùng hàng đợi offline; có mạng lại, "Thử lại" thành công → `SAVED` → `UNLOCKED` |
| AC-20e | Tổ trưởng đổi công tắc "Đang sử dụng máy thông điện" | Bắt buộc đăng nhập Tổ trưởng (permission `TesterMode.Change`) và chọn lý do; thiếu quyền/không lý do/Hủy → không đổi; đổi thành công → ghi log đổi chế độ (trạm, từ/đến, lý do, người duyệt) |
| AC-21 | Mất mạng/server tạm ngưng trong lúc trạm đang có nhiều bản ghi ở trạng thái "Chờ gửi" | Không chặn scan; tiến trình nền tiếp tục thử gửi lại định kỳ; khi kết nối phục hồi, toàn bộ bản ghi tồn đọng tự động đồng bộ theo đúng thứ tự thời gian, không cần thao tác thủ công |
| AC-22 | Xuất báo cáo tổng hợp theo bộ lọc đã chọn | Tải về file Excel (.xlsx) đúng dữ liệu đã lọc |
| AC-24 | Line có cấu hình nghỉ trưa 12:00–13:00, thời điểm hiện tại đang trong khung giờ này | Sản lượng kế hoạch lũy kế trên màn hình trạm giữ nguyên giá trị tại 12:00, không tăng thêm cho tới 13:00 |
| AC-25 | Bảng theo dõi theo giờ tại màn hình trạm có mốc 12:35 (nằm trong khung nghỉ trưa 12:00–13:00) | Dòng 12:35 vẫn hiển thị bình thường; cột PLAN = giá trị lũy kế tại 12:00 (không cộng thêm phần rơi vào giờ nghỉ) |
| AC-26 | Kế hoạch Lot A (SL 1000) đang `Running`, đã scan OK 400 sản phẩm tại công đoạn X, Tổ trưởng bấm "Tạm dừng" | Kế hoạch chuyển `Paused`, không mất tiến độ; Line có thể Áp dụng kế hoạch khác |
| AC-27 | Vài ngày sau, Tổ trưởng mở màn hình "Chọn kế hoạch", chọn lại Lot A (đang `Paused`) | Hiển thị rõ "Đã chạy 400/1000 — còn 600" (tính động từ lịch sử scan OK), không hiển thị nhầm như còn nguyên 1000 |
| AC-28 | Tổ trưởng bấm "Đóng kế hoạch" cho 1 lot đang `Paused` chưa đủ số lượng | Hệ thống yêu cầu xác nhận trước khi chuyển sang `Cancelled`, nêu rõ số lượng còn thiếu |
| AC-29 | Model chưa được cấu hình Quy cách đóng gói (FR-24), Operator cố scan tem đầu tiên tại "Đóng thùng" | Hệ thống chặn, báo lỗi yêu cầu cấu hình Quy cách đóng gói cho Model trước, không ghi nhận lượt scan là hợp lệ |
| AC-30 | Quy cách đóng gói = 50, thùng hiện tại vừa được quét đủ 50 tem OK | Tự động in 1 tem dán thùng theo mẫu đã cấu hình cho Model, số thùng (BoxNo) tăng thêm 1, bộ đếm reset về 0 |
| AC-31 | Tem đã được quét OK tại "Đóng thùng" trước đó, Operator quét lại đúng tem đó | Bị từ chối ngay theo đúng FR-08 (không ghi đè) — **sửa lại 25/08/2026 (FR-27)**: hiển thị thông báo Lưu/Thoát, CHƯA lưu gì; chỉ lưu lịch sử kèm danh tính người xác nhận khi Supervisor đăng nhập bấm "Lưu"; bấm "Thoát" thì không lưu gì cả (kể cả audit) — KHÔNG cộng thêm số lượng vào thùng hiện tại, KHÔNG tạo thêm bản ghi OK trong mọi trường hợp (mục 6 quy tắc 21, thay thế quy tắc 16 bản gốc) |
| AC-32 | Kế hoạch đã đóng dở 1 số thùng tại "Đóng thùng", tắt/mở lại ứng dụng tại trạm | Hiển thị đúng số thùng hiện tại và số lượng đã quét dở của thùng đó, không yêu cầu nhập lại số thùng |
| AC-33 | Thùng hiện tại đang đóng dở (vd 3/10), Admin/Tổ trưởng sửa Quy cách đóng gói của Model đó thành 8 (FR-24) | Thùng đang dở vẫn tiếp tục tính đủ ở mốc 10 (giá trị snapshot lúc mở thùng), không đổi giữa chừng; quy cách 8 chỉ áp dụng cho thùng mở sau đó (mục 6 quy tắc 17) |
| AC-34 | Cấu hình đóng gói ghi Model "ABC-123", kế hoạch sản xuất ghi "abc-123 " (khác hoa/thường, dư khoảng trắng) | Hệ thống vẫn khớp đúng cấu hình đóng gói cho kế hoạch đó (so khớp không phân biệt hoa/thường, tự trim) — chỉ áp dụng cho bước tra cứu này, không đổi cách hiển thị/lưu Model ở nơi khác (mục 6 quy tắc 19) |
| AC-35 | Tem dán thùng in lỗi/không ra giấy dù hệ thống đã ghi nhận đủ số lượng | Không bị chặn đóng thùng kế tiếp; Operator/Tổ trưởng có thể chủ động bấm "In lại" để in bù bất cứ lúc nào (mục 6 quy tắc 20) |
| AC-36 | Trạm được cấu hình cho công đoạn "Lắp ráp" (khác "Đóng thùng"), Operator scan trùng tem tại trạm đó | Luồng scan tiêu chuẩn (FR-07/FR-08) — không có bộ đếm/thùng, không tự in tem; tem trùng bị từ chối, **sửa lại 25/08/2026**: áp dụng đúng cơ chế Lưu/Thoát chung của FR-27 như mọi công đoạn khác (không còn là đặc thù riêng của "Đóng thùng" — FR-27 áp dụng đồng nhất toàn hệ thống) |
| AC-37 | Operator scan tem bị từ chối (trùng tem/chưa qua công đoạn trước/đang khóa rework), hệ thống hiển thị thông báo Lưu/Thoát | Bấm "Thoát"/Esc: đóng ngay, không lưu bất kỳ bản ghi nào. Bấm "Lưu": yêu cầu Tổ trưởng/Admin/Manager đăng nhập; đăng nhập đúng và có quyền `Scan.ConfirmReject` → lưu lịch sử kèm danh tính người xác nhận, thông báo "Lưu thành công" tự tắt sau 1-2 giây; đăng nhập sai/thiếu quyền/Hủy → không lưu gì (FR-27, mục 6 quy tắc 21) |
| AC-38 | Trạm Thông điện công tắc BẬT, không có tem chờ dán, máy gửi `RESULT OK` | Server cấp mã đúng format SELIM (Model bỏ `-`, mã ngày dương lịch, số thứ tự kế tiếp của Lot trên toàn hệ thống), App in tem rồi hiện "DÁN TEM SỐ … VÀ QUÉT MÃ QR"; gọi lại cùng `(BOOT, SEQ)` trả đúng mã cũ (FR-29) |
| AC-39 | Đang chờ quét sau khi in tem, Operator quét đúng mã vừa in / quét mã khác | Đúng mã: `BIND` → lưu `Scan` OK → `SAVED`, tem Đã xác nhận. Mã khác: "SAI TEM", không `BIND`, không lưu, máy vẫn khóa (FR-29) |
| AC-40 | Tem đã in, rút dây (hoặc Hủy kết quả/máy reset/mất kết nối) trước khi quét, sau đó máy gửi `RESULT OK` mới | Không in tem mới, không cấp số mới; App hiện "DÙNG TEM ĐÃ IN SỐ … — DÁN VÀ QUÉT"; số thứ tự không bị bỏ trống (FR-29, quy tắc 22) |
| AC-41 | Còn tem chờ dán, Tổ trưởng đổi kế hoạch/Lot | Bị chặn tới khi dùng hết tem hoặc Tổ trưởng Hủy tem (số bị bỏ trống, có log) (FR-29) |
| AC-42 | Tem hỏng, Operator bấm "In lại" (bất kỳ lần nào) | Yêu cầu Tổ trưởng đăng nhập trước khi in; in cùng mã, mọi lần có log kèm người duyệt, không sinh mã mới (FR-29, sửa 06/11/2026) |
| AC-43 | Công tắc TẮT (Bypass), Operator bấm "In tem" | Yêu cầu Tổ trưởng đăng nhập cho từng tem; in tem với kết thúc = lúc in, bắt đầu = kết thúc − takt time; quét đúng mã lưu `Scan` `TesterMode = Bypass`, bản ghi tem có cờ In tay + người duyệt (FR-29) |
| AC-44 | Tổ trưởng nhập Model đã từng có takt time / Model mới khi tạo kế hoạch | Model cũ: tự điền takt time đã nhớ, sửa được và lưu đè khi lưu kế hoạch. Model mới: ô trống, cảnh báo, bắt buộc nhập > 0 (FR-30) |
| AC-45 | Kế hoạch tại trạm Thông điện chọn template loại `Thiết kế`, máy gửi `RESULT OK` | Trạm tự vẽ tem theo bố cục, in thẳng ra máy in mặc định (không mở Excel/LibreOffice), mã và quy tắc FR-29 không đổi (FR-31) |
| AC-46 | Tem thông điện in ra (template Excel hoặc Thiết kế) | QR mã hóa chế độ chữ-số, ECC L; quét được bằng máy quét trạm; tem đóng thùng không đổi cách sinh QR (FR-31) |
| AC-47 | Tổ trưởng/Admin sửa vị trí thông số của template `Thiết kế` đang được dùng | Hiện xác nhận số trạm đang dùng; lưu lịch sử trước/sau; lần in kế tiếp theo bố cục mới; tem/`Scan` đã có không đổi (FR-31, quy tắc 23) |
| AC-48 | Tổ trưởng chỉnh Lệch X/Y hoặc Xoay 180° tại 1 trạm rồi bấm In thử | Chỉ trạm đó bị ảnh hưởng, có log; In thử ra tem dữ liệu mẫu, không cấp số, không sinh bản ghi tem; bị chặn khi trạm đang giữ kết quả OK/chờ quét (FR-31) |
| AC-49 | Tổ trưởng tạo/sửa kế hoạch để trống Revision | Không cho lưu, báo Revision bắt buộc (FR-32) |
| AC-50 | Kế hoạch cũ trống Revision: Tổ trưởng Áp dụng / máy thông điện báo OK | Bị chặn, báo bổ sung Revision; không cấp tem, không bỏ số. Bổ sung Revision được dù đã có scan (FR-32, quy tắc 24) |
| AC-51 | Kế hoạch Model `DA96-01506C`, Revision `B` đang chạy tại trạm Thông điện, in tem / In lại / In thử | Andon hiện `DA96-01506C / REV: B`; chữ Model trên tem `DA9601506CB`; QR giữ nguyên như trước, không chứa Revision; In lại dùng Revision lúc cấp tem (FR-32) |
| AC-52 | Trạm cấu hình "Lần 2", máy gửi `RESULT OK`, Operator quét tem đã OK ở TĐ1 | Không in tem; `BIND` → lưu `Scan` OK → `SAVED`; log thông điện `OK` có mã tem, Test Round = 2 (FR-33) |
| AC-53 | Trạm "Lần 2", máy OK, quét tem chưa OK ở TĐ1 (hoặc đã OK ở TĐ2) | Banner "CHƯA THÔNG ĐIỆN LẦN 1" (hoặc lý do tương ứng); không lưu `Scan`, không Lưu/Thoát; App tự `DISCARD`; log `REJECTED` có mã tem + lý do (FR-33) |
| AC-54 | Quét tại Ngoại quan tem chưa OK ở TĐ2 | Từ chối, thông báo "CHƯA THÔNG ĐIỆN LẦN 2" (FR-33) |
| AC-55 | Máy gửi `RESULT,R=NG,GM=3A7F,NETS=1-2;3-4;7-8` (mẫu `1-2;3-4;5-6;7-8`) | Banner "DÂY NG — HỞ: 5-6", khóa quét, không BIND; log `NG` không mã tem; không dùng Scan NG/Rework; thông điện lại OK quét được ngay (FR-34) |
| AC-56 | Máy OK rồi rút dây trước khi quét / Tổ trưởng hủy / máy reset khi đang chờ | Đúng 1 dòng log `REJECTED` kèm lý do cho kết quả đó (FR-34) |
| AC-57 | Tổ trưởng Áp dụng kế hoạch tại trạm có máy; máy OK trước khi bấm "Đã cài đúng — Lưu" | Banner xác nhận mẫu theo Model/Rev (không hiện GM), Lưu bắt buộc đăng nhập Tổ trưởng; kết quả trước khi Lưu bị tự `DISCARD`, không ghi log; sau Lưu chạy bình thường (FR-35) |
| AC-58 | Đang chạy, Learn mẫu mới trên máy (GM đổi) | App khóa quét, ghi event `GOLDEN_CHANGED`, hiện lại banner xác nhận với GM mới (FR-35) |
| AC-59 | Xuất "file gửi khách" cho Lot A165 | Excel 2 sheet `Summary`/`Test Log` đúng cột FR-36; chỉ dòng OK/NG, không REJECTED/Bypass; Operator bỏ dấu; giờ VN (FR-36) |
| AC-60 | Lot 900 đóng đủ, kế hoạch tự Completed, tem thùng cuối in lỗi; tắt/mở lại app trạm Đóng thùng | Nút "IN LẠI" sáng, in đúng thùng cuối do trạm đó đóng; có log in lại (FR-37) |
| AC-61 | Tổ trưởng nhập Model + Lot + Số thùng của thùng thuộc kế hoạch đã Completed | Xem trước đúng thùng (số lượng, ngày đóng, Week), In ra tem theo snapshot, dùng lệch in của trạm đang in; có log in lại. Thùng không tồn tại/đang đóng dở → báo lỗi, không in (FR-38) |
| AC-62 | Admin xoá 1 dòng OK có Scan của tem in lỗi (chưa qua công đoạn sau, chưa vào thùng), nhập lý do | Dòng log + Scan biến mất khỏi số OK/Excel nội bộ + gửi khách, có đúng 1 bản lưu trữ kèm người xoá + lý do, `LotTagCounter` không đổi, `GeneratedTag` = Cancelled (US-44) |
| AC-63 | Xoá dòng của tem đã có Scan ở công đoạn đứng sau / tem đã vào thùng; hoặc người không có `TesterLog.Delete` | 409 (ghi rõ công đoạn/thùng, không đổi dữ liệu) / 403; xoá cả TĐ2 + TĐ1 trong cùng 1 lần thì được (US-44) |
| AC-64 | Tổ trưởng ở trạm bất kỳ quét tem đã xác nhận (do trạm khác cấp), chọn khổ giấy đúng, bấm In lại | In 1 tem cùng mã, cùng Model/Revision; tăng số lần in, có log kèm lý do và trạm in; không đổi `Scan`/sản lượng/thùng (FR-39) |
| AC-65 | Quét tem Đã hủy / Chờ dán / không có trong hệ thống; hoặc chọn khổ giấy không khớp mẫu tem | Không in, báo đúng lý do; khổ không khớp thì cảnh báo và chỉ in khi Tổ trưởng xác nhận (FR-39) |
| AC-66 | Kế hoạch mới 100 sợi, sợi đầu thông điện OK, đã in tem | Trạm khóa "CHỜ QC", ACTUAL = 0, không cấp tem mới, không cho quét; Tổ trưởng xác nhận OK, dán + quét đúng tem thì chạy tiếp, đủ 100 sợi không kể mẫu mới Completed (FR-40) |
| AC-67 | Bấm "NG — LÀM LẠI" ở sợi đầu tiên | Không hỏi đăng nhập/lý do; sợi OK kế tiếp tự in tem cùng số, mã mới và lại Chờ QC; tem cũ báo "SAI TEM" (FR-40) |
| AC-68 | Quét tem hàng mẫu ở công đoạn sau; xuất log gửi khách | Từ chối "Tem hàng mẫu"; file khách không có dòng hàng mẫu, log nội bộ có và ghi "Hàng mẫu" (FR-40) |

---

## 8. CÁC QUYẾT ĐỊNH ĐÃ CHỐT & MỤC CÒN CẦN XÁC NHẬN

### 8.1 Đã chốt qua trao đổi với khách hàng

- Số lượng Line thực tế và số công đoạn từng Line: **chưa xác định tại thời điểm viết SRS** — sẽ khảo sát cụ thể trong giai đoạn triển khai. Kiến trúc đã thiết kế linh hoạt (cấu hình được, không hard-code), nên không ảnh hưởng đến thiết kế hệ thống.
- Máy thông điện **chỉ gửi kết quả OK** (`#RESULT`), khi NG không gửi gì và không khóa (dây đem đi sửa, sửa xong thông điện lại). ~~Hệ thống suy luận NG qua timeout (FR-13)~~ — **bỏ 12/10/2026** (xem quyết định ngày 12/10/2026 bên dưới). Về vật lý, chỉ 1 sản phẩm được kiểm tra tại 1 thời điểm tại mỗi trạm (không có trường hợp nhiều sản phẩm chờ kết quả cùng lúc).
- Các thao tác cần Tổ trưởng tại trạm máy thông điện (đổi công tắc chế độ — FR-11, Hủy kết quả đang chờ — FR-12) thực hiện **ngay tại màn hình trạm** (cần đăng nhập/xác thực riêng, permission động theo ADR-004), không phải hàng đợi duyệt từ xa. (Cơ chế "Xác nhận lưu NG / Hủy — kiểm tra lại" sau timeout đã bỏ 12/10/2026.)
- **"QC" chỉ là cách gọi khác của vai trò Tổ trưởng, không phải 1 role riêng biệt** — toàn bộ các mục nhắc đến "Tổ trưởng/QC" trong tài liệu trước đây đã thống nhất chỉ còn 1 vai trò **Tổ trưởng**, đúng theo bảng vai trò người dùng ở mục 2.2 (không bổ sung role mới).
- **Không có tình huống 1 tem bị scan đồng thời tại 2 Line khác nhau** — vì tem là vật lý duy nhất, tại 1 thời điểm chỉ tồn tại ở đúng 1 vị trí, nên rule chống trùng tem (mục 6, quy tắc 3 / FR-08) không cần thiết kế riêng cho race condition giữa 2 Line. Tầng code (`ScanService`) vẫn xử lý theo transaction thông thường khi ghi nhận lượt scan, không cần cơ chế khóa/đồng bộ đặc biệt cho tình huống này.
- Máy scan sử dụng model **Zebra DS2208** — đã xác nhận hỗ trợ chế độ HID phù hợp (mục 2.3).
- Trạm gộp nhiều công đoạn trên 1 PC: **dự kiến không có**, nếu phát sinh thì **tối đa 2 màn hình/2 công đoạn** trên 1 PC — thiết kế theo mục 6, quy tắc 7 vẫn áp dụng đúng cho trường hợp này.
- Cơ chế xử lý khi lượt scan bị từ chối: giữ **mặc định từ chối cứng**, không cho ghi đè/xử lý ngoại lệ.
- Có yêu cầu **xuất báo cáo ra Excel** (đã bổ sung FR-23), không yêu cầu xuất PDF ở giai đoạn này.
- **Hạ tầng mạng LAN nội bộ nhà máy được đánh giá ổn định**, rủi ro mất mạng kéo dài diện rộng là thấp → **rút gọn FR-16**: bỏ cơ chế cảnh báo theo ngưỡng (200 bản ghi/15 phút) và báo cáo đối soát riêng; chỉ giữ lại hàng đợi cục bộ ghi trước + retry tự động + idempotency (GUID) để chống mất dữ liệu do crash/mất điện/server tạm ngưng — áp dụng đồng nhất cho mọi trạm, không phân biệt theo vị trí trong chuỗi công đoạn (xem FR-16 đã cập nhật).
- **Đảo ngược quyết định trước đó, 20/08/2026 — Đóng thùng chính thức đưa vào phạm vi hệ thống này** (trước đây dự kiến tách thành ứng dụng riêng, xem lịch sử ở mục 1.2 bản cũ): "Đóng thùng" được mô hình hóa là 1 công đoạn (Stage) bình thường trong danh mục/trình tự công đoạn, tái sử dụng nguyên vẹn cơ chế scan/chống trùng/kiểm tra công đoạn liền trước (FR-08) — chỉ bổ sung thêm lớp đếm lũy kế theo thùng + tự động in tem khi đủ số lượng (FR-24/FR-25/FR-26), snapshot Quy cách đóng gói theo từng thùng (mục 6 quy tắc 17), quy ước hiển thị tiến độ theo Lot (mục 6 quy tắc 18), và bước Supervisor xác nhận-đã-biết khi có tem trùng — **không phải ghi đè**, chỉ audit, không cộng số lượng (mục 6 quy tắc 16, quyết định lại 20/08/2026). Lý do đảo ngược: tính năng port lại từ 1 app WinForms cũ độc lập (`PrintLabel`, DB `line_andon_history1`) sang tích hợp thẳng vào kiến trúc MES hiện tại, tận dụng được engine chống trùng/kiểm tra trình tự đã có thay vì tự viết lại. Cơ chế in tem giữ nguyên theo mẫu Excel template (quyết định kỹ thuật, không thuộc phạm vi SRS). Xem chi tiết `Documents/BACKLOG-user-story.md` US-24/US-25/US-26.
- Danh mục lý do lỗi khi Scan NG: dùng **nhập tự do (free text)** kèm gợi ý autocomplete từ lịch sử, không cấu hình danh mục cố định trước (đã cập nhật FR-18).
- Cách kích hoạt Chế độ Scan NG: giữ **cả 2 phương án** (nút bấm cho trạm có màn hình cảm ứng/chuột, mã vạch NG cố định cho trạm chỉ có đầu đọc mã vạch) — Admin cấu hình theo từng trạm tùy hạ tầng thực tế.
- Các giá trị timeout/cấu hình kết nối (Chế độ Scan NG 30s; cổng COM, baud, PING/link timeout của máy thông điện trong section `Tester` — timeout chờ Arduino 45s đã bỏ 12/10/2026) **cấu hình qua file cấu hình cục bộ tại từng trạm** (ví dụ `appsettings.json`), không phải cấu hình tập trung ở Admin/server — cho phép chỉnh riêng theo từng trạm mà không cần deploy lại hay phụ thuộc kết nối server.
- **Nền tảng UI cho ứng dụng trạm làm việc: WPF (kèm mẫu kiến trúc MVVM), không dùng WinForms** — quyết định kiến trúc chính thức, xem chi tiết bối cảnh và lý do tại `ADR-001-lua-chon-wpf-hay-winforms.md`.
- **Thời gian nghỉ cấu hình theo từng Line** (không theo từng kế hoạch/ca) — áp dụng chung cho mọi kế hoạch chạy trên Line đó. Chỉ ảnh hưởng cách tính sản lượng kế hoạch lũy kế hiển thị tại màn hình trạm (dừng tăng trong lúc nghỉ, tính tiếp sau khi hết nghỉ), không thay đổi công thức sản lượng chuẩn/giờ gốc (FR-06) — xem FR-01, FR-09a, mục 6 quy tắc 11.
- Trường "Ca làm việc" (Shift) tại màn hình Cài đặt kế hoạch: **không cần** — Lot + Thời gian bắt đầu đã đủ xác định phiên chạy, đã bỏ khỏi FR-05.
- Trường "Người vận hành" (trước đây "Tên nhân viên") tại màn hình Cài đặt kế hoạch: là **danh sách nhân viên vận hành phụ trách lô đó tại công đoạn của trạm đang thao tác** (có thể nhiều người), không phải người đăng nhập thao tác màn hình cấu hình (ADR-005). **Sửa lại 14/12/2026 (US-39)**: lưu theo cặp (Kế hoạch, Công đoạn), sửa ở công đoạn nào chỉ đổi công đoạn đó.
- Màn hình Cài đặt kế hoạch hiển thị **ngay sản lượng chuẩn/giờ** (FR-06) khi nhập takt time, không cần đợi qua màn hình trạm mới thấy — giúp phát hiện sớm lỗi nhập liệu.
- Kế hoạch sản xuất có **vòng đời trạng thái** `Draft/Running/Paused/Completed/Cancelled` (không phải cờ bật/tắt đơn giản), cho phép tạm dừng và chạy lại nhiều lần; "đã chạy/còn lại" luôn tính động từ lịch sử scan OK theo cặp (kế hoạch, công đoạn) — xem FR-05a, mục 6 quy tắc 12.
- Combobox "Công đoạn" tại màn hình Chọn kế hoạch **giữ nguyên** (không lược bỏ) — mục đích để Tổ trưởng cấu hình/áp dụng kế hoạch cho các công đoạn khác cùng Line, không giới hạn theo công đoạn vật lý của trạm đang thao tác — xem mục 6 quy tắc 13.
- **Số lượng Line thực tế: nhiều hơn 2 Line** — chưa có con số/danh sách công đoạn chính xác từng Line (vẫn cần khảo sát tại xưởng, xem mục 8.2), nhưng đã đủ để loại trừ giả định "2 Line" khi ước lượng hạ tầng.
- **Công đoạn dùng máy thông điện hiện tại: chỉ có Thông điện**, chưa có công đoạn nào khác — chỉ cần cấu hình `UseArduino = true` (cờ "Trạm có máy thông điện") cho các trạm Thông điện ở giai đoạn triển khai đầu.
- **Không cần toàn bộ máy scan cùng 1 model** — thiết kế đã dựa vào VendorID/ProductID đọc trực tiếp qua HID (mục 5.1), không phụ thuộc model cụ thể; chỉ cần xác định đúng VID/PID của từng thiết bị Zebra thực tế khi cấu hình từng trạm, khác model không ảnh hưởng thiết kế.
- **"Model" ở màn hình Cài đặt kế hoạch thay thế hẳn cặp `ProductCode`/`ProductName`** cũ (dư thừa) — gộp thành 1 cột duy nhất (đã cập nhật FR-05).
- Kế hoạch chuyển `Completed` **theo cả 2 cơ chế**: tự động khi đủ số lượng, **và** cho phép Tổ trưởng đóng sớm thủ công — áp dụng **độc lập theo từng công đoạn** trong cùng 1 kế hoạch, không chờ tất cả công đoạn cùng hoàn thành (đã cập nhật FR-05a, mục 6 quy tắc 12).
- **Lịch sử scan phải bất biến (snapshot) và kế hoạch đã có scan bị khóa tuyệt đối Khách hàng/Model/Lot/Revision** — quyết định chốt ngày 14/08/2026, xử lý gap phát hiện giữa FR-05 (cho sửa tự do Khách hàng/Model/Lot/Revision kể cả khi đã có scan) và FR-10/US-10 (tra cứu lịch sử scan qua join động tới kế hoạch, không có dữ liệu độc lập) — nếu không xử lý, sửa kế hoạch sau khi đã scan sẽ làm lịch sử scan hiển thị sai thông tin lô hàng đã thực sự đi qua công đoạn. Giải pháp 2 phần: (a) `Scan` lưu snapshot 6 field (Khách hàng/Model/Lot/Revision/Số lượng kế hoạch/Takt time) tại thời điểm scan; (b) `ProductionPlanService.UpdateAsync` chặn tuyệt đối sửa Khách hàng/Model/Lot/Revision khi kế hoạch đã có ≥1 bản ghi scan, không có đường Confirm override như Số lượng/Takt time. Xem FR-05, FR-10, mục 6 quy tắc 14.
- Ràng buộc "1 kế hoạch `Running` tại 1 thời điểm" áp dụng theo cặp **(Line, Công đoạn)**, không theo cả Line — các công đoạn khác nhau của cùng 1 Line được chạy kế hoạch khác nhau cùng lúc, đúng thực tế dây chuyền có WIP giữa các trạm (đã cập nhật FR-05, FR-05a). Đây là thay đổi so với ràng buộc gốc (chỉ theo `LineId`) — cần sửa ràng buộc unique trong `ProductionPlanService` sang theo `(LineId, StageId)` khi triển khai.
- **Đảo ngược mô hình tích hợp máy thông điện, 12/10/2026 — "thông điện TRƯỚC, quét QR SAU"** (thay thế mô hình "scan tem trước → chờ OK → timeout 45 giây suy luận NG → Tổ trưởng xác nhận NG" ở bản SRS cũ): sau khi firmware ESP32 hoàn thành (`Documents/spec-firmware-app-link.md`, `Documents/spec-app-wpf-station.md`), các nội dung đã chốt với người giao việc là: (1) máy chỉ gửi kết quả OK, NG không gửi gì; state machine App `Disconnected/Ready/WaitScan/Binding/Saving/Discarding`; heartbeat PING 1 giây / timeout 5 giây; đồng bộ lại theo `HELLO`/`BOOT`/`PONG`. (2) Kiểm tra tem giữ nguyên logic FR-08, chỉ tem hợp lệ mới `BIND`; quét khi App chưa giữ kết quả OK thì gửi `BIND,SEQ=0` ngay, không kiểm tra tem trên server; thứ tự kiểm tra tem (không lưu) → `BIND` → `BIND_OK` → lưu `Scan` → server commit → `SAVED` → `UNLOCKED`; tem bị từ chối thì máy vẫn khóa và áp dụng banner Lưu/Thoát (FR-27). (3) **Hai cờ**: "Trạm có máy" = `WorkStation.UseArduino` (Admin), "Đang sử dụng máy" = công tắc runtime trên server do Tổ trưởng bật/tắt (permission động, bắt buộc lý do — gợi ý + tự gõ, có log; chỉ đổi được khi không có kết quả đang chờ; mặc định BẬT khi trạm mới có `UseArduino = true`; không đọc được trạng thái công tắc thì chặn quét). (4) Trạm không có máy, hoặc có máy nhưng công tắc TẮT: luồng scan thường; riêng công tắc TẮT lưu `Result = Ok` + `TesterMode = Bypass`, **tính là đã qua công đoạn**, không banner BYPASS, báo cáo lọc riêng. (5) Dây NG dùng Chế độ Scan NG + Mở khóa rework sẵn có; quét QR dây NG theo luồng thường → máy trả `BIND_FAIL,REASON=NG` → "DÂY NG — dùng chế độ Scan NG", không lưu, event log `SCAN_ON_NG`. (6) Hủy kết quả đang chờ cần quyền Tổ trưởng, có log. (7) **Không có vai trò "Kỹ thuật"**; cấu hình COM/baud/timeout ở `appsettings.json` cục bộ (section `Tester`); các trường `ComPort/BaudRate/CommandProtocol` trên `WorkStation` không còn dùng cho kết nối. (8) **Bỏ**: timeout 45 giây và suy luận NG (FR-13 hủy), Tổ trưởng xác nhận NG, cấu hình `ArduinoTimeoutSeconds`, bảng `LichSuLenhArduino` (log serial ghi file Serilog mức Debug). (9) Lưu trữ: thêm cột vào `Scan` (`TesterMode` = `None/Tester/Bypass`, `TesterBootId`, `TesterSeq`, `GoldenCrc`, `FirmwareVersion`, `TestedAtUtc`), unique `(WorkStationId, TesterBootId, TesterSeq)` chống lưu trùng khi retry; bảng event log sự kiện máy; bảng log đổi chế độ. (10) Mất server khi `Saving`: không `SAVED`, máy vẫn khóa, "Thử lại"/Tổ trưởng Hủy; **trạm có máy không dùng hàng đợi offline FR-16**. Xem US-11, US-12, US-13 (hủy), US-14.
- **Bổ sung 05/11/2026 — In tem QR tại trạm Thông điện (FR-29) và ghi nhớ takt time theo Model (FR-30)**, chốt với người giao việc qua 5 vòng: Thông điện là công đoạn đầu tiên, tem QR SELIM sinh và in sau `RESULT OK`, quét xác nhận đúng mã mới lưu `Scan`; không sửa firmware (thời gian bắt đầu theo `TESTING`/takt time, giá trị đo cố định); số thứ tự theo Lot toàn hệ thống, không bỏ số (tem chờ dán dùng lại); hằng số chung mọi Model, gom 1 màn hình cấu hình; template thư viện chung chọn khi chọn kế hoạch; in tay Bypass Tổ trưởng duyệt từng tem; `TagCode` nâng lên 150 ký tự; takt time ghi nhớ theo Model. Xem US-29, US-30.
- **Bổ sung 05/11/2026 (sau in thử trên BIXOLON SLP-TX403, tem 70 × 15 mm) — FR-31**: template Excel khó canh vị trí và QR chế độ byte/ECC M bị co ảnh không quét được; QR chế độ chữ-số + ECC L không viền trong ảnh quét được. Chốt: thêm template loại `Thiết kế` (form nhập mm + xem trước, 3 thông số), Admin và Tổ trưởng cùng được sửa (permission), trạm tự vẽ + in thẳng; Excel giữ song song, dự kiến bỏ cho tem thông điện sau 2–4 tuần chạy ổn định; lệch X/Y + xoay 180° theo trạm do Tổ trưởng chỉnh. Xem US-31.
- **Bổ sung 11/12/2026 — Double Inspection + Circuit Test LOG DATA (FR-33 → FR-36)**, chốt với người giao việc qua 6 vòng (có duyệt dữ liệu mẫu end-to-end): TĐ2 là công đoạn/trạm/máy riêng sau TĐ1, không in tem; từ chối tại TĐ2 không lưu lịch sử, App tự DISCARD; Bypass giữ cơ chế cũ cho cả TĐ1/TĐ2, không đưa vào file khách; người giao việc **tự sửa firmware** để gửi NG + `NETS` (chỉ đo thông/không thông, dây không linh kiện) + `#GOLDEN`; mỗi kết quả máy 1 dòng log OK/NG/REJECTED, NG không có mã tem (chấp nhận), có cột nhân viên; mất kết nối thì máy vẫn chạy, không có log; không dùng Scan NG/Rework ở trạm thông điện (tạm thời); mẫu chuẩn do Tổ trưởng xác nhận khi Áp dụng kế hoạch (không gắn cố định với Model); xuất Excel tiếng Anh theo Lot, không FPY, không REJECTED. Ngoại quan lần 2 chỉ đánh dấu vật lý. Xem US-33 → US-36.
- **Bổ sung 14/12/2026 — Người vận hành theo công đoạn (US-39)**: sửa người vận hành ở trạm Thông điện 2/Đóng thùng làm đổi cả công đoạn Thông điện vì dùng chung ở cấp kế hoạch. Chốt: chuyển xuống cặp (Kế hoạch, Công đoạn); migration sao chép giá trị cũ cho mọi công đoạn của kế hoạch; snapshot Scan/log thông điện/Andon/tem đóng thùng theo công đoạn; lịch sử cũ giữ nguyên. Xem mục 6 quy tắc 28, US-39.
- **Bổ sung 15/12/2026 — In lại tem thùng (FR-37/FR-38)**: sự cố Lot 900 đóng đủ, kế hoạch tự Completed, tem thùng cuối in lỗi, mở lại app thì mất nút In lại. Chốt: giữ nguyên việc tự Completed kế hoạch; nút In lại nhanh lấy thùng gần nhất của chính trạm khi không còn kế hoạch Running; thêm chức năng Tổ trưởng nhập Model + Lot + Số thùng để in lại thùng bất kỳ (permission `PackingLabel.Reprint`, số bản 1–5, lý do không bắt buộc, ghi log). Xem mục 6 quy tắc 29, US-41/US-42.
- **Bổ sung 24/12/2026 — QC xác nhận sợi đầu tiên (FR-40)**: QC vẫn là vai trò Tổ trưởng; 1 lần cho mỗi kế hoạch, cài lại mẫu không cần QC xác nhận lại; QC xác nhận trước khi dán + quét tem; NG không cần đăng nhập, thông điện lại in lại tem cùng số; tem mẫu lấy số bình thường của Lot; file log gửi SELIM không có hàng mẫu.

### 8.2 Còn cần xác nhận trước khi phát triển

- [ ] **Mở 05/11/2026 (US-29)** — Tốc độ in tem qua Excel/LibreOffice (vài giây/tem) có theo kịp nhịp từng dây tại trạm Thông điện không: cần đo trên máy in USB thật; nếu chậm thì chuyển sang gửi lệnh in trực tiếp (TSPL/ZPL) — cần ADR riêng. *Cập nhật 05/11/2026:* template loại `Thiết kế` (FR-31) in thẳng qua driver Windows, không mở Excel — đo tốc độ lại sau khi có FR-31. Bảng mã năm (A = 2015, đếm liền) là tạm thời, người giao việc có thể cập nhật.
- [ ] Danh sách công đoạn cụ thể + số lượng chính xác từng Line (đã biết có nhiều hơn 2 Line) — cần khảo sát tại xưởng trước khi cấu hình hệ thống lần đầu.
- [ ] Nội dung cụ thể cần có trong báo cáo Excel (FR-23) — các cột dữ liệu, cách nhóm/tổng hợp — khách hàng sẽ chốt sau, để thiết kế đúng mẫu báo cáo khi phát triển.
- [x] **Đã chốt 17/08/2026** — Gap phát hiện lúc code US-07: `AndonBoardWindow` bắt input máy scan bằng keyboard-wedge (`TextBox` chuẩn), khác thiết kế gốc mục 5.1/quy tắc 7 (đọc trực tiếp HID theo VendorID/ProductID). Quyết định: **chấp nhận keyboard-wedge** làm giải pháp chính thức (đã sửa mục 5.1, quy tắc 7 cho khớp), kèm bù trừ bằng cờ cấu hình cục bộ `EnableManualScanInput` (mặc định `false`, chỉ bật ở dev/staging để test khi chưa có máy quét — xem mục 5.1) — không giải quyết được triệt để rủi ro "gõ tay giả mạo scan thật" ở tầng kỹ thuật (keyboard-wedge không phân biệt được nguồn input), chỉ giảm rủi ro vô tình bằng cách bắt buộc bật rõ ràng + cảnh báo trực quan. Nếu phát sinh trạm gộp nhiều công đoạn/PC, phải quay lại đọc HID theo VendorID/ProductID (quy tắc 7).
- [ ] **Mở 12/10/2026** — Kiểm tra số pin (`PINS`, từ `HELLO` của máy thông điện) so với Model đang chạy và chặn quét khi sai máy/firmware: **để sau**; hiện chỉ đọc `PINS` để hiển thị/ghi log (FR-14). (Lý do đổi công tắc chế độ đã chốt 12/10/2026: gợi ý + tự gõ.)
- [ ] **(mới 18/08/2026, US-21 Lot-centric)** Luồng scan OK thông thường không gắn với định danh cá nhân Operator (đúng thiết kế ADR-005 — Operator không đăng nhập cá nhân) — báo cáo theo Lot chỉ hiển thị được **Trạm làm việc** đã thực hiện lượt scan, không hiển thị được tên người thao tác thực tế. Cần Ban quản lý xác nhận: chấp nhận hiển thị Trạm làm việc thay tên người, hay cần bổ sung 1 cơ chế định danh Operator nhẹ (vd chọn tên đầu ca, không phải đăng nhập cá nhân đầy đủ) — đây là thay đổi kiến trúc lớn (đụng ADR-005), không tự quyết.
  **Cập nhật 19/08/2026**: theo yêu cầu bổ sung của Ban quản lý, đã snapshot thêm `ProductionPlan.OperatorNames` vào `Scan` (FR-10) và hiển thị tại drill-down báo cáo Lot (FR-21, US-21 AC12). Đây là **giải pháp bổ sung/tham khảo, KHÔNG phải giải pháp triệt để cho gap này** — `OperatorNames` là free-text khai báo ở cấp `ProductionPlan` (áp dụng chung mọi công đoạn của kế hoạch, không phân biệt theo từng công đoạn/lượt scan cụ thể), do đó chỉ trả lời "kế hoạch tại công đoạn này được khai báo có những ai phụ trách", KHÔNG xác định được chính xác cá nhân nào đã thực hiện MỘT lượt scan cụ thể. Gap gốc (thiếu định danh Operator theo từng lượt, đụng ADR-005) **vẫn còn tồn tại, chưa cần Ban quản lý xác nhận thêm** — họ đã chấp nhận rõ mức độ chính xác này khi giao yêu cầu ("để biết được ở công đoạn đó có những ai thực hiện", không đòi hỏi định danh theo từng lượt). **Cập nhật 14/12/2026 (US-39)**: `OperatorNames` nay là dữ liệu của cặp (Kế hoạch, Công đoạn). Câu "áp dụng chung mọi công đoạn của kế hoạch" ở trên **không còn đúng**. Giới hạn còn lại: vẫn không xác định được cá nhân đã bấm scan 1 lượt cụ thể.
- [x] **Đã chốt 18/08/2026** — "Người sửa hàng" (US-21 AC11): Ban quản lý quyết định dùng chính danh tính người ĐĂNG NHẬP vào chức năng "Mở khóa rework" (`ReworkUnlockPage`, US-19) làm "Người sửa hàng" (`ReworkUnlock.UnlockedByUserName`) — KHÔNG cần thu thập thêm dữ liệu mới. Điều kiện bắt buộc đi kèm: đăng nhập vào chức năng này phải **hết hiệu lực ngay sau khi dùng xong 1 lần**, mỗi lần vào lại chức năng "Mở khóa rework" đều phải đăng nhập lại — nếu không, danh tính ghi nhận có thể sai (người đăng nhập lần đầu vẫn đứng tên dù người khác thao tác sửa hàng ở lần sau, do phiên đăng nhập dùng chung không tự hết hạn). Đây là **thay đổi bắt buộc cho US-19** (đổi từ phiên đăng nhập Tổ trưởng DÙNG CHUNG hiện tại — `ISupervisorSessionService`, giống `PlanSettingsPage`/`LineStageSequencePage` — sang đăng nhập lại mỗi lần, cùng idiom re-auth-mỗi-lần đã có sẵn ở luồng Scan NG US-18) — xem AC mới bổ sung tại US-19, `Documents/BACKLOG-user-story.md`. US-21 AC11 cập nhật lại nhãn "Người sửa hàng" (không còn là "Người mở khóa" tạm bợ) NHƯNG phụ thuộc đúng vào việc US-19 đã áp dụng re-auth-mỗi-lần — nếu chưa, dữ liệu hiển thị có thể không chính xác.
- [x] **Đã xử lý 19/08/2026 (đổi hướng, không còn là SUM)** — (mới 18/08/2026, US-21a) Ý nghĩa của
  `ProductionPlan.PlannedQuantity` khi 1 Lot chạy qua nhiều Line: Ban quản lý xác nhận **"Tổng số lượng Lot" không
  được suy ra từ PlannedQuantity dưới bất kỳ hình thức nào (SUM hay khác)** — đây là 1 field nhập tay độc lập
  (entity `Lot`, xem FR-21a viết lại). Vì vậy câu hỏi gốc (PlannedQuantity riêng từng Line hay khai lặp lại) không
  còn ảnh hưởng tới công thức "Tổng số lượng Lot" nữa — mỗi `PlannedQuantity` vẫn giữ đúng ý nghĩa gốc là số lượng
  MỤC TIÊU của riêng kế hoạch đó tại đúng (Line, Công đoạn), không cần diễn giải thêm cho mục đích cộng dồn Lot.
- [x] **Đã chốt 19/08/2026** — Cách hiển thị "đủ/chưa đủ" ở báo cáo Lot-centric (US-21a): Ban quản lý xác nhận so
  sánh theo TỪNG dòng (Line, Công đoạn) riêng biệt (`OkCount` dòng đó so với `Lot.TotalQuantity`), không cần 1 con
  số tổng hợp duy nhất cho cả Lot — không cần định nghĩa thêm khái niệm "công đoạn cuối cùng của Lot".
- [x] **Đã chốt 20/08/2026** — Model trong cấu hình đóng gói (FR-24) so khớp với `ProductionPlan.Model` **không phân biệt hoa/thường + tự trim khoảng trắng** (không so chuỗi tuyệt đối), kèm autocomplete gợi ý — giữ nguyên free-text, **không** tách thành danh mục Model riêng. Phạm vi thay đổi CHỈ áp dụng cho bước tra cứu cấu hình đóng gói này, không đụng tới cách `ProductionPlan.Model` dùng ở nơi khác trong hệ thống (mục 6 quy tắc 19).
- [x] **Đã chốt 20/08/2026** — Sau khi Supervisor xác nhận tem trùng tại "Đóng thùng" (FR-25, mục 6 quy tắc 16): **KHÔNG cộng thêm số lượng**, KHÔNG tạo thêm bản ghi OK — xác nhận chỉ mang tính audit (lưu vết ai đã biết/xử lý tình huống), cho phép Operator tiếp tục thao tác bình thường. Đảo ngược giả định ban đầu của backlog (được cộng thêm).
- [x] **Đã chốt 20/08/2026** — Máy in gặp lỗi đúng lúc đủ số lượng để in tem thùng (FR-26): **không chặn** đóng thùng kế tiếp (cơ chế in Excel COM chỉ phát hiện được lỗi ở mức lệnh gọi, không phát hiện được lỗi vật lý sau khi gửi lệnh in) — luôn có sẵn thao tác In lại thủ công (mục 6 quy tắc 20).
- [x] **Đã chốt 20/08/2026** — Cấu hình Quy cách đóng gói (FR-24) thay đổi khi đang đóng dở 1 thùng: **không hồi tố** — thùng đang dở tiếp tục dùng đúng số lượng mục tiêu đã snapshot lúc mở thùng, quy cách mới chỉ áp dụng cho thùng mở sau đó (mục 6 quy tắc 17).
- [x] **Đã chốt 20/08/2026** — Không cần trạng thái riêng cho "đã đóng thùng xong toàn bộ Lot": chỉ hiển thị % hoàn thành, dùng lại đúng nhãn Đủ/Chưa đủ đã có ở US-21/US-21a — tránh phát sinh khái niệm "hoàn thành" mới song song với `PlanStatus.Completed` (mục 6 quy tắc 18).
- [x] **Đã chốt 25/08/2026 (US-27, qua 2 vòng làm rõ với agent `ba`)** — Đảo ngược 1 phần quy tắc nền tảng "mọi lượt scan kể cả bị từ chối đều tự động lưu lịch sử" (FR-10/mục 6 quy tắc 6 gốc): lượt scan bị **hệ thống tự động từ chối** (trùng tem/chưa qua công đoạn trước/đang khóa rework/...) nay **chỉ lưu khi Tổ trưởng/Admin/Manager đăng nhập xác nhận "Lưu"**, bấm "Thoát" thì không lưu gì kể cả audit — chấp nhận hệ quả báo cáo tỷ lệ lỗi (FR-20) sau này chỉ thấy lỗi đã xác nhận, không phải toàn bộ lỗi thực tế phát sinh. Áp dụng đồng nhất mọi công đoạn, **thay thế hẳn** cơ chế audit riêng "tem trùng tại Đóng thùng" đã chốt 20/08/2026 (mục 6 quy tắc 16 cũ, nay là quy tắc 21). Ngoại lệ: Chế độ Scan NG chủ động (US-18, FR-18) giữ nguyên 100%, không thuộc phạm vi này. Xem FR-27, `Documents/backlog/US-27-xac-nhan-to-truong-truoc-khi-luu-scan-bi-tu-choi/README.md`.
