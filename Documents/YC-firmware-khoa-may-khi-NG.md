# Yêu cầu sửa firmware — Khoá máy khi NG (chờ App xác nhận)

- **Ngày:** 11/12/2026
- **Áp dụng cho:** firmware máy thông điện ESP32, module 2.16 (kết nối App) và state machine 2.12/2.15
- **Tài liệu gốc:** `spec-firmware-app-link.md` (giao thức v2). File này chỉ mô tả **phần thay đổi**; phần nào không nhắc tới thì giữ nguyên như spec gốc.
- **Mức thay đổi:** nhỏ — thêm 1 trạng thái khoá cho kết quả NG, dùng lại lệnh `#SAVED` / `#DISCARD` / `#RESULT?` đã có, không thêm lệnh mới.

---

## 1. Lý do

Dây đi qua 2 lần thông điện:

- **TĐ1:** dây chưa có tem. NG thì không in tem → App chỉ ghi log NG, không cần quét gì.
- **TĐ2:** dây **đã có tem QR** (in từ TĐ1). Khi NG, App cần người vận hành **quét tem của sợi dây lỗi** để biết tem nào bị NG.

Hiện tại (spec v2, mục 5.1) khi NG máy **không khoá**: báo FAIL xong là sẵn sàng đo tiếp. Người vận hành có thể rút dây lỗi, cắm sợi khác đo luôn trước khi quét tem → App nhận 2 kết quả chồng nhau và có thể gắn nhầm tem của sợi sau vào lỗi của sợi trước.

**Giải pháp:** khi NG (có link App), máy **khoá** giống như khi OK, cho tới khi App gửi lệnh mở khoá. Firmware **không cần biết** đang ở TĐ1 hay TĐ2 — App tự quyết định:

| Trạm | App làm gì khi nhận `R=NG` | Người vận hành thấy |
|---|---|---|
| TĐ1 | Ghi log NG → gửi `#SAVED` **ngay** | Như hiện tại, gần như không thấy khoá (< 1 s) |
| TĐ2 | Bắt quét tem → lưu NG kèm tem → gửi `#SAVED` | Phải quét tem dây lỗi mới đo được sợi tiếp theo |

---

## 2. Thay đổi giao thức (mục 4 spec gốc)

### 2.1 `#HELLO` — thêm key `NGLOCK`

```
#HELLO,FW=1.6.0,PINS=64,GM=C7E2,BOOT=8F21C04D,NGLOCK=1
```

- `NGLOCK=1`: firmware khoá khi NG (theo tài liệu này). App dựa vào key này để biết phải gửi `#SAVED` cho kết quả NG.
- Firmware cũ không có key → App hiểu là không khoá (giữ tương thích).
- Tăng `FW_VERSION` (vd `1.6.0`).

### 2.2 `#PONG` — thêm giá trị `ST=WAIT_NG`

| `ST` | Ý nghĩa |
|---|---|
| `WAIT_NG` *(mới)* | Đang khoá sau kết quả NG, chờ App gửi `SAVED`/`DISCARD`. `SEQ` = SEQ của kết quả NG đang chờ |

Ví dụ: `#PONG,ST=WAIT_NG,SEQ=106`

### 2.3 Lệnh App → ESP32: ý nghĩa mở rộng (không thêm lệnh)

| Lệnh | Spec v2 | **Sửa** |
|---|---|---|
| `#SAVED,SEQ=<n>` | Chỉ hợp lệ ở `kWaitSaved` (OK đã BIND) | Thêm: hợp lệ ở `kWaitNgAck` khi SEQ khớp → mở khoá, trả `#UNLOCKED,SEQ=<n>` |
| `#DISCARD,SEQ=<n>` | `kWaitBind`/`kWaitSaved` | Thêm: hợp lệ ở `kWaitNgAck` khi SEQ khớp → mở khoá, trả `#VOID,SEQ=<n>,REASON=DISCARD` |
| `#RESULT?` | Chỉ gửi lại kết quả OK đang chờ | Thêm: đang `kWaitNgAck` → gửi lại nguyên dòng `#RESULT,...,R=NG,...` (cùng SEQ, cùng `NETS`) |
| `#BIND,SEQ=<n>` | — | Không đổi. Đang `kWaitNgAck` → `#BIND_FAIL,SEQ=<n>,REASON=NG` (App không gửi BIND cho NG) |

### 2.4 Luồng mới

**TĐ1 — NG (App mở khoá ngay):**
```
ESP → #RESULT,SEQ=106,R=NG,GM=C7E2,NETS=...     (LCD/LED/còi báo NG, KHOÁ)
App   ghi log NG
App → #SAVED,SEQ=106
ESP → #UNLOCKED,SEQ=106                          (hết khoá)
      … rút dây đem đi sửa → cắm sợi kế tiếp
```

