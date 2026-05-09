using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using BanSach.Models;
using System.Net;
using System.Data.Entity;
// Bổ sung thư viện Oracle (Nếu chưa cài thì cứ để nguyên dòng lệnh có đường dẫn dài ở dưới)
using Oracle.ManagedDataAccess.Client;

namespace BanSach.Controllers
{
    public class GioHangController : Controller
    {
        private NhaSachEntities db = new NhaSachEntities();

        // 1. XEM GIỎ HÀNG
        [HttpGet]
        [Authorize]
        public ActionResult Index(int? id)
        {
            if (id == null)
            {
                var user = db.KhachHangs.FirstOrDefault(k => k.UsernameKH == User.Identity.Name);
                if (user != null) id = Convert.ToInt32(user.MaKH);
                else return RedirectToAction("Login", "Account");
            }

            ViewBag.kh_id = id;

            // --- BỔ SUNG: Tính tổng phần trăm giảm giá (VIP + Voucher) để đưa ra giao diện ---
            var khach = db.KhachHangs.Find(id);
            int giamKhach = khach != null ? Convert.ToInt32(khach.GiamGia ?? 0) : 0;
            int giamVoucher = Session["VoucherDiscount"] != null ? Convert.ToInt32(Session["VoucherDiscount"]) : 0;

            ViewBag.GiamGia = giamKhach + giamVoucher;
            if (ViewBag.GiamGia > 100) ViewBag.GiamGia = 100; // Không được giảm quá 100%
            // ---------------------------------------------------------------------------------

            var listItems = db.GioHangs.Where(u => u.MaKH == id && u.MaDH == null).ToList();
            return View(listItems);
        }

        // 2. TRANG THANH TOÁN
        [HttpGet]
        [Authorize]
        public ActionResult ThanhToan(int? kh)
        {
            if (kh == null)
            {
                var user = db.KhachHangs.FirstOrDefault(k => k.UsernameKH == User.Identity.Name);
                if (user != null) kh = Convert.ToInt32(user.MaKH);
                else return RedirectToAction("Index");
            }

            var khachhang = db.KhachHangs.Find(kh);
            var giohang = db.GioHangs.Where(u => u.MaKH == kh && u.MaDH == null).ToList();

            if (khachhang == null || giohang.Count == 0)
            {
                return RedirectToAction("Index", new { id = kh });
            }

            ProceedPaymentModel model = new ProceedPaymentModel();
            model.MaKH = kh;
            model.Ho_TenKH = khachhang.HoKH + " " + khachhang.TenKH;
            model.SDTDatHang = khachhang.DienThoai;
            model.DiaChiNhanHang = khachhang.DiaChi;

            var taiKhoan = db.TaiKhoans.FirstOrDefault(t => t.Username == khachhang.UsernameKH);
            model.EmailXacNhan = taiKhoan != null ? taiKhoan.Email : "";

            model.TongTien = 0;
            model.SachDaMua = new List<ItemPayment>();

            int stt = 1;
            foreach (var item in giohang)
            {
                ItemPayment p = new ItemPayment();
                p.STT = stt++;
                p.MaSach = Convert.ToInt32(item.MaSach);
                if (item.SanPham != null)
                {
                    p.TenSach = item.SanPham.TuaSach;
                    p.AnhMinhHoa = item.SanPham.AnhMinhHoa;
                    p.DonGia = Convert.ToDouble(item.SanPham.DonGia ?? 0);
                }

                p.SoLuong = Convert.ToInt32(item.SoLuong ?? 0);
                p.ThanhTien = Convert.ToDouble(item.ThanhTien ?? 0);

                model.SachDaMua.Add(p);
                model.TongTien += p.ThanhTien;
            }

            // --- BỔ SUNG: ÁP DỤNG MÃ VOUCHER VÀO TỔNG THANH TOÁN ---
            model.GiamGia = Convert.ToInt32(khachhang.GiamGia ?? 0);
            if (Session["VoucherDiscount"] != null)
            {
                model.GiamGia += Convert.ToInt32(Session["VoucherDiscount"]);
            }
            if (model.GiamGia > 100) model.GiamGia = 100;

            double tienGiam = (model.TongTien ?? 0) * ((double)model.GiamGia / 100);
            model.TongThanhToan = (model.TongTien ?? 0) - tienGiam + 15000;
            // --------------------------------------------------------

            return View(model);
        }

