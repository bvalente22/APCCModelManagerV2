using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;

namespace APCCModelManagerV2.Converters
{
    /// <summary>
    /// Converts enum to int for ComboBox binding
    /// </summary>
    public class EnumToIntConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null) return 0;
            return (int)value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null) return 0;
            return Enum.ToObject(targetType, value);
        }
    }

    /// <summary>
    /// Converts enum value to boolean for RadioButton binding
    /// Usage: IsChecked="{Binding EnumProperty, Converter={StaticResource EnumToBooleanConverter}, ConverterParameter=EnumValue}"
    /// </summary>
    public class EnumToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null)
                return false;

            string parameterString = parameter.ToString();
            if (string.IsNullOrEmpty(parameterString))
                return false;

            // Try to parse the parameter as the enum type
            if (Enum.IsDefined(value.GetType(), parameterString))
            {
                object enumValue = Enum.Parse(value.GetType(), parameterString);
                return value.Equals(enumValue);
            }

            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (parameter == null || !(value is bool boolValue) || !boolValue)
                return Binding.DoNothing;

            string parameterString = parameter.ToString();
            if (string.IsNullOrEmpty(parameterString))
                return Binding.DoNothing;

            return Enum.Parse(targetType, parameterString);
        }
    }

    /// <summary>
    /// Converts boolean to Visibility (Collapsed when false)
    /// </summary>
    public class BooleanToVisibilityCollapsedConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return boolValue ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility visibility)
            {
                return visibility == Visibility.Visible;
            }
            return false;
        }
    }

    /// <summary>
    /// Inverse of BooleanToVisibilityCollapsedConverter - Visible when false, Collapsed when true
    /// </summary>
    public class InverseBooleanToVisibilityCollapsedConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return boolValue ? Visibility.Collapsed : Visibility.Visible;
            }
            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility visibility)
            {
                return visibility != Visibility.Visible;
            }
            return true;
        }
    }

    /// <summary>
    /// Extracts filename from full path
    /// </summary>
    public class FileNameConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || string.IsNullOrWhiteSpace(value.ToString()))
                return "Not selected";

            try
            {
                return Path.GetFileName(value.ToString());
            }
            catch
            {
                return value.ToString();
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Converts boolean to int with inversion: true = 0, false = 1
    /// Used for ComboBox where first item (index 0) = Enable (true), second item (index 1) = Disable (false)
    /// </summary>
    public class InverseBooleanToIntConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return boolValue ? 0 : 1;  // true = index 0 (Enable), false = index 1 (Disable)
            }
            return 0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int intValue)
            {
                return intValue == 0;  // index 0 = true (Enable), index 1 = false (Disable)
            }
            return true;
        }
    }
}