**TĐ2 — NG (phải quét tem):**
```
ESP → #RESULT,SEQ=106,R=NG,GM=C7E2,NETS=...     (KHOÁ, LCD "NG - Scan QR tag")
      (người vận hành có thể rút dây ra cầm trên tay — máy VẪN KHOÁ)
      (cắm sợi khác vào — máy KHÔNG đo)
App   người vận hành quét tem dây lỗi → App lưu NG kèm tem
App → #SAVED,SEQ=106
ESP → #UNLOCKED,SEQ=106                          (hết khoá)
```

**TĐ2 — Tổ trưởng cho bỏ qua quét tem (tem hỏng):**
```
App → #DISCARD,SEQ=106
ESP → #VOID,SEQ=106,REASON=DISCARD               (hết khoá; App vẫn giữ log NG, chỉ không có tem)
```

**App lỡ mất dòng NG:**
```
ESP → #PONG,ST=WAIT_NG,SEQ=106
App → #RESULT?
ESP → #RESULT,SEQ=106,R=NG,GM=C7E2,NETS=...
```

---

## 3. Thay đổi state machine (mục 5 spec gốc)

### 3.1 Trạng thái mới `kWaitNgAck`

| Trạng thái | Vào khi | Thoát khi |
|---|---|---|
| `kWaitNgAck` *(mới)* | Live scan kết thúc **Fail** **và** `isAppConnected()`, sau khi đã gửi `#RESULT,R=NG` | `SAVED` SEQ khớp → gửi `UNLOCKED` · `DISCARD` SEQ khớp → gửi `VOID,REASON=DISCARD` · mất link → huỷ tại chỗ. Cả 3 trường hợp: còn dây trên jig → `kWaitRemove`, không còn dây → `kWaitInsert` |

**Không có link** khi Fail → giữ nguyên như hiện tại: báo NG, vào thẳng `kWaitRemove`, không khoá, không gửi gì.

### 3.2 Khác biệt quan trọng so với khoá OK (`kWaitBind`)

| | Khoá OK (`kWaitBind`/`kWaitSaved`) | **Khoá NG (`kWaitNgAck`)** |
|---|---|---|
| Rút dây ra | Gửi `VOID,REASON=REMOVED`, **hết khoá** | **KHÔNG** gửi VOID, **VẪN KHOÁ** |
| Lý do | OK phải chứng minh đúng sợi trên jig lúc quét | NG thì dây thường bị rút ra đem sửa; giữ khoá để người vận hành quét tem sợi đang cầm trên tay trước khi đo sợi khác |
| Cắm dây vào khi đang khoá | Không tự Live scan | Không tự Live scan |
| Cần `BIND` | Có | Không (`BIND` → `BIND_FAIL,REASON=NG`) |

### 3.3 Quy tắc khi đang `kWaitNgAck`

- **Không** tự khởi động Live scan dù dò thấy dây cắm vào.
- Nút **Start, Test, Learn, Lưu**: bỏ qua, LCD dòng 1 hiện `Scan QR first` ~1,5 s (giống khoá OK).
- Nút **Exit**: bỏ qua — chỉ App mới mở khoá được.
- Nút **Xoá counter**: vẫn cho phép.
- LED Fail / còi: giữ hành vi báo NG như hiện tại (2.15); LED Fail tắt khi hết khoá.
- Dò dây vẫn chạy nhưng **chỉ để biết** lúc mở khoá nên về `kWaitRemove` hay `kWaitInsert`, không gửi VOID.
- Mất link (quá `LINK_TIMEOUT_MS` không có PING): huỷ khoá tại chỗ, LCD dòng 1 `App lost-NG unlock`, về `kWaitRemove`/`kWaitInsert`. Khi link có lại: `#HELLO` + `PONG ...,SEQ=0`. (Không để máy kẹt khi App tắt.)
- `#GOLDEN?` vẫn trả lời bình thường (như spec gốc).
- Cờ `lastFail_` giữ nguyên cách dùng hiện tại.

### 3.4 Lưu kết quả NG đang chờ

Giữ nguyên dòng `#RESULT` NG (hoặc `SEQ` + chuỗi `NETS`) tới khi thoát `kWaitNgAck`, để trả lời `#RESULT?` đúng y dòng cũ. Dùng chung bộ nhớ với kết quả OK đang chờ (tại 1 thời điểm chỉ có tối đa 1 kết quả chờ).

### 3.5 Counter Pass/Fail cục bộ

Không đổi: Fail tăng counter ngay lúc kết luận, không phụ thuộc App mở khoá.

---

## 4. Hiển thị LCD (20x4, chỉ ASCII)

