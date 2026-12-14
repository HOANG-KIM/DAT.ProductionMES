# US-39: Người vận hành theo từng công đoạn của kế hoạch (không dùng chung cả kế hoạch)

**Là** Tổ trưởng / Ban quản lý
**Tôi muốn** khai báo "Người vận hành" riêng cho từng công đoạn của một kế hoạch sản xuất, để việc sửa tên ở trạm này không làm đổi tên ở công đoạn khác
**Để** lịch sử scan, log thông điện, Andon board, tem đóng thùng và báo cáo Lot luôn hiện đúng người phụ trách của chính công đoạn đó

**Bối cảnh:** phát hiện 14/12/2026. Hiện `ProductionPlan.OperatorNames` là 1 giá trị dùng chung cho cả kế hoạch (FR-05, FR-10, SRS mục 8.1/8.2). Tình huống lỗi: kế hoạch A đã cài cho công đoạn Thông điện với người vận hành XXX. Tổ trưởng sang trạm Thông điện 2 hoặc Đóng thùng, vào "Cài đặt kế hoạch" sửa người vận hành thành YYY. Hậu quả: công đoạn Thông điện cũng thành YYY. Các lượt scan Thông điện sau đó bị snapshot tên YYY (sai), Andon board trạm Thông điện hiện YYY, log thông điện và tem đóng thùng cũng lấy YYY.

Nguyên tắc chốt (yêu cầu người giao việc 14/12/2026): **người vận hành độc lập theo từng cặp (Kế hoạch, Công đoạn)**. Sửa ở công đoạn nào thì chỉ công đoạn đó đổi. Lịch sử scan cũ giữ nguyên (đã là snapshot, US-10).

Các điểm ghi **(Đề xuất)** là BA đề xuất; người giao việc đã đồng ý triển khai theo mặc định ở mục "Câu hỏi mở" (14/12/2026).

---

## Acceptance Criteria

- **AC1 — Người vận hành thuộc cặp (Kế hoạch, Công đoạn)**
  - Mỗi cặp (Kế hoạch, Công đoạn) có một giá trị "Người vận hành" riêng (free-text, nhiều tên, tối đa 500 ký tự như hiện nay). Giá trị này nằm ở cấp `ProductionPlanStage`, không còn ở cấp `ProductionPlan`.
  - Sửa người vận hành của công đoạn X không thay đổi giá trị của bất kỳ công đoạn nào khác trong cùng kế hoạch, và không đổi kế hoạch khác.
  - Công đoạn chưa được khai báo thì giá trị là rỗng, hiển thị "(chưa khai báo)". **Không** lấy giá trị của công đoạn khác làm mặc định.

- **AC2 — Trang "Cài đặt kế hoạch" tại trạm chỉ đọc/ghi người vận hành của công đoạn của trạm (Đề xuất)**
  - Given Tổ trưởng đăng nhập nâng quyền tại trạm có `StageId` = S (cấu hình `appsettings.json` của trạm) và đang mở kế hoạch P
  - When màn hình nạp kế hoạch để sửa
  - Then ô "Người vận hành" hiển thị giá trị của cặp (P, S). Nhãn ghi rõ công đoạn, ví dụ "Người vận hành — công đoạn Thông điện".
  - When Tổ trưởng sửa và lưu
  - Then chỉ cặp (P, S) được cập nhật. Các cặp (P, công đoạn khác) giữ nguyên. Các trường còn lại của kế hoạch (Số lượng, Takt time, Lot...) vẫn chung cho cả kế hoạch như cũ.
  - Kịch bản nghiệm thu chính (tái hiện lỗi): kế hoạch A, Thông điện = "XXX". Tại trạm Thông điện 2 hoặc Đóng thùng, Tổ trưởng sửa thành "YYY". Kết quả: công đoạn của trạm đó = "YYY", Thông điện vẫn "XXX".

