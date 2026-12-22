# US-44: Xoá mã tem lỗi in khỏi log thông điện (web-admin, cần quyền)

**Là** Admin (mặc định chỉ Admin có quyền `TesterLog.Delete`)
**Tôi muốn** xoá trên trang "Log thông điện" của web-admin những dòng log (OK hoặc NG) thuộc tem đã in lỗi (lệch, mất chữ...) và đã bị bỏ đi, kèm lý do
**Để** số lượng thông điện / số tem in / số OK-NG của Lot đang chạy và file Excel xuất ra khớp thực tế, không phải vào MySQL xoá tay ở bảng `TesterTestLog` và `Scan` (dễ sai, không để lại dấu vết ai xoá, xoá gì)

**Bối cảnh:** tại trạm thông điện in tem QR (SELIM), có trường hợp tem đã in -> đã quét -> sau đó mới phát hiện tem in lỗi. Tem bị bỏ, sản phẩm được thông điện lại và ra tem mới. Tem lỗi vẫn nằm trong Lot (cả `TesterTestLog` lẫn `Scan`) nên làm sai số lượng.

**Nguyên tắc:**
- KHÔNG xoá mềm trên bảng gốc. Khi xoá: chép snapshot bản ghi `TesterTestLog` + `Scan` liên quan sang bảng lưu trữ mới, rồi xoá khỏi bảng gốc trong CÙNG 1 transaction. Nhờ vậy mọi nơi đọc từ bảng gốc (xuất Excel nội bộ + gửi khách US-36, Andon, báo cáo Lot, báo cáo sản xuất, đếm số lượng) tự không tính tem đã xoá, không phải sửa từng nơi.
- Bảng lưu trữ CHỈ để truy vết/kiểm tra, KHÔNG được tính vào bất kỳ số lượng hay file xuất nào.
- Đây là ngoại lệ có kiểm soát của quy tắc "mọi lượt scan đều lưu lịch sử, không có scan biến mất" (SRS mục 6): dữ liệu vẫn còn trong bảng lưu trữ kèm người xoá + lý do, chỉ không còn tính vào sản lượng.
- Đơn vị xoá là 1 dòng log (1 dòng = 1 kết quả của máy).

## Acceptance Criteria

- **AC1 — Permission và phạm vi cấp mặc định**
  - Given catalog permission hiện có resource `TesterLog` và action `Delete` (đã có trong enum, chưa có trong catalog/seed)
  - Then thêm permission `TesterLog.Delete` vào catalog + seed. Mặc định **chỉ cấp Admin**, KHÔNG cấp Supervisor và Manager (người giao việc chốt 21/12/2026). Seed chỉ cấp 1 lần khi tạo permission; lưu ý `DbSeeder` hiện tự cấp mọi permission `TesterLog` mới cho cả Supervisor và Manager, nên cần chỉnh để 2 role này không nhận `TesterLog.Delete`. Admin cấp/thu hồi cho role khác qua UI phân quyền (ADR-004), web-admin tự hiện nhãn mới ở trang Phân quyền (cần thêm nhãn tiếng Việt cho action Xoá nếu chưa có).
  - Then `TesterLog.View` vẫn đủ để xem log như US-34 AC6; có `View` nhưng không có `Delete` thì KHÔNG thấy nút xoá/ô chọn, và gọi API xoá trực tiếp bị `403`.

- **AC2 — Hiển thị chức năng xoá trên trang "Log thông điện"**
  - Given người dùng có `TesterLog.Delete` đang xem trang "Log thông điện"
  - Then mỗi dòng có ô chọn (chọn được nhiều dòng) và có nút "Xoá" (xoá các dòng đã chọn) + tiện ích "Xoá tất cả dòng của tem này" ở dòng có mã tem; áp dụng cho cả dòng `OK` và `NG`
  - Given dòng có kết quả `REJECTED`
  - Then xử lý theo AC3/AC4 như mọi dòng khác (xoá được; nếu có `ScanId` thì xoá cả Scan liên kết, nếu không thì chỉ xoá dòng log)

