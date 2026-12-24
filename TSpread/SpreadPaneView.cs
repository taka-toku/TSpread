using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using System.Drawing;

namespace TSpread
{
    /// <summary>Hosts up to four independently scrollable views of a sheet.</summary>
    [ToolboxItem(false)]
    public sealed class SpreadPaneView : UserControl
    {
        private readonly Func<SpreadGrid> createGrid;
        private readonly SplitContainer rows = CreateSplitter(Orientation.Horizontal);
        private readonly SplitContainer top = CreateSplitter(Orientation.Vertical);
        private readonly SplitContainer bottom = CreateSplitter(Orientation.Vertical);
        private SpreadGrid topRight;
        private SpreadGrid bottomLeft;
        private SpreadGrid bottomRight;
        private bool movingDivider;
        private readonly Panel horizontalTrack = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly Panel verticalTrack = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly HScrollBar leftBar = new HScrollBar();
        private readonly HScrollBar rightBar = new HScrollBar();
        private readonly VScrollBar upperBar = new VScrollBar();
        private readonly VScrollBar lowerBar = new VScrollBar();
        private bool syncingScroll;
        private SpreadGrid activePane;
        private Point activeCellMarker = new Point(-1, -1);
        private SpreadGrid wheelPane;
        private int wheelRemainder;

        private bool ScrollPaneByWheel(SpreadGrid grid, MouseEventArgs e)
        {
            const int deltaPerNotch = 120;

            if (wheelPane != grid)
            {
                wheelPane = grid;
                wheelRemainder = 0;
            }

            wheelRemainder += e.Delta;
            int notches = wheelRemainder / deltaPerNotch;
            wheelRemainder %= deltaPerNotch;

            int row = grid.FirstDisplayedScrollingRowIndex;
            int lines = SystemInformation.MouseWheelScrollLines;
            if (notches == 0 || row < 0 || lines == 0)
                return true;

            if (lines < 0)
                lines = Math.Max(1, grid.DisplayedRowCount(false));

            int steps = Math.Abs(notches) * lines;
            int targetRow = row;

            for (int i = 0; i < steps; i++)
            {
                int next = notches > 0
                    ? grid.Rows.GetPreviousRow(targetRow,
                        DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen)
                    : grid.Rows.GetNextRow(targetRow,
                        DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen);

                if (next < 0)
                    break;

                targetRow = next;
            }

            if (targetRow != row)
            {
                bool lower = grid == bottomLeft || grid == bottomRight;
                ScrollGroup(true, lower, targetRow);
            }

            return true;
        }
        private bool HasRightPane => !top.Panel2Collapsed;
        private bool HasLowerPane => !rows.Panel2Collapsed;

