using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using BanSach.Models; // Thay BanSach bằng tên project của bạn

namespace BanSach.Controllers
{
    public class PhieuNhapController : Controller
    {
        NhaSachEntities db = new NhaSachEntities();

        // 1. Hiển thị danh sách Lịch sử Phiếu Nhập
        public ActionResult Index()
        {
            // Lấy danh sách phiếu nhập từ Database (sắp xếp mới nhất lên đầu)
            var danhSachPhieu = db.PhieuNhaps.OrderByDescending(p => p.NgayNhap).ToList();

            // Gửi danh sách này sang View
            return View(danhSachPhieu);
        }

        // 2. Hiện Form tạo phiếu nhập kho
        [HttpGet]
        public ActionResult Create()
        {
            // Tạo danh sách chọn sách (Dropdown)
            ViewBag.MaSach = new SelectList(db.SanPhams, "MaSach", "TuaSach");
            return View();
        }

        // 3. Xử lý khi bấm nút Lưu
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(PhieuNhap model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    // 1. Gán thời gian nhập là hiện tại
                    model.NgayNhap = DateTime.Now;

                    // 2. Lưu thông tin phiếu nhập mới vào Database
                    db.PhieuNhaps.Add(model);

                    // THÔNG TIN QUAN TRỌNG: 
                    // Toàn bộ code cập nhật (sach.SoLuong += ...) đã được LƯỢC BỎ.
                    // Chúng ta nhường nhiệm vụ này cho Trigger dưới Oracle xử lý để đảm bảo tính nhất quán (ACID),
                    // tránh tuyệt đối lỗi cộng dồn 2 lần (Double Update).

                    // 3. Lưu thay đổi xuống Database (Lúc này Trigger Oracle sẽ tự động kích hoạt)
                    db.SaveChanges();

                    // 4. Thông báo thành công ra màn hình
                    TempData["ThongBao"] = "Nhập kho thành công! Số lượng trên gian hàng đã tự động tăng lên.";

                    // Quay lại trang danh sách Phiếu nhập
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Bắt lỗi nếu có trục trặc kết nối hoặc lỗi từ Oracle đẩy lên
                    ModelState.AddModelError("", "Đã xảy ra lỗi hệ thống: " + ex.Message);
                }
            }

            // Nếu dữ liệu form không hợp lệ hoặc bị lỗi CATCH, load lại dropdown danh sách sách
            ViewBag.MaSach = new SelectList(db.SanPhams, "MaSach", "TuaSach", model.MaSach);
            return View(model);
        }

        // 4. Giải phóng bộ nhớ kết nối DB khi chạy xong
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}