        // ========================================================
        // 3. XỬ LÝ ĐẶT HÀNG (SỬ DỤNG STORED PROCEDURE TỪ ORACLE)
        // ========================================================
        [HttpPost]
        [Authorize]
        public ActionResult DatHang(ProceedPaymentModel model)
        {
            var itemsInCart = db.GioHangs.Where(x => x.MaKH == model.MaKH && x.MaDH == null).ToList();
            if (itemsInCart.Count == 0) return RedirectToAction("Index", "Home");

            try
            {
                // 1. Tính toán giảm giá để truyền xuống Database
                var khachhang = db.KhachHangs.Find(model.MaKH);
                decimal giamGiaKhach = khachhang != null ? Convert.ToDecimal(khachhang.GiamGia ?? 0) : 0;
                decimal giamGiaVoucher = Session["VoucherDiscount"] != null ? Convert.ToDecimal(Session["VoucherDiscount"]) : 0;

                decimal giamGiaTong = giamGiaKhach + giamGiaVoucher;
                if (giamGiaTong > 100) giamGiaTong = 100; // Khống chế tối đa 100%

                // 2. Khởi tạo các tham số truyền vào Stored Procedure
                var p_MaKH = new OracleParameter("p_MaKH", OracleDbType.Int32) { Value = model.MaKH };
                var p_TenKhach = new OracleParameter("p_TenKhach", OracleDbType.NVarchar2) { Value = model.Ho_TenKH ?? (object)DBNull.Value };
                var p_SDT = new OracleParameter("p_SDT", OracleDbType.Varchar2) { Value = model.SDTDatHang ?? (object)DBNull.Value };
                var p_Email = new OracleParameter("p_Email", OracleDbType.Varchar2) { Value = model.EmailXacNhan ?? (object)DBNull.Value };
                var p_DiaChi = new OracleParameter("p_DiaChi", OracleDbType.NVarchar2) { Value = model.DiaChiNhanHang ?? (object)DBNull.Value };
                var p_GiamGia = new OracleParameter("p_GiamGia", OracleDbType.Decimal) { Value = giamGiaTong };

                // Tham số OUT để hứng thông báo lỗi / thành công từ Oracle
                var p_Message = new OracleParameter("p_Message", OracleDbType.NVarchar2, 200);
                p_Message.Direction = System.Data.ParameterDirection.Output;

                // 3. Thực thi Stored Procedure (Giao phó sinh mệnh Transaction cho Oracle)
                db.Database.ExecuteSqlCommand(
                    "BEGIN SP_CHOT_DON_COMBO_GIOHANG(:p_MaKH, :p_TenKhach, :p_SDT, :p_Email, :p_DiaChi, :p_GiamGia, :p_Message); END;",
                    p_MaKH, p_TenKhach, p_SDT, p_Email, p_DiaChi, p_GiamGia, p_Message
                );

                string thongBao = p_Message.Value.ToString();

                // 4. Xử lý logic hiển thị dựa trên câu trả lời của Oracle
                if (thongBao.Contains("thành công"))
                {
                    // Xóa Voucher khỏi bộ nhớ để khách không lặp lại cho đơn sau
                    Session.Remove("VoucherCode");
                    Session.Remove("VoucherDiscount");

                    TempData["ThongBao"] = "Đặt hàng thành công! Đơn hàng của bạn đang chờ xử lý.";
                    return RedirectToAction("PaymentHistory", "HoaDon", new { id = model.MaKH });
                }
                else
                {
                    // Bị ROLLBACK do hết hàng (hoặc tranh mua) -> Báo lỗi và giữ ở trang Thanh Toán
                    TempData["Loi"] = thongBao;
                    return RedirectToAction("ThanhToan", new { kh = model.MaKH });
                }
            }
            catch (Exception ex)
            {
                // Bắt lỗi hệ thống (Cúp điện, đứt mạng...)
                TempData["Loi"] = "Lỗi hệ thống trong quá trình chốt đơn: " + ex.Message;
                return RedirectToAction("ThanhToan", new { kh = model.MaKH });
            }
        }

        // 4. RENDER INVOICE
        [ChildActionOnly]
        public ActionResult RenderInvoice(List<GioHang> model, int id)
        {
            ViewBag.kh_id = id;
            var khach = db.KhachHangs.Find(id);
            if (khach != null) ViewBag.GiamGia = Convert.ToInt32(khach.GiamGia ?? 0);
            return PartialView("~/Views/GioHang/RenderInvoice.cshtml", model);
        }