        private void InitializeScrollBars()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, SystemInformation.VerticalScrollBarWidth));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, SystemInformation.HorizontalScrollBarHeight));

            rows.Margin = Padding.Empty;
            horizontalTrack.Controls.Add(leftBar);
            horizontalTrack.Controls.Add(rightBar);
            verticalTrack.Controls.Add(upperBar);
            verticalTrack.Controls.Add(lowerBar);

            layout.Controls.Add(rows, 0, 0);
            layout.Controls.Add(horizontalTrack, 0, 1);
            layout.Controls.Add(verticalTrack, 1, 0);
            Controls.Add(layout);

            horizontalTrack.Resize += (sender, args) => RefreshOuterScrollBars();
            verticalTrack.Resize += (sender, args) => RefreshOuterScrollBars();
            rows.SplitterMoved += (sender, args) => RefreshOuterScrollBars();
            top.SplitterMoved += (sender, args) => RefreshOuterScrollBars();

            leftBar.ValueChanged += (sender, args) => ScrollGroup(false, false, leftBar.Value);
            rightBar.ValueChanged += (sender, args) => ScrollGroup(false, true, rightBar.Value);
            upperBar.ValueChanged += (sender, args) => ScrollGroup(true, false, upperBar.Value);
            lowerBar.ValueChanged += (sender, args) => ScrollGroup(true, true, lowerBar.Value);

            RefreshOuterScrollBars();
        }


        /// <param name="createGrid">Creates a new, unparented grid for each pane. Bind each grid to the same data to share edits.</param>
        public SpreadPaneView(Func<SpreadGrid> createGrid)
        {
            this.createGrid = createGrid ?? throw new ArgumentNullException(nameof(createGrid));
            rows.Panel1.Controls.Add(top);
            rows.Panel2.Controls.Add(bottom);
            //Controls.Add(rows);
            PrimaryGrid = AddGrid(top.Panel1);
            top.SplitterMoved += (sender, args) => AlignColumnDivider(top, bottom);
            bottom.SplitterMoved += (sender, args) => AlignColumnDivider(bottom, top);
            InitializeScrollBars();
            UpdatePaneMarkers();
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SpreadGrid PrimaryGrid { get; }

        /// <summary>Shows or hides the lower and right panes. Hidden panes retain their scroll positions.</summary>
        public void SetSplit(bool splitRows, bool splitColumns)
        {
            bool openRows = rows.Panel2Collapsed && splitRows;
            bool openColumns = top.Panel2Collapsed && splitColumns;
            if (splitColumns && topRight == null)
                topRight = AddGrid(top.Panel2);
            if (splitRows && bottomLeft == null)
                bottomLeft = AddGrid(bottom.Panel1);
            if (splitRows && splitColumns && bottomRight == null)
                bottomRight = AddGrid(bottom.Panel2);

            bool isSplit = splitRows || splitColumns;
            PrimaryGrid.SetTrackPaneHeaderGesture(isSplit);
            topRight?.SetTrackPaneHeaderGesture(isSplit);
            bottomLeft?.SetTrackPaneHeaderGesture(isSplit);
            bottomRight?.SetTrackPaneHeaderGesture(isSplit);

            rows.Panel2Collapsed = !splitRows;
            top.Panel2Collapsed = !splitColumns;
            bottom.Panel2Collapsed = !splitColumns;
            if (openRows)
                MoveDivider(rows, rows.Height / 2);
            if (openColumns)
                MoveDivider(top, top.Width / 2);
            AlignColumnDivider(top, bottom);
            RefreshOuterScrollBars();
            UpdatePaneMarkers();
            ClearInactivePaneSelections();
            UpdatePaneSelectionMarkers();
        }

        private SpreadGrid AddGrid(SplitterPanel panel)
        {
            var grid = createGrid();
            if (grid == null || grid.Parent != null || grid.IsDisposed)
                throw new InvalidOperationException("The pane factory must return a new grid for each pane.");

            grid.Dock = DockStyle.Fill;
            grid.ScrollBars = ScrollBars.None;
            grid.Scroll += OnPaneScroll;
            // 列ヘッダーは上端だけ、行ヘッダーは左端だけに表示する。
            grid.ColumnHeadersVisible = grid.ColumnHeadersVisible &&
                (panel == top.Panel1 || panel == top.Panel2);

            grid.RowHeadersVisible = grid.RowHeadersVisible &&
                (panel == top.Panel1 || panel == bottom.Panel1);
            grid.Enter += (sender, args) => ActivatePane(grid);

            grid.CurrentCellChanged += (sender, args) =>
            {
                if (activePane == grid)
                    UpdatePaneMarkers(keepCellMarker: grid.IsProcessingPaneHeaderGesture());
            };
            grid.CellMouseClick += (sender, args) =>
            {
                if (activePane == grid && args.Button == MouseButtons.Left && args.RowIndex >= 0 &&
                    args.ColumnIndex >= 0 && !grid.IsProcessingPaneHeaderGesture())
                    UpdatePaneMarkers();
            };
            grid.SelectionChanged += (sender, args) =>
            {
                if (activePane == grid && (HasRightPane || HasLowerPane))
                    UpdatePaneSelectionMarkers();
            };
            grid.CornerSelectionChanged += (sender, args) =>
            {
                if (activePane == grid && (HasRightPane || HasLowerPane))
                    UpdatePaneSelectionMarkers();
            };
            grid.PaneMouseWheel = e => ScrollPaneByWheel(grid, e);
            panel.Controls.Add(grid);
            return grid;
        }

        private static SplitContainer CreateSplitter(Orientation orientation)
        {
            return new SplitContainer { Dock = DockStyle.Fill, Orientation = orientation, Panel2Collapsed = true };
        }

        private void AlignColumnDivider(SplitContainer source, SplitContainer target)
        {
            if (movingDivider || rows.Panel2Collapsed || source.Panel2Collapsed || target.Panel2Collapsed)
                return;

            movingDivider = true;
            try
            {
                MoveDivider(target, source.SplitterDistance);
            }
            finally
            {
                movingDivider = false;
            }
        }

        private static void MoveDivider(SplitContainer container, int distance)
        {
            int length = container.Orientation == Orientation.Vertical ? container.Width : container.Height;
            int minimum = container.Panel1MinSize;
            int maximum = length - container.SplitterWidth - container.Panel2MinSize;
            if (maximum >= minimum)
            {
                int next = Math.Max(minimum, Math.Min(distance, maximum));
                if (container.SplitterDistance != next)
                    container.SplitterDistance = next;
            }
        }
        public void SplitAtCell(DataGridViewCell cell)
        {
            if (cell == null)
                throw new ArgumentNullException(nameof(cell));

            var grid = cell.DataGridView as SpreadGrid;
            if (grid == null || cell.RowIndex < 0 || cell.ColumnIndex < 0 ||
                (grid != PrimaryGrid && grid != topRight &&
                 grid != bottomLeft && grid != bottomRight))
            {
                throw new ArgumentException("セルはこのビューのグリッドに属している必要があります。", nameof(cell));
            }

            var bounds = grid.GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, true);
            if (!grid.Visible || bounds.Width <= 0 || bounds.Height <= 0)
                return;

            bool splitRows = cell.RowIndex > 0;
            bool splitColumns = cell.OwningColumn.DisplayIndex > 0;

            // 分割でレイアウトが変わる前に、セルの位置を取得する。
            // 右側・下側のペインで選択した場合も、分割コンテナー基準に変換する。
            var screenPoint = grid.PointToScreen(bounds.Location);
            int rowDistance = rows.PointToClient(screenPoint).Y;
            int columnDistance = top.PointToClient(screenPoint).X;
            int firstRow = grid.FirstDisplayedScrollingRowIndex;
            int firstColumn = grid.FirstDisplayedScrollingColumnIndex;
            int splitRow = cell.RowIndex;
            int splitColumn = cell.ColumnIndex;
            SetSplit(splitRows, splitColumns);

            if (splitRows)
                MoveDivider(rows, rowDistance);

            if (splitColumns)
            {
                MoveDivider(top, columnDistance);
                AlignColumnDivider(top, bottom);
            }
            SetPaneOrigin(PrimaryGrid, firstRow, firstColumn);

            if (splitColumns)
                SetPaneOrigin(topRight, firstRow, splitColumn);

            if (splitRows)
                SetPaneOrigin(bottomLeft, splitRow, firstColumn);

            if (splitRows && splitColumns)
                SetPaneOrigin(bottomRight, splitRow, splitColumn);
            // 分割に使ったセルが表示されるペインへ選択を引き継ぐ。
            var target = splitRows
                ? (splitColumns ? bottomRight : bottomLeft)
                : (splitColumns ? topRight : PrimaryGrid);

            if (splitRow < target.Rows.Count &&
                splitColumn < target.Columns.Count &&
                (target.Rows.GetRowState(splitRow) & DataGridViewElementStates.Visible) != 0 &&
                target.Columns[splitColumn].Visible)
            {
                var targetCell = target[splitColumn, splitRow];
                target.CurrentCell = targetCell;

                target.ClearSelection();
                targetCell.Selected = true;

                //activePane = target;
                ActivatePane(target);
                target.Focus();
            }

            UpdatePaneMarkers();
            RefreshOuterScrollBars();
        }
        private static void SetPaneOrigin(SpreadGrid grid, int rowIndex, int columnIndex)
        {
            if (rowIndex >= 0 && rowIndex < grid.Rows.Count)
            {
                var state = grid.Rows.GetRowState(rowIndex);
                var mask = DataGridViewElementStates.Visible | DataGridViewElementStates.Frozen;

                if ((state & mask) == DataGridViewElementStates.Visible)
                    grid.FirstDisplayedScrollingRowIndex = rowIndex;
            }

            if (columnIndex >= 0 && columnIndex < grid.Columns.Count)
            {
                var column = grid.Columns[columnIndex];
                if (column.Visible && !column.Frozen)
                    grid.FirstDisplayedScrollingColumnIndex = columnIndex;
            }
        }
        private void RefreshOuterScrollBars()
        {
            if (syncingScroll || PrimaryGrid == null)
                return;

            syncingScroll = true;
            try
            {
                int width = horizontalTrack.ClientSize.Width;
                int height = verticalTrack.ClientSize.Height;

                leftBar.SetBounds(0, 0, HasRightPane ? top.Panel1.Width : width,
                    horizontalTrack.ClientSize.Height);
                upperBar.SetBounds(0, 0, verticalTrack.ClientSize.Width,
                    HasLowerPane ? rows.Panel1.Height : height);

                rightBar.Visible = HasRightPane;
                if (HasRightPane)
                {
                    rightBar.SetBounds(top.Panel2.Left, 0, top.Panel2.Width,
                        horizontalTrack.ClientSize.Height);
                    UpdateBar(rightBar, topRight, false);
                }

                lowerBar.Visible = HasLowerPane;
                if (HasLowerPane)
                {
                    lowerBar.SetBounds(0, rows.Panel2.Top, verticalTrack.ClientSize.Width,
                        rows.Panel2.Height);
                    UpdateBar(lowerBar, bottomLeft, true);
                }

                UpdateBar(leftBar, PrimaryGrid, false);
                UpdateBar(upperBar, PrimaryGrid, true);
            }
            finally
            {
                syncingScroll = false;
            }
        }

        private static void UpdateBar(ScrollBar bar, SpreadGrid grid, bool vertical)
        {
            int count = vertical ? grid.Rows.Count : grid.Columns.Count;
            int index = vertical ? grid.FirstDisplayedScrollingRowIndex
                : grid.FirstDisplayedScrollingColumnIndex;
            int position = !vertical && index >= 0 ? grid.Columns[index].DisplayIndex : index;
            int page = Math.Max(1, vertical ? grid.DisplayedRowCount(false)
                : grid.DisplayedColumnCount(false));

            bar.Enabled = index >= 0 && count > page;
            bar.LargeChange = page;
            bar.Maximum = Math.Max(0, count - 1) + page - 1;
            bar.Value = Math.Max(0, position);
        }

        private void ScrollGroup(bool vertical, bool second, int position)
        {
            if (syncingScroll)
                return;

            syncingScroll = true;
            try
            {
                if (vertical)
                {
                    SetScrollPosition(second ? bottomLeft : PrimaryGrid, true, position);
                    if (HasRightPane)
                        SetScrollPosition(second ? bottomRight : topRight, true, position);
                }
                else
                {
                    SetScrollPosition(second ? topRight : PrimaryGrid, false, position);
                    if (HasLowerPane)
                        SetScrollPosition(second ? bottomRight : bottomLeft, false, position);
                }
            }
            finally
            {
                syncingScroll = false;
            }

            RefreshOuterScrollBars();
        }

        private void OnPaneScroll(object sender, ScrollEventArgs e)
        {
            if (syncingScroll)
                return;

            var grid = (SpreadGrid)sender;
            bool vertical = e.ScrollOrientation == ScrollOrientation.VerticalScroll;
            int index = vertical ? grid.FirstDisplayedScrollingRowIndex
                : grid.FirstDisplayedScrollingColumnIndex;
            if (index < 0)
                return;

            bool second = vertical
                ? grid == bottomLeft || grid == bottomRight
                : grid == topRight || grid == bottomRight;
            int position = vertical ? index : grid.Columns[index].DisplayIndex;

            ScrollGroup(vertical, second, position);
        }

        private static void SetScrollPosition(SpreadGrid grid, bool vertical, int position)
        {
            if (grid == null || !grid.Visible)
                return;

            if (vertical)
            {
                if (position < 0 || position >= grid.Rows.Count)
                    return;

                var row = grid.Rows.GetNextRow(position - 1,
                    DataGridViewElementStates.Visible, DataGridViewElementStates.Frozen);
                if (row >= 0 && row != grid.FirstDisplayedScrollingRowIndex)
                    grid.FirstDisplayedScrollingRowIndex = row;
            }
            else
            {
                DataGridViewColumn first = null;
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    if (column.Visible && !column.Frozen && column.DisplayIndex >= position &&
                        (first == null || column.DisplayIndex < first.DisplayIndex))
                    {
                        first = column;
                    }
                }

                if (first != null && first.Index != grid.FirstDisplayedScrollingColumnIndex)
                    grid.FirstDisplayedScrollingColumnIndex = first.Index;
            }
        }

        private void UpdatePaneMarkers(bool keepCellMarker = false)
        {
            if (PrimaryGrid == null)
                return;

            if (activePane == null ||
                (!HasRightPane && (activePane == topRight || activePane == bottomRight)) ||
                (!HasLowerPane && (activePane == bottomLeft || activePane == bottomRight)))
            {
                activePane = PrimaryGrid;
            }

            if (!keepCellMarker)
                activeCellMarker = activePane.CurrentCellAddress;

            UpdatePaneMarker(PrimaryGrid);
            UpdatePaneMarker(topRight);
            UpdatePaneMarker(bottomLeft);
            UpdatePaneMarker(bottomRight);
        }

        private void UpdatePaneMarker(SpreadGrid grid)
        {
            if (grid != null)
                grid.SetPaneMarkers(activeCellMarker, grid != activePane || grid.CurrentCellAddress != activeCellMarker);
        }

        private void UpdatePaneSelectionMarkers()
        {
            HashSet<int> selectedRows = null;
            HashSet<int> selectedColumns = null;
            bool split = HasRightPane || HasLowerPane;
            bool allHeaders = split && activePane?.HasCornerSelection() == true;
            if (!allHeaders && split && activePane != null)
            {
                foreach (DataGridViewRow row in activePane.SelectedRows)
                {
                    if (selectedRows == null)
                        selectedRows = new HashSet<int>();
                    selectedRows.Add(row.Index);
                }

                foreach (DataGridViewColumn column in activePane.SelectedColumns)
                {
                    if (selectedColumns == null)
                        selectedColumns = new HashSet<int>();
                    selectedColumns.Add(column.Index);
                }
            }

            UpdatePaneSelectionMarkers(PrimaryGrid, selectedRows, selectedColumns, allHeaders);
            UpdatePaneSelectionMarkers(topRight, selectedRows, selectedColumns, allHeaders);
            UpdatePaneSelectionMarkers(bottomLeft, selectedRows, selectedColumns, allHeaders);
            UpdatePaneSelectionMarkers(bottomRight, selectedRows, selectedColumns, allHeaders);
        }

        private void UpdatePaneSelectionMarkers(SpreadGrid grid, HashSet<int> selectedRows, HashSet<int> selectedColumns, bool allHeaders)
        {
            grid?.SetPaneSelectionMarkers(grid == activePane ? null : selectedRows,
                grid == activePane ? null : selectedColumns, allHeaders && grid != activePane);
        }

        private void ActivatePane(SpreadGrid grid)
        {
            activePane = grid;
            UpdatePaneMarkers(keepCellMarker: grid.IsProcessingPaneHeaderGesture());
            ClearInactivePaneSelections();

            var cell = activePane.CurrentCell;
            if (cell != null && !cell.Selected)
                cell.Selected = true;

            UpdatePaneSelectionMarkers();
        }

        private void ClearInactivePaneSelections()
        {
            ClearInactiveSelection(PrimaryGrid);
            ClearInactiveSelection(topRight);
            ClearInactiveSelection(bottomLeft);
            ClearInactiveSelection(bottomRight);
        }

        private void ClearInactiveSelection(SpreadGrid grid)
        {
            if (grid != null && grid != activePane)
                grid.ClearSelection();
        }

        public void UnsplitPanes()
        {
            SetSplit(false, false);
        }
    }
}
