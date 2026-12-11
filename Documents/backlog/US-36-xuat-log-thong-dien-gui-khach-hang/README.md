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

*(Chưa triển khai.)*
