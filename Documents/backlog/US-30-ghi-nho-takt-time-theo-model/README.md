# US-30: Ghi nhớ takt time theo Model

**Là** Tổ trưởng tạo/sửa kế hoạch sản xuất
**Tôi muốn** hệ thống nhớ takt time đã nhập cho từng Model và tự điền lại khi tôi nhập Model đó lần sau
**Để** không phải tra cứu và nhập lại takt time mỗi lần tạo kế hoạch cho cùng 1 Model

**Bối cảnh:** chốt với người giao việc 05/11/2026, phát sinh trong lúc làm rõ US-29 (in tem QR tại trạm thông điện dùng takt time để tính thời gian bắt đầu kiểm tra khi không đo được). Hiện tại takt time đã **bắt buộc > 0** khi tạo/sửa kế hoạch (`CreateProductionPlanRequestValidator`, `UpdateProductionPlanRequestValidator`) nhưng chưa được ghi nhớ theo Model.

---

## Acceptance Criteria

- **AC1 — Ghi nhớ theo Model**
  - Given Tổ trưởng lưu kế hoạch (tạo mới hoặc sửa) với Model X và takt time T
  - When lưu thành công
  - Then hệ thống lưu/ghi đè takt time T cho Model X. Ghi nhớ **theo Model**, không theo Line.
  - So khớp Model **không phân biệt hoa/thường + tự trim khoảng trắng** (cùng quy ước Model của đóng gói, US-24/AC9).
- **AC2 — Tự điền khi nhập Model đã có**
  - Given Model X đã có takt time ghi nhớ
  - When Tổ trưởng nhập/chọn Model X ở form kế hoạch
  - Then ô takt time tự điền giá trị đã nhớ; Tổ trưởng sửa được, giá trị mới được ghi nhớ khi lưu kế hoạch (AC1).
- **AC3 — Model chưa có takt time**
  - Given Model X chưa từng có takt time
  - When Tổ trưởng nhập Model X
  - Then ô takt time để trống, hiện cảnh báo "Model mới — nhập takt time"; vẫn bắt buộc nhập (> 0) mới lưu được kế hoạch (giữ validator hiện có).
- **AC4 — Không hồi tố**
  - Đổi takt time ghi nhớ của Model **không** làm thay đổi takt time của các kế hoạch đã tạo, cũng không đổi snapshot `Scan.TaktTimeSeconds`.
  - Quy tắc sửa takt time khi kế hoạch đang chạy (US-05/AC5) giữ nguyên.

---

**Quyết định đã chốt (05/11/2026, người giao việc):**
1. Ghi nhớ theo **Model** (không theo Model + Line).
2. Model chưa có takt time → để trống, cảnh báo, bắt buộc nhập.
3. Lưu đè khi Tổ trưởng nhập takt time mới cho Model.

**Gợi ý kỹ thuật (không bắt buộc):** bảng riêng `ModelTaktTime` (Model, ModelNormalized, TaktTimeSeconds, UpdatedAt, UpdatedByUserName), không trộn vào `PackingModelConfig` (cấu hình đóng thùng). Ghi nhớ trong cùng transaction với lưu kế hoạch ở Service. Form kế hoạch hiện nằm ở `Station.Wpf` (`PlanSettingsViewModel`) — thêm API tra cứu takt theo Model.

**Nguồn FR:** SRS FR-30 (bổ sung 05/11/2026); mục 7 AC-44
**Phụ thuộc:** US-05 (tạo/cập nhật kế hoạch)

---

## Trạng thái triển khai

- **Trạng thái:** 🟡 Một phần
- **Cập nhật:** 2026-11-05

## Lịch sử triển khai (ghi chú backlog)

#### 2026-11-05 (ba, tạo story mới)
- Phát sinh từ yêu cầu người giao việc khi làm rõ US-29: takt time bắt buộc và ghi nhớ theo Model.
- Đồng bộ SRS: FR-30 mới, mục 7 AC-44.

#### 2026-11-05 (dev, implement backend + Station.Wpf)
- **Domain:** entity `ModelTaktTime` (Model, ModelNormalized, TaktTimeSeconds, UpdatedAtUtc, UpdatedByUserName).
- **Application:** `ProductionPlanService` ghi nhớ/ghi đè takt theo Model (trim + upper invariant) trong cùng `SaveChanges` với Create/Update kế hoạch (AC1); `GetModelTaktTimeAsync` tra cứu (AC2/AC3); không đụng kế hoạch/scan cũ (AC4).
- **Infrastructure:** `ModelTaktTimeConfiguration`, `DbSet<ModelTaktTime>`, migration `AddModelTaktTime` (chưa `database update` lên DB thật).
- **Api:** `GET api/v1/production-plans/model-takt-time?model=` (policy `ProductionPlan.View`), 404 nếu Model chưa có.
- **Station.Wpf:** `PlanSettingsViewModel.LoadModelTaktTimeCommand` gọi khi rời ô Model: tự điền Takt time (sửa được) hoặc để 0:00 + cảnh báo "Model mới — nhập takt time"; chỉ tra lại khi Model thực sự đổi (mở kế hoạch cũ không bị ghi đè takt).
- **Test:** 5 test mới trong `ProductionPlanServiceTests` (tạo mới, ghi đè khác hoa/thường, sửa kế hoạch, tra cứu, Model chưa có); 21/21 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi.
- **Còn thiếu / lý do giữ 🟡:** chưa chạy migration lên DB thật; chưa test tay UI WPF trên máy trạm.
