using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web;
using System.Web.Mvc;
using BanSach.Models;

namespace BanSach.Controllers
{
    public class HoaDonController : Controller
    {
        NhaSachEntities db = new NhaSachEntities();

        // 1. Danh sách đơn hàng (Admin)
        [Authorize]
        [HttpGet]
        public ActionResult Index()
        {
            var hoadon = db.HoaDons.OrderByDescending(x => x.NgayLapHD).ToList();

            // --- VÁ LỖI TRIGGER ORACLE CHO ADMIN ---
            foreach (var item in hoadon)
            {
                item.TongThanhToan = item.TongTien - (item.TongTien * (item.GiamGia ?? 0) / 100) + 15000;
            }
            return View(hoadon);
        }

        // ==========================================================
        // 2. XÓA ĐƠN HÀNG (ĐÃ TÍCH HỢP GHI NHẬN BOM HÀNG KHI XÓA)
        // ==========================================================
        [Authorize]
        [HttpPost]
        public ActionResult AdminDelete(int id)
        {
            var donhang = db.HoaDons.Find(id);
            if (donhang != null)
            {
                // --- BƯỚC 1: GHI NHẬN BOM HÀNG TRƯỚC KHI XÓA ---
                if (donhang.MaKH != null)
                {
                    var khach = db.KhachHangs.Find(donhang.MaKH);
                    if (khach != null)
                    {
                        khach.SoLanHuyDon = (khach.SoLanHuyDon ?? 0) + 1; // Cộng 1 vạch bom hàng

                        // Khóa tài khoản nếu vi phạm >= 4 lần
                        if (khach.SoLanHuyDon >= 4)
                        {
                            var tk = db.TaiKhoans.FirstOrDefault(t => t.Username == khach.UsernameKH);
                            if (tk != null)
                            {
                                tk.block = true; // Khóa mõm tài khoản
                                db.Entry(tk).State = EntityState.Modified;
                            }
                        }
                        db.Entry(khach).State = EntityState.Modified;
                    }
                }

                // --- BƯỚC 2: TRẢ SÁCH VỀ KHO & XÓA DỮ LIỆU ---
                var items = db.GioHangs.Where(x => x.MaDH == id).ToList();
                foreach (var item in items)
                {
                    var sp = db.SanPhams.Find(item.MaSach);
                    if (sp != null)
                    {
                        sp.SoLuong = (sp.SoLuong ?? 0) + (item.SoLuong ?? 0); // Trả lại kho
                        db.Entry(sp).State = EntityState.Modified;
                    }
                    db.GioHangs.Remove(item);
                }
                db.HoaDons.Remove(donhang);
                db.SaveChanges(); // Lưu tất cả thay đổi
            }
            return RedirectToAction("Index");
        }

