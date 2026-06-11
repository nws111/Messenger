using System.Globalization;
using System.Windows.Data;

namespace MessengerDesktop;

public class BoolToGroupConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => (bool)value ? "Группа" : "Личный чат";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}