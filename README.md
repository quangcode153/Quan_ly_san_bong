# SportChain VN — Hệ thống Quản lý Chuỗi Sân Thể Thao

Hệ thống quản lý chuỗi cho thuê sân thể thao gồm 3 thành phần chính:
- **Backend Web API** (`src/backend/BTLtruc_quan.WebApi`): .NET 8.0, Entity Framework Core, SQL Server, SignalR Realtime, JWT Auth.
- **Desktop App** (`src/frontend/BTLtruc_quan.WinForms`): .NET 8.0 Windows Forms (đặt sân trực quan, POS quầy lễ tân, VietQR/MoMo, quản trị chi nhánh, thống kê).
- **AI Chatbot** (`Chat_bot`): Node.js + Express, hỗ trợ 2 tầng: **Groq Cloud (Online)** và **Rule-Based (Offline)** truy vấn trực tiếp SQL Server theo phân quyền JWT.

---

## 1. Yêu cầu môi trường (Prerequisites)

Trước khi cài đặt, đảm bảo máy đã cài đủ:
1. **.NET 8.0 SDK** (tải từ trang chủ Microsoft .NET).
2. **Microsoft SQL Server** (SQL Server Developer/Standard tại `localhost` hoặc SQL Server Express `.\SQLEXPRESS`).
3. **Node.js 18+** (khuyên dùng bản LTS, đi kèm `npm`).

---

## 2. Cấu hình biến môi trường (`.env`)

### 2.1. Cấu hình cho AI Chatbot (`Chat_bot/.env`)
1. Copy file `Chat_bot/.env.example` thành `Chat_bot/.env`:
   ```powershell
   Copy-Item Chat_bot\.env.example Chat_bot\.env
   ```
2. Mở `Chat_bot/.env` và điền thông tin:
   ```env
   PORT=3001
   DB_SERVER=localhost
   DB_NAME=BTLtruc_quanDb
   # Để trống DB_USER và DB_PASSWORD nếu dùng Windows Authentication
   DB_USER=
   DB_PASSWORD=
   GROQ_API_KEY=your_groq_api_key_here
   GROQ_MODEL=qwen/qwen3.8-27b
   JWT_SECRET_KEY="BTLtrucQuan_Default_SuperSecret_Key_2026_ChangeInProd!@#"
   ```
   - **Lấy `GROQ_API_KEY` miễn phí** tại: https://console.groq.com/keys để bật chế độ AI thông minh (Groq Cloud). Nếu chưa có key, Chatbot vẫn chạy bình thường ở chế độ **Rule-Based Offline**.
   - Nếu SQL Server dùng instance Express, đổi `DB_SERVER=.\SQLEXPRESS`.

### 2.2. Cấu hình cho Backend / WinForms (tùy chọn)
- Mặc định Backend đọc cấu hình từ `src/backend/BTLtruc_quan.WebApi/appsettings.json` (`Server=localhost;Database=BTLtruc_quanDb;Trusted_Connection=True;TrustServerCertificate=True;`).
- Nếu muốn ghi đè chuỗi kết nối hoặc cấu hình MoMo/URL, copy `.env.example` ở thư mục gốc thành `.env` và chỉnh sửa theo nhu cầu.

---

## 3. Khởi tạo Cơ sở dữ liệu (SQL Server)

Backend đã tích hợp sẵn **EF Core Auto-Migration + Seed Data**:
- Khi chạy Backend lần đầu (`run_backend.bat` hoặc `run_all.bat`), hệ thống sẽ tự động tạo database `BTLtruc_quanDb`, chạy toàn bộ migrations và nạp dữ liệu mẫu (4 roles, 6 chi nhánh, 44 sân, sản phẩm quầy, đơn đặt mẫu).
- *(Tùy chọn)* Nếu muốn tạo DB thủ công bằng SSMS, có thể chạy file script:
  `src/backend/BTLtruc_quan.WebApi/Data/init_btltruc_quan.sql`

---

## 4. Cách chạy toàn hệ thống

### Cách 1: Chạy tất cả bằng 1 click (Khuyên dùng)
Double-click hoặc chạy từ terminal tại thư mục gốc:
```bat
run_all.bat
```
Script sẽ tự động:
1. Cài `node_modules` cho `Chat_bot` (nếu là lần đầu) và bật **AI Chatbot** tại `http://localhost:3001`.
2. Bật **Backend WebApi** tại `http://localhost:5000`.
3. Mở ứng dụng **WinForms** (`BTLtruc_quan.WinForms`).

### Cách 2: Chạy tách từng phần
- Chạy Backend + Chatbot: `run_backend.bat`
- Chạy riêng WinForms: `run_winforms.bat`

*(Lưu ý: Khi mở solution bằng Visual Studio, sử dụng file `BTLtruc_quan.sln`.)*

---

## 5. Tài khoản đăng nhập mẫu (Seed mặc định)

Mật khẩu chung cho các tài khoản mẫu: **`Admin@123`**

| Vai trò | Email đăng nhập | Quyền hạn |
| :--- | :--- | :--- |
| **Admin** | `admin@sportchain.vn` | Quản trị toàn chuỗi, xem doanh thu tổng, Audit Log |
| **Branch Manager** | `manager.cn1@sportchain.vn` | Quản lý chi nhánh Cầu Giấy, xem doanh thu & kho chi nhánh |
| **Staff** | `staff.cn1@sportchain.vn` | Lễ tân / Thu ngân POS tại chi nhánh |
| **Customer** | `khachhang@gmail.com` | Đặt sân trực tuyến, xem lịch sử & mua đồ tại quầy |

---

## 6. Kiểm tra nhanh & Xử lý lỗi thường gặp

- **Kiểm tra Chatbot**: Mở trình duyệt hoặc gọi `GET http://localhost:3001/api/health`. Nếu thấy `"status": "OK"`, `"hasGroqKey": true` là AI Online đã sẵn sàng.
- **Lỗi không kết nối được SQL Server**:
  - Kiểm tra dịch vụ `SQL Server (MSSQLSERVER)` hoặc `SQL Server (SQLEXPRESS)` đang chạy trong `services.msc`.
  - Nếu dùng `.\SQLEXPRESS`, nhớ cập nhật `DB_SERVER=.\SQLEXPRESS` trong `Chat_bot/.env` và `DefaultConnection` trong `appsettings.json` (hoặc `.env` ở thư mục gốc).
- **Lỗi Chat_bot báo sai quyền Admin về Customer**: Đảm bảo `JWT_SECRET_KEY` trong `Chat_bot/.env` trùng khớp với `JwtSettings:SecretKey` của Backend (`BTLtrucQuan_Default_SuperSecret_Key_2026_ChangeInProd!@#`).
