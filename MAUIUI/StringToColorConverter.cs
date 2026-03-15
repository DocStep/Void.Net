using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using VoidNet;

namespace MAUI;


public class StringToColorConverter : IValueConverter {
    public object Convert (object value, Type targetType, object parameter, CultureInfo culture) {
        if (value is Packet_Chat_Server item) {
            string colorStr = item.UserInfo.colorChat;
            Color.TryParse(colorStr, out Color color);
            if (color is not null) return color;
        }
        return Colors.LightGray;
    }

    public object ConvertBack (object value, Type targetType, object parameter, CultureInfo culture) {
        throw new NotImplementedException();
    }

}