| Lúc | Dòng gợi ý |
|---|---|
| Vào `kWaitNgAck` | Dòng 1 `NG - Scan QR tag` (các dòng còn lại giữ màn hình báo lỗi NG như hiện tại) |
| Bấm nút bị chặn | Dòng 1 `Scan QR first` ~1,5 s |
| Nhận `SAVED` | Dòng 1 `NG saved` ~1,5 s |
| Nhận `DISCARD` | Dòng 1 `NG void` ~1,5 s |
| Mất link | Dòng 1 `App lost-NG unlock` |

Ở TĐ1 App gửi `SAVED` gần như ngay lập tức nên người vận hành chỉ thấy `NG saved` thoáng qua.

---

## 5. Kiểm thử bổ sung (nối tiếp mục 8 spec gốc)

| # | Kịch bản | Kỳ vọng |
|---|---|---|
| T24 | Có link, cắm dây NG | `#RESULT,...,R=NG,...`; `PONG ST=WAIT_NG,SEQ=n`; LCD `NG - Scan QR tag` |
| T25 | T24 → App gửi `#SAVED,SEQ=n` (dây còn trên jig) | `#UNLOCKED,SEQ=n`, về `kWaitRemove`; rút dây → chờ cắm |
| T26 | T24 → rút dây ra | **Không** có `VOID`, `PONG` vẫn `ST=WAIT_NG,SEQ=n` |
| T27 | T26 → cắm sợi khác vào | Máy **không** đo, không gửi `RESULT` mới |
| T28 | T26 → `#SAVED,SEQ=n` | `#UNLOCKED`, về `kWaitInsert`; cắm sợi mới → đo bình thường, SEQ = n+1 |
| T29 | T24 → `#DISCARD,SEQ=n` | `#VOID,SEQ=n,REASON=DISCARD`, hết khoá |
| T30 | T24 → `#SAVED` sai SEQ | `#ERR,CODE=BAD_SEQ`, vẫn khoá |
| T31 | T24 → `#RESULT?` | Gửi lại đúng dòng NG cũ (cùng SEQ, cùng NETS) |
| T32 | T24 → `#BIND,SEQ=0` / `#BIND,SEQ=n` | `#BIND_FAIL,...,REASON=NG`, vẫn khoá |
| T33 | T24 → bấm Start/Test/Learn/Exit | Bỏ qua, `Scan QR first`; vẫn khoá |
| T34 | T24 → ngừng PING quá `LINK_TIMEOUT_MS` | Tự hết khoá, LCD `App lost-NG unlock` |
| T35 | Không có link, cắm dây NG | Như cũ: báo NG, không khoá, không gửi gì |
| T36 | Boot có link | `#HELLO` có `NGLOCK=1` |

---

## 6. Checklist cho người làm firmware

- [ ] Tăng `FW_VERSION`, thêm `NGLOCK=1` vào `#HELLO`.
- [ ] Thêm trạng thái `kWaitNgAck` vào `HarnessState`; Fail + có link → gửi `RESULT R=NG` rồi vào `kWaitNgAck` (thay vì `kWaitRemove`).
- [ ] `PONG`: `ST=WAIT_NG` + SEQ đang chờ.
- [ ] `SAVED` / `DISCARD` / `RESULT?` xử lý ở `kWaitNgAck` (mục 2.3); `BIND` → `REASON=NG`.
- [ ] Ở `kWaitNgAck`: rút dây **không** VOID, cắm dây **không** Live scan, chặn nút (mục 3.3).
- [ ] Mất link → tự hết khoá.
- [ ] LCD các dòng mục 4.
- [ ] Chạy T24 → T36, và chạy lại T8, T9, T15 (các kịch bản NG cũ) vì hành vi NG đã đổi.

---

## 7. Phía App (để người làm firmware biết, không cần làm)

App (Station.Wpf) sẽ được sửa song song:

- Đọc `NGLOCK` trong `#HELLO`. Có `NGLOCK=1` mới gửi `SAVED` cho kết quả NG; firmware cũ thì giữ cách cũ.
- TĐ1: nhận NG → ghi log → `#SAVED` ngay.
- TĐ2: nhận NG → bắt quét tem → lưu NG kèm tem → `#SAVED`; Tổ trưởng cho bỏ qua → `#DISCARD`.

**Thứ tự triển khai:** cập nhật App **trước**, nạp firmware mới **sau**. App mới vẫn chạy được với firmware cũ (không có `NGLOCK` → NG không khoá như cũ). Ngược lại, nếu nạp firmware mới mà App chưa cập nhật, App cũ sẽ không gửi `SAVED` cho NG → máy kẹt khoá tới khi mất link (tắt App) mới tự mở.