- **AC3 — Xoá dòng log có mã tem (OK hoặc NG)**
  - Given dòng log có mã tem và liên kết `Scan` qua `TesterTestLog.ScanId`
  - When người có quyền xác nhận xoá, nhập lý do
  - Then trong 1 transaction: (a) chép snapshot dòng `TesterTestLog` + bản ghi `Scan` liên kết vào bảng lưu trữ (vd `TesterLogDeletion`), kèm người xoá, thời điểm xoá, lý do; (b) xoá dòng khỏi `TesterTestLog` và xoá `Scan` liên kết khỏi `Scan`
  - Then sau khi xoá: số OK/NG của Lot, số lượng thông điện, Andon, báo cáo Lot/sản xuất và cả 2 loại file Excel (nội bộ + gửi khách, US-36) không còn tính dòng/tem đó; danh sách trên trang tự làm mới
  - Given dòng log thuộc kế hoạch đã kết thúc (Completed)
  - Then vẫn cho xoá như dòng của kế hoạch đang chạy, không chặn theo trạng thái kế hoạch (người giao việc chốt 21/12/2026)

- **AC4 — Xoá dòng NG không có mã tem**
  - Given dòng NG không có mã tem (TĐ1, bỏ qua quét tem, mất kết nối... có `NoTagReason`, không có `ScanId`)
  - When xoá
  - Then chỉ xoá dòng `TesterTestLog` (kèm snapshot + lý do như AC3); không có `Scan` nào bị xoá

- **AC5 — Xoá nhiều dòng và "xoá tất cả dòng của tem này"**
  - Given 1 tem có nhiều dòng log (vd NG rồi OK)
  - When chọn nhiều dòng rồi xoá, hoặc bấm "Xoá tất cả dòng của tem này"
  - Then tất cả dòng được chọn / tất cả dòng của tem đó được xử lý trong CÙNG 1 transaction với cùng 1 lý do; nếu bất kỳ dòng nào vi phạm AC8/AC9 thì KHÔNG xoá dòng nào (all-or-nothing) và báo rõ dòng/tem nào bị chặn
  - Then có hộp xác nhận hiện trước khi xoá: số dòng, số tem, số `Scan` sẽ bị xoá, Lot/Model bị ảnh hưởng

- **AC6 — Lý do bắt buộc**
  - When xác nhận xoá mà lý do trống (hoặc chỉ khoảng trắng)
  - Then chặn, báo lỗi tại ô lý do, không xoá gì. Lý do nhập tự do, KHÔNG có danh sách chọn nhanh (người giao việc chốt 21/12/2026); tối đa 200 ký tự (giống lý do in lại US-42)

- **AC7 — Tem đã phát hành (`GeneratedTag`) khi bị xoá**
  - Given tem bị xoá có bản ghi `GeneratedTag` (US-29)
  - Then `GeneratedTag` được chuyển `Status = Cancelled`, ghi `CancelledBy`, `CancelledAt`, `CancelReason` (= lý do xoá); KHÔNG xoá bản ghi `GeneratedTag`
  - Then KHÔNG giảm `LotTagCounter`: tem thông điện lại nhận số thứ tự mới, Lot chấp nhận nhảy số (khách SELIM chấp nhận số thứ tự tem trong Lot không liền nhau — người giao việc xác nhận 21/12/2026)
  - Then mã tem đã `Cancelled` không được quét/thông điện lại với mã cũ như tem hợp lệ (hành vi trạng thái `Cancelled` hiện có giữ nguyên — dev xác nhận khi khảo sát code, xem điểm mở 7)