- **AC3 — Tạo kế hoạch mới: người vận hành áp cho công đoạn của trạm đang thao tác (Đề xuất)**
  - Given Tổ trưởng tạo kế hoạch mới tại trạm có công đoạn S, và S thuộc trình tự công đoạn của Line đã chọn
  - When nhập "Người vận hành" và lưu
  - Then giá trị chỉ được ghi cho cặp (kế hoạch mới, S). Các công đoạn khác của kế hoạch để rỗng, cho tới khi Tổ trưởng tại trạm công đoạn đó nhập ở AC2.
  - Ô "Người vận hành" vẫn **bắt buộc** khi S thuộc trình tự của Line (giữ rule hiện tại: không để trống, tối đa 500 ký tự).
  - Given Line đã chọn (combobox "Line áp dụng", US-05 AC1a) khác Line của trạm và công đoạn S **không** thuộc trình tự của Line đó
  - Then ô "Người vận hành" bị vô hiệu hóa kèm ghi chú "Công đoạn của trạm này không thuộc Line đã chọn — người vận hành sẽ được khai báo tại trạm của từng công đoạn". Vẫn lưu được kế hoạch. Phía server nếu nhận `OperatorNames` không rỗng cho công đoạn không thuộc trình tự Line thì từ chối với thông báo rõ ràng (không bỏ qua âm thầm).

- **AC4 — Màn "Chọn kế hoạch" hiển thị người vận hành theo công đoạn đang chọn**
  - Given combobox "Công đoạn" ở màn Chọn kế hoạch (SRS mục 6 quy tắc 13) đang chọn công đoạn T
  - Then cột/ô "Người vận hành" của mỗi kế hoạch hiện giá trị của cặp (kế hoạch, T). Chọn công đoạn khác thì hiện giá trị khác.
  - Màn này chỉ **xem**, không sửa người vận hành. Muốn sửa phải làm tại trạm của công đoạn đó (AC2).

- **AC5 — Snapshot lượt scan lấy theo công đoạn của lượt scan**
  - Given trạm công đoạn S có kế hoạch P đang Running
  - When có lượt scan (OK, NG chủ động US-18, bị từ chối được Tổ trưởng "Lưu" theo US-27, Bypass, NG thông điện TĐ2 US-37)
  - Then `Scan.OperatorNames` = người vận hành của cặp (P, S) tại thời điểm tạo bản ghi.
  - Sửa người vận hành của (P, S) sau đó **không** đổi các `Scan` đã lưu. Sửa người vận hành của (P, công đoạn khác) không ảnh hưởng gì tới scan của S.
  - Lượt scan bị từ chối rồi được xác nhận "Lưu" (US-27) vẫn dùng snapshot tại lượt scan gốc (US-10 AC5), không tra cứu lại.
  - Hàng đợi offline (FR-16): giữ nguyên hành vi hiện có là snapshot tại lúc server xử lý. Không đổi trong story này.

- **AC6 — Lịch sử cũ giữ nguyên**
  - Mọi `Scan.OperatorNames`, `TesterTestLog.OperatorNames` đã có không bị sửa bởi migration hay bởi bất kỳ thao tác nào sau này.

- **AC7 — Andon board theo công đoạn**
  - Andon board của trạm công đoạn S hiển thị người vận hành của cặp (kế hoạch Running tại S, S) (ô PER). Rỗng thì hiện "(chưa khai báo)" thay vì để trống.
  - Đổi người vận hành ở công đoạn khác không làm Andon của S đổi. Andon của S cập nhật theo cơ chế làm tươi hiện có sau khi sửa ở chính S.

- **AC8 — Log thông điện, báo cáo Lot, tem đóng thùng**
  - **Log thông điện (US-34):** dòng log mới ghi `OperatorNames` của cặp (kế hoạch, công đoạn của trạm thông điện). Web-admin `/tester-logs` và Excel US-36 cột "Nhân viên" tự đúng nhờ snapshot, không đổi cấu trúc. Dòng cũ giữ nguyên.
  - **Báo cáo Lot (US-21 AC12) và Excel báo cáo Lot:** cột "Nhân viên" vẫn là `Scan.OperatorNames` (snapshot), nay là người của chính công đoạn đã scan. Đổi lại diễn giải: "Người vận hành khai báo theo (kế hoạch, công đoạn)".
  - **Tem đóng thùng (US-28/US-38, token `{{OperatorNames}}`):** lấy người vận hành của cặp (kế hoạch của thùng, công đoạn của trạm đóng thùng). Hành vi hiện có của "In lại" giữ nguyên: đọc giá trị hiện tại, không snapshot trên thùng. Mô tả token trong web-admin sửa thành "Nhân viên vận hành (theo công đoạn Đóng thùng của kế hoạch)".

