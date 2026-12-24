using System;
using System.Data;
using System.Windows.Forms;

namespace TSpread.Tests
{
    internal sealed class LayoutTestPage : TabPage
    {
        private enum DisplayMode
        {
            Normal,
            Expanded
        }

        private readonly DataTable records = new DataTable();
        private readonly SpreadGrid grid = new SpreadGrid
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersWidth = 100
        };
        private readonly CheckBox clearCoveredValues = new CheckBox { Text = "左上以外の値を消去", AutoSize = true };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoSize = true };
        private readonly Button testBoundary;
        private DisplayMode mode = DisplayMode.Expanded;

        internal LayoutTestPage() : base("結合・論理行")
        {
            records.Columns.Add("Code").Caption = "品番";
            records.Columns.Add("Name").Caption = "品名";
            records.Columns.Add("Note").Caption = "備考";
            records.Columns.Add("Detail").Caption = "明細";
            records.Columns.Add("Warehouse").Caption = "倉庫";
            records.Columns.Add("Quantity", typeof(int)).Caption = "数量";

            var modes = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            modes.Controls.Add(CreateButton("通常表示", () => ShowMode(DisplayMode.Normal)));
            modes.Controls.Add(CreateButton("複数行に展開", () => ShowMode(DisplayMode.Expanded)));
            modes.Controls.Add(CreateButton("サンプルを初期化", ResetSample));

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            actions.Controls.Add(CreateButton("サンプルを結合", ApplySampleMerges));
            actions.Controls.Add(CreateButton("結合解除", () =>
            {
                grid.ClearMerges();
                ShowStatus("結合を解除しました。保持した値は再表示され、消去した値は空欄のままです。");
            }));
            actions.Controls.Add(clearCoveredValues);
            testBoundary = CreateButton("境界を跨ぐ結合を試す", TryCrossRecordMerge);
            actions.Controls.Add(testBoundary);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(modes, 0, 0);
            layout.Controls.Add(actions, 0, 1);
            layout.Controls.Add(status, 0, 2);
            layout.Controls.Add(grid, 0, 3);
            Controls.Add(layout);
        }

        private void ShowMode(DisplayMode next)
        {
            if (mode == next)
                return;

            mode = next;
            ResetSample();
        }

        internal void ResetSample()
        {
            grid.CancelEdit();
            grid.UnbindExpandedRows();
            grid.ClearMerges();
            grid.Rows.Clear();
            grid.Columns.Clear();
            grid.SetSelectionMode(DataGridViewSelectionMode.RowHeaderSelect);
            records.Rows.Clear();
            records.Rows.Add("A-101", "コーヒー", "午前配送", "豆 500 g", "東京", 12);
            records.Rows.Add("A-102", "紅茶", "割れ物注意", "缶 100 g", "大阪", 8);
            records.Rows.Add("A-103", "緑茶", "冷暗所保管", "袋 200 g", "名古屋", 20);

            if (mode == DisplayMode.Normal)
            {
                AddColumns("品番", "品名", "備考", "明細", "倉庫", "数量");
                foreach (DataRow record in records.Rows)
                    grid.Rows.Add(record.ItemArray);
            }
            else
            {
                AddColumns("品番", "品名", "備考");
                grid.BindExpandedRows(records.DefaultView, new[,]
                {
                    { "Code", "Name", "Note" },
                    { "Detail", "Warehouse", "Quantity" }
                });
            }

            for (int i = 0; i < grid.Rows.Count; i++)
            {
                int record = grid.GetLogicalRowIndex(i) + 1;
                grid.Rows[i].HeaderCell.Value = record + "件目";
            }
            grid.ClearSelection();
            testBoundary.Enabled = mode != DisplayMode.Normal;
            ShowStatus("表示を切り替えるとサンプルが初期化されます。");
        }

        private void AddColumns(params string[] labels)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                var column = grid.AddTypedColumn("Sample" + i, labels[i]);
                column.Width = mode == DisplayMode.Normal ? 78 : 150;
            }
        }

        private void ApplySampleMerges()
        {
            grid.ClearMerges();
            if (mode == DisplayMode.Normal)
                grid.MergeColumnHeaders(1, 2);
            grid.MergeCells(1, 0, 2, 1, clearCoveredValues.Checked);
            if (mode != DisplayMode.Normal)
                grid.MergeCells(0, 0, 1, 2, clearCoveredValues.Checked);
            ShowStatus(clearCoveredValues.Checked ? "結合し、左上以外のデータセルの値を消去しました。" :
                "結合前の値を保持しました。［結合解除］で確認できます。");
        }

        private void TryCrossRecordMerge()
        {
            int first = grid.GetLogicalRowIndex(1) + 1;
            int second = grid.GetLogicalRowIndex(2) + 1;
            try
            {
                grid.MergeCells(2, 1, 1, 2);
                grid.Unmerge(2, 1);
                ShowStatus("想定外: レコード境界を跨ぐ結合が受け付けられました。");
            }
            catch (ArgumentException ex)
            {
                ShowStatus(first + "件目と" + second + "件目の境界: " + ex.Message);
            }
        }

        private void ShowStatus(string message)
        {
            string name = mode == DisplayMode.Normal ? "通常表示" : "複数行に展開";
            status.Text = "［" + name + "］ " + records.Rows.Count + "件 / " + grid.Rows.Count + "表示行　" + message;
        }

        private static Button CreateButton(string label, Action click)
        {
            var button = new Button { Text = label, AutoSize = true };
            button.Click += (sender, args) => click();
            return button;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
                records.Dispose();
        }
    }
}
