using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Data.Entity;
using BanSach.Models;
using PagedList;
using System.Text;
using System.Text.RegularExpressions;

namespace BanSach.Controllers
{
    public class HomeController : Controller
    {
        NhaSachEntities db = new NhaSachEntities();

        private string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            Regex regex = new Regex("\\p{IsCombiningDiacriticalMarks}+");
            string temp = text.Normalize(NormalizationForm.FormD);
            string unsign = regex.Replace(temp, String.Empty).Replace('\u0111', 'd').Replace('\u0110', 'D').ToLower();
            return Regex.Replace(unsign, "[^a-z0-9\\s]", "").Trim();
        }

        [HttpGet]
        public ActionResult Index(int? page, int? type, string kind, string search_text, string filter, string price_range)
        {
            if (page == null) page = 1;
            if (type == null) type = 0;
            int pageSize = 15;
            int pageNumber = (page ?? 1);

            // =========================================================================
            // 0. XỬ LÝ LẤY VOUCHER "NGON" NHẤT CHO BANNER TRANG CHỦ (TỰ ĐỘNG)
            // =========================================================================
            var activeVoucher = db.VOUCHER
                .Where(v => v.HANSUDUNG >= DateTime.Now && v.SOLUONGCONLAI > 0)
                .OrderByDescending(v => v.PHANTRAMGIAM)
                .FirstOrDefault();

            ViewBag.PromoVoucher = activeVoucher;

            // =========================================================================
            // 1. THUẬT TOÁN AI GỢI Ý (ĐÃ TỐI ƯU CỰC ĐẠI: TÁCH RỜI GROUP BY VÀ JOIN)
            // =========================================================================
            List<SanPham> sachGoiY = Session["SachGoiYCaNhan"] as List<SanPham>;

            if (sachGoiY == null)
            {
                sachGoiY = new List<SanPham>();

                if (User.Identity.IsAuthenticated)
                {
                    string username = User.Identity.Name;
                    var khachHang = db.KhachHangs.FirstOrDefault(k => k.UsernameKH == username);

                    if (khachHang != null)
                    {
                        var maKH = khachHang.MaKH;
                        var theLoaiYeuThich = (from gh in db.GioHangs
                                               join hd in db.HoaDons on gh.MaDH equals hd.MaHD
                                               join sp in db.SanPhams on gh.MaSach equals sp.MaSach
                                               where gh.MaKH == maKH && (hd.TrangThai == "Đã giao hàng" || hd.TrangThai == "Hoàn tất")
                                               group gh by sp.TheLoai into g
                                               orderby g.Sum(x => x.SoLuong) descending
                                               select g.Key).FirstOrDefault();

                        if (!string.IsNullOrEmpty(theLoaiYeuThich))
                        {
                            var sachDaMua = db.GioHangs.Where(gh => gh.MaKH == maKH).Select(gh => gh.MaSach).Distinct().ToList();

                            sachGoiY = db.SanPhams
                                         .Where(s => s.TheLoai == theLoaiYeuThich && s.TRANGTHAIKHO == "Còn hàng" && !sachDaMua.Contains(s.MaSach))
                                         .OrderByDescending(x => x.MaSach)
                                         .Take(10)
                                         .ToList();
                        }
                    }
                }

                if (sachGoiY.Count == 0)
                {
                    var topMaSachBanChay = (from gh in db.GioHangs
                                            where gh.MaDH != null
                                            group gh by gh.MaSach into g
                                            orderby g.Sum(x => x.SoLuong) descending
                                            select g.Key).Take(10).ToList();

                    sachGoiY = db.SanPhams
                                 .Where(s => topMaSachBanChay.Contains(s.MaSach) && s.TRANGTHAIKHO == "Còn hàng")
                                 .ToList();
                }

                Session["SachGoiYCaNhan"] = sachGoiY;
            }

            // NẠP DỮ LIỆU FUNCTION 1: LƯỢT BÁN CHO SÁCH GỢI Ý
            foreach (var item in sachGoiY)
            {
                item.LuotBan_HienThi = db.Database.SqlQuery<string>($"SELECT NHASACH.FN_DEM_LUOT_BAN({item.MaSach}) FROM DUAL").FirstOrDefault();
            }

            ViewBag.SachGoiYCaNhan = sachGoiY;

            // Gán các biến cho View
            ViewBag.type = type;
            ViewBag.price_range = price_range;
            ViewBag.kind = kind;
            ViewBag.search_text = search_text;
            ViewBag.filter = filter;

            // =========================================================================
            // 2. TÌM KIẾM ĐỘC QUYỀN VỚI ORACLE FUNCTION-BASED INDEX
            // =========================================================================
            if (type == 2 && !string.IsNullOrEmpty(search_text))
            {
                string keyword = RemoveDiacritics(search_text.Trim()).ToLower();
                db.Database.CommandTimeout = 180;
                List<decimal> matchingIds = new List<decimal>();

                if (filter == "name" || string.IsNullOrEmpty(filter))
                {
                    string sqlQuery = "SELECT MaSach FROM SanPham WHERE FN_BODAU_TIENGVIET(TuaSach) LIKE :p0";
                    matchingIds = db.Database.SqlQuery<decimal>(sqlQuery, "%" + keyword + "%").ToList();
                }
                else if (filter == "author")
                {
                    string sqlQuery = "SELECT s.MaSach FROM SanPham s JOIN TacGia t ON s.TacGia = t.MaTacGia WHERE FN_BODAU_TIENGVIET(t.TenTacGia) LIKE :p0";
                    matchingIds = db.Database.SqlQuery<decimal>(sqlQuery, keyword + "%").ToList();
                }
                else if (filter == "category")
                {
                    string sqlQuery = "SELECT s.MaSach FROM SanPham s JOIN LoaiSach l ON s.TheLoai = l.MaLoai WHERE FN_BODAU_TIENGVIET(l.TenLoai) LIKE :p0";
                    matchingIds = db.Database.SqlQuery<decimal>(sqlQuery, keyword + "%").ToList();
                }
                else
                {
                    string sqlQuery = "SELECT MaSach FROM SanPham WHERE FN_BODAU_TIENGVIET(TuaSach) LIKE :p0";
                    matchingIds = db.Database.SqlQuery<decimal>(sqlQuery, keyword + "%").ToList();
                }

                ViewBag.itemCount = matchingIds.Count;
                var pagedIds = matchingIds.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

                var finalBooks = db.SanPhams
                                   .Include(s => s.LoaiSach)
                                   .Include(s => s.TacGia1)
                                   .Include(s => s.NhaXuatBan1)
                                   .Where(s => pagedIds.Contains(s.MaSach))
                                   .OrderBy(x => x.TuaSach)
                                   .ToList();

                // NẠP DỮ LIỆU FUNCTION 1: LƯỢT BÁN CHO KẾT QUẢ TÌM KIẾM
                foreach (var item in finalBooks)
                {
                    item.LuotBan_HienThi = db.Database.SqlQuery<string>($"SELECT NHASACH.FN_DEM_LUOT_BAN({item.MaSach}) FROM DUAL").FirstOrDefault();
                }

                return View(new StaticPagedList<SanPham>(finalBooks, pageNumber, pageSize, matchingIds.Count));
            }
            else
            {
                // =========================================================================
                // 3. XEM DANH MỤC / LỌC (CHIẾN THUẬT 2 NHỊP ĐỂ LÁCH LỖI INCLUDE)
                // =========================================================================
                IQueryable<SanPham> query = db.SanPhams;

                if (type == 1 && kind != "ALL" && !string.IsNullOrEmpty(kind))
                {
                    query = Kind_Search(query, kind);
                }
                else if (type == 3 && !string.IsNullOrEmpty(price_range))
                {
                    query = Price_Search(query, price_range);
                }

                int totalItems = query.Count();
                ViewBag.itemCount = totalItems;

                var pagedIds = query.OrderBy(x => x.TuaSach)
                                    .Select(x => x.MaSach)
                                    .Skip((pageNumber - 1) * pageSize)
                                    .Take(pageSize)
                                    .ToList();

                var pagedBooks = db.SanPhams
                                   .Include(s => s.LoaiSach)
                                   .Include(s => s.TacGia1)
                                   .Include(s => s.NhaXuatBan1)
                                   .Where(s => pagedIds.Contains(s.MaSach))
                                   .OrderBy(x => x.TuaSach)
                                   .ToList();

                // NẠP DỮ LIỆU FUNCTION 1: LƯỢT BÁN CHO DANH SÁCH LỌC CHÍNH
                foreach (var item in pagedBooks)
                {
                    item.LuotBan_HienThi = db.Database.SqlQuery<string>($"SELECT NHASACH.FN_DEM_LUOT_BAN({item.MaSach}) FROM DUAL").FirstOrDefault();
                }

                return View(new StaticPagedList<SanPham>(pagedBooks, pageNumber, pageSize, totalItems));
            }
        }

        [HttpPost]
        public ActionResult Index(string kind, string search_text, string filter, string price_range)
        {
            if (kind != null) return RedirectToAction("Index", new { type = 1, kind = kind });
            if (price_range != null) return RedirectToAction("Index", new { type = 3, price_range = price_range });
            if (search_text != null) return RedirectToAction("Index", new { type = 2, search_text = search_text, filter = filter });
            return View();
        }

        [NonAction]
        public IQueryable<SanPham> Kind_Search(IQueryable<SanPham> q, string kind)
        {
            return q.Where(u => u.TheLoai == kind);
        }

        [NonAction]
        public IQueryable<SanPham> Price_Search(IQueryable<SanPham> q, string price_range)
        {
            switch (price_range)
            {
                case "<100": return q.Where(a => a.DonGia < 100000);
                case "100-300": return q.Where(a => a.DonGia >= 100000 && a.DonGia <= 300000);
                case ">300": return q.Where(a => a.DonGia > 300000);
                default: return q;
            }
        }

        public ActionResult Error() { return View(); }
        public ActionResult About() { return View(); }
        public ActionResult Feedback() { return View(); }
        public ActionResult Support() { return View(); }
        public ActionResult Policy() { ViewBag.Message = "Your policy page."; return View(); }
    }
}