- **AC9 — Xác nhận khi đổi người vận hành giữa chừng (Đề xuất)**
  - Given cặp (P, S) đang `Running` hoặc `Paused` và đã có ít nhất 1 lượt scan ở S
  - When Tổ trưởng đổi "Người vận hành" của (P, S) sang giá trị khác (so sánh sau khi trim)
  - Then server trả 409 kèm thông báo nêu rõ công đoạn, ví dụ: "Đổi người vận hành công đoạn Thông điện từ 'XXX' sang 'YYY'. Các lượt scan đã lưu giữ nguyên tên cũ." UI hiện hộp xác nhận "Xác nhận lưu thay đổi?" (cùng cơ chế `Confirm` đã có cho Số lượng/Takt time ở PlanSettings). Xác nhận mới lưu.
  - Chưa có scan, hoặc cặp ở Draft/Completed/Cancelled: sửa tự do, không cần xác nhận.
  - Lần đầu khai báo (giá trị cũ rỗng) không cần xác nhận.
  - Ghi log ứng dụng (Serilog) cho mỗi lần đổi: tài khoản, kế hoạch, công đoạn, giá trị cũ → mới. Không tạo bảng audit riêng.

- **AC10 — Áp dụng kế hoạch khi công đoạn chưa khai báo người vận hành (Đề xuất)**
  - Given Tổ trưởng "Áp dụng" kế hoạch P tại trạm công đoạn S mà cặp (P, S) chưa có người vận hành
  - Then hiện cảnh báo "Công đoạn này chưa khai báo người vận hành — các lượt scan sẽ lưu tên trống. Vào Cài đặt kế hoạch để nhập". Cho **Tiếp tục** hoặc **Hủy**. Không chặn cứng.
  - Nếu tiếp tục, `Scan.OperatorNames` = rỗng cho tới khi khai báo. Scan đã lưu không bị sửa ngược khi khai báo muộn (AC6).

- **AC11 — Công đoạn chưa có bản ghi `ProductionPlanStage` (get-or-create)**
  - Khi Tổ trưởng lưu người vận hành cho cặp (P, S) mà chưa có bản ghi thì hệ thống **tạo bản ghi Draft** (cùng cơ chế get-or-create hiện có) rồi ghi người vận hành. Không đổi `PlanStatus` của cặp.
  - Cặp chưa có bản ghi hiển thị người vận hành rỗng ở mọi nơi đọc (AC4, AC7).
  - Công đoạn thêm vào trình tự Line sau khi kế hoạch đã tạo: bắt đầu rỗng, không tự thừa hưởng từ công đoạn khác.

- **AC12 — Công đoạn không thuộc kế hoạch / Line**
  - Cập nhật người vận hành cho công đoạn không thuộc trình tự công đoạn của Line của kế hoạch → server từ chối (cùng thông báo lỗi `GetOrCreatePlanStageAsync` đang dùng).
  - Trạm cấu hình `StageId` không thuộc trình tự Line của kế hoạch đang xem trong PlanSettings → ô người vận hành bị vô hiệu hóa với ghi chú như AC3. Các trường chung vẫn sửa được.
  - Kế hoạch không tồn tại → lỗi 404 như hiện tại.

- **AC13 — Migration dữ liệu**
  - Thêm cột `OperatorNames` (chuỗi tối đa 500, không null, mặc định rỗng) vào `ProductionPlanStage`.
  - Với mỗi kế hoạch hiện có: (a) cập nhật mọi `ProductionPlanStage` đã tồn tại của kế hoạch đó bằng `ProductionPlan.OperatorNames`; (b) với mỗi công đoạn thuộc trình tự Line (`LineStageSequence`) mà kế hoạch chưa có bản ghi, **tạo bản ghi Draft** với `OperatorNames` = giá trị của kế hoạch. Lý do: mọi công đoạn đang dùng chung 1 giá trị, nên sao chép cho tất cả giữ đúng hiện trạng.
  - Sau khi sao chép, **bỏ cột** `ProductionPlan.OperatorNames` (tránh 2 nguồn sự thật). **Backup DB trước khi chạy.** `Down` khôi phục cột bằng giá trị của công đoạn có `SequenceNumber` nhỏ nhất trong kế hoạch.
  - Chạy trên DB không có dữ liệu phải không lỗi. Cắt BOM khỏi file SQL sinh ra trước khi deploy (MySQL 5.7).
  - Không dùng khóa ngoại (quy ước dự án).