        // 5. THÊM VÀO GIỎ HÀNG
        [HttpPost]
        [Authorize]
        public ActionResult AddItem(int MaKH, int MaSach, int quantity)
        {
            var sp = db.SanPhams.Find(MaSach);
            if (sp == null) return HttpNotFound();

            int tonKho = Convert.ToInt32(sp.SoLuong ?? 0);
            if (tonKho < quantity)
            {
                TempData["Loi"] = "Rất tiếc, số lượng sách trong kho không đủ đáp ứng yêu cầu của bạn!";
                return Redirect(Request.UrlReferrer.ToString());
            }

            var cartItem = db.GioHangs.FirstOrDefault(x => x.MaKH == MaKH && x.MaSach == MaSach && x.MaDH == null);

            if (cartItem != null)
            {
                if (tonKho < cartItem.SoLuong + quantity)
                {
                    TempData["Loi"] = "Bạn đã có sản phẩm này trong giỏ. Số lượng kho không đủ để cộng thêm!";
                    return Redirect(Request.UrlReferrer.ToString());
                }

                cartItem.SoLuong += quantity;
                cartItem.ThanhTien = cartItem.SoLuong * sp.DonGia;
                cartItem.Thoigian = DateTime.Now;
                db.Entry(cartItem).State = EntityState.Modified;
            }
            else
            {
                GioHang gh = new GioHang();
                gh.MaKH = MaKH;
                gh.MaSach = MaSach;
                gh.SoLuong = quantity;
                gh.ThanhTien = quantity * sp.DonGia;
                gh.Thoigian = DateTime.Now;
                db.GioHangs.Add(gh);
            }

            db.SaveChanges();
            TempData["ThongBao"] = "Đã thêm " + sp.TuaSach + " vào giỏ hàng thành công!";
            return Redirect(Request.UrlReferrer.ToString());
        }

        // 6. CẬP NHẬT SỐ LƯỢNG 
        [HttpPost]
        [Authorize]
        public ActionResult ModifyQuantity(int gh, int kh, int quantity)
        {
            var cart = db.GioHangs.Find(gh);
            var sp = db.SanPhams.Find(cart.MaSach);

            if (cart != null && sp != null)
            {
                if ((sp.SoLuong ?? 0) < quantity)
                {
                    TempData["Loi"] = "Không thể cập nhật! Số lượng tồn kho hiện tại chỉ còn " + sp.SoLuong + " cuốn.";
                    return RedirectToAction("Index", new { id = kh });
                }

                cart.SoLuong = quantity;
                cart.ThanhTien = quantity * sp.DonGia;
                db.SaveChanges();
                TempData["ThongBao"] = "Đã cập nhật số lượng thành công!";
            }
            return RedirectToAction("Index", new { id = kh });
        }

        // 7. XÓA SẢN PHẨM KHỎI GIỎ
        [HttpPost]
        [Authorize]
        public ActionResult Delete(int gh, int kh)
        {
            var cart = db.GioHangs.Find(gh);
            if (cart != null)
            {
                db.GioHangs.Remove(cart);
                db.SaveChanges();
            }
            return RedirectToAction("Index", new { id = kh });
        }

        // ========================================================
        // 8. TÍNH NĂNG MỚI: KIỂM TRA VÀ ÁP DỤNG VOUCHER
        // ========================================================
        [HttpPost]
        [Authorize]
        public ActionResult ApDungVoucher(string maVoucher, int kh)
        {
            if (string.IsNullOrEmpty(maVoucher))
            {
                TempData["Loi_Voucher"] = "Vui lòng nhập mã giảm giá!";
                return RedirectToAction("Index", new { id = kh });
            }

            try
            {
                // MÔ PHỎNG LOGIC CHECK MÃ
                if (maVoucher.ToUpper() == "FREESHIP")
                {
                    Session["VoucherCode"] = maVoucher.ToUpper();
                    Session["VoucherDiscount"] = 5; // Giảm 5%
                    TempData["ThongBao_Voucher"] = "Áp dụng mã FREESHIP thành công! Giảm thêm 5%.";
                }
                else if (maVoucher.ToUpper() == "HUFLIT2026")
                {
                    Session["VoucherCode"] = maVoucher.ToUpper();
                    Session["VoucherDiscount"] = 15; // Giảm 15%
                    TempData["ThongBao_Voucher"] = "Áp dụng mã HUFLIT2026 thành công! Giảm thêm 15%.";
                }
                else
                {
                    Session.Remove("VoucherCode");
                    Session.Remove("VoucherDiscount");
                    TempData["Loi_Voucher"] = "Mã giảm giá không hợp lệ, đã hết hạn hoặc không tồn tại!";
                }
            }
            catch (Exception ex)
            {
                TempData["Loi_Voucher"] = "Có lỗi xảy ra: " + ex.Message;
            }

            return RedirectToAction("Index", new { id = kh });
        }
    }
}