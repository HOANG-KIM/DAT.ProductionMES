using System.Globalization;
using System.Windows.Data;
using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Converters;

/// <summary>
/// US-40: hiển thị <see cref="PlanStatus"/> bằng tiếng Việt cho Tổ trưởng thay cho tên enum tiếng Anh thô
/// ("Running", "Completed"...). Nhận cả <c>PlanStatus</c> lẫn <c>PlanStatus?</c>; null = chưa xác định ("—").
/// </summary>
public class PlanStatusToTextConverter : IValueConverter
{
    public static string ToText(PlanStatus? status) => status switch
    {
        PlanStatus.Draft => "Chưa chạy",
        PlanStatus.Running => "Đang chạy",
        PlanStatus.Paused => "Tạm dừng",
        PlanStatus.Completed => "Hoàn thành",
        PlanStatus.Cancelled => "Đã đóng",
        _ => "—",
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        ToText(value as PlanStatus?);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
