using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;
using BanSach.Models;

namespace BanSach.Controllers
{
    public class AccountController : Controller
    {
        NhaSachEntities db = new NhaSachEntities();

        // GET: Account
        [Authorize]
        [HttpGet]
        public ActionResult _Profile(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                username = User.Identity.Name;
            }

            ProfileModel pro = new ProfileModel();
            pro.username = username;

            var userAccount = db.TaiKhoans.FirstOrDefault(u => u.Username == username);
            if (userAccount == null)
            {
                return RedirectToAction("Login");
            }
            pro.Email = userAccount.Email;

            var check = db.KhachHangs.FirstOrDefault(x => x.UsernameKH == username);
            if (check != null)
            {
                pro.HoTen = check.HoKH + " " + check.TenKH;
                pro.SDT = check.DienThoai;
                pro.DiaChi = check.DiaChi;
                pro.GioiTinh = check.GioiTinh;
                pro.avatar = check.AnhDaiDien;
                pro.SinhNhat = check.NgaySinh;

                // Lấy Điểm và Hạng VIP ra ngoài giao diện (Dùng Try-Catch nhẹ để tránh lỗi null)
                pro.DiemTichLuy = check.DIEMTICHLUY != null ? Convert.ToInt32(check.DIEMTICHLUY) : 0;
                pro.HangThanhVien = check.HANGTHANHVIEN != null ? check.HANGTHANHVIEN.ToString() : "Đồng";
            }
            else
            {
                var ad = db.Admins.FirstOrDefault(x => x.UsernameAD == username);
                if (ad != null)
                {
                    pro.HoTen = ad.HoAD + " " + ad.TenAD;
                    pro.SDT = ad.DienThoai;
                    pro.DiaChi = ad.DiaChi;
                    pro.GioiTinh = ad.GioiTinh;
                    pro.avatar = ad.AnhDaiDien;
                    pro.SinhNhat = ad.NgaySinh;
                }
                else
                {
                    pro.HoTen = "N/A";
                }
            }
            return View(pro);
        }

        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Login(LoginModel model)
        {
            TaiKhoan taiKhoan = db.TaiKhoans.FirstOrDefault(x => x.Username == model.UsernameOrEmail);
            if (taiKhoan == null)
            {
                taiKhoan = db.TaiKhoans.FirstOrDefault(x => x.Email == model.UsernameOrEmail);
                if (taiKhoan == null)
                {
                    ModelState.AddModelError("Invalid", "Tài khoản hoặc email không tồn tại.");
                    return View();
                }
            }

            if (taiKhoan.Password != model.Password)
            {
                ModelState.AddModelError("Invalid", "Mật khẩu không chính xác.");
                return View();
            }

            // ĐÃ SỬA: Dùng block (chữ b thường) và true
            if (taiKhoan.block == true)
            {
                return RedirectToAction("Error", "Home");
            }

            FormsAuthentication.SetAuthCookie(taiKhoan.Username, false);
            Session["user"] = taiKhoan.Username;
            Session["role"] = taiKhoan.Role;
            taiKhoan.Latest_Login = DateTime.Now;
            db.Entry(taiKhoan).State = EntityState.Modified;
            db.SaveChanges();
            return RedirectToAction("Index", "Home");
        }

