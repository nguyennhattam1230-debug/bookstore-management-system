using System;

namespace BanSach.Models
{
    public class ItemPayment
    {
        public int STT { get; set; }

        // Bổ sung MaSach để định danh sản phẩm khi đặt hàng
        public int MaSach { get; set; }

        // Đổi tên hoặc bổ sung TenSach để khớp với Controller
        public string TenSach { get; set; }

        // Bổ sung AnhMinhHoa để hiển thị hình ảnh trên trang thanh toán
        public string AnhMinhHoa { get; set; }

        // Sử dụng kiểu int và double trực tiếp để thuận tiện cho tính toán
        public int SoLuong { get; set; }
        public double DonGia { get; set; }
        public double ThanhTien { get; set; }
    }
}