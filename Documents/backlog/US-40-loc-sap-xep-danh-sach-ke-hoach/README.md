# US-40: Lọc, sắp xếp và tìm kiếm danh sách kế hoạch ở tab "Cài đặt kế hoạch" và "Chọn kế hoạch"

**Là** Tổ trưởng
**Tôi muốn** danh sách kế hoạch tại trạm chỉ hiện các kế hoạch còn cần làm, kế hoạch đang chạy nằm trên cùng, và tìm nhanh được theo Khách hàng / Model / Lot
**Để** khi số kế hoạch tăng lên theo thời gian, màn hình không bị rối và không phải cuộn tìm

**Bối cảnh:** yêu cầu 14/12/2026. Kế hoạch chạy đủ số lượng chỉ chuyển `Completed` tại công đoạn đó (US-05a AC5), không bị xoá. Tab "Chọn kế hoạch" (US-05b) đã ẩn kế hoạch Completed/Cancelled nhưng sắp cũ nhất trước. Tab "Cài đặt kế hoạch" (US-05) hiện **mọi kế hoạch của mọi Line**, không lọc trạng thái, không sắp xếp. Danh sách sẽ dài ra mãi.

Quyết định đã chốt với người giao việc (14/12/2026):
- "Đã kết thúc" xét **theo công đoạn của trạm đang đứng** (`StationOptions.StageId`), không chờ mọi công đoạn xong.
- Thứ tự: Running → Paused ghim đầu, còn lại theo Thời gian bắt đầu **mới nhất trước**.
- Đợt này chỉ làm: ô tìm kiếm và cột trạng thái có màu. **Không** làm lọc theo Line, lọc khoảng thời gian, phân trang server.
- Chức năng **xoá kế hoạch**: người giao việc quyết định bỏ qua, không làm.

---

## Acceptance Criteria

- **AC1: Tab "Cài đặt kế hoạch" mặc định ẩn kế hoạch đã kết thúc tại công đoạn của trạm**
  - Given trạm có `StageId` = S
  - Then danh sách không hiện kế hoạch có trạng thái `Completed` hoặc `Cancelled` tại cặp (kế hoạch, S).
  - Kế hoạch đã xong ở công đoạn khác nhưng chưa xong ở S vẫn hiện. Kế hoạch xong ở S nhưng còn chạy ở công đoạn khác thì ẩn.
  - Kế hoạch chưa có bản ghi `ProductionPlanStage` tại S được coi là `Draft` (giống US-05b).

- **AC2: Xem lại kế hoạch đã kết thúc**
  - Ô tích "Hiện cả kế hoạch đã kết thúc (tại công đoạn trạm)" ở tab Cài đặt kế hoạch. Tích vào thì tải lại đầy đủ.
  - Tab Chọn kế hoạch giữ ô tích "Hiện cả kế hoạch đã Completed/Cancelled" như cũ (US-05a AC7).

- **AC3: Thứ tự sắp xếp, áp dụng cho cả 2 tab**
  - Kế hoạch `Running` lên đầu, tiếp theo `Paused`, còn lại sắp theo Thời gian bắt đầu giảm dần (mới nhất trước). Cùng Thời gian bắt đầu thì kế hoạch tạo sau (Id lớn hơn) đứng trước.
  - Trạng thái dùng để sắp là trạng thái tại công đoạn của trạm (tab Cài đặt) hoặc công đoạn đang chọn trong combobox (tab Chọn kế hoạch).
  - Server sắp sẵn. Kế hoạch vừa tạo được chèn lên đầu danh sách ngay, không cần tải lại.

- **AC4: Ô tìm kiếm, áp dụng cho cả 2 tab**
  - Gõ để lọc ngay (không cần bấm nút) theo Khách hàng / Model / Lot, khớp chuỗi con.
  - Không phân biệt hoa/thường, bỏ qua dấu thanh tiếng Việt ("hai" khớp "Hải"). "Đ" là chữ cái riêng nên "d" không khớp "Đ".
  - Lọc trên client với danh sách đã nạp; ô trống thì hiện tất cả.

