using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Presentation.Converters;

public class OrderStatusToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not OrderStatus status)
        {
            return Visibility.Collapsed;
        }

        if (parameter is not string param)
        {
            return Visibility.Collapsed;
        }

        bool visible = param switch
        {
            "status_open" => status == OrderStatus.Open,
            "status_inpreparation" => status == OrderStatus.InPreparation,
            "status_ready" => status == OrderStatus.Ready,
            "status_completed" => status == OrderStatus.Completed,
            "status_cancelled" => status == OrderStatus.Cancelled,
            "status_cancelable" => status == OrderStatus.Open || status == OrderStatus.InPreparation || status == OrderStatus.Ready,
            "status_actionable" => status == OrderStatus.InPreparation || status == OrderStatus.Ready,
            "status_closable" => status == OrderStatus.InPreparation || status == OrderStatus.Ready,
            _ => false
        };

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}