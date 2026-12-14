namespace ProductionMES.Domain.Enums;

/// <summary>US-38/AC3: loại phần tử trên mẫu tem đóng thùng thiết kế.</summary>
public enum PackingLabelElementKind
{
    /// <summary>Hộp chữ — nội dung tự do, chèn được token <c>{{...}}</c> của tem đóng thùng.</summary>
    Text = 0,

    /// <summary>Đường kẻ ngang hoặc dọc.</summary>
    Line = 1,

    /// <summary>Khung chữ nhật (chỉ viền).</summary>
    Rectangle = 2,

    /// <summary>Mã QR — nội dung giống QR tem thùng US-28.</summary>
    QrCode = 3,
}