- **AC14 — Tương thích client trạm trong thời gian chuyển đổi**
  - Station.Wpf và API cập nhật cùng đợt deploy. Trạm chưa cập nhật gọi Create/Update có `OperatorNames` không rỗng mà thiếu công đoạn → server **từ chối** với thông báo "Cập nhật phần mềm trạm", tránh ghi nhầm công đoạn.

---

## Phụ thuộc

- US-05, US-05a, US-05b, US-03 (get-or-create `ProductionPlanStage`).
- US-10 (snapshot scan), US-27, US-21 (báo cáo Lot AC12), Andon (ô PER).
- US-34/US-36/US-37 (log thông điện), US-28/US-38 (tem đóng thùng, token `{{OperatorNames}}`).
- ADR-005 (Tổ trưởng nâng quyền tại trạm).

## Phạm vi ảnh hưởng

- **Domain:** `ProductionPlanStage` thêm `OperatorNames`; bỏ `ProductionPlan.OperatorNames`; cập nhật XML doc `Scan.OperatorNames`, `TesterTestLog.OperatorNames`.
- **Application:** `ProductionPlanService` (Create/Update nhận StageId của trạm, ghi vào cặp qua get-or-create, Confirm AC9); `ProductionPlanStageService.GetByLineAndStageAsync`; `ScanService.BuildScan` và nơi gọi; `AndonBoardService`; `TesterLogSupport.Build`; `PackingBoxService.BuildLabelDataAsync`; DTO/Validator liên quan; mô tả token `PackingLabelTokens.cs`.
- **Infrastructure:** migration (thêm cột + copy + tạo bản ghi thiếu + bỏ cột cũ), `ProductionPlanStageConfiguration`, `ProductionPlanConfiguration`.
- **Api:** `ProductionPlansController` + DTO.
- **Station.Wpf:** `PlanSettingsViewModel`/`PlanSettingsPage.xaml` (nhãn theo công đoạn, vô hiệu hóa ô AC3/AC12, xác nhận AC9), `PlanSelectionViewModel/Page`, cảnh báo AC10 khi Áp dụng, Models/DTO.
- **web-admin:** chỉ comment/nhãn mô tả (`ScanHistoryDrilldownDrawer.tsx`, `scanHistory.ts`), mô tả token tem đóng thùng.
- **Report/Excel:** `LotReportExportService`, `TesterLogExportService` không đổi code.
- **Test:** `ProductionPlanServiceTests`, `ProductionPlanStageServiceTests`, `ScanServiceTests`, `AndonBoardServiceTests`, `TesterLog*Tests`, `PackingBox*Tests`; có test tái hiện đúng lỗi AC2.

## Ngoài phạm vi

- Định danh người thao tác theo từng lượt scan (SRS 8.2, ADR-005).
- Danh mục nhân viên (chọn từ danh sách thay vì free-text).
- Sửa ngược `Scan`/`TesterTestLog` đã lưu.
- Sửa người vận hành của công đoạn khác ngay trong màn Chọn kế hoạch.

## Câu hỏi mở (đã áp dụng mặc định, 14/12/2026)

1. Bỏ ngay cột `ProductionPlan.OperatorNames` (backup DB trước). Phương án an toàn hơn nếu cần: giữ 1 phiên bản nullable.
2. Migration tạo `ProductionPlanStage` Draft cho công đoạn chưa có bản ghi để copy tên: có.
3. Tổ trưởng chỉ sửa người vận hành của công đoạn của trạm hiện tại; màn Chọn kế hoạch chỉ xem.
4. Không có bảng audit riêng (chỉ log + xác nhận).
5. Trạm chưa cập nhật phần mềm: server từ chối nếu thiếu công đoạn.
6. Áp dụng kế hoạch khi chưa có người vận hành: cảnh báo mềm, không chặn.
7. Xác nhận khi đổi giữa chừng: chỉ khi cặp Running/Paused và đã có scan.

---

## Lịch sử triển khai