- **AC8 — Xoá theo thứ tự: công đoạn sau trước, công đoạn trước sau**
  - Given tem đã có bản ghi `Scan` ở công đoạn sau (vd TĐ2 hoặc công đoạn kế tiếp; kiểm tra toàn hệ thống, không giới hạn Line, vì kiểm tra "đã qua công đoạn liền trước" cũng tra toàn hệ thống)
  - When xoá dòng của tem đó ở công đoạn trước (vd TĐ1)
  - Then bị từ chối `409`, thông báo rõ: "Tem đã được quét ở công đoạn <tên công đoạn> (Line/trạm, thời điểm) — hãy xoá ở công đoạn đó trước", không đổi dữ liệu
  - When người dùng đã xoá xong dòng của tem ở công đoạn sau, rồi xoá lại ở công đoạn trước
  - Then xoá được bình thường (người giao việc chốt 21/12/2026: phải xoá từ công đoạn sau về công đoạn trước)
  - Given khi chọn nhiều dòng của cùng 1 tem ở cả công đoạn sau lẫn công đoạn trước trong CÙNG 1 lần xoá (vd "Xoá tất cả dòng của tem này" có cả TĐ2 và TĐ1)
  - Then hệ thống xử lý được vì công đoạn sau cũng nằm trong lần xoá đó (không báo 409), vẫn all-or-nothing theo AC5
  - Given công đoạn sau KHÔNG phải công đoạn thông điện (chỉ có `Scan`, không có dòng `TesterTestLog`)
  - Then bản này CHẶN `409` với thông báo "Tem đã được quét ở công đoạn <tên công đoạn> (Line/trạm, thời điểm) — chưa hỗ trợ xoá tem đã qua công đoạn này". Việc xoá lượt quét ở công đoạn thường để làm sau, story riêng (người giao việc chốt 21/12/2026). Công đoạn đứng TRƯỚC công đoạn thông điện không ảnh hưởng, không chặn

- **AC9 — Chặn xoá: tem đã vào thùng**
  - Given `Scan` liên kết có `PackingBoxId` có giá trị
  - When xoá
  - Then bị từ chối `409`, thông báo rõ: "Tem đã vào thùng số X (Model/Lot) — không xoá được", không đổi dữ liệu

- **AC10 — Quyền và xác thực**
  - Given người gọi chưa đăng nhập -> `401`; đã đăng nhập nhưng thiếu `TesterLog.Delete` -> `403`; mọi trường hợp này không đổi dữ liệu
  - Given quyền bị thu hồi giữa phiên
  - Then lần gọi xoá kế tiếp bị `403`, UI báo "Bạn không còn quyền xoá" và ẩn chức năng xoá

- **AC11 — Dòng không tồn tại / đã bị xoá bởi người khác**
  - Given 1 dòng được chọn đã bị xoá (vd 2 người cùng xoá)
  - When xác nhận xoá
  - Then báo "Dòng log không còn tồn tại, hãy tải lại danh sách", không tạo bản ghi lưu trữ trùng; với yêu cầu nhiều dòng thì xử lý theo all-or-nothing của AC5

- **AC12 — Chống ghi trùng khi trạm retry (idempotent)**
  - Given endpoint `GET test-logs/lookup` (theo `bootId` + `seq`) dùng để trạm kiểm tra bản ghi đã tồn tại trước khi ghi lại
  - Given 1 bản ghi đã bị xoá (có trong bảng lưu trữ) rồi trạm retry gửi lại đúng `(bootId, seq)` đó
  - Then `lookup` phải tra thêm bảng lưu trữ và trả lời "đã xử lý" để trạm KHÔNG tạo lại bản ghi vừa xoá (không làm tem lỗi sống lại trong Lot)

- **AC13 — Lưu trữ không bị tính vào số liệu**
  - Then bảng lưu trữ không được dùng trong bất kỳ truy vấn đếm số lượng, báo cáo, Andon hay xuất Excel (nội bộ + gửi khách); không có API nào cho phép phục hồi (khôi phục) tem đã xoá ở bản đầu; bảng chỉ thêm, không sửa/xoá

- **AC14 — Andon và Station.Wpf**
  - Then Station.Wpf KHÔNG sửa code; KHÔNG phát SignalR khi xoá (người giao việc chốt 21/12/2026). Số liệu Andon lấy từ server nên tự đúng ở lần làm mới kế tiếp: theo chu kỳ `AndonBoardRefreshIntervalSeconds` (mặc định 30s) hoặc ngay sau lượt scan kế tiếp tại trạm, tuỳ cái nào đến trước

