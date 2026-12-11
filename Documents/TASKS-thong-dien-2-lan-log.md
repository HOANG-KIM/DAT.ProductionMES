# Danh sách task: Thông điện 2 lần + Log thông điện (US-33 → US-36)

> Giao cho agent `dev`. Nhánh làm việc: `feature/thong-dien-2-lan-log` (đã tách từ `master` sau khi merge PR #2).
> Lập ngày 11/12/2026. Yêu cầu gốc: khách SELIM "Double Inspection" + "Circuit Test LOG DATA".

---

## 0. Đọc trước khi code (bắt buộc)

| Tài liệu | Đọc để biết |
|---|---|
| `CLAUDE.md` | Luật layer, quy ước đặt tên, EF Migrations, cách cập nhật backlog |
| `Documents/backlog/US-34-ket-qua-ng-chi-tiet-pin-va-log-thong-dien/README.md` | AC đầy đủ US-34 |
| `Documents/backlog/US-35-xac-nhan-mau-chuan-khi-ap-dung-ke-hoach/README.md` | AC đầy đủ US-35 |
| `Documents/backlog/US-33-tram-thong-dien-lan-2-khong-in-tem/README.md` | AC đầy đủ US-33 |
| `Documents/backlog/US-36-xuat-log-thong-dien-gui-khach-hang/README.md` | AC đầy đủ US-36 |
| `Documents/spec-firmware-app-link.md` mục 2, 4 (đặc biệt **4.5 `NETS`**), 5 | Giao thức v2 — **nguồn chân lý** |
| SRS FR-12, FR-33 → FR-36, mục 6 quy tắc 25–27, AC-52 → AC-59 | Quy tắc nghiệp vụ tổng |
| `Documents/API-Conventions.md`, `Documents/ADR-004-role-permission-dong.md`, `Documents/ADR-005-auth-station-wpf.md`, `Documents/ADR-007-...md` | Quy ước API, permission, auth trạm, màu Andon |

**Nếu README story và file này lệch nhau → theo README story.** File này chỉ chia việc và chỉ điểm bắt đầu trong code; tên file dưới đây là điểm bắt đầu để tìm, agent tự xác minh trong code trước khi sửa.

## 1. Bối cảnh rút gọn

- **Firmware mới chưa có.** Người giao việc tự sửa firmware theo `spec-firmware-app-link.md`. Mọi phần App phải test được bằng **simulator** (`tools/ProductionMES.Tester.Simulator`) và unit test, đồng thời **vẫn chạy với firmware cũ** (US-34 AC7).
- Code liên quan máy thông điện nằm ở:
  - `src/ProductionMES.Station.Tester/` — parser giao thức (`Protocol/`), state machine (`Station/TesterStationController.cs`, `TesterAbstractions.cs`), `TesterLink.cs`.
  - `src/ProductionMES.Station.Wpf/ViewModels/AndonBoardViewModel.Tester*.cs`, `Services/Tester/`.
  - Server: `ScanService`, `TesterController`, `TesterLabelService`, entity `Scan`, `TesterEventLog`, `WorkStation`, `ProductionPlanStage`.
  - Test: `tests/ProductionMES.Station.Tester.Tests`, `tests/ProductionMES.Application.Tests`.
- Thứ tự làm: **US-34 → US-35 → US-33 → US-36** (mục 3 bên dưới). Mỗi story xong thì build + test + cập nhật tài liệu (mục 4) rồi commit riêng.

---

## 2. Quy tắc chung khi làm

- Định danh code tiếng Anh, comment/tài liệu tiếng Việt.
- Controller chỉ gọi Service; Service không viết LINQ/SQL trực tiếp, chỉ qua Repository/UnitOfWork. Query báo cáo/xuất Excel dùng **Dapper**.
- Schema chỉ qua **EF Core Migrations**, không khóa ngoại ở DB. Pomelo/EF Design giữ `8.0.2`, MySQL `5.7.16`.
- Permission mới thêm vào enum + seed (`src/ProductionMES.Infrastructure/Persistence/DbSeeder.cs`) theo ADR-004, rồi gắn policy ở `Api/Authorization/PermissionPolicies.cs`.
- Endpoint trạm dùng scheme `StationApiKey` (ADR-005); thao tác cần Tổ trưởng dùng luồng đăng nhập nâng quyền tại trạm đã có (giống đổi công tắc máy, In lại tem).
- Andon giữ mockup nền tối (ADR-007), không dùng Light theme.
- Không commit `appsettings.Development.json`, `src/ProductionMES.Station.Wpf/appsettings.json` (đang sửa dở cục bộ), `migrate*.sql`, `setup-client/`, `templates/`.

---

## 3. Task

### Phần A — US-34: NG + chi tiết pin + log thông điện

**A1. Parser giao thức v2** — `Station.Tester/Protocol/`
- [ ] `ResultMessage`: thêm `R` = `OK`/`NG` (enum), `Nets` (string, có thể rỗng; `null` khi firmware cũ không gửi).
- [ ] Message mới `GoldenMessage(GoldenCrc, Pins, Nets)` cho dòng `#GOLDEN`.
- [ ] Lệnh mới `GOLDEN?` trong `TesterCommandKind` (có/không kèm `GM`).
- [ ] Test parser: `RESULT` OK/NG có/không `NETS`, `NETS=` rỗng, `GOLDEN` với `GM=0000`, dòng 64 pin dài ~226 byte.

**A2. Thư viện so mẫu — tính lỗi HỞ/CHẬP** (đặt ở chỗ dùng chung được cho cả trạm và server, vd `ProductionMES.Shared` hoặc `Station.Tester` + bản sao phía Application — agent chọn, ghi lý do)
- [ ] Parse/chuẩn hóa chuỗi `NETS` theo mục 4.5 spec (pin tăng dần, net xếp theo pin nhỏ nhất, bỏ net 1 pin).
- [ ] So mẫu ↔ thực tế ra danh sách lỗi: **HỞ** (2 pin cùng net mẫu nhưng khác net đo), **CHẬP** (các net mẫu khác nhau bị gộp khi đo). Định dạng hiển thị tiếng Việt `HỞ: 5-6`, `CHẬP: (1-2)↔(3-4)`, `HỞ: 7-8 · CHẬP: 7↔(5-6)`; bản tiếng Anh cho Excel `OPEN: 5-6`, `SHORT: (1-2)<->(3-4)`.
- [ ] Unit test đủ 4 ví dụ trong spec mục 4.5 + net 64 pin + `NETS` rỗng.

**A3. Domain + Infrastructure** (tên gợi ý, agent có thể đổi cho khớp quy ước)
- [ ] Entity `TesterGoldenSample`: `GoldenCrc` (unique), `Pins`, `Nets`, `FirstSeenAtUtc`, `FirstSeenBootId`, `FirmwareVersion`.
- [ ] Entity `TesterTestLog` (1 dòng = 1 kết quả máy): `WorkStationId`, `StageId`, `LineId`, `TestRound` (1/2 — lấy từ US-33; trước khi có US-33 mặc định 1), `ProductionPlanId`, snapshot `Customer/Model/Lot/Revision/OperatorNames`, `TagCode?`, `Result` (enum `Ok/Ng/Rejected`), `RejectReason?`, `GoldenCrc`, `Nets?`, `DefectText?`, `FirmwareVersion`, `TesterBootId`, `TesterSeq`, `StartedAtUtc`, `EndedAtUtc`, `ScanId?`.
- [ ] Unique `(WorkStationId, TesterBootId, TesterSeq)` chống ghi trùng khi retry; index theo `Lot`, `EndedAtUtc`.
- [ ] Migration EF.

**A4. Application + Api (phía trạm gọi)**
- [ ] Endpoint (StationApiKey) gửi mẫu chuẩn: lưu nếu GM chưa có.
- [ ] Endpoint (StationApiKey) ghi 1 dòng log `NG` / `REJECTED`. Server tự snapshot kế hoạch đang chạy + `OperatorNames`, tự tính `DefectText` từ mẫu trong DB.
- [ ] Dòng log `OK`: ghi **trong cùng transaction** với lưu `Scan` OK (mở rộng `CreateTesterScanRequest` / `ScanService` thêm `Nets`, `StartedAt`), gắn `ScanId` + `TagCode`.
- [ ] Không có kế hoạch Running → không ghi log (US-34 AC5).
- [ ] Event mới `NetsMismatch` trong `TesterEventType` (OK nhưng NETS khác mẫu — chỉ cảnh báo).
- [ ] Unit test service: ghi OK/NG/REJECTED, retry trùng trả bản ghi cũ, snapshot đúng, tính lỗi đúng.

**A5. State machine trạm** — `Station.Tester/Station/TesterStationController.cs`
- [ ] Nhận `RESULT,R=NG` → gửi log NG lên server, phát notice `WireNg` kèm chuỗi lỗi, **ở lại Ready** (không WaitScan, không BIND/DISCARD).
- [ ] Gặp GM chưa biết (qua `HELLO`/`RESULT`/`GOLDEN`) → gửi `#GOLDEN?`, nhận `#GOLDEN` → đẩy lên server; không lấy được sau 2 lần thử → trạng thái chặn quét + banner (US-34 AC3).
- [ ] Mỗi kết quả OK kết thúc bằng VOID/DISCARD/từ chối/reboot/mất kết nối → gửi log `REJECTED` với lý do tương ứng (đúng 1 dòng/kết quả).
- [ ] Ghi `StartedAt` = lúc thấy `ST=TESTING`, không có thì = kết thúc − takt time (dùng lại logic US-29).
- [ ] Quét QR khi dây NG (`BIND_FAIL,REASON=NG`): đổi thông báo thành "DÂY NG — sửa xong thông điện lại".
- [ ] Firmware cũ (không có `NETS`): chạy như cũ, log `Nets = null`, phát cờ để Andon hiện banner vàng (AC7).
- [ ] Test trong `TesterStationControllerTests` / `TesterIntegrationTests` cho từng nhánh trên.

**A6. Simulator** — `tools/ProductionMES.Tester.Simulator`
- [ ] Hỗ trợ giao thức v2: gửi `RESULT` OK/NG kèm `NETS`, trả `#GOLDEN?`, lệnh giả lập "Learn + Lưu" tự gửi `#GOLDEN` với GM mới, tùy chọn chạy chế độ firmware cũ.

**A7. Station.Wpf (Andon)**
- [ ] Banner đỏ "DÂY NG — <lỗi>", khóa ô quét tới kết quả kế tiếp.
- [ ] Banner vàng "Firmware chưa hỗ trợ log chi tiết (FW x.y.z)".
- [ ] Ẩn nút/mã vạch Chế độ Scan NG (US-18) ở trạm có máy (công tắc BẬT **và** TẮT — US-33 AC8).

**A8. web-admin: trang "Log thông điện"** (US-34 AC6)
- [ ] Permission `TesterLog.View` (seed Admin/Manager/Supervisor).
- [ ] API danh sách có phân trang + lọc: Lot, Model, khoảng ngày, trạm, lần thông điện, kết quả, mã tem (Dapper).
- [ ] Trang danh sách + xem chi tiết (NETS mẫu và thực tế cạnh nhau, danh sách lỗi). Đặt cạnh `web-admin/src/features/reports`.

### Phần B — US-35: Xác nhận mẫu chuẩn

**B1. Server**
- [ ] Entity `TesterGoldenConfirmation`: `WorkStationId`, `ProductionPlanId`, `Model`, `Revision`, `GoldenCrc`, `ConfirmedByUserId/Name`, `ConfirmedAtUtc` + migration.
- [ ] Permission `TesterGolden.Confirm` (seed Supervisor/Admin/Manager).
- [ ] Endpoint xác nhận: **bắt buộc token Tổ trưởng của lần đăng nhập này** (không dùng lại phiên Áp dụng — AC1).
- [ ] Endpoint (StationApiKey) lấy xác nhận gần nhất của (trạm, kế hoạch) để trạm biết đã xác nhận với GM nào (AC4).
- [ ] Event mới `GoldenChanged` (từ/đến).
- [ ] Unit test.

**B2. Trạm**
- [ ] Trạng thái "chờ xác nhận mẫu": sau Áp dụng kế hoạch, khi máy kết nối lần đầu, khi GM ≠ GM đã xác nhận, khi bật lại công tắc mà GM khác. Trong trạng thái này: OK → tự `#DISCARD`, NG → bỏ qua, **không ghi log, không cho quét**.
- [ ] Khởi động lại App, kế hoạch + GM không đổi → không hỏi lại.
- [ ] `GM=0000` → giữ banner "Máy chưa có mẫu — cần Learn", không cho Lưu.
- [ ] Banner Andon: "ĐÃ CÀI MẪU CHUẨN ĐÚNG CHO MODEL <Model> / REV <Revision> CHƯA?" + nút "ĐÃ CÀI ĐÚNG — ĐĂNG NHẬP ĐỂ LƯU". **Không hiển thị GM**. GM đổi giữa ca thêm dòng "Mẫu trên máy vừa thay đổi — xác nhận lại".
- [ ] Công tắc TẮT (Bypass) → không hỏi.
- [ ] Test state machine cho từng điều kiện kích hoạt.

### Phần C — US-33: Trạm Thông điện lần 2

**C1. Cấu hình trạm**
- [ ] `WorkStation`: thêm "Lần thông điện" (gợi ý enum `TesterRound { First = 1, Second = 2 }`, mặc định `First` cho trạm hiện có) + migration.
- [ ] DTO/validator/API quản lý trạm + form web-admin `features/work-stations` (chỉ hiện khi "Trạm có máy thông điện").
- [ ] `station-state` trả thêm lần thông điện cho trạm.

**C2. Trạm Lần 2**
- [ ] Sau `RESULT OK`: **không** cấp/in tem, vào thẳng chờ quét với chữ "THÔNG ĐIỆN LẦN 2 OK — QUÉT TEM TRÊN DÂY".
- [ ] Màn Chọn kế hoạch không bắt chọn template tem; ẩn In lại / Hủy tem / In tay Bypass.
- [ ] Quét tem → kiểm tra FR-08 (chỉ kiểm tra) → hợp lệ: BIND → lưu → SAVED như US-12.
- [ ] **Mọi lý do từ chối** (chưa qua TĐ1, trùng tem TĐ2, khóa rework…): banner đúng lý do, **không lưu `Scan`, không Lưu/Thoát US-27**, App tự `#DISCARD`, log `REJECTED` có mã tem + lý do. (Đã chốt: giữ cách này, không thêm cảnh báo "có thể quét nhầm".)
- [ ] Trạm Lần 1 giữ nguyên hành vi US-29 ("SAI TEM" → vẫn chờ, không DISCARD).
- [ ] `TesterTestLog.TestRound` lấy theo cấu hình trạm.

**C3. Thông báo "CHƯA THÔNG ĐIỆN LẦN n"**
- [ ] Khi từ chối vì chưa qua công đoạn liền trước và công đoạn liền trước được phục vụ bởi trạm thông điện → thông báo "CHƯA THÔNG ĐIỆN LẦN <n>" (n theo cấu hình trạm của công đoạn đó). Công đoạn thường giữ câu cũ. Áp dụng ở cả TĐ2 lẫn công đoạn thường sau TĐ2 (vd Ngoại quan).
- [ ] Unit test `ScanService`/`ProductionPlanStageService` cho 3 trường hợp: liền trước là TĐ1, là TĐ2, là công đoạn thường.

**C4. Bypass ở trạm Lần 2**
- [ ] Giữ cơ chế US-11, lưu `TesterMode = Bypass`, không ghi log thông điện, không có In tay.

### Phần D — US-36: Xuất Excel gửi khách

- [ ] Permission `TesterLog.Export` (seed Admin/Manager/Supervisor).
- [ ] Service xuất (ClosedXML đã có trong `ProductionMES.Application`, xem cách US-23 làm): lọc Lot (1 hoặc nhiều) + khoảng ngày tùy chọn; không chọn Lot thì bắt buộc khoảng ngày. **Chỉ dòng OK/NG**.
- [ ] Sheet `Summary`: `Model | Lot | Rev | 1st Test OK | 1st Test NG | 2nd Test OK | 2nd Test NG` (đếm theo lượt, **không** First Pass Yield).
- [ ] Sheet `Test Log`: `Label (QR) | Start | End | Station | Test Round | Operator | Model | Lot | Rev | Result | Measured Nets | Defect | Reference Nets | First Seen`. Giờ VN (`yyyy-MM-dd HH:mm:ss`, xem BUG-01), Operator **bỏ dấu tiếng Việt**, `Test Round` = `1st`/`2nd`, Defect tiếng Anh.
- [ ] Tên file `CircuitTestLog_<Lot hoặc yyyyMMdd-yyyyMMdd>.xlsx`.
- [ ] Nút "Xuất file gửi khách" trên trang Log thông điện (A8).
- [ ] Test: đúng cột, loại REJECTED, bỏ dấu, đếm Summary đúng theo dữ liệu mẫu ở README US-36 AC5; 20.000 dòng < 30 giây.

---

## 4. Định nghĩa "xong" cho mỗi story

1. `dotnet build ProductionMES.sln` không lỗi biên dịch. Lỗi khóa file MSB3021/MSB3027 do app đang chạy thì ghi rõ, không tính là lỗi.
2. `dotnet test tests/ProductionMES.Application.Tests` và `dotnet test tests/ProductionMES.Station.Tester.Tests` pass hết.
3. `npm run build` trong `web-admin` OK (nếu story có sửa web-admin).
4. Thêm mục "Lịch sử triển khai" vào README story theo format `#### YYYY-MM-DD (dev, mô tả ngắn)` + bullet từng phần (xem `CLAUDE.md`).
5. Cập nhật cột Trạng thái + ngày trong bảng `Documents/BACKLOG-user-story.md`. **Dùng 🟡 Một phần** khi chưa test với firmware mới / máy thật / migration chưa chạy DB thật; không tự đặt ✅.
6. Commit riêng từng story, message dạng `US-34: ...`, có dòng `Co-Authored-By`.

## 5. Ngoài phạm vi (không làm)

- Sửa firmware ESP32 (người giao việc tự làm).
- Ngoại quan lần 2 (chỉ đánh dấu vật lý / cấu hình công đoạn thường).
- Tự động gửi email log hàng tuần.
- Đăng ký cố định mẫu chuẩn ↔ Model; hiển thị GM/mẫu lần trước trên banner.
- Cảnh báo "có thể đã quét nhầm" ở TĐ2.
- Hàng đợi offline / gửi bù kết quả khi mất kết nối máy.
- Viết lại toàn bộ `Documents/spec-app-wpf-station.md` (chỉ cần nếu agent thấy cần, không bắt buộc).

## 6. Báo cáo khi xong

Liệt kê theo story: commit hash, số test thêm, kết quả build/test, phần còn thiếu, các chỗ phải tự quyết định khác với tài liệu (kèm lý do).
