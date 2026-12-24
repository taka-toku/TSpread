using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace TSpread.Tests
{
    internal static class SpreadGridTests
    {
        internal static List<TestResult> Run()
        {
            var results = new List<TestResult>();
            RunCase(results, "選択：行・列ヘッダー選択が既定", DefaultHeaderSelection);
            RunCase(results, "ウィンドウ枠：表示順に固定し、解除で列幅設定を復元", FreezeAndUnfreezePanes);
            RunCase(results, "ウィンドウ枠：4 ペインでデータを共有", SplitPanesShareData);
            RunCase(results, "シートごとに設定が独立する", SheetSetting);
            RunCase(results, "コピー：非表示列を設定に応じて含める", CopyHiddenColumns);
            RunCase(results, "貼り付け：非表示列をスキップする", PasteWithoutHiddenColumns);
            RunCase(results, "貼り付け：引用符、数値、非表示列、読み取り専用列を扱う", PasteWithHiddenColumns);
            RunCase(results, "貼り付け：不正な数値があれば値を変更しない", RejectInvalidNumber);
            RunCase(results, "セル型：6種類の列を選択できる", TypedColumns);
            RunCase(results, "表示形式：折り返しと行の高さを切り替えられる", ToggleCellWrapping);
            RunCase(results, "表示形式：ヘッダーを Excel 形式・連番・元の見出しに切り替える", SwitchHeaderNotation);
            RunCase(results, "表示形式：日付と数値の元の値を変更しない", TypedValuesAndFormats);
            RunCase(results, "日付型：直接編集で時刻とミリ秒を保持する", EditDateTimeWithMilliseconds);
            RunCase(results, "貼り付け：6種類の列にまたがるデータを扱う", PasteTypedColumns);
            RunCase(results, "コピー：行全体を選ぶと末尾の非表示列も含める", CopyFullRow);
            RunCase(results, "コピーと貼り付け：タブ・引用符・改行を保持する", RoundTripQuotedValues);
            RunCase(results, "貼り付け：非表示行と新規行を変更しない", SkipHiddenAndNewRows);
            RunCase(results, "貼り付け：グリッド全体が読み取り専用なら変更しない", ReadOnlyGrid);
            RunCase(results, "選択：セル範囲と離れたセルを複数選択できる", SelectCells);
            RunCase(results, "選択：行・列全体を選べ、列選択中に列を追加できる", SelectRowsAndColumns);
            RunCase(results, "選択：設定を切り替えず行ヘッダーと列ヘッダーを使える", SelectBothHeaders);
            RunCase(results, "選択：セル・行・列モードでサンプル範囲を切り替える", SwitchSampleRange);
            RunCase(results, "描画：行・列の選択範囲に色を重ねる", PaintSelectionOverlay);
            RunCase(results, "描画：現在セルを移動すると行・列ヘッダーのマーカーも移動する", MoveHeaderMarkers);
            RunCase(results, "ソート：列ヘッダーの左ダブルクリックで昇順・降順を切り替える", SortOnHeaderDoubleClick);
            RunCase(results, "Merge cells and respect grouped record boundaries", MergeGroupedRows);
            RunCase(results, "Expand records and respect record boundaries", ExpandDataRows);
            RunCase(results, "展開表示：ヘッダーの段別にレコードを並べ替える", SortExpandedRecords);
            RunCase(results, "描画：左上コーナーで行・列ヘッダーをマークする", MarkHeadersFromCorner);
            RunCase(results, "描画：スクロール時も結合セルに内側の罫線を描かない", PaintScrolledMerge);
            RunCase(results, "アウトライン：入れ子の開閉状態を保持する", ToggleNestedOutlines);
            RunCase(results, "アウトライン：階層を一括切り替えする", ShowOutlineLevels);
            RunCase(results, "アウトライン：バインド済み行を開閉する", ToggleBoundOutlines);
            RunCase(results, "アウトライン：バインド元のキーから階層を作る", GroupBoundOutlinesByKeys);
            return results;
        }

        private static void GroupBoundOutlinesByKeys(SpreadGrid _)
        {
            using (var table = new System.Data.DataTable())
            using (var source = new BindingSource())
            using (var grid = new SpreadGrid { AllowUserToAddRows = false, BindingContext = new BindingContext() })
            {
                table.Columns.Add("Id", typeof(int));
                table.Columns.Add("Category");
                table.Columns.Add("Subcategory");
                table.Rows.Add(0, "A", DBNull.Value);
                table.Rows.Add(1, "A", "X");
                table.Rows.Add(2, "A", "X");
                table.Rows.Add(3, "B", DBNull.Value);
                table.Rows.Add(4, "B", DBNull.Value);
                grid.SetRowOutlineKeys("Category", "Subcategory");
                source.DataSource = table;
                grid.DataSource = source;

                grid.ShowRowOutlineLevel(2);
                Equal(true, grid.Rows[1].Visible);
                Equal(false, grid.Rows[2].Visible);
                Equal(true, grid.Rows[4].Visible);

                source.Sort = "Category DESC, Id ASC";
                Equal(3, grid[0, 0].Value);
                grid.ShowRowOutlineLevel(1);
                Equal(true, grid.Rows[0].Visible);
                Equal(false, grid.Rows[1].Visible);
                Equal(true, grid.Rows[2].Visible);
                Equal(false, grid.Rows[4].Visible);
                Equal(5, source.Count);

                grid.SetRowOutlineKeys();
                Equal(true, grid.Rows[4].Visible);
            }
        }

        private static void ToggleBoundOutlines(SpreadGrid _)
        {
            using (var table = new System.Data.DataTable())
            using (var source = new BindingSource())
            using (var grid = new SpreadGrid { AllowUserToAddRows = false, BindingContext = new BindingContext() })
            {
                table.Columns.Add("Id", typeof(int));
                for (int i = 0; i < 5; i++)
                    table.Rows.Add(i);
                source.DataSource = table;
                grid.DataSource = source;
                grid.AddRowOutline(0, 4);
                grid.AddRowOutline(1, 2);
                source.Position = 2;
                grid.CurrentCell = grid[0, 2];

                grid.ShowRowOutlineLevel(1);
                Equal(0, source.Position);
                Equal(false, grid.Rows[2].Visible);
                Equal(true, grid.Rows[4].Visible);
                Equal(5, source.Count);
                Equal(5, table.Rows.Count);

                grid.ShowRowOutlineLevel(2);
                Equal(true, grid.Rows[1].Visible);
                Equal(false, grid.Rows[2].Visible);
                grid.SetRowOutlineCollapsed(1, false);
                Equal(true, grid.Rows[2].Visible);

                grid.ShowRowOutlineLevel(1);
                source.Sort = "Id DESC";
                Equal(4, grid[0, 0].Value);
                for (int i = 0; i < grid.Rows.Count; i++)
                    Equal(true, grid.Rows[i].Visible);
            }
        }

        private static void ShowOutlineLevels(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                grid.Columns.Add("Item", "Item");
                grid.Rows.Add(6);
                grid.Rows[5].Visible = false;
                grid.AddRowOutline(0, 4);
                grid.AddRowOutline(1, 2);
                grid.CurrentCell = grid[0, 2];

                grid.ShowRowOutlineLevel(1);
                Equal(new Point(0, 0), grid.CurrentCellAddress);
                Equal(true, grid.Rows[0].Visible);
                Equal(false, grid.Rows[1].Visible);
                Equal(false, grid.Rows[3].Visible);
                Equal(true, grid.Rows[4].Visible);

                grid.ShowRowOutlineLevel(2);
                Equal(true, grid.Rows[1].Visible);
                Equal(false, grid.Rows[2].Visible);
                Equal(true, grid.Rows[3].Visible);

                grid.ShowRowOutlineLevel(3);
                Equal(true, grid.Rows[2].Visible);
                Equal(false, grid.Rows[5].Visible);
            }
        }

        private static void ToggleNestedOutlines(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                grid.Columns.Add("Item", "Item");
                grid.Rows.Add(6);
                grid.Rows[4].Visible = false;
                grid.AddRowOutline(0, 5);
                grid.AddRowOutline(1, 3);
                grid.CurrentCell = grid[0, 2];
                grid.SetRowOutlineCollapsed(1, true);
                Equal(new Point(0, 1), grid.CurrentCellAddress);
                Equal(false, grid.Rows[2].Visible);
                grid.SetRowOutlineCollapsed(0, true);
                Equal(false, grid.Rows[1].Visible);
                Equal(true, grid.Rows[5].Visible);
                grid.SetRowOutlineCollapsed(0, false);
                Equal(true, grid.Rows[1].Visible);
                Equal(false, grid.Rows[2].Visible);
                grid.ClearRowOutlines();
                Equal(true, grid.Rows[2].Visible);
                Equal(false, grid.Rows[4].Visible);
            }
        }

        private static void PaintScrolledMerge(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { Size = new Size(360, 180), AllowUserToAddRows = false, GridColor = Color.Magenta })
            using (var bitmap = new Bitmap(grid.Width, grid.Height))
            {
                for (int i = 0; i < 7; i++)
                    grid.Columns[grid.Columns.Add("C" + i, "C" + i)].Width = 80;
                grid.Rows.Add(12);
                grid.CreateControl();
                grid.CurrentCell = null;
                grid.ClearSelection();
                grid.MergeCells(0, 0, 3, 3);

                grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, grid.Size));
                grid.FirstDisplayedScrollingColumnIndex = 1;
                grid.FirstDisplayedScrollingRowIndex = 1;
                grid.DrawToBitmap(bitmap, new Rectangle(Point.Empty, grid.Size));

                var first = grid.GetCellDisplayRectangle(1, 1, true);
                var last = grid.GetCellDisplayRectangle(2, 2, true);
                int line = grid.GridColor.ToArgb();
                Equal(false, bitmap.GetPixel(first.Left, first.Top + 8).ToArgb() == line);
                Equal(false, bitmap.GetPixel(first.Left + 8, first.Top).ToArgb() == line);
                Equal(false, bitmap.GetPixel(first.Right - 1, first.Top + 8).ToArgb() == line);
                Equal(false, bitmap.GetPixel(first.Left + 8, first.Bottom - 1).ToArgb() == line);
                Equal(line, bitmap.GetPixel(last.Right - 1, last.Top + 8).ToArgb());
                Equal(line, bitmap.GetPixel(last.Left + 8, last.Bottom - 1).ToArgb());
            }
        }

        private static void MergeGroupedRows(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                grid.Columns.Add("A", "A");
                grid.Columns.Add("B", "B");
                grid.Rows.Add("anchor", "covered");
                grid.Rows.Add("lower", "value");
                grid.Rows.Add("next", "record");
                grid.SetRowGroups(2, 1);
                Equal(0, grid.GetLogicalRowIndex(1));
                Equal(1, grid.GetLogicalRowIndex(2));

                grid.MergeCells(0, 0, 2, 2);
                Equal("covered", grid[1, 0].Value);
                Equal(true, grid.Unmerge(1, 1));
                RejectMerge(() => grid.MergeCells(0, 1, 1, 2));
                RejectMerge(() => grid.MergeRowHeaders(1, 2));

                grid.MergeCells(0, 0, 2, 2, clearCoveredValues: true);
                grid.MergeRowHeaders(0, 2);
                grid.MergeColumnHeaders(0, 2);
                Equal("anchor", grid[0, 0].Value);
                Equal(null, grid[1, 1].Value);
                Equal("record", grid[1, 2].Value);
            }
        }

        private static void ExpandDataRows(SpreadGrid _)
        {
            using (var table = new System.Data.DataTable())
            using (var grid = new SpreadGrid())
            {
                table.Columns.Add("Name");
                table.Columns.Add("Detail");
                table.Rows.Add("first", "detail");
                table.Rows.Add("second", "next detail");
                grid.Columns.Add("A", "A");
                grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
                grid.ColumnHeadersHeight = 32;
                grid.BindExpandedRows(table.DefaultView, new[,] { { "Name" }, { "Detail" } });

                Equal(64, grid.ColumnHeadersHeight);
                Equal(DataGridViewColumnHeadersHeightSizeMode.DisableResizing, grid.ColumnHeadersHeightSizeMode);
                Equal(4, grid.Rows.Count);
                Equal("detail", grid[0, 1].Value);
                Equal("second", grid[0, 2].Value);
                Equal(1, grid.GetLogicalRowIndex(3));
                RejectMerge(() => grid.MergeCells(0, 1, 1, 2));
                grid.MergeCells(0, 0, 1, 2, clearCoveredValues: true);
                Equal("first", table.Rows[0]["Name"]);
                Equal(DBNull.Value, table.Rows[0]["Detail"]);
                table.Rows.Add("third", "last detail");
                Equal(6, grid.Rows.Count);
                grid.UnbindExpandedRows();
                Equal(0, grid.Rows.Count);
                Equal(32, grid.ColumnHeadersHeight);
                Equal(DataGridViewColumnHeadersHeightSizeMode.EnableResizing, grid.ColumnHeadersHeightSizeMode);
            }
        }

        private static void SortExpandedRecords(SpreadGrid _)
        {
            using (var table = new System.Data.DataTable())
            using (var grid = new ExpandedSortTestGrid())
            {
                table.Columns.Add("Name");
                table.Columns.Add("Unit Count", typeof(int));
                table.Rows.Add("Zulu", 2);
                table.Rows.Add("Alpha", 10);
                grid.Columns.Add("A", "A");
                grid.Columns.Add("Blank", "Blank");
                grid.BindExpandedRows(table.DefaultView, new[,] { { "Name", null }, { "Unit Count", null } });

                int upper = grid.ColumnHeadersHeight / 2 - 1;
                int lower = grid.ColumnHeadersHeight / 2;
                grid.DoubleClickHeader(0, upper);
                Equal("Alpha", grid[0, 0].Value);
                Equal(10, grid[0, 1].Value);
                grid.DoubleClickHeader(0, lower);
                Equal("Zulu", grid[0, 0].Value);
                Equal(2, grid[0, 1].Value);
                grid.DoubleClickHeader(0, lower);
                Equal("Alpha", grid[0, 0].Value);
                Equal(10, grid[0, 1].Value);
                Equal("Zulu", grid[0, 2].Value);
                Equal(2, grid[0, 3].Value);
                grid.DoubleClickHeader(1, lower);
                Equal("Alpha", grid[0, 0].Value);
            }
        }

        private static void MarkHeadersFromCorner(SpreadGrid _)
        {
            using (var grid = new ExpandedSortTestGrid { Size = new Size(320, 160), AllowUserToAddRows = false })
            using (var bitmap = new Bitmap(grid.Width, grid.Height))
            {
                grid.Columns.Add("A", "A");
                grid.Columns.Add("B", "B");
                grid.Rows.Add(2);
                grid.EnableHeadersVisualStyles = false;
                grid.RowHeadersDefaultCellStyle.BackColor = Color.White;
                grid.ColumnHeadersDefaultCellStyle.BackColor = Color.LightGray;
                grid.CreateControl();
                grid.CurrentCell = grid[0, 0];
                var row = grid.GetCellDisplayRectangle(-1, 1, false);
                var column = grid.GetCellDisplayRectangle(1, -1, false);
                var bounds = new Rectangle(Point.Empty, grid.Size);
                bool highContrast = SystemInformation.HighContrast;
                int inset = highContrast ? 2 : 8;
                var rowSample = new Point(row.Right - inset, row.Top + 8);
                var columnSample = new Point(column.Left + 8, column.Bottom - inset);
                grid.DrawToBitmap(bitmap, bounds);
                int rowNormal = bitmap.GetPixel(rowSample.X, rowSample.Y).ToArgb();
                int columnNormal = bitmap.GetPixel(columnSample.X, columnSample.Y).ToArgb();

                grid.ClickCorner();
                grid.DrawToBitmap(bitmap, bounds);
                int rowSelected = bitmap.GetPixel(rowSample.X, rowSample.Y).ToArgb();
                int columnSelected = bitmap.GetPixel(columnSample.X, columnSample.Y).ToArgb();
                if (highContrast)
                {
                    Equal(SystemColors.Highlight.ToArgb(), rowSelected);
                    Equal(SystemColors.Highlight.ToArgb(), columnSelected);
                }
                else
                {
                    Equal(false, rowNormal == rowSelected);
                    Equal(false, columnNormal == columnSelected);
                    Equal(rowSelected, columnSelected);
                }

                grid.ClearSelection();
                grid.DrawToBitmap(bitmap, bounds);
                Equal(rowNormal, bitmap.GetPixel(rowSample.X, rowSample.Y).ToArgb());
                Equal(columnNormal, bitmap.GetPixel(columnSample.X, columnSample.Y).ToArgb());
            }
        }

        private sealed class ExpandedSortTestGrid : SpreadGrid
        {
            internal void DoubleClickHeader(int column, int y)
            {
                var mouse = new MouseEventArgs(MouseButtons.Left, 2, 5, y, 0);
                OnColumnHeaderMouseDoubleClick(new DataGridViewCellMouseEventArgs(column, -1, 5, y, mouse));
            }

            internal void ClickCorner()
            {
                var bounds = GetCellDisplayRectangle(-1, -1, true);
                int x = bounds.Left + bounds.Width / 2;
                int y = bounds.Top + bounds.Height / 2;
                Equal(DataGridViewHitTestType.TopLeftHeader, HitTest(x, y).Type);
                var position = new IntPtr((y << 16) | (x & 0xFFFF));
                var down = Message.Create(Handle, 0x0201, new IntPtr(1), position);
                var up = Message.Create(Handle, 0x0202, IntPtr.Zero, position);
                WndProc(ref down);
                WndProc(ref up);
            }
        }

        private static void RejectMerge(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                return;
            }
            throw new InvalidOperationException("Expected the merge to be rejected.");
        }

        private static void DefaultHeaderSelection(SpreadGrid grid)
        {
            Equal(true, grid.SelectRowsAndColumnsByHeader);
            Equal(DataGridViewSelectionMode.CellSelect, grid.SelectionMode);
        }

        private static void FreezeAndUnfreezePanes(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                grid.Columns.Add("A", "A");
                grid.Columns.Add("B", "B");
                grid.Columns.Add("C", "C");
                grid.Rows.Add(3);
                grid.Columns[2].DisplayIndex = 0;
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                grid.FreezePanes(grid.Rows[1].Cells[0]);

                Equal(true, grid.Rows[0].Frozen);
                Equal(false, grid.Rows[1].Frozen);
                Equal(true, grid.Columns[2].Frozen);
                Equal(false, grid.Columns[0].Frozen);
                Equal(DataGridViewAutoSizeColumnMode.None, grid.Columns[2].AutoSizeMode);

                grid.UnfreezePanes();
                Equal(false, grid.Rows[0].Frozen);
                Equal(false, grid.Columns[2].Frozen);
                Equal(DataGridViewAutoSizeColumnMode.NotSet, grid.Columns[2].AutoSizeMode);
            }
        }

        private static void SplitPanesShareData(SpreadGrid _)
        {
            var grids = new List<SpreadGrid>();
            using (var table = GridTestData.Create())
            using (var panes = new SpreadPaneView(() =>
            {
                var grid = new SpreadGrid { BindingContext = new BindingContext(), DataSource = table };
                grids.Add(grid);
                return grid;
            }))
            {
                panes.Size = new Size(600, 400);
                panes.CreateControl();
                Equal(1, grids.Count);
                panes.SetSplit(true, true);
                Equal(4, grids.Count);
                Equal(grids[0], panes.PrimaryGrid);

                table.Rows[0][GridTestData.NameColumn] = "更新";
                foreach (var grid in grids)
                    Equal("更新", grid.Rows[0].Cells[GridTestData.NameColumn].Value);

                panes.SetSplit(false, false);
                panes.SetSplit(true, true);
                Equal(4, grids.Count);
            }
        }

        private static void SwitchHeaderNotation(SpreadGrid _)
        {
            using (var grid = new RecordingHeaderGrid { Size = new Size(1080, 170), AllowUserToAddRows = false })
            using (var bitmap = new Bitmap(grid.Width, grid.Height))
            {
                for (int i = 0; i < 27; i++)
                    grid.AddTypedColumn("Column" + i, "見出し" + (i + 1)).Width = 34;
                grid.Rows.Add(2);
                grid.Columns[26].HeaderText = "元の列";
                grid.Rows[1].HeaderCell.Value = "元の行";
                grid.CreateControl();

                var bounds = new Rectangle(Point.Empty, grid.Size);
                grid.HeaderNotation = SpreadHeaderNotation.Excel;
                grid.DrawToBitmap(bitmap, bounds);
                Equal("Z", grid.Labels[new Point(25, -1)]);
                Equal("AA", grid.Labels[new Point(26, -1)]);
                Equal("2", grid.Labels[new Point(-1, 1)]);

                grid.HeaderNotation = SpreadHeaderNotation.Numeric;
                grid.DrawToBitmap(bitmap, bounds);
                Equal("27", grid.Labels[new Point(26, -1)]);
                Equal("2", grid.Labels[new Point(-1, 1)]);
                grid.Columns[26].DisplayIndex = 0;
                grid.DrawToBitmap(bitmap, bounds);
                Equal("1", grid.Labels[new Point(26, -1)]);

                grid.HeaderNotation = SpreadHeaderNotation.Custom;
                grid.Labels.Clear();
                grid.DrawToBitmap(bitmap, bounds);
                Equal(0, grid.Labels.Count);
                Equal("元の列", grid.Columns[26].HeaderText);
                Equal("元の行", grid.Rows[1].HeaderCell.Value);
            }
        }

        private sealed class RecordingHeaderGrid : SpreadGrid
        {
            internal Dictionary<Point, string> Labels { get; } = new Dictionary<Point, string>();

            protected override void PaintHeaderLabel(DataGridViewCellPaintingEventArgs e, string label)
            {
                base.PaintHeaderLabel(e, label);
                Labels[new Point(e.ColumnIndex, e.RowIndex)] = label;
            }
        }

        private static void ToggleCellWrapping(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                grid.AddTypedColumn("Text", "文字").Width = 100;
                grid.Rows.Add(GridTestData.LongCellText);
                grid.CreateControl();
                var row = grid.Rows[0];
                var cell = row.Cells[0];
                int singleLineHeight = row.Height;
                Equal(false, grid.WrapCellText);

                grid.WrapCellText = true;
                Equal(DataGridViewTriState.True, cell.InheritedStyle.WrapMode);
                Equal(DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders, grid.AutoSizeRowsMode);
                Equal(true, row.Height > singleLineHeight);
                Equal(GridTestData.LongCellText, cell.Value);

                grid.WrapCellText = false;
                Equal(DataGridViewTriState.False, cell.InheritedStyle.WrapMode);
                Equal(DataGridViewAutoSizeRowsMode.None, grid.AutoSizeRowsMode);
                Equal(singleLineHeight, row.Height);

                grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
                grid.WrapCellText = true;
                grid.WrapCellText = false;
                Equal(DataGridViewAutoSizeRowsMode.AllCells, grid.AutoSizeRowsMode);
            }
        }

        private static void PaintSelectionOverlay(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { Size = new Size(800, 240) })
            using (var bitmap = new Bitmap(grid.Width, grid.Height))
            {
                GridTestData.PopulateTypedColumns(grid);
                grid.CreateControl();
                grid.DefaultCellStyle.SelectionBackColor = Color.White;
                grid.ClearSelection();
                grid.Rows[1].Cells[0].Selected = true;
                var cell = grid.GetCellDisplayRectangle(0, 1, false);
                var outside = grid.GetCellDisplayRectangle(3, 0, false);
                var bounds = new Rectangle(Point.Empty, grid.Size);

                grid.DrawToBitmap(bitmap, bounds);
                int normal = bitmap.GetPixel(cell.Right - 8, cell.Bottom - 5).ToArgb();
                int unchanged = bitmap.GetPixel(outside.Left + 5, outside.Bottom - 5).ToArgb();

                foreach (var mode in new[] { DataGridViewSelectionMode.RowHeaderSelect, DataGridViewSelectionMode.ColumnHeaderSelect })
                {
                    grid.SetSelectionMode(mode);
                    grid.ClearSelection();
                    if (mode == DataGridViewSelectionMode.RowHeaderSelect)
                        grid.Rows[1].Selected = true;
                    else
                        grid.Columns[0].Selected = true;

                    grid.DrawToBitmap(bitmap, bounds);
                    Equal(SystemInformation.HighContrast, bitmap.GetPixel(cell.Right - 8, cell.Bottom - 5).ToArgb() == normal);
                    Equal(unchanged, bitmap.GetPixel(outside.Left + 5, outside.Bottom - 5).ToArgb());
                }
            }
        }

        private static void SortOnHeaderDoubleClick(SpreadGrid _)
        {
            using (var grid = new HeaderTestGrid { AllowUserToAddRows = false })
            {
                var column = grid.AddTypedColumn("Number", "金額", SpreadCellType.Number);
                var locked = grid.AddTypedColumn("Label", "ラベル");
                locked.SortMode = DataGridViewColumnSortMode.NotSortable;
                grid.Rows.Add(20m, "B");
                grid.Rows.Add(10m, "C");
                grid.Rows.Add(30m, "A");

                grid.ClickHeader(column, MouseButtons.Left, 1);
                Equal(20m, grid.Rows[0].Cells[0].Value);
                Equal(SortOrder.None, grid.SortOrder);
                grid.ClickHeader(column, MouseButtons.Left, 2);
                Equal(10m, grid.Rows[0].Cells[0].Value);
                Equal(SortOrder.Ascending, column.HeaderCell.SortGlyphDirection);

                grid.SetSelectionMode(DataGridViewSelectionMode.ColumnHeaderSelect);
                grid.ClickHeader(column, MouseButtons.Left, 1);
                Equal(true, column.Selected);
                Equal(10m, grid.Rows[0].Cells[0].Value);
                grid.ClickHeader(locked, MouseButtons.Left, 2);
                grid.ClickHeader(column, MouseButtons.Right, 2);
                Equal(10m, grid.Rows[0].Cells[0].Value);
                grid.ClickHeader(column, MouseButtons.Left, 2);
                Equal(30m, grid.Rows[0].Cells[0].Value);
                Equal(SortOrder.Descending, column.HeaderCell.SortGlyphDirection);
            }
        }

        private sealed class HeaderTestGrid : SpreadGrid
        {
            internal void ClickHeader(DataGridViewColumn column, MouseButtons button, int clicks)
            {
                CreateControl();
                ClickHeaderCell(column.Index, -1, button, clicks);
            }

            internal void ClickRowHeader(int rowIndex)
            {
                CreateControl();
                ClickHeaderCell(-1, rowIndex, MouseButtons.Left, 1);
            }

            private void ClickHeaderCell(int columnIndex, int rowIndex, MouseButtons button, int clicks)
            {
                var bounds = GetCellDisplayRectangle(columnIndex, rowIndex, false);
                int x = bounds.Left + bounds.Width / 2;
                int y = bounds.Top + bounds.Height / 2;
                var args = new MouseEventArgs(button, clicks, x, y, 0);
                OnMouseDown(args);
                if (clicks == 2 && columnIndex >= 0)
                    OnColumnHeaderMouseDoubleClick(new DataGridViewCellMouseEventArgs(columnIndex, -1,
                        x - bounds.Left, y - bounds.Top, args));
                OnMouseUp(args);
            }
        }

        private static void SelectBothHeaders(SpreadGrid _)
        {
            using (var grid = new HeaderTestGrid { SelectRowsAndColumnsByHeader = true, AllowUserToAddRows = false })
            {
                grid.AddTypedColumn("A", "A");
                var second = grid.AddTypedColumn("B", "B");
                grid.Rows.Add("a1", "b1");
                grid.Rows.Add("a2", "b2");

                grid.ClickRowHeader(0);
                Equal(1, grid.SelectedRows.Count);
                Equal(true, grid.Rows[0].Selected);
                Equal(2, grid.SelectedCells.Count);

                grid.ClickHeader(second, MouseButtons.Left, 1);
                Equal(1, grid.SelectedColumns.Count);
                Equal(true, second.Selected);
                Equal(0, grid.SelectedRows.Count);
                Equal(true, grid.Rows[1].Cells[1].Selected);
                Equal(false, grid.Rows[0].Cells[0].Selected);
                Equal(SortOrder.None, grid.SortOrder);

                grid.ClickRowHeader(1);
                Equal(1, grid.SelectedRows.Count);
                Equal(true, grid.Rows[1].Selected);
                Equal(0, grid.SelectedColumns.Count);
                Equal(true, grid.Rows[1].Cells[0].Selected);
                Equal(true, grid.SelectRowsAndColumnsByHeader);
            }
        }

        private static void EditDateTimeWithMilliseconds(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                const string format = "dd.MM.yyyy 'at' HH:mm:ss.fff";
                var column = grid.AddTypedColumn("Date", "Date", SpreadCellType.Date, format);
                column.DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
                grid.Rows.Add(1);
                var cell = grid.Rows[0].Cells[0];
                grid.CurrentCell = cell;
                grid.CreateControl();
                Equal(true, grid.BeginEdit(true));
                ((DataGridViewTextBoxEditingControl)grid.EditingControl).Text = "15.04.2026 at 23:59:58.007";
                Equal(true, grid.EndEdit());

                var expected = new DateTime(2026, 4, 15, 23, 59, 58, 7);
                Equal(expected, cell.Value);
                Equal("15.04.2026 at 23:59:58.007", cell.FormattedValue);
                column.DefaultCellStyle.Format = "yyyy-MM-dd";
                Equal("2026-04-15", cell.FormattedValue);
                Equal(expected, cell.Value);
                column.DefaultCellStyle.Format = SpreadDateColumn.DateTimeWithMillisecondsFormat;
                Equal("2026/04/15 23:59:58.007", cell.FormattedValue);
            }
        }

        private static void TypedColumns(SpreadGrid _)
        {
            using (var grid = new SpreadGrid())
            {
                GridTestData.PopulateTypedColumns(grid);
                Equal(typeof(string), grid.Columns["Text"].ValueType);
                Equal(typeof(DataGridViewButtonCell), grid.Rows[0].Cells["Button"].GetType());
                Equal(typeof(DataGridViewCheckBoxCell), grid.Rows[0].Cells["CheckBox"].GetType());
                Equal(typeof(DataGridViewComboBoxCell), grid.Rows[0].Cells["ComboBox"].GetType());
                Equal(typeof(DateTime), grid.Rows[0].Cells["Date"].ValueType);
                Equal(typeof(decimal), grid.Rows[0].Cells["Number"].ValueType);
                Equal("確認", grid.Rows[0].Cells["Button"].FormattedValue);
                Equal("00123", grid.Rows[2].Cells["Text"].Value);
                Equal(2, ((DataGridViewComboBoxColumn)grid.Columns["ComboBox"]).Items.Count);
            }
        }

        private static void TypedValuesAndFormats(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { AllowUserToAddRows = false })
            {
                var date = grid.AddTypedColumn("Date", "Date", SpreadCellType.Date, "yyyy-MM-dd");
                var number = grid.AddTypedColumn("Number", "Number", SpreadCellType.Number, "N2");
                date.DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
                number.DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
                grid.Rows.Add(1);
                grid.CurrentCell = grid.Rows[0].Cells["Date"];

                Equal(2, grid.PasteText("2026-04-15\t1234.5"));
                var dateCell = grid.Rows[0].Cells["Date"];
                var numberCell = grid.Rows[0].Cells["Number"];
                Equal("2026-04-15", dateCell.FormattedValue);
                Equal("1,234.50", numberCell.FormattedValue);
                date.DefaultCellStyle.Format = "dd.MM.yyyy";
                number.DefaultCellStyle.Format = "0.000";
                Equal("15.04.2026", dateCell.FormattedValue);
                Equal("1234.500", numberCell.FormattedValue);
                Equal(new DateTime(2026, 4, 15), dateCell.Value);
                Equal(1234.5m, numberCell.Value);
            }
        }

        private static void SheetSetting(SpreadGrid grid)
        {
            using (var other = new SpreadGrid())
            {
                Equal(false, grid.IncludeHiddenColumnsInClipboard);
                grid.IncludeHiddenColumnsInClipboard = true;
                Equal(false, other.IncludeHiddenColumnsInClipboard);
            }
        }

        private static void CopyHiddenColumns(SpreadGrid grid)
        {
            grid.ClearSelection();
            grid.Rows[0].Cells[GridTestData.NameColumn].Selected = true;
            grid.Rows[0].Cells[GridTestData.QuantityColumn].Selected = true;
            Equal("りんご\t10", grid.GetClipboardContent().GetData(DataFormats.UnicodeText));

            grid.IncludeHiddenColumnsInClipboard = true;
            Equal("りんご\tA-001\t10", grid.GetClipboardContent().GetData(DataFormats.UnicodeText));
        }

        private static void PasteTypedColumns(SpreadGrid _)
        {
            using (var grid = new SpreadGrid())
            {
                GridTestData.PopulateTypedColumns(grid);
                grid.Columns["Date"].DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
                grid.Columns["Number"].DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
                Equal(10, grid.PasteText(GridTestData.TypedColumnsTsv));
                var firstRow = grid.Rows[0];
                Equal("貼り付け\t品", firstRow.Cells["Text"].Value);
                Equal(true, firstRow.Cells["Button"].ReadOnly);
                Equal("確認", firstRow.Cells["Button"].Value);
                Equal(false, firstRow.Cells["CheckBox"].Value);
                Equal("優先", firstRow.Cells["ComboBox"].Value);
                Equal(new DateTime(2026, 5, 1, 9, 8, 7, 6), firstRow.Cells["Date"].Value);
                Equal("2026/05/01 09:08:07.006", firstRow.Cells["Date"].FormattedValue);
                Equal(-2500m, firstRow.Cells["Number"].Value);
                Equal(true, grid.Rows[1].Cells["CheckBox"].Value);
                Equal(new DateTime(2028, 2, 29), grid.Rows[1].Cells["Date"].Value);
                Equal(0m, grid.Rows[1].Cells["Number"].Value);
                Equal("00123", grid.Rows[2].Cells["Text"].Value);
            }
        }

        private static void CopyFullRow(SpreadGrid grid)
        {
            grid.Columns[GridTestData.HiddenColumn].DisplayIndex = grid.Columns.Count - 1;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.ClearSelection();
            grid.Rows[0].Selected = true;

            Equal("りんご\t10\t確定", grid.GetClipboardContent().GetData(DataFormats.UnicodeText));
            grid.IncludeHiddenColumnsInClipboard = true;
            Equal("りんご\t10\t確定\tA-001", grid.GetClipboardContent().GetData(DataFormats.UnicodeText));
        }

        private static void RoundTripQuotedValues(SpreadGrid grid)
        {
            grid.IncludeHiddenColumnsInClipboard = true;
            const string text = "りんご\t\"赤\"\r\n箱入り";
            grid.Rows[0].Cells[GridTestData.NameColumn].Value = text;
            grid.ClearSelection();
            grid.Rows[0].Cells[GridTestData.NameColumn].Selected = true;
            grid.Rows[0].Cells[GridTestData.QuantityColumn].Selected = true;
            var tsv = (string)grid.GetClipboardContent().GetData(DataFormats.UnicodeText);

            grid.CurrentCell = grid.Rows[1].Cells[GridTestData.NameColumn];
            Equal(3, grid.PasteText(tsv));
            Equal(text, grid.Rows[1].Cells[GridTestData.NameColumn].Value);
            Equal("A-001", grid.Rows[1].Cells[GridTestData.HiddenColumn].Value);
            Equal(10, grid.Rows[1].Cells[GridTestData.QuantityColumn].Value);
        }

        private static void SkipHiddenAndNewRows(SpreadGrid grid)
        {
            grid.AllowUserToAddRows = true;
            Equal(3, grid.NewRowIndex);
            grid.Rows[1].Visible = false;
            Equal(2, grid.PasteText("先頭行\r\n最終行\r\n範囲外"));
            Equal("先頭行", grid.Rows[0].Cells[GridTestData.NameColumn].Value);
            Equal("みかん", grid.Rows[1].Cells[GridTestData.NameColumn].Value);
            Equal("最終行", grid.Rows[2].Cells[GridTestData.NameColumn].Value);
            Equal(4, grid.Rows.Count);
        }

        private static void ReadOnlyGrid(SpreadGrid grid)
        {
            grid.ReadOnly = true;
            Equal(0, grid.PasteText("変更されない"));
            Equal("りんご", grid.Rows[0].Cells[GridTestData.NameColumn].Value);
        }

        private static void SelectCells(SpreadGrid grid)
        {
            Equal(true, grid.MultiSelect);
            Equal(DataGridViewSelectionMode.CellSelect, grid.SelectionMode);
            grid.ClearSelection();
            for (int row = 0; row < 2; row++)
            {
                grid.Rows[row].Cells[GridTestData.NameColumn].Selected = true;
                grid.Rows[row].Cells[GridTestData.QuantityColumn].Selected = true;
            }
            Equal(4, grid.SelectedCells.Count);
            grid.Rows[2].Cells[GridTestData.LockedColumn].Selected = true;
            Equal(5, grid.SelectedCells.Count);
            Equal(false, grid.Rows[2].Cells[GridTestData.NameColumn].Selected);
        }

        private static void SelectRowsAndColumns(SpreadGrid grid)
        {
            grid.SetSelectionMode(DataGridViewSelectionMode.RowHeaderSelect);
            grid.ClearSelection();
            grid.Rows[0].Selected = true;
            grid.Rows[2].Selected = true;
            Equal(2, grid.SelectedRows.Count);
            Equal(true, grid.Rows[2].Cells[GridTestData.QuantityColumn].Selected);

            var column = grid.Columns[GridTestData.NameColumn];
            column.SortMode = DataGridViewColumnSortMode.Automatic;
            grid.SetSelectionMode(DataGridViewSelectionMode.ColumnHeaderSelect);
            grid.ClearSelection();
            column.Selected = true;
            grid.Columns[GridTestData.LockedColumn].Selected = true;
            Equal(2, grid.SelectedColumns.Count);
            Equal(true, grid.Rows[1].Cells[GridTestData.NameColumn].Selected);
            Equal(DataGridViewColumnSortMode.Programmatic, column.SortMode);
            var added = grid.AddTypedColumn("Extra", "追加列");
            Equal(DataGridViewColumnSortMode.Programmatic, added.SortMode);
        }

        private static void SwitchSampleRange(SpreadGrid _)
        {
            using (var grid = new SpreadGrid())
            {
                GridTestData.PopulateTypedColumns(grid);
                GridTestData.SelectSampleRange(grid, trailing: false);
                Equal(4, grid.SelectedCells.Count);
                Equal(new Point(0, 0), grid.CurrentCellAddress);

                grid.SetSelectionMode(DataGridViewSelectionMode.RowHeaderSelect);
                GridTestData.SelectSampleRange(grid, trailing: true);
                Equal(2, grid.SelectedRows.Count);
                Equal(false, grid.Rows[0].Selected);
                Equal(true, grid.Rows[2].Selected);

                grid.SetSelectionMode(DataGridViewSelectionMode.ColumnHeaderSelect);
                GridTestData.SelectSampleRange(grid, trailing: false);
                Equal(true, grid.Columns[0].Selected);
                GridTestData.SelectSampleRange(grid, trailing: true);
                Equal(2, grid.SelectedColumns.Count);
                Equal(false, grid.Columns[0].Selected);
                Equal(true, grid.Columns[5].Selected);
                Equal(new Point(4, 1), grid.CurrentCellAddress);
            }
        }

        private static void MoveHeaderMarkers(SpreadGrid _)
        {
            using (var grid = new SpreadGrid { Size = new Size(800, 240) })
            using (var bitmap = new Bitmap(grid.Width, grid.Height))
            {
                GridTestData.PopulateTypedColumns(grid);
                grid.CreateControl();
                var bounds = new Rectangle(Point.Empty, grid.Size);
                int markerColor = (SystemInformation.HighContrast ? SystemColors.Highlight : Color.SeaGreen).ToArgb();
                var firstColumn = grid.GetCellDisplayRectangle(0, -1, false);
                var firstRow = grid.GetCellDisplayRectangle(-1, 0, false);
                grid.DrawToBitmap(bitmap, bounds);
                Equal(markerColor, bitmap.GetPixel(firstColumn.Left + 8, firstColumn.Bottom - 2).ToArgb());
                Equal(markerColor, bitmap.GetPixel(firstRow.Right - 2, firstRow.Top + 8).ToArgb());

                grid.CurrentCell = grid.Rows[1].Cells[2];
                var nextColumn = grid.GetCellDisplayRectangle(2, -1, false);
                var nextRow = grid.GetCellDisplayRectangle(-1, 1, false);
                grid.DrawToBitmap(bitmap, bounds);
                Equal(false, bitmap.GetPixel(firstColumn.Left + 8, firstColumn.Bottom - 2).ToArgb() == markerColor);
                Equal(false, bitmap.GetPixel(firstRow.Right - 2, firstRow.Top + 8).ToArgb() == markerColor);
                Equal(markerColor, bitmap.GetPixel(nextColumn.Left + 8, nextColumn.Bottom - 2).ToArgb());
                Equal(markerColor, bitmap.GetPixel(nextRow.Right - 2, nextRow.Top + 8).ToArgb());
            }
        }

        private static void PasteWithoutHiddenColumns(SpreadGrid grid)
        {
            Equal(2, grid.PasteText("新しい品名\t42\t変更不可"));
            Equal("新しい品名", grid.Rows[0].Cells[GridTestData.NameColumn].Value);
            Equal("A-001", grid.Rows[0].Cells[GridTestData.HiddenColumn].Value);
            Equal(42, grid.Rows[0].Cells[GridTestData.QuantityColumn].Value);
            Equal("確定", grid.Rows[0].Cells[GridTestData.LockedColumn].Value);
        }

        private static void PasteWithHiddenColumns(SpreadGrid grid)
        {
            grid.IncludeHiddenColumnsInClipboard = true;
            Equal(6, grid.PasteText(GridTestData.SampleTsv));
            Equal("テスト\t品", grid.Rows[0].Cells[GridTestData.NameColumn].Value);
            Equal("入力001", grid.Rows[0].Cells[GridTestData.HiddenColumn].Value);
            Equal(12, grid.Rows[0].Cells[GridTestData.QuantityColumn].Value);
            Equal("確定", grid.Rows[0].Cells[GridTestData.LockedColumn].Value);
            Equal("入力002", grid.Rows[1].Cells[GridTestData.HiddenColumn].Value);
            Equal(34, grid.Rows[1].Cells[GridTestData.QuantityColumn].Value);
        }

        private static void RejectInvalidNumber(SpreadGrid grid)
        {
            try
            {
                grid.PasteText("変更されない\t数値ではない");
            }
            catch (FormatException)
            {
                Equal("りんご", grid.Rows[0].Cells[GridTestData.NameColumn].Value);
                Equal(10, grid.Rows[0].Cells[GridTestData.QuantityColumn].Value);
                return;
            }

            throw new InvalidOperationException("不正な数値が拒否されませんでした。");
        }

        private static void RunCase(List<TestResult> results, string name, Action<SpreadGrid> test)
        {
            try
            {
                using (var data = GridTestData.Create())
                using (var grid = new SpreadGrid { BindingContext = new BindingContext() })
                {
                    GridTestData.Bind(grid, data);
                    test(grid);
                }
                results.Add(new TestResult(name, null));
            }
            catch (Exception ex)
            {
                results.Add(new TestResult(name, ex));
            }
        }

        private static void Equal(object expected, object actual)
        {
            if (!Equals(expected, actual))
                throw new InvalidOperationException($"期待値: {expected} / 実際: {actual}");
        }

        internal sealed class TestResult
        {
            internal TestResult(string name, Exception error)
            {
                Name = name;
                Error = error;
            }

            private string Name { get; }
            private Exception Error { get; }
            internal bool Passed => Error == null;

            public override string ToString() => Passed ? $"PASS: {Name}" : $"FAIL: {Name} ? {Error.GetType().Name}: {Error.Message}";
        }
    }
}
