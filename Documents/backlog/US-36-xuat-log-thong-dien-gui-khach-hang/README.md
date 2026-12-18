# US-36: Xuất log thông điện gửi khách hàng (Excel tiếng Anh, theo Lot)

**Là** Tổ trưởng / Ban quản lý
**Tôi muốn** xuất file Excel log thông điện theo Lot xuất hàng, đúng mẫu đã duyệt
**Để** gửi Phòng chất lượng SELIM hàng tuần theo yêu cầu "Circuit Test LOG DATA"

**Bối cảnh:** chốt với người giao việc 11/12/2026, cùng đợt US-33/US-34/US-35. Nguồn dữ liệu là bảng log thông điện (US-34). Xuất tay trên web-admin là đủ, **không** tự động gửi email. Khách chưa quy định mẫu file, nên dùng mẫu dưới đây (người giao việc đã duyệt).

---

## Acceptance Criteria

- **AC1 — Màn hình xuất**
  - Trên trang "Log thông điện" (US-34 AC6), nút **"Xuất file gửi khách"** (permission `TesterLog.Export`, seed Admin/Manager/Supervisor).
  - Bộ lọc: **Lot** (chọn 1 hoặc nhiều, autocomplete — lọc chính), khoảng ngày (tùy chọn). Không chọn Lot thì bắt buộc khoảng ngày.
  - Tên file: `CircuitTestLog_<Lot hoặc yyyyMMdd-yyyyMMdd>.xlsx`.

- **AC2 — Chỉ gồm kết quả máy thật**
  - Chỉ xuất dòng `OK` và `NG`. **Không** xuất `REJECTED` (lỗi thao tác trong xưởng) và **không** có lượt Bypass (không nằm trong log thông điện).

- **AC3 — Sheet `Summary`**
  - Mỗi (Model, Lot, Rev) một dòng, đếm theo **số lượt**:

  | Model | Lot | Rev | 1st Test OK | 1st Test NG | 2nd Test OK | 2nd Test NG |
  |---|---|---|---|---|---|---|

  - **Không** có First Pass Yield (chốt 11/12/2026).

- **AC4 — Sheet `Test Log`**
  - Mỗi lượt một dòng, sắp theo thời điểm bắt đầu:

  | Label (QR) | Start | End | Station | Test Round | Operator | Model | Lot | Rev | Result | Measured Nets | Defect | Reference Nets | First Seen |
  |---|---|---|---|---|---|---|---|---|---|---|---|---|---|

  - `Label (QR)`: trống với NG. `Start`/`End`: `yyyy-MM-dd HH:mm:ss` giờ VN (UTC+7, theo BUG-01). `Test Round`: `1st` / `2nd`.
  - `Operator`: snapshot nhân viên, **bỏ dấu tiếng Việt** (vd `Nguyen Van An`).
  - `Defect`: tiếng Anh, `OPEN: 5-6`, `SHORT: (1-2)<->(3-4)`. Trống khi OK.
  - `Reference Nets` / `First Seen`: NETS và thời điểm lần đầu thấy của mẫu chuẩn (GM) dùng cho lượt đó.

- **AC5 — Ví dụ đã duyệt**

  | Label (QR) | Start | End | Station | Test Round | Operator | Model | Lot | Rev | Result | Measured Nets | Defect | Reference Nets | First Seen |
  |---|---|---|---|---|---|---|---|---|---|---|---|---|---|
  | | 2026-12-11 08:00:05 | 2026-12-11 08:00:12 | L01-TD1 | 1st | Nguyen Van An | LQDA9601506 | A165 | B | NG | 1-2;3-4;7-8 | OPEN: 5-6 | 1-2;3-4;5-6;7-8 | 2026-12-11 08:00 |
  | LQDA9601506CSK86…/A165-00001-00005-00001/… | 2026-12-11 08:03:40 | 2026-12-11 08:03:47 | L01-TD1 | 1st | Nguyen Van An | LQDA9601506 | A165 | B | OK | 1-2;3-4;5-6;7-8 | | 1-2;3-4;5-6;7-8 | 2026-12-11 08:00 |
  | | 2026-12-11 08:12:23 | 2026-12-11 08:12:30 | L01-TD2 | 2nd | Tran Thi Binh | LQDA9601506 | A165 | B | NG | 1-2-3-4;5-6;7-8 | SHORT: (1-2)<->(3-4) | 1-2;3-4;5-6;7-8 | 2026-12-11 08:00 |