- **AC15 — Mục "Lịch sử xoá log thông điện" riêng trên web-admin (bắt buộc ở bản đầu)**
  - Then web-admin có 1 mục menu RIÊNG "Lịch sử xoá log thông điện" (ngang hàng mục "Log thông điện", không phải tab bên trong), route và trang riêng (người giao việc chốt 21/12/2026)
  - Then mục này dùng permission riêng: resource mới `TesterLogDeletion` + action `View` (`TesterLogDeletion.View`), mặc định CHỈ cấp Admin. Resource mới không nằm trong điều kiện cấp cho Supervisor/Manager của `DbSeeder`, nên chỉ Admin nhận. Admin cấp thêm cho role khác qua UI phân quyền nếu cần; web-admin thêm nhãn tiếng Việt cho resource mới ở trang Phân quyền
  - Then người không có `TesterLogDeletion.View` KHÔNG thấy mục menu, vào thẳng URL thì bị chặn như các trang có `PermissionGuard` khác, gọi API thì nhận `403`
  - Then trang chỉ đọc: lọc theo Lot, Model, mã tem, khoảng ngày, người xoá; hiện thời điểm xoá, người xoá, lý do, kết quả (OK/NG/REJECTED), công đoạn, Line/trạm, mã tem, Lot/Model; xem được snapshot chi tiết của dòng đã xoá; phân trang theo API-Conventions

- **AC16 — Kiểm thử số liệu (xác minh yêu cầu cốt lõi)**
  - Given Lot A có 10 tem OK và 2 tem NG; xoá 1 tem OK có `Scan` (chưa sang công đoạn sau, chưa vào thùng)
  - Then số OK của Lot A còn 9 (NG vẫn 2); xuất Excel nội bộ và Excel gửi khách đều không còn dòng của tem đó; bảng lưu trữ có đúng 1 bản ghi snapshot kèm lý do và người xoá; `LotTagCounter` không đổi
  - Given xoá 1 dòng NG có mã tem
  - Then số NG của Lot giảm 1, số OK không đổi

## Ràng buộc kỹ thuật cho dev (theo quy ước dự án, không phải giải pháp chi tiết)

- Chức năng xoá có kèm snapshot + lý do, không phải xoá "bản ghi thuần liên kết", nên theo `API-Conventions.md` (`DELETE` chỉ dùng cho bản ghi liên kết/cấu hình) nên dùng `POST` có body (vd `POST api/v1/tester/test-logs/delete` kèm danh sách Id + lý do) thay vì `DELETE` có body; dev chốt route cụ thể và bổ sung vào `API-Conventions.md` nếu thêm nhóm endpoint mới.
- Cần migration thêm bảng lưu trữ (không khoá ngoại, theo quy ước dự án) + seed permission `TesterLog.Delete`; nhớ bỏ BOM khi xuất script SQL.
- Service chứa business rule (chặn công đoạn sau/thùng, all-or-nothing), qua Repository/UnitOfWork; Controller chỉ gọi Service.

## Phụ thuộc

US-29 (in tem QR, `GeneratedTag`/`LotTagCounter`), US-33 / US-37 (TĐ1-TĐ2, NG), US-34 (log thông điện, AC6), US-36 (xuất Excel nội bộ + gửi khách), US-38..US-42 (đóng thùng, `PackingBoxId`), ADR-004 (permission động), API-Conventions.

**Cần sửa SRS khi triển khai:** thêm ngoại lệ có kiểm soát vào quy tắc "mọi lượt scan đều lưu lịch sử" (mục 6) — cho phép xoá có quyền + lý do + lưu trữ; thêm AC tương ứng ở mục 7.

