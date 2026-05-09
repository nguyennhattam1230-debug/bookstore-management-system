using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web;
using System.Web.Mvc;
using BanSach.Models;

namespace BanSach.Controllers
{
    public class SanPhamsController : Controller
    {
        private NhaSachEntities db = new NhaSachEntities();

        // GET: SanPhams
        public ActionResult Index(string searchString)
        {
            IQueryable<SanPham> query = db.SanPhams;

            if (!String.IsNullOrEmpty(searchString))
            {
                query = query.Where(s => s.MaSach.ToString().Contains(searchString) || s.TuaSach.Contains(searchString));
            }

            var result = query.OrderByDescending(s => s.MaSach).Take(100).ToList();
            return View(result);
        }

        [HttpGet]
        public ActionResult AddAuthor()
        {
            TacGia db = new TacGia();
            return View(db);
        }

        [HttpPost]
        public ActionResult AddAuthor(TacGia TG)
        {
            using (NhaSachEntities db = new NhaSachEntities())
            {
                if (db.TacGias.Any(x => x.TenTacGia == TG.TenTacGia))
                {
                    ModelState.AddModelError("Invalid", "Author name Exists");
                    return View();
                }
                if (TG.TenTacGia is null)
                {
                    ModelState.AddModelError("Invalid", "Enter Author name");
                    return View();
                }

                db.TacGias.Add(TG);
                db.SaveChanges();
            }
            ModelState.Clear();
            ViewBag.Success = "Registration Success";
            return View("AddAuthor", new TacGia());
        }

        [HttpGet]
        public ActionResult AddNhaXuatBAN()
        {
            NhaXuatBan NXB = new NhaXuatBan();
            return View(NXB);
        }

        [HttpPost]
        public ActionResult AddNhaXuatBAN(NhaXuatBan NXB)
        {
            using (NhaSachEntities db = new NhaSachEntities())
            {
                if (db.NhaXuatBans.Any(x => x.TenNXB == NXB.TenNXB))
                {
                    ModelState.AddModelError("Invalid", " Nhà xuất bản tồn tại");
                    return View();
                }
                if (NXB.TenNXB is null)
                {
                    ModelState.AddModelError("Invalid", "Nhập tên nhà xuất bản");
                    return View();
                }
                db.NhaXuatBans.Add(NXB);
                db.SaveChanges();
            }
            ModelState.Clear();
            ViewBag.SuccessNXB = "Registration Success";
            return View("AddNhaXuatBAN", new NhaXuatBan());
        }

        // GET: SanPhams/Details/5
        public ActionResult Details(int? id)
        {
            if (id == null) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            SanPham sanPham = db.SanPhams.Find(id);
            if (sanPham == null) return HttpNotFound();

            // ===================================================================
            // GỌI FUNCTION 2 & 3 TỪ ORACLE (NGÀY GIAO DỰ KIẾN & HUY HIỆU XÁC THỰC)
            // ===================================================================
            int maKH = 0;
            string diaChiKH = "";

            // Kiểm tra xem khách đã đăng nhập chưa để lấy địa chỉ và mã KH
            if (User.Identity.IsAuthenticated)
            {
                string username = User.Identity.Name;
                var kh = db.KhachHangs.FirstOrDefault(k => k.UsernameKH == username);
                if (kh != null)
                {
                    maKH = (int)kh.MaKH;
                    diaChiKH = kh.DiaChi;
                }
            }

            // Gọi 2 Function và gán vào 2 thuộc tính ảo ở Partial Class của bạn
            sanPham.NgayGiaoDuKien = db.Database.SqlQuery<string>($"SELECT NHASACH.FN_NGAY_GIAO_DU_KIEN(N'{diaChiKH.Replace("'", "''")}') FROM DUAL").FirstOrDefault();
            sanPham.HuyHieuXacThuc = db.Database.SqlQuery<string>($"SELECT NHASACH.FN_XAC_THUC_DA_MUA_HANG({maKH}, {id}) FROM DUAL").FirstOrDefault();


            // -------------------------------------------------------------------
            // TÍNH NĂNG 3: AI GỢI Ý MUA KÈM (ĐÃ TỐI ƯU CỰC MẠNH)
            // -------------------------------------------------------------------
            var cacDonHang = db.GioHangs
                .Where(g => g.MaSach == id && g.MaDH != null)
                .Select(g => g.MaDH)
                .ToList();

            var goiYSachIds = db.GioHangs
                .Where(g => cacDonHang.Contains(g.MaDH) && g.MaSach != id)
                .GroupBy(g => g.MaSach)
                .OrderByDescending(group => group.Count())
                .Take(5)
                .Select(group => group.Key)
                .ToList();

            ViewBag.GoiYSach = db.SanPhams
                                 .Where(s => goiYSachIds.Contains(s.MaSach))
                                 .ToList();

            return View(sanPham);
        }