        // 3. Xem chi tiết hóa đơn (Dùng cho In hóa đơn - Invoice)
        [HttpGet]
        [Authorize]
        public ActionResult Invoice(int? id)
        {
            if (id == null) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            var hoadon = db.HoaDons.Find(id);
            if (hoadon == null) return HttpNotFound();

            InvoiceDetail inv = new InvoiceDetail();
            inv.MaDH = Convert.ToInt32(hoadon.MaHD);
            inv.MaKH = Convert.ToInt32(hoadon.MaKH);

            if (!string.IsNullOrEmpty(hoadon.TenKhach))
            {
                inv.Ho_TenKH = hoadon.TenKhach;
            }
            else
            {
                var kh = db.KhachHangs.Find(hoadon.MaKH);
                inv.Ho_TenKH = (kh != null) ? (kh.HoKH + " " + kh.TenKH) : "Khách hàng " + hoadon.MaKH;
            }

            inv.SDTDatHang = hoadon.SDTDatHang;
            inv.EmailXacNhan = hoadon.EmailXacNhan;
            inv.DiaChiNhanHang = hoadon.DiaChiNhanHang;
            inv.NgayLapHD = hoadon.NgayLapHD;
            inv.NgayNhan = hoadon.NgayNhanHang;
            inv.TrangThai = hoadon.TrangThai;

            inv.TongTien = (double)(hoadon.TongTien ?? 0);
            inv.GiamGia = (int)(hoadon.GiamGia ?? 0);

            // --- VÁ LỖI TRIGGER ORACLE Ở TRANG CHI TIẾT INVOICE ---
            // Ép tính toán lại chuẩn xác 100% bằng C# thay vì dùng số bị đè của Oracle
            inv.TongThanhToan = inv.TongTien - (inv.TongTien * inv.GiamGia / 100) + 15000;

            inv.SachDaMua = new List<ItemPayment>();

            var giohang = db.GioHangs.Where(u => u.MaDH == id).ToList();
            for (int i = 0; i < giohang.Count; i++)
            {
                ItemPayment item = new ItemPayment();
                item.STT = i + 1;
                if (giohang[i].SanPham != null)
                {
                    item.TenSach = giohang[i].SanPham.TuaSach;
                    item.DonGia = (double)(giohang[i].SanPham.DonGia ?? 0);
                }
                item.SoLuong = Convert.ToInt32(giohang[i].SoLuong ?? 0);
                item.ThanhTien = (double)(giohang[i].ThanhTien ?? 0);
                inv.SachDaMua.Add(item);
            }

            return View(inv);
        }

        // 4. Hủy đơn hàng (User tự hủy)
        [HttpPost]
        [Authorize]
        public ActionResult Cancel(int idDon, int idKhach)
        {
            var hoadon = db.HoaDons.Find(idDon);
            if (hoadon == null) return RedirectToAction("Index", "Home");

            var giohang = db.GioHangs.Where(u => u.MaDH == idDon).ToList();
            foreach (var item in giohang)
            {
                if (item.SanPham != null)
                {
                    item.SanPham.SoLuong = (item.SanPham.SoLuong ?? 0) + (item.SoLuong ?? 0);
                    db.Entry(item.SanPham).State = EntityState.Modified;
                }
                db.GioHangs.Remove(item);
            }

            db.HoaDons.Remove(hoadon);

            var khach = db.KhachHangs.Find(idKhach);
            if (khach != null)
            {
                khach.SoLanHuyDon = (khach.SoLanHuyDon ?? 0) + 1;
                if (khach.SoLanHuyDon >= 4)
                {
                    var tk = db.TaiKhoans.FirstOrDefault(t => t.Username == khach.UsernameKH);
                    if (tk != null)
                    {
                        tk.block = true;
                        db.Entry(tk).State = EntityState.Modified;
                    }
                }
                db.Entry(khach).State = EntityState.Modified;
            }

            db.SaveChanges();
            TempData["ThongBao"] = "Đã hủy đơn hàng thành công.";
            return RedirectToAction("Index", "Home");
        }

        // 5. Lịch sử mua hàng (User)
        [HttpGet]
        [Authorize]
        public ActionResult PaymentHistory(int? id)
        {
            if (id == null) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            var hoadon = db.HoaDons.Where(u => u.MaKH == id).OrderByDescending(h => h.NgayLapHD).ToList();

            // --- VÁ LỖI TRIGGER ORACLE CHO DANH SÁCH LỊCH SỬ ---
            foreach (var item in hoadon)
            {
                item.TongThanhToan = item.TongTien - (item.TongTien * (item.GiamGia ?? 0) / 100) + 15000;
            }
            return View(hoadon);
        }

