# US-41: In lại tem thùng vừa đóng khi trạm không còn kế hoạch Running

**Là** Công nhân vận hành / Tổ trưởng tại trạm Đóng thùng
**Tôi muốn** nút "IN LẠI" vẫn dùng được cho thùng cuối cùng mà chính trạm này vừa đóng, kể cả khi kế hoạch đã tự chuyển Completed (hoặc Paused) và kể cả sau khi tắt/mở lại ứng dụng
**Để** không bị mất tem thùng cuối của Lot chỉ vì máy in lỗi đúng lúc kế hoạch vừa chạy đủ số lượng

**Bối cảnh (sự cố thật, 15/12/2026):** Lot 900 chạy đủ -> kế hoạch tự Completed (US-05a AC5) -> tem thùng cuối in lỗi -> người dùng tắt/mở lại app -> `GET api/v1/packing-boxes/state` chỉ tìm thùng trong (Model, Lot) của kế hoạch đang Running tại (Line, Stage) của trạm (`PackingBoxService.FindRunningProductionPlanAsync`), không có thì ném `BusinessRuleException`, Station.Wpf nuốt lỗi và nút "IN LẠI" bị mờ -> không in lại được. Bản thân bước in (`GET api/v1/packing-boxes/{id}/print-spec`, `{id}/label`) chỉ cần boxId và in theo snapshot của thùng, không phụ thuộc kế hoạch Running.

## Acceptance Criteria

- **AC1 — Không còn kế hoạch Running: vẫn trả thùng Completed gần nhất của chính trạm**
  - Given trạm Đóng thùng không có kế hoạch Running tại (Line, Stage) của trạm (kế hoạch đã Completed/Paused, hoặc chưa chọn kế hoạch), và trạm này từng đóng xong ít nhất 1 thùng
  - When Station.Wpf mở/mở lại và lấy trạng thái đóng thùng
  - Then server trả về thùng Completed gần nhất (theo thời điểm hoàn tất) do CHÍNH trạm đó đóng (lọc theo `WorkStationId`), không lọc theo kế hoạch/Model/Lot; nút "IN LẠI" sáng và in đúng thùng đó
- **AC2 — Màn hình không lỗi khi không có kế hoạch Running**
  - Given trạm không có kế hoạch Running
  - When lấy trạng thái đóng thùng
  - Then không trả lỗi nghiệp vụ làm vô hiệu nút "IN LẠI"; các phần phụ thuộc kế hoạch Running (thùng đang mở, bộ đếm, số thùng gợi ý, tiến độ Lot) để trống/ẩn; KHÔNG mở overlay nhập số thùng bắt đầu; quét tem vẫn bị chặn theo quy tắc hiện hành (chưa có kế hoạch Running) như cũ
- **AC3 — Có kế hoạch Running: hành vi cũ không đổi**
  - Given trạm có kế hoạch Running
  - When lấy trạng thái đóng thùng
  - Then `LastCompletedBox` vẫn tính theo (Model, Lot) của kế hoạch Running như US-25 AC16 (thùng dùng chung theo (Model, Lot) khi chuyển Line)
- **AC4 — Thùng của kế hoạch đã Completed/Paused vẫn in được**
  - Given thùng thuộc kế hoạch đã Completed hoặc Paused
  - When bấm "IN LẠI"
  - Then bước in chỉ phụ thuộc boxId (print-spec/label), dữ liệu in lấy từ snapshot của thùng (US-28, US-38 AC6), in được như bình thường
- **AC5 — Trạm chưa từng đóng thùng nào**
  - Given không có kế hoạch Running và trạm chưa có thùng Completed nào
  - When mở app
  - Then nút "IN LẠI" bị mờ, không báo lỗi
- **AC6 — Thùng của trạm khác không lẫn vào**
  - Given Line có nhiều trạm Đóng thùng, trạm B đóng thùng mới nhất
  - When trạm A (không có kế hoạch Running) mở app
  - Then trạm A chỉ thấy thùng gần nhất do chính trạm A đóng (không lấy thùng của trạm B)
- **AC7 — Không đổi vòng đời kế hoạch**
  - Then kế hoạch vẫn tự Completed khi đủ PlannedQuantity (US-05a AC5/AC7 giữ nguyên); story này không mở lại/không đổi trạng thái kế hoạch

**Phụ thuộc:** US-25 (AC4/AC13/AC16/AC17), US-28, US-38 (in snapshot), US-05a (vòng đời kế hoạch), ADR-005 (StationApiKey)

**Nguồn FR:** FR-25; FR-37 (bổ sung 15/12/2026)

**Quyết định đã chốt (người giao việc, 15/12/2026):**
1. Khi không có kế hoạch Running, chọn thùng theo `WorkStationId` của trạm (không theo `LineId`).
2. Có kế hoạch Running nhưng thùng cần in thuộc Lot/kế hoạch khác: KHÔNG xử lý ở story này (giữ theo (Model, Lot) như US-25 AC16), in qua US-42.
3. Chỉ trả đúng 1 thùng gần nhất; nhu cầu in thùng cũ hơn giải quyết ở US-42.

---

## Trạng thái triển khai
- **Trạng thái:** ✅ Xong
- **Cập nhật:** 2026-12-18

## Lịch sử triển khai

#### 2026-12-15 (dev, server GetState không ném lỗi khi không có kế hoạch Running + Station.Wpf giữ nút IN LẠI)
- **Application:** `PackingBoxService.GetStateAsync` dùng `FindRunningProductionPlanOrNullAsync`; không có kế hoạch Running thì trả state với `HasRunningPlan = false`, `LastCompletedBox` = thùng Completed gần nhất có `WorkStationId == trạm` (CompletedAtUtc desc, Id desc), `CurrentBox` null, `RequiresStartingBoxNo` false. Có Running giữ nguyên (theo (Model, Lot)). Các hàm khác (`SetStartingBoxNo`, scan...) vẫn ném lỗi như cũ. `PackingBoxStateDto` thêm `HasRunningPlan` (mặc định true).
- **Station.Wpf:** `Models/PackingBoxStateDto` thêm `HasRunningPlan`; `AndonBoardViewModel.ApplyPackingState` khi `HasRunningPlan = false` thì không mở overlay nhập số thùng, xóa bộ đếm/Lot, đặt `_lastCompletedPackingBoxId`/`PackingHasCompletedBox` theo `LastCompletedBox` (null thì nút IN LẠI mờ).
- **Test:** thêm 4 test `PackingBoxServiceTests` (không Running trả thùng gần nhất của trạm; không lấy thùng trạm khác; trạm chưa có thùng; có Running giữ hành vi cũ). Toàn bộ 703/703 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi.
- **Còn thiếu / lý do giữ 🟡:** chưa test tay trên trạm/máy in thật (kế hoạch Completed -> tắt/mở app -> bấm IN LẠI).

#### 2026-12-18 (dev, chốt Xong)
- **Test:** người giao việc xác nhận đã test OK 18/12/2026 (commit code `c733127`); Application.Tests 703/703 pass.
- **Build:** `dotnet build ProductionMES.sln` 0 lỗi.