        public ActionResult Create()
        {
            ViewBag.TheLoai = new SelectList(db.LoaiSaches, "MaLoai", "TenLoai");
            ViewBag.NhaXuatBan = new SelectList(db.NhaXuatBans, "MaNXB", "TenNXB");
            ViewBag.TacGia = new SelectList(db.TacGias, "MaTacGia", "TenTacGia");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create([Bind(Include = "MaSach,TuaSach,TacGia,NhaXuatBan,NgayXuatBan,TheLoai,SoLuong,DonGia,AnhMinhHoa")] SanPham sanPham)
        {
            if (ModelState.IsValid)
            {
                db.SanPhams.Add(sanPham);
                db.SaveChanges();
                return RedirectToAction("Index");
            }

            ViewBag.TheLoai = new SelectList(db.LoaiSaches, "MaLoai", "TenLoai", sanPham.TheLoai);
            ViewBag.NhaXuatBan = new SelectList(db.NhaXuatBans, "MaNXB", "TenNXB", sanPham.NhaXuatBan);
            ViewBag.TacGia = new SelectList(db.TacGias, "MaTacGia", "TenTacGia", sanPham.TacGia);
            return View(sanPham);
        }

        public ActionResult Edit(int? id)
        {
            if (id == null) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            SanPham sanPham = db.SanPhams.Find(id);
            if (sanPham == null) return HttpNotFound();
            ViewBag.TheLoai = new SelectList(db.LoaiSaches, "MaLoai", "TenLoai", sanPham.TheLoai);
            ViewBag.NhaXuatBan = new SelectList(db.NhaXuatBans, "MaNXB", "TenNXB", sanPham.NhaXuatBan);
            ViewBag.TacGia = new SelectList(db.TacGias, "MaTacGia", "TenTacGia", sanPham.TacGia);
            return View(sanPham);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit([Bind(Include = "MaSach,TuaSach,TacGia,NhaXuatBan,NgayXuatBan,TheLoai,SoLuong,DonGia,AnhMinhHoa")] SanPham sanPham)
        {
            if (ModelState.IsValid)
            {
                db.Entry(sanPham).State = EntityState.Modified;
                db.SaveChanges();
                return RedirectToAction("Index");
            }
            ViewBag.TheLoai = new SelectList(db.LoaiSaches, "MaLoai", "TenLoai", sanPham.TheLoai);
            ViewBag.NhaXuatBan = new SelectList(db.NhaXuatBans, "MaNXB", "TenNXB", sanPham.NhaXuatBan);
            ViewBag.TacGia = new SelectList(db.TacGias, "MaTacGia", "TenTacGia", sanPham.TacGia);
            return View(sanPham);
        }

        public ActionResult Delete(int? id)
        {
            if (id == null) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            SanPham sanPham = db.SanPhams.Find(id);
            if (sanPham == null) return HttpNotFound();
            return View(sanPham);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            SanPham sanPham = db.SanPhams.Find(id);
            db.SanPhams.Remove(sanPham);
            db.SaveChanges();
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}