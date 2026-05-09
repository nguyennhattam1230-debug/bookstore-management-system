using System;
using System.Linq;
using System.Web.Mvc;
using BanSach.Models;
using System.Collections.Generic;

namespace BanSach.Controllers
{
    // [Authorize(Roles = "admin")] 
    public class ReportController : Controller
    {
        private NhaSachEntities db = new NhaSachEntities();

        // 1. Báo cáo Sách bán chạy
        public ActionResult TopSeller()
        {
            string sql = "SELECT * FROM V_SACH_BAN_CHAY";
            var data = db.Database.SqlQuery<BaoCaoSachBanChay>(sql).ToList();
            return View(data);
        }

        // ============================================================
        // 2. BÁO CÁO DOANH THU (NGÀY / TUẦN / THÁNG) KẾT HỢP TAB
        // ============================================================
        public ActionResult Revenue()
        {
            // DÙNG SQLQUERY ĐỂ CHỌC THẲNG XUỐNG DB - BỎ QUA LỖI ENTITY FRAMEWORK
            ViewBag.KPI = db.Database.SqlQuery<KpiMoi>("SELECT * FROM MV_KPI_TONG_QUAN").FirstOrDefault();
            ViewBag.DoanhThuNgay = db.Database.SqlQuery<DoanhThuNgayMoi>("SELECT * FROM V_DOANH_THU_NGAY ORDER BY Ngay DESC").ToList();
            ViewBag.DoanhThuTuan = db.Database.SqlQuery<DoanhThuTuanMoi>("SELECT * FROM V_DOANH_THU_TUAN ORDER BY Nam DESC, Tuan DESC").ToList();
            ViewBag.DoanhThuThang = db.Database.SqlQuery<DoanhThuThangMoi>("SELECT * FROM V_DOANH_THU_THANG ORDER BY Nam DESC, Thang DESC").ToList();

            return View();
        }

        // 3. Cảnh báo Sách sắp hết
        public ActionResult OutOfStock()
        {
            string sql = "SELECT * FROM V_SACH_SAP_HET";
            var data = db.Database.SqlQuery<BaoCaoTonKho>(sql).ToList();
            return View(data);
        }

        // 4. Báo cáo Khách Hàng VIP
        public ActionResult VipCustomer()
        {
            var data = db.V_KHACH_HANG_VIP.OrderByDescending(n => n.TONGTIENDACHI).ToList();
            return View(data);
        }

        // 5. Thống kê theo Thể Loại
        public ActionResult CategoryStats()
        {
            var data = db.V_DOANH_THU_THE_LOAI.OrderByDescending(n => n.TONGTONKHO).ToList();
            return View(data);
        }

        // 6. Đơn hàng Mới (Chờ xử lý)
        public ActionResult PendingOrders()
        {
            var data = db.V_DON_HANG_MOI.OrderByDescending(n => n.NGAYLAPHD).ToList();
            return View(data);
        }

        // 7. Báo cáo Doanh Thu Theo Năm 
        public ActionResult YearlyRevenue()
        {
            var data = db.MV_BAO_CAO_NAM.OrderByDescending(n => n.NAM).ToList();
            return View(data);
        }

        // 8. CHỨC NĂNG REFRESH MATERIALIZED VIEW
        public ActionResult RefreshMView()
        {
            try
            {
                db.Database.ExecuteSqlCommand("BEGIN DBMS_MVIEW.REFRESH('MV_BAO_CAO_NAM'); END;");
                TempData["ThongBao"] = "Đã cập nhật dữ liệu báo cáo mới nhất thành công!";
            }
            catch (Exception ex)
            {
                TempData["Loi"] = "Lỗi cập nhật: " + ex.Message;
            }
            return RedirectToAction("YearlyRevenue");
        }

        // 9. BÁO CÁO CẢNH BÁO TỒN KHO CHẾT 
        public ActionResult DeadStock()
        {
            var data = db.V_SACH_TON_KHO_CHET.OrderByDescending(n => n.TONGVONTONDONG).ToList();
            return View(data);
        }

        // 10. PHÂN TÍCH CHỈ SỐ RFM KHÁCH HÀNG 
        public ActionResult CustomerRFM()
        {
            var data = db.MV_KHACH_HANG_RFM.OrderByDescending(x => x.TONGCHITIEU).ToList();
            return View(data);
        }

