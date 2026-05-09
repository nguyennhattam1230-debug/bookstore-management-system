using System;

namespace BanSach.Models
{
    public class BaoCaoTonKho
    {
        public int MaSach { get; set; }
        public string TuaSach { get; set; }
        public int? TonKho { get; set; }
        public decimal? DonGia { get; set; }
        // public string NhaXuatBan { get; set; } // Nếu view có cột này thì bỏ comment ra
    }
}