**Quyết định đã chốt (người giao việc, 21/12/2026):**
1. Permission mới `TesterLog.Delete`, mặc định CHỈ Admin (không Supervisor, không Manager); Admin cấp thêm qua UI phân quyền nếu cần.
2. Không xoá mềm: snapshot sang bảng lưu trữ rồi xoá khỏi bảng gốc trong 1 transaction; tem xoá không tính vào số lượng/Excel.
3. Xoá theo từng dòng log, chọn nhiều dòng, có "xoá tất cả dòng của tem này"; OK và NG đều xoá được.
4. Kế hoạch/Lot đã kết thúc vẫn cho xoá.
5. `GeneratedTag` chuyển `Cancelled`, không giảm `LotTagCounter`; khách SELIM chấp nhận Lot nhảy số.
6. Tem đã có ở công đoạn sau: phải xoá ở công đoạn sau trước rồi mới xoá ở công đoạn trước. Tem đã vào thùng: chặn.
7. Lý do bắt buộc, nhập tự do, không có danh sách chọn nhanh.
8. "Lịch sử xoá log thông điện" là mục menu riêng (không phải tab), permission riêng `TesterLogDeletion.View`, mặc định chỉ Admin xem; làm ngay bản đầu.
9. Andon không cần cập nhật ngay, chờ lần làm mới kế tiếp (không phát SignalR).
10. `test-logs/lookup` tra thêm bảng lưu trữ.
11. Station.Wpf không đổi code.

12. Tem đã quét ở công đoạn thường đứng sau thông điện: bản này chặn; xoá theo thứ tự từ công đoạn thường về thông điện để làm sau (story riêng). Tem đã vào thùng: chặn.

## Điểm còn mở

1. **Tem `Cancelled` bị quét lại:** dev đã khảo sát (21/12/2026): hệ thống HIỆN CHƯA chặn — `ScanService` không đọc `GeneratedTag.Status`; chỉ chống trùng theo `(TagCode, StageId)` và "đã qua công đoạn liền trước". Vì `Scan` đã bị xoá nên mã cũ về mặt server không còn dấu vết đã quét. Theo chỉ đạo KHÔNG tự thêm logic; cần người giao việc quyết định có bổ sung AC (chặn mã `Cancelled` ở `POST api/v1/scans/tester`) hay không.

## Để làm sau (ngoài phạm vi US-44)

- Xoá lượt quét ở công đoạn thường đứng sau thông điện, theo thứ tự từ công đoạn sau về công đoạn thông điện (2 cách đã bàn: xoá gộp từ trang Log thông điện, hoặc trang riêng xoá lượt quét công đoạn thường).
- Gỡ tem khỏi thùng.

---

## Trạng thái triển khai
- **Trạng thái:** 🟡 Một phần (code + build + test pass; chưa chạy migration/E2E trên MySQL thật, còn điểm mở AC7 về tem Cancelled bị quét lại)
- **Cập nhật:** 2026-12-21

## Lịch sử triển khai

#### 2026-12-21 (ba, tạo story)
- **Tài liệu:** tạo story US-44 từ yêu cầu của người giao việc (xoá tem in lỗi khỏi log thông điện thay vì xoá tay trong MySQL); chưa có code.

#### 2026-12-21 (ba, chốt điểm mở với người giao việc)
- **Tài liệu:** quyền xoá mặc định chỉ Admin; Lot đã kết thúc vẫn xoá được; làm luôn tab "Lịch sử xoá"; không phát SignalR cho Andon; xoá theo thứ tự công đoạn sau → trước; lý do nhập tự do, không chọn nhanh; khách SELIM chấp nhận Lot nhảy số. Còn mở: tem đã sang công đoạn thường / đã vào thùng.

#### 2026-12-21 (ba, đổi "Lịch sử xoá" thành mục riêng)
- **Tài liệu:** AC15 đổi từ tab trong trang "Log thông điện" thành mục menu riêng "Lịch sử xoá log thông điện", permission riêng `TesterLogDeletion.View`, mặc định chỉ Admin.

#### 2026-12-21 (ba, chốt phạm vi công đoạn sau)
- **Tài liệu:** tem đã quét ở công đoạn thường đứng sau thông điện và tem đã vào thùng: bản này chặn, chuyển sang mục "Để làm sau".