        // 11. LẤY CHI TIẾT ĐƠN HÀNG 
        [HttpPost]
        public JsonResult GetChiTietDonHangTheoNgay(int day, int month, int year)
        {
            try
            {
                db.Configuration.ProxyCreationEnabled = false;
                DateTime startDate = new DateTime(year, month, day);
                DateTime endDate = startDate.AddDays(1);

                var rawData = (from h in db.HoaDons
                               join k in db.KhachHangs on h.MaKH equals k.MaKH into hk
                               from k in hk.DefaultIfEmpty()
                               where h.NgayLapHD >= startDate && h.NgayLapHD < endDate
                                  && (h.TrangThai == "Đã giao hàng" || h.TrangThai == "Hoàn tất")
                               orderby h.MaHD descending
                               select new
                               {
                                   MaHD = h.MaHD,
                                   NgayLapHD = h.NgayLapHD,
                                   TenKhachVangLai = h.TenKhach,
                                   SDTVangLai = h.SDTDatHang,
                                   HoKH = k.HoKH,
                                   TenKH = k.TenKH,
                                   DienThoaiKH = k.DienThoai,
                                   TongThanhToan = h.TongThanhToan
                               }).ToList();

                var orders = rawData.Select(x => new
                {
                    MaDonHang = "HD" + (x.NgayLapHD.HasValue ? x.NgayLapHD.Value.ToString("yyMMdd") : "000000") + "-" + x.MaHD.ToString().PadLeft(4, '0'),
                    ThoiGian = x.NgayLapHD.HasValue ? x.NgayLapHD.Value.ToString("HH:mm") : "",
                    TenKhach = !string.IsNullOrEmpty(x.TenKhachVangLai) ? x.TenKhachVangLai : (!string.IsNullOrEmpty(x.HoKH) ? (x.HoKH + " " + x.TenKH).Trim() : "Khách ẩn danh"),
                    SDT = !string.IsNullOrEmpty(x.SDTVangLai) ? x.SDTVangLai : (!string.IsNullOrEmpty(x.DienThoaiKH) ? x.DienThoaiKH : "N/A"),
                    TongTien = x.TongThanhToan
                }).ToList();

                return Json(new { success = true, data = orders });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // ============================================================
        // 12. [API MỚI] LẤY CHI TIẾT PHÂN BỔ DOANH THU CỦA 1 THÁNG
        // ============================================================
        [HttpPost]
        public JsonResult GetChiTietThang(int month, int year)
        {
            try
            {
                // Truy xuất Oracle bóc tách các ngày thuộc tháng đó
                string sql = $"SELECT * FROM V_DOANH_THU_NGAY WHERE EXTRACT(MONTH FROM Ngay) = {month} AND EXTRACT(YEAR FROM Ngay) = {year} ORDER BY Ngay DESC";
                var data = db.Database.SqlQuery<DoanhThuNgayMoi>(sql).ToList();

                var result = data.Select(x => new {
                    Ngay = string.Format("{0:dd/MM/yyyy}", x.NGAY),
                    SoDon = x.SODONHANG,
                    DoanhThu = x.TONGDOANHTHU
                }).ToList();

                return Json(new { success = true, data = result });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        // ============================================================
        // 13. [API MỚI] LẤY CHI TIẾT PHÂN BỔ DOANH THU CỦA 1 TUẦN
        // ============================================================
        [HttpPost]
        public JsonResult GetChiTietTuan(int tuan, int year)
        {
            try
            {
                string tuanStr = tuan.ToString().PadLeft(2, '0'); // Định dạng lại thành '01', '09'...
                // Truy xuất Oracle theo tuần chuẩn ISO (IW)
                string sql = $"SELECT * FROM V_DOANH_THU_NGAY WHERE TO_CHAR(Ngay, 'IW') = '{tuanStr}' AND TO_CHAR(Ngay, 'IYYY') = '{year}' ORDER BY Ngay DESC";
                var data = db.Database.SqlQuery<DoanhThuNgayMoi>(sql).ToList();

                var result = data.Select(x => new {
                    Ngay = string.Format("{0:dd/MM/yyyy}", x.NGAY),
                    SoDon = x.SODONHANG,
                    DoanhThu = x.TONGDOANHTHU
                }).ToList();

                return Json(new { success = true, data = result });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }
    }

    // ====================================================================
    // CÁC CLASS HỖ TRỢ MAP DỮ LIỆU TỪ ORACLE (CHỐNG LỖI TRẮNG TRANG)
    // ====================================================================
    public class KpiMoi
    {
        public decimal? DOANHTHUHOMNAY { get; set; }
        public decimal? DONHANGCHOXULY { get; set; }
        public decimal? TONGDAUSACHCONBAN { get; set; }
        public decimal? TONGKHACHHANG { get; set; }
    }

    public class DoanhThuNgayMoi
    {
        public DateTime? NGAY { get; set; }
        public decimal? SODONHANG { get; set; }
        public decimal? TONGDOANHTHU { get; set; }
    }

    public class DoanhThuTuanMoi
    {
        public string TUANNAM { get; set; }
        public decimal? SODONHANG { get; set; }
        public decimal? TONGDOANHTHU { get; set; }
    }

    public class DoanhThuThangMoi
    {
        public string THANGNAM { get; set; }
        public decimal? SODONHANG { get; set; }
        public decimal? TONGDOANHTHU { get; set; }
    }
}