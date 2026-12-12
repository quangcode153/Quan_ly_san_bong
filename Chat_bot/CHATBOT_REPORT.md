# Báo Cáo Tổng Quan: `Chat_bot` (Hệ Thống Đặt Sân Thể Thao)

Tài liệu tóm tắt cấu trúc, cấu hình và cơ chế hoạt động của `Chat_bot` sau khi đã được chuyển đổi từ mẫu ban đầu sang phục vụ database **`BTLtruc_quanDb`** của project `BTL_LapTrinhWindow`.

---

## 1. Cấu trúc thư mục

- `package.json`: Khai báo dependencies (`express`, `mssql`, `cors`, `dotenv`, `@google/generative-ai`, `@azure/identity`) và script (`npm start`, `npm run dev`).
- `.env`: Cấu hình biến môi trường (`PORT=3001`, `DB_SERVER=localhost`, `DB_NAME=BTLtruc_quanDb`, `GROQ_API_KEY`, `GROQ_MODEL=qwen/qwen3.8-27b`).
- `public/`: Giao diện web tĩnh (`index.html`, `widget.css`, `widget.js`). Trong `widget.js`, `backendUrl` mặc định là `''` (gọi cùng origin `http://localhost:3001/api/chat`).
- `src/server.js`: Khởi tạo Express server tại cổng `3001`, phục vụ `public/` và gắn router `/api`.
- `src/routes/chatRoutes.js`:
  - `POST /api/chat`: Nhận `{ message, history, productContext }` → gọi `processChatMessage(...)`.
  - `GET /api/health`: Kiểm tra kết nối SQL Server (`BTLtruc_quanDb`) và trạng thái `hasGroqKey`.
  - `GET /api/test-stock`: Test trực tiếp `checkAvailableSlots({ date, branchName, courtType })`.
- `src/config/db.js` & `src/config/queryRunner.ps1`:
  - Kết nối SQL Server theo cơ chế Dual-Mode: ưu tiên `mssql` TCP pool; nếu cổng `1433` chưa mở sẽ tự động chuyển sang `queryRunner.ps1` (ADO.NET).
  - `db.js` tự động gộp câu SQL thành 1 dòng (`replace(/\s+/g, ' ').trim()`) trước khi truyền qua `-Query` của `queryRunner.ps1` để tránh lỗi phân tích tham số PowerShell.
  - `queryRunner.ps1` hỗ trợ **Windows Authentication (`Integrated Security=True`)** khi `DB_USER` / `DB_PASSWORD` để trống, kết nối tới `localhost` / `BTLtruc_quanDb`.
- `src/services/inventoryService.js`: Chứa các hàm truy vấn SQL Server:
  - `searchCourts`: `courts`, `branches`, `court_types`
  - `getCourtPrices`: `price_rules`
  - `checkAvailableSlots`: `time_slots`, `booking_slots`
  - `getServicesAndEquipment`: `services`
  - `getActivePromotions`: `vouchers`
- `src/services/aiService.js`: Xử lý hội thoại AI (Tầng 1 + fallback Tầng 2).
- `src/services/ruleBasedService.js`: Engine trả lời theo luật (Tầng 2 - Offline) khi Groq lỗi hoặc mất mạng.

---

## 2. Cơ chế hoạt động của AI (`aiService.js`)

1. **Tầng 1 – Groq Cloud API (`GROQ_MODEL=qwen/qwen3.8-27b`):**
   - **Nhúng sẵn dữ liệu tĩnh vào `SYSTEM_PROMPT` (cache 5 phút):** Hàm `getStaticContextPrompt()` tự động lấy danh sách sân/chi nhánh, bảng giá, dịch vụ đi kèm và mã giảm giá để Groq trả lời thẳng trong **1 lần gọi**, không cần gọi tool.
   - **Tool realtime duy nhất (`checkAvailableSlots`):** Chỉ gọi khi khách hỏi lịch trống theo ngày cụ thể.
   - **Tự động Retry 1 lần:** Nếu Groq trả lỗi `400 tool_use_failed` (model gõ nhầm tên tool), hệ thống tự động gọi lại `callGroqChat` 1 lần trước khi fallback.
2. **Tầng 2 – Rule-Based Offline (`ruleBasedService.js`):**
   - Tự động kích hoạt nếu Tầng 1 gặp lỗi (mất mạng, hết quota, lỗi API...).

---

## 3. Cách khởi động & tích hợp vào `BTL_LapTrinhWindow`

- **Chạy server:**
  ```powershell
  npm install
  npm start
  ```
- **Kiểm tra nhanh:**
  - Giao diện test: `http://localhost:3001`
  - Health check: `http://localhost:3001/api/health`
- **Tích hợp vào WinForms (`BTLtruc_quan.WinForms`):**
  - Gọi `POST http://localhost:3001/api/chat` bằng `HttpClient` với body JSON `{ "message": "...", "history": [] }` và đọc trường `reply` trả về, hoặc nhúng `WebView2` trỏ tới `http://localhost:3001`.

---

## 4. Hướng dẫn tự động thích ứng khi Database thay đổi Schema

Khi gắn `Chat_bot` vào project chính có thay đổi cấu trúc bảng/cột T-SQL, thực hiện theo các bước sau:

1. **Đọc schema mới của Database:**
   - Kiểm tra file script SQL (ví dụ `doc/script_database.sql`) hoặc truy vấn `INFORMATION_SCHEMA.COLUMNS` trên `BTLtruc_quanDb`.
   - Đối chiếu tên bảng và cột cho 5 nhóm dữ liệu:
     - Sân & chi nhánh (`courts`, `branches`, `court_types`)
     - Bảng giá (`price_rules`)
     - Khung giờ & lịch đặt (`time_slots`, `booking_slots`)
     - Dịch vụ đi kèm (`services`)
     - Khuyến mãi (`vouchers`)
2. **Cập nhật truy vấn SQL:**
   - Sửa các câu `SELECT` trong `src/services/inventoryService.js` cho khớp tên bảng, tên cột và điều kiện lọc (`deleted_at`, `is_active`, `status`...) mới.
   - Lưu ý: Giữ nguyên alias cột trả về (ví dụ `court_name`, `branch_name`, `court_type`, `start_time`, `end_time`, `price`, `code`...) để không phải sửa lại `aiService.js` và `ruleBasedService.js`.
3. **Kiểm tra lại:**
   - Chạy `GET /api/health` để xác nhận kết nối DB.
   - Test trực tiếp `searchCourts({})`, `checkAvailableSlots({})` hoặc gọi `POST /api/chat` để đảm bảo không có lỗi `[Native Runner]`.