        [Authorize]
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            Session.Abandon();
            return RedirectToAction("Index", "Home");
        }

        /* Register */
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Register(RegisterModel model)
        {
            if (ModelState.IsValid)
            {
                bool userExists = db.TaiKhoans.Any(x => x.Username == model.Username);
                if (userExists)
                {
                    ModelState.AddModelError("Username", "Tên đăng nhập này đã tồn tại, vui lòng chọn tên khác.");
                    return View(model);
                }

                bool emailExists = db.TaiKhoans.Any(x => x.Email == model.Email);
                if (emailExists)
                {
                    ModelState.AddModelError("Email", "Email này đã được sử dụng cho một tài khoản khác.");
                    return View(model);
                }

                if (!model.Password.Equals(model.ConfirmPassword))
                {
                    ModelState.AddModelError("ConfirmPassword", "Mật khẩu nhập lại không khớp.");
                    return View(model);
                }

                try
                {
                    using (var transaction = db.Database.BeginTransaction())
                    {
                        try
                        {
                            db.Configuration.ValidateOnSaveEnabled = false;

                            TaiKhoan tk = new TaiKhoan();
                            tk.Username = model.Username;
                            tk.Password = model.Password;
                            tk.Email = model.Email;
                            // ĐÃ SỬA: Dùng block (chữ b thường) và false
                            tk.block = false;
                            tk.Role = "USER";
                            tk.Latest_Login = DateTime.Now;
                            db.TaiKhoans.Add(tk);

                            db.SaveChanges();

                            KhachHang kh = new KhachHang();
                            kh.UsernameKH = model.Username;
                            kh.DienThoai = model.DienThoai;
                            kh.DIEMTICHLUY = 0;
                            kh.HANGTHANHVIEN = "Đồng";

                            string fullName = !string.IsNullOrEmpty(model.HoTen) ? model.HoTen.Trim() : "";
                            int lastSpaceIndex = fullName.LastIndexOf(' ');
                            if (lastSpaceIndex > 0)
                            {
                                kh.HoKH = fullName.Substring(0, lastSpaceIndex).Trim();
                                kh.TenKH = fullName.Substring(lastSpaceIndex + 1).Trim();
                            }
                            else
                            {
                                kh.HoKH = "";
                                kh.TenKH = fullName;
                            }
                            db.KhachHangs.Add(kh);

                            db.SaveChanges();

                            transaction.Commit();

                            db.Configuration.ValidateOnSaveEnabled = true;
                            Session["user"] = model.Username;
                            Session["role"] = "USER";
                            FormsAuthentication.SetAuthCookie(model.Username, false);

                            return RedirectToAction("_Profile", "Account", new { username = model.Username });
                        }
                        catch (Exception innerEx)
                        {
                            transaction.Rollback();
                            throw innerEx;
                        }
                    }
                }
                catch (Exception ex)
                {
                    db.Configuration.ValidateOnSaveEnabled = true;
                    string thongBaoLoiOracle = ex.Message;
                    if (ex.InnerException != null)
                    {
                        thongBaoLoiOracle = ex.InnerException.Message;
                        if (ex.InnerException.InnerException != null)
                        {
                            thongBaoLoiOracle = ex.InnerException.InnerException.Message;
                        }
                    }
                    ModelState.AddModelError("", "Database từ chối lưu: " + thongBaoLoiOracle);
                }
            }
            return View(model);
        }

        /* Forgot password */
        [HttpGet]
        public ActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        public ActionResult ForgotPassword(string UsernameOrEmail)
        {
            TaiKhoan myUser = db.TaiKhoans.FirstOrDefault(u => u.Username == UsernameOrEmail);
            if (myUser == null)
            {
                myUser = db.TaiKhoans.FirstOrDefault(u => u.Email == UsernameOrEmail);
                if (myUser == null)
                {
                    ModelState.AddModelError("Invalid", "Tài khoản hoặc email không tồn tại.");
                    return View();
                }
            }
            return RedirectToAction("ResetPassword", "Account", new { username = myUser.Username });
        }

        [HttpGet]
        public ActionResult ResetPassword(string username)
        {
            ViewBag.username = username;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ResetPassword(string Username, string Password, string ConfirmPassword)
        {
            var taiKhoan = db.TaiKhoans.Find(Username);
            if (taiKhoan == null) return HttpNotFound();

            if (!(Password.Equals(ConfirmPassword)))
            {
                ModelState.AddModelError("Invalid", "Mật khẩu không khớp.");
                ViewBag.username = Username;
                return View();
            }
            taiKhoan.Password = Password;
            db.Entry(taiKhoan).State = System.Data.Entity.EntityState.Modified;
            db.SaveChanges();
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        [Authorize]
        public ActionResult ChangePassword(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                username = User.Identity.Name;
            }
            ViewBag.username = username;
            return View();
        }

        [Authorize]
        [HttpPost]
        public ActionResult ChangePassword(string username, string password, string new_pass, string confirm)
        {
            var user = db.TaiKhoans.Find(username);
            if (user == null) return HttpNotFound();

            if (user.Password != password)
            {
                ModelState.AddModelError("Invalid", "Mật khẩu cũ không đúng.");
                ViewBag.username = username;
                return View();
            }
            if (new_pass != confirm)
            {
                ModelState.AddModelError("Invalid", "Mật khẩu mới không khớp.");
                ViewBag.username = username;
                return View();
            }
            user.Password = new_pass;
            db.Entry(user).State = System.Data.Entity.EntityState.Modified;
            db.SaveChanges();
            return RedirectToAction("Index", "Home");
        }

        [Authorize]
        public ActionResult Block(string username)
        {
            var taiKhoan = db.TaiKhoans.Find(username);
            if (taiKhoan != null)
            {
                // ĐÃ SỬA: Dùng block (chữ b thường)
                if (taiKhoan.block == true)
                    taiKhoan.block = false;
                else
                    taiKhoan.block = true;

                db.Entry(taiKhoan).State = System.Data.Entity.EntityState.Modified;
                db.SaveChanges();
            }
            return RedirectToAction("Index", "KhachHangs");
        }

        [HttpGet]
        public ActionResult Edit(string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                username = User.Identity.Name;
            }

            EditAccountModel pro = new EditAccountModel();
            pro.username = username;

            var userAccount = db.TaiKhoans.FirstOrDefault(u => u.Username == username);
            if (userAccount == null) return HttpNotFound();

            pro.Email = userAccount.Email;

            var check = db.KhachHangs.FirstOrDefault(x => x.UsernameKH == username);
            if (check != null)
            {
                pro.Ho_tendem = check.HoKH;
                pro.Ten = check.TenKH;
                pro.SDT = check.DienThoai;
                pro.DiaChi = check.DiaChi;
                pro.GioiTinh = check.GioiTinh;
                pro.SinhNhat = check.NgaySinh;
            }
            else
            {
                var ad = db.Admins.FirstOrDefault(x => x.UsernameAD == username);
                if (ad != null)
                {
                    pro.Ho_tendem = ad.HoAD;
                    pro.Ten = ad.TenAD;
                    pro.SDT = ad.DienThoai;
                    pro.DiaChi = ad.DiaChi;
                    pro.GioiTinh = ad.GioiTinh;
                    pro.SinhNhat = ad.NgaySinh;
                }
            }
            return View(pro);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditAccountModel model)
        {
            if (ModelState.IsValid)
            {
                var kh = db.KhachHangs.SingleOrDefault(x => x.UsernameKH == model.username);
                var tk = db.TaiKhoans.SingleOrDefault(x => x.Username == model.username);

                if (kh != null && tk != null)
                {
                    var duplicatePhone = db.KhachHangs.Any(x => x.DienThoai == model.SDT && x.UsernameKH != model.username);
                    if (duplicatePhone)
                    {
                        ModelState.AddModelError("", "Số điện thoại này đã có người khác sử dụng!");
                        return View(model);
                    }

                    var duplicateEmail = db.TaiKhoans.Any(x => x.Email == model.Email && x.Username != model.username);
                    if (duplicateEmail)
                    {
                        ModelState.AddModelError("", "Email này đã có người khác sử dụng!");
                        return View(model);
                    }

                    try
                    {
                        db.Configuration.ValidateOnSaveEnabled = false;

                        kh.HoKH = model.Ho_tendem;
                        kh.TenKH = model.Ten;
                        kh.DienThoai = model.SDT;
                        kh.DiaChi = model.DiaChi;
                        kh.GioiTinh = model.GioiTinh;
                        kh.NgaySinh = model.SinhNhat;

                        tk.Email = model.Email;

                        db.Entry(kh).State = EntityState.Modified;
                        db.Entry(tk).State = EntityState.Modified;

                        db.SaveChanges();
                        db.Configuration.ValidateOnSaveEnabled = true;

                        return RedirectToAction("_Profile", "Account", new { username = model.username });
                    }
                    catch (Exception ex)
                    {
                        db.Configuration.ValidateOnSaveEnabled = true;
                        string thongBaoLoi = ex.Message;
                        if (ex.InnerException != null)
                        {
                            thongBaoLoi = ex.InnerException.Message;
                            if (ex.InnerException.InnerException != null)
                            {
                                thongBaoLoi = ex.InnerException.InnerException.Message;
                            }
                        }
                        ModelState.AddModelError("", "Database từ chối lưu: " + thongBaoLoi);
                    }
                }
            }
            return View(model);
        }
    }
}