- **AC6 — Kích thước**
  - Lot lớn (vd 20.000 dòng) xuất được trong thời gian chấp nhận được (< 30 giây), không timeout. Dùng Dapper cho query (quy ước data access).

---

## Phụ thuộc

- US-34 (bảng log thông điện, bảng mẫu chuẩn), US-33 (lần thông điện), US-23 (cơ chế xuất Excel đã có — dùng lại thư viện/khuôn mẫu), BUG-01 (giờ VN).

---

## Lịch sử triển khai

#### 2026-12-11 (dev, xuất Excel log thông điện gửi khách — commit `017c10c` trên nhánh `feature/thong-dien-2-lan-log`)
- **Domain/Infrastructure:** `PermissionAction.Export`; seed `TesterLog.Export` cho Admin/Supervisor/Manager (cấp 1 lần khi tạo permission, không cần migration).
- **Application:** `ITesterLogExportService`/`TesterLogExportService` (ClosedXML đã có, không thêm package): lọc Lot (1 hoặc nhiều) + khoảng ngày theo thời điểm kết thúc, KHÔNG có Lot thì bắt buộc đủ `from` + `to` (`BusinessRuleException`); chỉ dòng OK/NG (loại REJECTED); sheet `Summary` (Model | Lot | Rev | 1st Test OK | 1st Test NG | 2nd Test OK | 2nd Test NG — đếm theo lượt, không First Pass Yield) và `Test Log` (14 cột đúng mẫu, sắp theo Start); giờ in nguyên văn `yyyy-MM-dd HH:mm:ss` (đã là giờ local nhà máy), `Test Round` `1st`/`2nd`, Operator bỏ dấu tiếng Việt (kể cả đ/Đ), Defect tính lại bằng tiếng Anh (`OPEN: 5-6`, `SHORT: (1-2)<->(3-4)`) từ NETS đo + mẫu chuẩn, Reference Nets/First Seen từ mẫu chuẩn theo GM; tên file `CircuitTestLog_<Lot hoặc yyyyMMdd-yyyyMMdd>.xlsx` (nhiều Lot không có khoảng ngày -> nối `+`, ký tự cấm trong tên file thay `_`).
- **Api:** `GET api/v1/tester/test-logs/export?lot=A&lot=B&from=&to=` (policy `TesterLog.Export`).
- **web-admin:** nút "Xuất file gửi khách" trên trang Log thông điện (hiện khi có `TesterLog.Export`) mở hộp chọn Lot (multi-select, autocomplete qua tìm Lot của báo cáo) + khoảng ngày; tải file với tên server đặt; nhãn permission "Xuất file gửi khách".
- **Test:** +16 test mới `TesterLogExportServiceTests` — ví dụ đã duyệt (cột/giá trị/thứ tự), loại REJECTED, Summary đếm theo lượt + không cột FPY, nhiều Lot, thiếu Lot + thiếu ngày, tên file, bỏ dấu, file rỗng, chưa có mẫu chuẩn, 20.000 dòng < 30 giây (chạy thực tế ~vài giây). `ProductionMES.Application.Tests` 606/606 pass; `ProductionMES.Station.Tester.Tests` 292/292 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi 0 cảnh báo; `npm run build` + `npm run lint` OK.
- **Còn thiếu / lý do giữ 🟡:** chưa mở file bằng Excel thật để kiểm tra hiển thị; chưa test tay UI web-admin (hộp xuất, tải file); dữ liệu mẫu chỉ là test tự dựng, chưa chạy trên DB thật; truy vấn dùng repository + EF (WHERE tại DB) thay cho Dapper vì repo chưa dùng Dapper ở đâu (đã đo 20.000 dòng đạt yêu cầu).

