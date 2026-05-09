# 📚 Hệ Thống Quản Trị & Kinh Doanh Nhà Sách Trực Tuyến (Bookstore Management System)

*Dự án Đồ án phần mềm & Cơ sở dữ liệu - Xây dựng hệ thống vận hành tập trung (Full-stack).*

## 🎯 Mục tiêu dự án
Dự án được xây dựng nhằm mục đích chuyển đổi quy trình quản lý nhà sách từ thủ công sang nền tảng số. Trọng tâm của hệ thống bao gồm một **Website thương mại điện tử** thân thiện với người dùng và một hệ thống **Cơ sở dữ liệu Oracle** đứng sau để chuẩn hóa dữ liệu, quản lý kho bãi và bảo mật thông tin nội bộ.

## ⚙️ Cấu trúc dự án & Năng lực vận hành

### 1. Website Bán Sách & Quản trị (Front-end & Back-end)
- Xây dựng nền tảng cho phép khách hàng mua sắm trực tuyến, tra cứu sách và thanh toán.
- Tích hợp trang Quản trị (Admin) để nhân viên kiểm soát đơn hàng và theo dõi tồn kho.

### 2. Chuẩn hóa & Lưu trữ Dữ liệu (Oracle Database)
- Hệ thống được thiết kế với **11 thực thể (Entities)** đạt chuẩn **3NF**, giúp triệt tiêu sự dư thừa dữ liệu.
- Hồ sơ nhân sự, khách hàng và lịch sử giao dịch được phân loại và lưu trữ độc lập, khoa học.

### 3. Tự động hóa Quy trình & Bảo mật (Triggers & RBAC)
- **16 Triggers tự động:** Tự động hoàn trả hàng về kho khi đơn bị hủy, chặn thao tác nhập sai số liệu (số âm), lưu vết thay đổi (Audit Log).
- **Phân quyền người dùng (RBAC):** Phân chia quyền hạn nghiêm ngặt (Admin, Thủ kho, Nhân viên Sale) để chống gian lận.

## 📂 Sơ đồ tài liệu (Repository Structure)
- **`Source_Code/`**: Toàn bộ mã nguồn Website của dự án.
- **`Database/`**: Chứa mã nguồn SQL (Tables, Store Procedures, Triggers, Views) chạy trên hệ thống Oracle.
- **`Docs/`**: Tài liệu phân tích đặc tả hệ thống (Use Case), sơ đồ luồng quy trình (UML) và các kịch bản kiểm thử (Test Scenarios).

---
*Dự án được phân tích, thiết kế và phát triển bởi **Nguyễn Nhật Tâm**.*