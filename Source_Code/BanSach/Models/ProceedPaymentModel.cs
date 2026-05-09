using System;
using System.Collections.Generic;

namespace BanSach.Models
{
    // Class chính chứa thông tin thanh toán
    public class ProceedPaymentModel
    {
        // Dùng int? để khớp với MaKH kiểu NUMBER trong Oracle sau khi ép kiểu
        public int? MaKH { get; set; }
        public string Ho_TenKH { get; set; }
        public string SDTDatHang { get; set; }
        public string EmailXacNhan { get; set; }
        public string DiaChiNhanHang { get; set; }

        // Danh sách sách đã mua (Sẽ tự động nhận ItemPayment từ file ItemPayment.cs riêng)
        public List<ItemPayment> SachDaMua { get; set; }

        public int? GiamGia { get; set; }
        public double? TongTien { get; set; }
        public double? TongThanhToan { get; set; }
    }
}