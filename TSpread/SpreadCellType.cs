using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;

namespace TSpread
{
    public enum SpreadCellType
    {
        Text,
        Button,
        CheckBox,
        ComboBox,
        Date,
        Number
    }

    public class SpreadDateColumn : DataGridViewTextBoxColumn
    {
        public const string DateTimeWithMillisecondsFormat = "yyyy/MM/dd HH:mm:ss.fff";

        public SpreadDateColumn()
        {
            CellTemplate = new SpreadDateCell();
            ValueType = typeof(DateTime);
            DefaultCellStyle.Format = "d";
        }
    }

    public class SpreadDateCell : DataGridViewTextBoxCell
    {
        public override object ParseFormattedValue(object formattedValue, DataGridViewCellStyle cellStyle,
            TypeConverter formattedValueTypeConverter, TypeConverter valueTypeConverter)
        {
            if (ValueType == typeof(DateTime) && formattedValue is string text && cellStyle != null &&
                !Equals(text, cellStyle.NullValue) && !string.IsNullOrEmpty(cellStyle.Format) &&
                DateTime.TryParseExact(text, cellStyle.Format, cellStyle.FormatProvider,
                    DateTimeStyles.AllowWhiteSpaces, out var value))
            {
                return value;
            }

            return base.ParseFormattedValue(formattedValue, cellStyle, formattedValueTypeConverter, valueTypeConverter);
        }
    }

    public class SpreadNumberColumn : DataGridViewTextBoxColumn
    {
        public SpreadNumberColumn()
        {
            ValueType = typeof(decimal);
            DefaultCellStyle.Format = "G";
        }
    }
}
