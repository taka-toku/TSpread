using System;
using System.Data;
using System.Windows.Forms;

namespace TSpread.Tests
{
    internal static class GridTestData
    {
        internal const string NameColumn = "品名";
        internal const string HiddenColumn = "内部コード";
        internal const string QuantityColumn = "数量";
        internal const string LockedColumn = "確定区分";
        internal const string VisibleColumnsTsv = "テスト品\t12\t変更不可\r\nテスト品2\t34\t変更不可";
        internal const string SampleTsv = "\"テスト\t品\"\t入力001\t12\t変更不可\r\nテスト品2\t入力002\t34\t変更不可";
        internal const string TypedColumnsTsv = "\"貼り付け\t品\"\t変更不可\tFalse\t優先\t2026-05-01 09:08:07.006\t-2500\r\n追加データ\t変更不可\tTrue\t標準\t2028-02-29\t0";
        internal const string LongCellText = "この長い説明文は、列幅に収まらないときにセルの中で折り返され、複数行に表示されます。";

        internal static DataTable Create()
        {
            var table = new DataTable();
            table.Columns.Add(NameColumn, typeof(string));
            table.Columns.Add(HiddenColumn, typeof(string));
            table.Columns.Add(QuantityColumn, typeof(int));
            table.Columns.Add(LockedColumn, typeof(string));
            table.Rows.Add("りんご", "A-001", 10, "確定");
            table.Rows.Add("みかん", "A-002", 20, "未確定");
            table.Rows.Add("ぶどう", "A-003", 30, "確定");
            return table;
        }

        internal static void Bind(SpreadGrid grid, DataTable data)
        {
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.DataSource = data;
            grid.Columns[HiddenColumn].Visible = false;
            grid.Columns[LockedColumn].ReadOnly = true;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.CurrentCell = grid.Rows[0].Cells[NameColumn];
        }

        internal static void PopulateTypedColumns(SpreadGrid grid)
        {
            grid.AllowUserToAddRows = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.AddTypedColumn("Text", "文字");
            var button = (DataGridViewButtonColumn)grid.AddTypedColumn("Button", "ボタン", SpreadCellType.Button);
            button.Text = "確認";
            button.UseColumnTextForButtonValue = true;
            grid.AddTypedColumn("CheckBox", "チェック", SpreadCellType.CheckBox);
            var combo = (DataGridViewComboBoxColumn)grid.AddTypedColumn("ComboBox", "区分", SpreadCellType.ComboBox);
            combo.Items.AddRange("標準", "優先");
            var date = grid.AddTypedColumn("Date", "日付・時刻", SpreadCellType.Date, SpreadDateColumn.DateTimeWithMillisecondsFormat);
            date.FillWeight = 175;
            grid.AddTypedColumn("Number", "金額", SpreadCellType.Number, "N2");

            ResetTypedRows(grid);
        }

        internal static void ResetTypedRows(SpreadGrid grid)
        {
            grid.Rows.Clear();
            grid.Rows.Add("りんご", null, true, "標準", new DateTime(2026, 4, 15, 13, 24, 35, 7), 1234.5m);
            grid.Rows.Add(LongCellText, null, false, "優先", new DateTime(2028, 2, 29, 23, 59, 59, 999), -98.75m);
            grid.Rows.Add("00123", null, true, "標準", new DateTime(2027, 1, 1), 0m);
            grid.CurrentCell = grid.Rows[0].Cells["Text"];
        }

        internal static void SelectSampleRange(SpreadGrid grid, bool trailing)
        {
            int row = trailing ? grid.Rows.Count - 2 : 0;
            int column = trailing ? grid.Columns.Count - 2 : 0;
            grid.CurrentCell = grid.Rows[row].Cells[column];
            grid.ClearSelection();

            switch (grid.SelectionMode)
            {
                case DataGridViewSelectionMode.RowHeaderSelect:
                    grid.Rows[row].Selected = true;
                    grid.Rows[row + 1].Selected = true;
                    break;
                case DataGridViewSelectionMode.ColumnHeaderSelect:
                    grid.Columns[column].Selected = true;
                    grid.Columns[column + 1].Selected = true;
                    break;
                default:
                    for (int r = row; r < row + 2; r++)
                        for (int c = column; c < column + 2; c++)
                            grid.Rows[r].Cells[c].Selected = true;
                    break;
            }
        }
    }
}