#### 2026-12-14 (dev, triển khai backend + Station.Wpf, commit e3bf994 + d827fb7)
- **Domain:** `ProductionPlanStage.OperatorNames` (varchar 500, mặc định rỗng); bỏ `ProductionPlan.OperatorNames`; cập nhật XML doc `Scan`/`TesterTestLog`.
- **Application:** `ProductionPlanService` Create/Update nhận `StageId` + `OperatorNames` của công đoạn trạm: kiểm tra trước khi lưu (thiếu StageId mà có tên -> 409 "Cập nhật phần mềm trạm" AC14; công đoạn ngoài trình tự Line mà có tên -> từ chối AC3/AC12; thuộc Line mà tên rỗng -> bắt buộc; cặp Running/Paused + đã có scan + đổi tên (tên cũ khác rỗng) mà chưa Confirm -> 409 nêu rõ công đoạn AC9), ghi qua get-or-create Draft (AC11), log Serilog (ILogger) tài khoản/kế hoạch/công đoạn/cũ -> mới. `GetAll`/`GetById` nhận `stageId` tùy chọn để trả `OperatorNames` của đúng công đoạn. `ScanService.BuildScan`, `TesterLogSupport.Build`, `AndonBoardService` (rỗng -> "(chưa khai báo)"), `ProductionPlanStageService.GetByLineAndStageAsync` (+ `ProductionPlanStageDto.OperatorNames`), `PackingBoxService.BuildLabelDataAsync` đọc theo cặp (Kế hoạch, Công đoạn); mô tả token `{{OperatorNames}}`. Validator chỉ còn MaxLength 500 (bắt buộc kiểm ở Service vì phụ thuộc trình tự Line).
- **Infrastructure:** migration `20261214022958_MoveOperatorNamesToProductionPlanStage` — thêm cột, UPDATE copy từ kế hoạch cho mọi `ProductionPlanStage` đã có, INSERT Draft cho công đoạn thuộc `LineStageSequence` còn thiếu, bỏ cột `ProductionPlan.OperatorNames`; `Down` khôi phục từ công đoạn `SequenceNumber` nhỏ nhất (fallback bản ghi đầu có tên). SQL tương thích MySQL 5.7, không khóa ngoại. Đã sinh thử script `dotnet ef migrations script` để kiểm tra. **Backup DB trước khi chạy; cắt BOM khỏi file SQL trước khi deploy.**
- **Api:** `GET production-plans[/id]` nhận query `stageId`; Create/Update request thêm `StageId`.
- **web-admin:** chỉ sửa comment/type doc (`ScanHistoryDrilldownDrawer.tsx`, `scanHistory.ts`); mô tả token tem đóng thùng sửa ở server (`PackingLabelTokens.cs`).
- **Station.Wpf:** `PlanSettingsViewModel` gửi `StageId` của trạm khi Create/Update, nạp danh sách theo `stageId`, nhãn "Người vận hành — công đoạn X", vô hiệu hóa ô + ghi chú khi công đoạn trạm không thuộc trình tự Line đang chọn (AC3/AC12, tra qua `ILineStageSequenceApiClient`), bắt buộc nhập khi áp dụng; 409 dùng lại popup Confirm có sẵn (AC9). `PlanSelection` hiện "(chưa khai báo)" theo công đoạn đang chọn (AC4) và cảnh báo mềm Tiếp tục/Hủy khi Áp dụng mà chưa khai báo (AC10).
- **Test:** thêm `ProductionPlanServiceOperatorNamesTests` (16 test: AC2 tái hiện lỗi, đọc theo stageId, get-or-create AC11, AC9 409/Confirm/chưa scan/lần đầu, AC12, AC14, Create AC3), test AC4 (`ProductionPlanStageServiceTests`), AC7 (`AndonBoardServiceTests`), AC5 (`ScanServiceTests` có thêm công đoạn khác cùng kế hoạch), sửa các test cũ theo mô hình mới. Tổng 688 test, pass 688.
- **Build:** `dotnet build ProductionMES.sln` OK (0 lỗi); `dotnet build src/ProductionMES.Station.Wpf` OK; `npm run build` (web-admin) OK.
- **Còn thiếu / lý do giữ 🟡:** chưa chạy migration trên DB MySQL thật (cần backup + kiểm tra dữ liệu copy); chưa nghiệm thu thủ công UI Station.Wpf (PlanSettings/PlanSelection) và chưa có test tự động cho WPF; web-admin không đổi chức năng. Trạm cũ chưa cập nhật gọi Create/Update có tên mà thiếu StageId sẽ bị từ chối (đúng AC14); popup Confirm chung của PlanSettings cũng hiện cho thông báo 409 này (hành vi chung có sẵn của màn hình).