#### 2026-12-21 (dev, triển khai backend + web-admin)
- **Domain:** thêm `PermissionResource.TesterLogDeletion` (=19); entity `TesterLogDeletion` (bảng lưu trữ, snapshot JSON dòng log + Scan, người xoá/thời điểm/lý do, BatchId, BootId+Seq để lookup).
- **Application:** `ITesterLogDeletionService`/`TesterLogDeletionService` (xoá all-or-nothing trong `ExecuteInTransactionAsync`, chặn 409 đã vào thùng / có Scan ở công đoạn đứng sau không nằm trong cùng lần xoá — thứ tự theo `LineStageSequence`, công đoạn không xác định được thứ tự coi là đứng sau; `GeneratedTag` -> `Cancelled` khi tem không còn dòng log nào khác, KHÔNG giảm `LotTagCounter`; lịch sử xoá + chi tiết); `DeleteTesterLogsRequestValidator` (lý do bắt buộc ≤200, ≤500 Id); `TesterLogService.LookupAsync` + `RecordCoreAsync` tra thêm bảng lưu trữ (idempotent, `TesterTestLogLookupDto.Deleted`).
- **Infrastructure:** `TesterLogDeletionConfiguration`, `DbSet`, migration `20261221042757_AddTesterLogDeletion`; `DbSeeder`: thêm `TesterLog.Delete` + `TesterLogDeletion.View` vào catalog, loại `Delete` khỏi phần cấp mặc định cho Supervisor/Manager (resource mới chỉ Admin).
- **Api:** `POST api/v1/tester/test-logs/delete` (`TesterLog.Delete`), `GET api/v1/tester/test-log-deletions` + `GET api/v1/tester/test-log-deletions/{id}` (`TesterLogDeletion.View`); policy đăng ký ở `PermissionPolicies.cs` + `Program.cs`.
- **web-admin:** trang "Log thông điện" có ô chọn nhiều dòng, nút "Xoá (n)", "Xoá cả tem", hộp xác nhận (số dòng/tem/Scan, Lot/Model, lý do bắt buộc, hiện lỗi 409/403/404), ẩn chức năng khi 403; trang mới `/tester-log-deletions` ("Lịch sử xoá log thông điện", `PermissionGuard`, menu riêng, drawer snapshot); nhãn ở trang Phân quyền.
- **Station.Wpf:** không đổi, không phát SignalR.
- **Tài liệu:** SRS mục 6 quy tắc 30 + AC-62/AC-63 (ngoại lệ có kiểm soát của quy tắc "mọi lượt scan đều lưu lịch sử").
- **Test:** thêm test mới (`TesterLogDeletionServiceTests`, `DeleteTesterLogsRequestValidatorTests`, 2 test lookup/ghi lại trong `TesterLogServiceTests`); `dotnet test tests/ProductionMES.Application.Tests` tổng 748/748 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi 0 cảnh báo; `npm run build` + `npm run lint` (web-admin) pass.
- **Còn thiếu / lý do giữ 🟡:** (1) chưa chạy migration + thử end-to-end trên MySQL 5.7 thật (đã sinh `migrate-us44.sql` idempotent, không commit); (2) điểm mở 1 ở trên — server chưa chặn quét lại mã tem `Cancelled`; (3) `ScanService` ghi OK retry theo (BootId, Seq) chưa tra bảng lưu trữ (chỉ `lookup` và `POST test-logs` đã tra, theo AC12); (4) chưa có test tự động cho `DbSeeder` (phần chặn Supervisor/Manager nhận `TesterLog.Delete`).

#### 2026-12-21 (deploy, lên VM production)
- **Deploy:** chạy migration `AddTesterLogDeletion` bằng Workbench trên MySQL `192.168.1.107`; deploy API + web-admin commit `4947fe6` lên VM `192.168.1.248` bằng `deploy/deploy.ps1` (lần đầu dùng script tự động); `/health` Healthy. Xem `Documents/DEPLOY-ubuntu-vm-hyperv.md` mục 0.
- **Còn thiếu / lý do giữ 🟡:** chưa có kết quả người giao việc test chức năng xoá trên production; điểm (2)–(4) của mục trên vẫn còn.
