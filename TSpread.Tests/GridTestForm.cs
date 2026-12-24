using System;
using System.Data;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TSpread.Tests
{
    public sealed class GridTestForm : Form
    {
        private readonly SpreadGrid visibleColumnsSheet = new SpreadGrid();
        private readonly SpreadGrid allColumnsSheet = new SpreadGrid { IncludeHiddenColumnsInClipboard = true };
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill, DrawMode = TabDrawMode.OwnerDrawFixed };
        private readonly CheckBox showHiddenColumn = new CheckBox { Text = "内部コードを表示（結果確認用）", AutoSize = true };
        private readonly SpreadGrid typedGrid = new SpreadGrid { Dock = DockStyle.Fill };
        private readonly ComboBox sampleRange = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label instructions = new Label { Dock = DockStyle.Fill, AutoSize = true };
        private readonly ListBox results = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        private readonly DataTable paneData = new DataTable();
        private readonly LayoutTestPage layoutPage = new LayoutTestPage();
        private TabPage panesPage;
        private TabPage outlinePage;

        public GridTestForm()
        {
            Text = "TSpread 動作テスト";
            ClientSize = new Size(850, 540);
            MinimumSize = new Size(650, 400);
            AutoScaleMode = AutoScaleMode.Font;

            AddSheet("非表示列を含めない", visibleColumnsSheet);
            AddSheet("非表示列を含める", allColumnsSheet);
            AddTypedColumnsTab();
            AddPanesTab();
            tabs.TabPages.Add(layoutPage);
            AddOutlineTab();
            showHiddenColumn.CheckedChanged += (sender, args) => UpdateColumnVisibility();
            tabs.DrawItem += DrawTestTab;
            tabs.SelectedIndexChanged += (sender, args) =>
            {
                tabs.Invalidate();
                UpdateInstructions();
            };

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            toolbar.Controls.Add(CreateButton("データを初期化", ResetData));
            toolbar.Controls.Add(CreateButton("貼り付け用データをコピー", CopySample));
            toolbar.Controls.Add(CreateButton("自動テストを実行", RunTests));
            toolbar.Controls.Add(showHiddenColumn);

            UpdateInstructions();
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            layout.Controls.Add(toolbar, 0, 0);
            layout.Controls.Add(instructions, 0, 1);
            layout.Controls.Add(tabs, 0, 2);
            layout.Controls.Add(results, 0, 3);
            Controls.Add(layout);
        }

        private void DrawTestTab(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= tabs.TabCount)
                return;

            bool active = e.Index == tabs.SelectedIndex;
            bool highContrast = SystemInformation.HighContrast;
            Color background = active
                ? (highContrast ? SystemColors.Highlight : Color.FromArgb(37, 79, 128))
                : (highContrast ? SystemColors.Control : Color.FromArgb(211, 216, 224));
            Color foreground = active
                ? (highContrast ? SystemColors.HighlightText : Color.White)
                : SystemColors.ControlText;

            using (var brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, e.Bounds);
            ControlPaint.DrawBorder(e.Graphics, e.Bounds, SystemColors.ControlDark, ButtonBorderStyle.Solid);
            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font,
                Rectangle.Inflate(e.Bounds, -3, 0), foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (active && (e.State & DrawItemState.Focus) != 0)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -2, -2), foreground, background);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ResetData();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearData(visibleColumnsSheet);
                ClearData(allColumnsSheet);
            }
            base.Dispose(disposing);
            if (disposing)
                paneData.Dispose();
        }

        private void AddPanesTab()
        {
            for (int c = 1; c <= 20; c++)
                paneData.Columns.Add("項目 " + c, typeof(string));
            for (int r = 1; r <= 100; r++)
            {
                var row = paneData.NewRow();
                for (int c = 0; c < paneData.Columns.Count; c++)
                    row[c] = (r == 1 ? "見出し " : "行 " + r + " / 列 ") + (c + 1);
                paneData.Rows.Add(row);
            }

            panesPage = new TabPage("ウィンドウ枠");
            SpreadGrid activeGrid = null;
            var panes = new SpreadPaneView(() =>
            {
                var grid = new SpreadGrid
                {
                    AllowUserToAddRows = false,
                    AllowUserToDeleteRows = false,
                    BindingContext = new BindingContext(),
                    DataSource = paneData
                };
                grid.Enter += (sender, args) => activeGrid = grid;
                return grid;
            }) { Dock = DockStyle.Fill };
            activeGrid = panes.PrimaryGrid;

            var options = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            //var splitRows = new CheckBox { Text = "上下に分割", AutoSize = true };
            //var splitColumns = new CheckBox { Text = "左右に分割", AutoSize = true };
            //Action updateSplit = () =>
            //{
            //    panes.SetSplit(splitRows.Checked, splitColumns.Checked);
            //    if (!activeGrid.Visible)
            //        activeGrid = panes.PrimaryGrid;
            //};
            //splitRows.CheckedChanged += (sender, args) => updateSplit();
            //splitColumns.CheckedChanged += (sender, args) => updateSplit();
            options.Controls.Add(CreateButton("現在セルで分割", () =>
            {
                var cell = activeGrid.CurrentCell;
                if (cell == null)
                    return;

                panes.SplitAtCell(cell);
                if (!activeGrid.Visible)
                    activeGrid = panes.PrimaryGrid;
            }));

            options.Controls.Add(CreateButton("分割解除", () =>
            {
                panes.UnsplitPanes();
                activeGrid = panes.PrimaryGrid;
                activeGrid.Focus();
            }));
            //options.Controls.Add(splitRows);
            //options.Controls.Add(splitColumns);
            options.Controls.Add(CreateButton("現在セルで固定", () =>
            {
                if (activeGrid.CurrentCell != null)
                    activeGrid.FreezePanes(activeGrid.CurrentCell);
            }));
            options.Controls.Add(CreateButton("固定解除", () => activeGrid.UnfreezePanes()));
            panesPage.Controls.Add(panes);
            panesPage.Controls.Add(options);
            tabs.TabPages.Add(panesPage);
        }

        private void AddOutlineTab()
        {
            var page = new TabPage("行アウトライン");
            outlinePage = page;
            var grid = new SpreadGrid
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                RowHeadersWidth = 70,
                HeaderNotation = SpreadHeaderNotation.Numeric,
                BindingContext = new BindingContext(),
                AutoGenerateColumns = false,
                ReadOnly = true
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Item", HeaderText = "分類・品目", Width = 220 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Quantity", HeaderText = "数量" });

            var data = new DataTable();
            data.Columns.Add("Item");
            data.Columns.Add("Quantity", typeof(int));
            data.Columns.Add("Category");
            data.Columns.Add("Subcategory");
            data.Rows.Add("飲料 合計", 40, "飲料", null);
            data.Rows.Add("　コーヒー 小計", 30, "飲料", "コーヒー");
            data.Rows.Add("　　豆", 12, "飲料", "コーヒー");
            data.Rows.Add("　　粉", 18, "飲料", "コーヒー");
            data.Rows.Add("　紅茶", 10, "飲料", null);
            data.Rows.Add("食品 合計", 15, "食品", null);
            data.Rows.Add("　クッキー", 15, "食品", null);
            grid.Disposed += (sender, args) => data.Dispose();
            grid.SetRowOutlineKeys("Category", "Subcategory");
            grid.DataSource = data;

            page.Controls.Add(grid);
            page.Controls.Add(new SpreadRowOutlineBar(grid));
            tabs.TabPages.Add(page);
        }

        private void AddSheet(string title, SpreadGrid sheet)
        {
            var page = new TabPage(title);
            sheet.Dock = DockStyle.Fill;
            page.Controls.Add(sheet);
            tabs.TabPages.Add(page);
        }

        private void AddTypedColumnsTab()
        {
            var page = new TabPage("セル型・表示形式");
            var grid = typedGrid;
            GridTestData.PopulateTypedColumns(grid);
            var formats = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AddFormatPicker(formats, "日付書式", grid.Columns["Date"], SpreadDateColumn.DateTimeWithMillisecondsFormat,
                "yyyy/MM/dd HH:mm:ss", "yyyy/MM/dd", "yyyy-MM-dd", "D");
            AddFormatPicker(formats, "数値書式", grid.Columns["Number"], "N2", "N0", "C2", "0.000");
            var selection = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            selection.Items.AddRange(new[] { "セル選択", "行ヘッダー選択", "列ヘッダー選択", "行・列ヘッダー選択" });
            var modes = new[] { DataGridViewSelectionMode.CellSelect, DataGridViewSelectionMode.RowHeaderSelect,
                DataGridViewSelectionMode.ColumnHeaderSelect, DataGridViewSelectionMode.CellSelect };
            selection.SelectedIndex = grid.SelectRowsAndColumnsByHeader ? 3 : 0;
            selection.SelectedIndexChanged += (sender, args) =>
            {
                grid.SelectRowsAndColumnsByHeader = selection.SelectedIndex == 3;
                grid.SetSelectionMode(modes[selection.SelectedIndex]);
                ApplySampleRange();
            };
            formats.Controls.Add(selection);
            sampleRange.Items.AddRange(new[] { "手動選択", "左上の範囲", "右下の範囲" });
            sampleRange.SelectedIndex = 0;
            sampleRange.SelectedIndexChanged += (sender, args) => ApplySampleRange();
            formats.Controls.Add(sampleRange);
            var wrap = new CheckBox { Text = "セル内で折り返す", AutoSize = true, Checked = grid.WrapCellText };
            wrap.CheckedChanged += (sender, args) => grid.WrapCellText = wrap.Checked;
            formats.Controls.Add(wrap);
            var headerNotation = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            headerNotation.Items.AddRange(new[] { "元の見出し", "Excel 形式", "行列とも連番" });
            var notations = new[] { SpreadHeaderNotation.Custom, SpreadHeaderNotation.Excel, SpreadHeaderNotation.Numeric };
            headerNotation.SelectedIndex = 0;
            headerNotation.SelectedIndexChanged += (sender, args) => grid.HeaderNotation = notations[headerNotation.SelectedIndex];
            formats.Controls.Add(new Label { Text = "ヘッダー表記", AutoSize = true, Margin = new Padding(6, 7, 3, 0) });
            formats.Controls.Add(headerNotation);
            grid.CellContentClick += (sender, args) =>
            {
                if (args.RowIndex >= 0 && args.ColumnIndex == grid.Columns["Button"].Index)
                    MessageBox.Show(this, Convert.ToString(grid.Rows[args.RowIndex].Cells["Text"].Value), "ボタンのクリック");
            };
            grid.DataError += (sender, args) =>
            {
                args.ThrowException = false;
                if ((args.Context & DataGridViewDataErrorContexts.Parsing) != 0)
                    MessageBox.Show(this, "列の型に合った値を入力してください。", "入力エラー");
            };
            page.Controls.Add(grid);
            page.Controls.Add(formats);
            tabs.TabPages.Add(page);
        }

        private bool IsTypedTab => tabs.SelectedTab != null && typedGrid.Parent == tabs.SelectedTab;

        private void ApplySampleRange()
        {
            if (sampleRange.SelectedIndex > 0)
                GridTestData.SelectSampleRange(typedGrid, trailing: sampleRange.SelectedIndex == 2);
        }

        private void UpdateInstructions()
        {
            if (tabs.SelectedTab == outlinePage)
            {
                showHiddenColumn.Enabled = false;
                instructions.Text = "DataTable にバインドしたサンプルです。［1／2／3］で表示階層を一括変更し、［＋／?］で個別に開閉します。";
                return;
            }
            if (tabs.SelectedTab == layoutPage)
            {
                showHiddenColumn.Enabled = false;
                instructions.Text = "展開表示では1件を上下2段に配置し、行ヘッダーは1件ごとに結合、列ヘッダーは上下段の項目名を表示します。\r\n" +
                    "列ヘッダーの上段・下段をダブルクリックすると、その項目でレコード全体を昇順・降順に並べ替えます。\r\n" +
                    "［サンプルを結合］で手動結合を試せます。［結合解除］後も、展開表示のヘッダー構成は維持されます。";
                return;
            }
            if (panesPage != null && tabs.SelectedTab == panesPage)
            {
                showHiddenColumn.Enabled = false;
                instructions.Text = "セルを選んで固定すると、その上の行と左の列が残ります。分割した各ペインは個別にスクロールでき、編集内容は共有されます。";
                return;
            }
            showHiddenColumn.Enabled = !IsTypedTab;
            if (IsTypedTab)
            {
                instructions.Text = "日付・時刻は 2026/04/15 13:24:35.007 のように入力できます。日付のみの入力も可能です。\r\n" +
                    "［セル内で折り返す］で、2行目の長い文字列の表示を切り替えられます。\r\n" +
                    "［ヘッダー表記］で、元の見出し・Excel 形式・行列とも連番を切り替えられます。\r\n" +
                    "書式を切り替えて日付・金額の表示を比較できます。サンプルは先頭の文字セルから Ctrl+V してください。\r\n" +
                    "セルはドラッグまたは Shift+クリックで範囲選択し、Ctrl+クリックで個別選択します。\r\n" +
                    "［行・列ヘッダー選択］では、左端で行、上端で列を選択できます。\r\n" +
                    "行・列ヘッダーのクリック、または左上・右下の範囲切り替えで選択色を確認できます。緑の線は現在セルの位置です。\r\n" +
                    "文字・日付・金額の列ヘッダーを左ダブルクリックすると、昇順・降順を切り替えます。";
                return;
            }

            string expected = tabs.SelectedIndex == 1 ? "内部コードも空になります。" : "内部コードは残ります。";
            instructions.Text = "内部コードを非表示にし、1行目の品名から確定区分まで選択して Ctrl+C / Ctrl+X を試してください。\r\n" +
                "切り取り後に内部コードを表示すると、このタブでは" + expected + "確定区分は変更されません。\r\n" +
                "サンプルを貼り付ける場合は、品名セルから Ctrl+V してください。";
        }

        private static void AddFormatPicker(FlowLayoutPanel panel, string label, DataGridViewColumn column, params string[] choices)
        {
            var picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            picker.Items.AddRange(choices);
            picker.SelectedItem = column.DefaultCellStyle.Format;
            picker.SelectedIndexChanged += (sender, args) => column.DefaultCellStyle.Format = (string)picker.SelectedItem;
            panel.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(6, 7, 3, 0) });
            panel.Controls.Add(picker);
        }

        private static Button CreateButton(string label, Action click)
        {
            var button = new Button { Text = label, AutoSize = true };
            button.Click += (sender, args) => click();
            return button;
        }

        private void ResetData()
        {
            ClearData(visibleColumnsSheet);
            ClearData(allColumnsSheet);
            GridTestData.Bind(visibleColumnsSheet, GridTestData.Create());
            GridTestData.Bind(allColumnsSheet, GridTestData.Create());
            GridTestData.ResetTypedRows(typedGrid);
            layoutPage.ResetSample();
            ApplySampleRange();
            UpdateColumnVisibility();
        }

        private static void ClearData(SpreadGrid grid)
        {
            var table = grid.DataSource as DataTable;
            if (table == null)
                return;

            grid.DataSource = null;
            table.Dispose();
        }

        private void UpdateColumnVisibility()
        {
            visibleColumnsSheet.Columns[GridTestData.HiddenColumn].Visible = showHiddenColumn.Checked;
            allColumnsSheet.Columns[GridTestData.HiddenColumn].Visible = showHiddenColumn.Checked;
        }

        private void CopySample()
        {
            if (tabs.SelectedTab == panesPage || tabs.SelectedTab == layoutPage || tabs.SelectedTab == outlinePage)
                return;

            try
            {
                bool includeHidden = showHiddenColumn.Checked || tabs.SelectedIndex == 1;
                Clipboard.SetText(IsTypedTab ? GridTestData.TypedColumnsTsv :
                    includeHidden ? GridTestData.SampleTsv : GridTestData.VisibleColumnsTsv);
            }
            catch (ExternalException ex)
            {
                MessageBox.Show(this, ex.Message, "クリップボードエラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RunTests()
        {
            results.Items.Clear();
            foreach (var result in SpreadGridTests.Run())
                results.Items.Add(result.ToString());
        }
    }
}