- **AC5: Cột "Trạng thái" bằng tiếng Việt, có màu, áp dụng cho cả 2 tab**
  - Chưa chạy (Draft, xám) · **Đang chạy** (Running, xanh lá, đậm) · **Tạm dừng** (Paused, cam, đậm) · Hoàn thành (Completed, xanh dương) · Đã đóng (Cancelled, xám mờ).
  - Màu lấy từ `Themes/AppColors.xaml` (ADR-007), thêm `StatusInfoBrush`.
  - Tab Cài đặt: trạng thái tại công đoạn của trạm. Trạm chưa cấu hình công đoạn thì ô hiện "—".
  - Ô "Trạng thái / Tiến độ" ở khung chi tiết của tab Chọn kế hoạch cũng hiện chữ tiếng Việt.

- **AC6: Bộ đếm**
  - Hiện "Hiển thị X / Y kế hoạch": X là số dòng sau khi lọc tìm kiếm, Y là số kế hoạch đã nạp từ server.

- **AC7: Tương thích API**
  - `GET api/v1/production-plans` thêm query `includeClosed` (mặc định `false`) và trả thêm `planStatus` trong DTO.
  - Chỉ lọc khi có `stageId`. Không gửi `stageId` thì không lọc và `planStatus` = null; thứ tự vẫn là mới nhất trước.
  - web-admin không gọi API này, nên không bị ảnh hưởng.

---

## Phụ thuộc

- US-05, US-05a, US-05b (đã xong); US-39 (tham số `stageId` của `GET production-plans`).

## Ngoài phạm vi (có thể làm đợt sau nếu danh sách vẫn quá dài)

- Lọc theo Line ở tab Cài đặt, lọc khoảng thời gian, phân trang phía server.
- Xoá kế hoạch (người giao việc đã quyết định không làm).

---

## Lịch sử triển khai

#### 2026-12-14 (dev, lọc/sắp xếp/tìm kiếm danh sách kế hoạch)
- **Application:** thêm `PlanListOrdering` (Running → Paused → StartTime giảm dần → Id giảm dần) dùng chung. `ProductionPlanService.GetAllAsync(stageId, includeClosed)` ẩn Completed/Cancelled tại công đoạn khi có `stageId` và trả `PlanStatus` (chưa có bản ghi = Draft); `GetByIdAsync` cũng trả `PlanStatus` khi có `stageId`. `ProductionPlanStageService.GetByLineAndStageAsync` đổi từ cũ nhất trước sang `PlanListOrdering`. `ProductionPlanDto.PlanStatus` (nullable).
- **Api:** `GET api/v1/production-plans` thêm query `includeClosed`.
- **Station.Wpf:** `ProductionPlanDto.PlanStatus`, `IProductionPlanApiClient.GetAllAsync(stageId, includeClosed)`. Thêm `PlanSearchFilter` (lọc client, bỏ dấu/hoa thường), `PlanStatusToTextConverter`, `Themes/PlanStatusTemplates.xaml` (ô trạng thái có màu, merge trong `App.xaml`), `StatusInfoBrush` trong `AppColors.xaml`. Tab Cài đặt: ô tìm kiếm, ô tích "Hiện cả kế hoạch đã kết thúc", bộ đếm, cột Trạng thái, kế hoạch mới chèn lên đầu. Tab Chọn kế hoạch: ô tìm kiếm, bộ đếm, cột Trạng thái có màu đưa lên đầu, thêm cột "Bắt đầu", khung chi tiết hiện trạng thái tiếng Việt.
- **Test:** thêm `ProductionPlanServiceListTests` (6 test AC1/AC2/AC3/AC5/AC7) và 1 test sắp xếp trong `ProductionPlanStageServiceTests`. Tổng 695 test, pass 695.
- **Build:** `dotnet build ProductionMES.sln` OK (0 lỗi).
- **Nghiệm thu:** người giao việc đã test OK trên bản build 14/12/2026 -> ✅. Chưa có test tự động cho phần WPF.