        // 6. TẠO ĐƠN HÀNG MỚI
        [HttpPost]
        [Authorize]
        public ActionResult Create(CreateReceipt model)
        {
            var giohang = db.GioHangs.Where(u => u.MaKH == model.MaKH && u.MaDH == null).ToList();
            if (giohang.Count == 0) return RedirectToAction("Index", "Home");

            HoaDon hd = new HoaDon();

            decimal maxId = 0;
            if (db.HoaDons.Any())
            {
                maxId = db.HoaDons.Max(h => h.MaHD);
            }
            hd.MaHD = (int)(maxId + 1);

            hd.MaKH = Convert.ToDecimal(model.MaKH);
            hd.NgayLapHD = DateTime.Now;
            hd.TrangThai = "Mới đặt";
            hd.NgayNhanHang = DateTime.Now.AddDays(3);

            var kh = db.KhachHangs.Find(model.MaKH);
            hd.TenKhach = !string.IsNullOrEmpty(model.Ho_TenKH) ? model.Ho_TenKH : (kh != null ? kh.HoKH + " " + kh.TenKH : "Khách vãng lai");
            hd.SDTDatHang = !string.IsNullOrEmpty(model.SDTDatHang) ? model.SDTDatHang : (kh != null ? kh.DienThoai : "");
            hd.DiaChiNhanHang = !string.IsNullOrEmpty(model.DiaChiNhanHang) ? model.DiaChiNhanHang : (kh != null ? kh.DiaChi : "Tại cửa hàng");

            hd.TongTien = Convert.ToDecimal(model.TongTien ?? 0);
            hd.GiamGia = Convert.ToDecimal(model.GiamGia ?? 0);
            hd.TongThanhToan = Convert.ToDecimal(model.TongThanhToan ?? 0);

            db.HoaDons.Add(hd);
            db.SaveChanges();

            foreach (var item in giohang)
            {
                item.MaDH = hd.MaHD;
                db.Entry(item).State = EntityState.Modified;
            }
            db.SaveChanges();

            TempData["ThongBao"] = "Đặt hàng thành công!";
            return RedirectToAction("PaymentHistory", new { id = model.MaKH });
        }

        // 7. CẬP NHẬT TRẠNG THÁI ĐƠN
        [Authorize]
        public ActionResult NextProcess(int? id, int type)
        {
            var donhang = db.HoaDons.Find(id);
            if (donhang != null)
            {
                if (type == 1) donhang.TrangThai = "Đang xử lý";
                else if (type == 2)
                {
                    donhang.TrangThai = "Đã giao hàng";
                    donhang.NgayNhanHang = DateTime.Now;
                }
                else if (type == 3)
                {
                    donhang.TrangThai = "Đã hủy";
                    if (donhang.MaKH != null)
                    {
                        var khach = db.KhachHangs.Find(donhang.MaKH);
                        if (khach != null)
                        {
                            khach.SoLanHuyDon = (khach.SoLanHuyDon ?? 0) + 1;
                            if (khach.SoLanHuyDon >= 4)
                            {
                                var tk = db.TaiKhoans.FirstOrDefault(t => t.Username == khach.UsernameKH);
                                if (tk != null)
                                {
                                    tk.block = true;
                                    db.Entry(tk).State = EntityState.Modified;
                                }
                            }
                            db.Entry(khach).State = EntityState.Modified;
                        }
                    }
                }

                db.Entry(donhang).State = EntityState.Modified;
                db.SaveChanges();
            }
            return RedirectToAction("Index");
        }

        // 8. XEM CHI TIẾT ĐƠN HÀNG (Admin)
        public ActionResult Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            HoaDon hoadon = db.HoaDons.Find(id);
            if (hoadon == null)
            {
                return HttpNotFound();
            }

            // --- VÁ LỖI TRIGGER ORACLE CHO ADMIN XEM ---
            hoadon.TongThanhToan = hoadon.TongTien - (hoadon.TongTien * (hoadon.GiamGia ?? 0) / 100) + 15000;

            return View(hoadon);
        }

        // Tính năng: Cứu vớt giỏ hàng bỏ quên
        public ActionResult GioHangBoQuen()
        {
            var gioHangQuen = db.V_GIO_HANG_BO_QUEN.OrderByDescending(x => x.SOGIODATROIQUA).ToList();
            return View(gioHangQuen);
        }
    }
}