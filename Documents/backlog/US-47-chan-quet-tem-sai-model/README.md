# US-47: Chặn quét tem sai Model

**Là** người vận hành/Tổ trưởng
**Tôi muốn** hệ thống từ chối ngay khi quét tem của Model khác với kế hoạch đang chạy
**Để** không lẫn dây của Model này vào Lot/thùng của Model khác

**Bối cảnh (25/12/2026):** ở Đóng thùng, Lot POSK2651-01489B thùng 5 bị quét lẫn dây DA96-01489A, Lot POSK2651-01489A thùng 11 bị quét lẫn dây DA96-01489B. FR-08 chỉ kiểm tra trùng tem và công đoạn liền trước nên không phát hiện được.

## Acceptance Criteria

- **AC1 — Từ chối tem sai Model ở mọi công đoạn**
  - Given kế hoạch đang chạy Model DA96-01489B
  - When quét tem SELIM có mã sản phẩm DA9601489A
  - Then từ chối với lý do "SAI MODEL: tem của DA9601489A, đang chạy DA96-01489B", trước các bước kiểm tra khóa rework, trùng tem, công đoạn liền trước
- **AC2 — Cách so khớp**
  - Mã tem = `LQ` + mã sản phẩm + `SK86` + ...; mã sản phẩm = Model bỏ dấu `-`; không phân biệt hoa/thường
  - Có `SK86` -> so khớp tuyệt đối (Model DA96-01489 không nhận tem DA96-01489A); không có -> chỉ so phần đầu
- **AC3 — Tem không bắt đầu bằng `LQ`** (khách khác) -> bỏ qua kiểm tra này
- **AC4 — Không ảnh hưởng số lượng**
  - Lượt bị từ chối không cộng vào thùng/sản lượng; dùng cơ chế Lưu/Thoát của US-27
  - Dùng lại `ScanResult.PreviousStageNotPassed` (như US-46), chỉ khác lý do -> không cần cập nhật App trạm, web-admin, không migration
- **Ngoài phạm vi:**
  - Không kiểm tra Lot (người giao việc chốt 26/12/2026): 2 Lot CÙNG Model quét lẫn nhau vẫn không bị phát hiện
  - Scan NG thủ công (US-18) không kiểm tra Model
  - Không sửa dữ liệu đã quét nhầm trước đó

**Phụ thuộc:** US-08, US-25, US-27, US-29

## Lịch sử triển khai

#### 2026-12-26 (dev, chặn quét tem sai Model)
- **Application:** thêm `TagModelChecker`; `ScanService` gọi trong lõi kiểm tra chung (scan thường, kiểm tra trước, lưu theo máy thông điện, NG Thông điện 2)
- **Test:** thêm `TagModelCheckerTests` + 3 ca trong `ScanServicePackingTests`; toàn bộ `ProductionMES.Application.Tests` 803 pass
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi, 0 cảnh báo
- **Còn thiếu / lý do giữ 🟡:** chưa commit, chưa thử tại trạm. Phải kiểm tra Model của các kế hoạch SELIM đang chạy nhập đúng dạng (vd `DA96-01489B`), nếu không trạm sẽ từ chối cả Lot

#### 2026-12-26 (dev, deploy server)
- **Api:** đã deploy production (`0ef94ad-dirty`, chung bản với US-46), `/health` Healthy, không migration
- **Còn thiếu / lý do giữ 🟡:** chưa quét thử tem đúng/sai Model tại trạm
