using System;

namespace BanSach.Models
{
    public class BaoCaoSachBanChay
    {
        public int MaSach { get; set; }
        public string TuaSach { get; set; }
        public string TacGia { get; set; }
        public decimal? TongSoLuongBan { get; set; } // Dùng decimal? để tránh lỗi null
    }
}