#### 2026-12-11 (dev, định dạng chuyên nghiệp file Excel gửi khách + sheet Legend)
- **Application:** `TesterLogExportService` giữ nguyên nội dung/cột/giá trị; thêm khối tiêu đề 6 dòng ở Summary + Test Log (`CIRCUIT TEST LOG DATA`, Customer, Lot(s), Period, Generated, Total records) rồi 1 dòng trống, header bảng tại `HeaderRow = 8`; header nền #1F4E78 chữ trắng, viền mảnh, dòng xen màu, AutoFilter, freeze tới header; Result OK chữ xanh, NG chữ đỏ + nền đỏ nhạt cả dòng; Start/End là DateTime thật của Excel với định dạng `yyyy-MM-dd HH:mm:ss`; wrap + căn trên cho Nets/Defect/Note; Summary căn phải số + dòng `Total` in đậm; page setup A4 ngang, fit 1 trang rộng, lặp header, footer `Page &P of &N`; Document properties (Title/Subject = Lot); sheet mới `Legend` (cuối) giải thích cột, net notation, defect code, Test Round, Result/Note, múi giờ UTC+7. Constructor nhận thêm `TimeProvider?` (tùy chọn) để test cố định giờ xuất.
- **Test:** cập nhật test cũ theo hằng số `HeaderRow`/`FirstDataRow`; +6 test (khối tiêu đề, Period theo khoảng ngày đã chọn, sheet Legend đủ cột, dòng NG tô màu, Start/End DateTime + định dạng, dòng Total Summary). `ProductionMES.Application.Tests` 640/640 pass.
- **Build:** `dotnet build ProductionMES.sln` bị Api đang chạy khóa DLL (không kill); build `ProductionMES.Api` ra thư mục tạm 0 lỗi 0 cảnh báo.
- **Còn thiếu / lý do giữ 🟡:** chưa mở file bằng Excel thật để kiểm tra mắt (đã xuất file mẫu); chưa test tay UI web-admin; chưa chạy trên DB thật.

#### 2026-12-18 (dev, tách 2 nút: "Xuất Excel nội bộ" (đủ cột) và "Xuất file gửi khách" (bỏ 4 cột NETS))
- **Yêu cầu (người giao việc 18/12/2026):** nút cũ giữ nguyên chức năng, chỉ đổi tên thành "Xuất Excel nội bộ"; thêm nút "Xuất file gửi khách" cùng nội dung nhưng sheet Test Log bỏ các cột Measured Nets, Defect, Reference Nets, First Seen, sheet Legend bỏ thông tin liên quan.
- **Application:** enum `TesterLogExportVariant` (`Internal`/`Customer`) ở `ITesterLogExportService`; `ExportAsync` nhận thêm `variant` (mặc định `Internal`). Sheet Test Log dựng từ danh sách cột (tiêu đề, độ rộng, căn lề, wrap) — bản `Customer` bỏ 4 cột `InternalOnlyTestLogHeaders` (còn 11 cột, Note là cột cuối) và không nạp mẫu chuẩn. Legend bản `Customer`: bỏ 4 dòng mô tả cột đó, bỏ mục "Net notation" và "Defect codes", OK/NG ghi "Circuit test passed./failed." thay vì nhắc tới nets. Summary và khối tiêu đề không đổi. Tên file: gửi khách `CircuitTestLog_<key>.xlsx`, nội bộ thêm hậu tố `_Internal` để không gửi nhầm.
- **Api:** `GET api/v1/tester/test-logs/export` thêm query `variant=Internal|Customer` (mặc định `Internal`), cùng permission `TesterLog.Export`.
- **web-admin:** trang Log thông điện có 2 nút "Xuất Excel nội bộ" và "Xuất file gửi khách" (cùng modal chọn Lot/khoảng ngày, tiêu đề modal theo loại); `exportTesterLogs` gửi `variant`.
- **Test:** sửa tên file mong đợi của bản nội bộ (`_Internal`); +3 test (gửi khách đủ 11 cột + màu NG/OK đúng cột Result; Legend gửi khách không còn thông tin 4 cột; Legend nội bộ vẫn đủ) + kiểm tra tên file nội bộ trong theory `BuildFileName`. `ProductionMES.Application.Tests` 706/706 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi; `npm run build` + `npm run lint` (web-admin) OK.
- **Còn thiếu / lý do giữ 🟡:** như trước (chưa test tay UI, chưa mở file bằng Excel thật trên DB thật).
