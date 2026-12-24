using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace TSpread
{
    public partial class SpreadGrid
    {
        private readonly List<Rectangle> mergedRanges = new List<Rectangle>();
        private int[] logicalRowStarts;
        private DataView expandedData;
        private string[,] expandedFields;
        private bool updatingExpandedRows;
        private bool expandedRefreshPending;
        private bool expandingRowSelection;
        private bool HasLogicalRows => logicalRowStarts != null || expandedData != null;
        private int DataRowCount => NewRowIndex < 0 ? Rows.Count : Rows.Count - 1;

        /// <summary>Groups all existing data rows into consecutive records. Pass no counts to remove grouping.</summary>
        public void SetRowGroups(params int[] rowCounts)
        {
            if (rowCounts == null)
                throw new ArgumentNullException(nameof(rowCounts));
            if (expandedData != null)
                throw new InvalidOperationException("展開表示を解除してから行をグループ化してください。");

            var starts = rowCounts.Length == 0 ? null : new int[rowCounts.Length];
            int next = 0;
            for (int i = 0; i < rowCounts.Length; i++)
            {
                int count = rowCounts[i];
                if (count < 1 || count > DataRowCount - next)
                    throw new ArgumentOutOfRangeException(nameof(rowCounts));
                starts[i] = next;
                next += count;
            }
            if (starts != null && next != DataRowCount)
                throw new ArgumentException("グループの行数の合計をデータ行数と一致させてください。", nameof(rowCounts));

            if (starts != null)
                ClearRowOutlines();
            logicalRowStarts = starts;
            if (starts != null)
            {
                foreach (DataGridViewColumn column in Columns)
                    UseDoubleClickSort(column);
            }
            ClearMerges();
        }

        /// <summary>Displays each DataView record using a matrix of field names [display row, column index].
        /// For multi-row records, each field's Caption is used in the corresponding column header band.
        /// Null entries are blank.</summary>
        public void BindExpandedRows(DataView source, string[,] fields)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (source.Table == null)
                throw new ArgumentException("データテーブルが設定されたビューを指定してください。", nameof(source));
            if (fields == null)
                throw new ArgumentNullException(nameof(fields));
            if (DataSource != null || expandedData != null || DataRowCount != 0)
                throw new InvalidOperationException("展開表示には空の未バインドグリッドを使ってください。");
            if (fields.GetLength(0) == 0 || Columns.Count == 0 || fields.GetLength(1) != Columns.Count)
                throw new ArgumentException("フィールド配置の列数をグリッドの列数と一致させてください。", nameof(fields));

            var usedFields = new HashSet<DataColumn>();
            foreach (string field in fields)
            {
                if (field == null)
                    continue;
                if (!source.Table.Columns.Contains(field) || !usedFields.Add(source.Table.Columns[field]))
                    throw new ArgumentException("フィールド名が存在しないか、配置内で重複しています。", nameof(fields));
            }
            int levels = fields.GetLength(0);
            int count = checked(source.Count * levels);
            int headerHeight = GetExpandedHeaderHeight(levels);

            ClearMerges();
            logicalRowStarts = null;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            VirtualMode = true;
            foreach (DataGridViewColumn column in Columns)
                UseDoubleClickSort(column);

            expandedFields = (string[,])fields.Clone();
            expandedData = source;
            source.ListChanged += ExpandedDataChanged;
            SetExpandedHeaderLayout(levels, headerHeight);
            RowCount = count;
        }

        /// <summary>Detaches the expanded source and removes the display rows, leaving the columns in place.</summary>
        public void UnbindExpandedRows()
        {
            if (expandedData == null)
                return;

            DetachExpandedData();
            RowCount = 0;
            VirtualMode = false;
            ClearMerges();
        }

        private void DetachExpandedData(bool restoreHeaders = true)
        {
            if (expandedData != null)
                expandedData.ListChanged -= ExpandedDataChanged;
            expandedData = null;
            expandedFields = null;
            RestoreExpandedHeaderLayout(restoreHeaders);
        }

        private void ExpandedDataChanged(object sender, ListChangedEventArgs e)
        {
            if (expandedData == null || updatingExpandedRows)
                return;

            int count = checked(expandedData.Count * expandedFields.GetLength(0));
            if (e.ListChangedType != ListChangedType.ItemChanged || count != Rows.Count)
            {
                ClearMerges();
                RowCount = count;
            }
            Invalidate();
        }

        private string GetExpandedField(int columnIndex, int rowIndex)
        {
            return expandedFields != null && columnIndex >= 0 && columnIndex < expandedFields.GetLength(1) &&
                rowIndex >= 0 && rowIndex / expandedFields.GetLength(0) < expandedData.Count
                ? expandedFields[rowIndex % expandedFields.GetLength(0), columnIndex] : null;
        }

        private bool CanEditExpandedCell(int columnIndex, int rowIndex)
        {
            if (expandedData == null)
                return true;
            var field = GetExpandedField(columnIndex, rowIndex);
            return field != null && expandedData.AllowEdit && !expandedData.Table.Columns[field].ReadOnly;
        }

        protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
        {
            base.OnCellValueNeeded(e);
            if (expandedData != null)
            {
                var field = GetExpandedField(e.ColumnIndex, e.RowIndex);
                e.Value = field == null ? null : expandedData[e.RowIndex / expandedFields.GetLength(0)][field];
            }
        }

        protected override void OnCellValuePushed(DataGridViewCellValueEventArgs e)
        {
            var field = GetExpandedField(e.ColumnIndex, e.RowIndex);
            if (field != null && expandedData.AllowEdit && !expandedData.Table.Columns[field].ReadOnly)
            {
                updatingExpandedRows = true;
                try
                {
                    expandedData[e.RowIndex / expandedFields.GetLength(0)][field] = e.Value ?? DBNull.Value;
                }
                finally
                {
                    updatingExpandedRows = false;
                }
                // Editing a sort/filter field can move the record. Update RowCount after the edit callback.
                if (!string.IsNullOrEmpty(expandedData.Sort) || !string.IsNullOrEmpty(expandedData.RowFilter))
                {
                    if (!expandedRefreshPending && IsHandleCreated)
                    {
                        expandedRefreshPending = true;
                        var source = expandedData;
                        BeginInvoke((MethodInvoker)(() =>
                        {
                            expandedRefreshPending = false;
                            if (expandedData == source)
                                ExpandedDataChanged(source, new ListChangedEventArgs(ListChangedType.Reset, -1));
                        }));
                    }
                    else if (!IsHandleCreated)
                    {
                        ExpandedDataChanged(expandedData, new ListChangedEventArgs(ListChangedType.Reset, -1));
                    }
                }
            }
            base.OnCellValuePushed(e);
        }

        protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e)
        {
            base.OnCellBeginEdit(e);
            if (IsCoveredByMerge(e.ColumnIndex, e.RowIndex) || !CanEditExpandedCell(e.ColumnIndex, e.RowIndex))
                e.Cancel = true;
        }

        /// <summary>Returns the zero-based record index for a display row.</summary>
        public int GetLogicalRowIndex(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= DataRowCount)
                throw new ArgumentOutOfRangeException(nameof(rowIndex));
            if (expandedData != null)
                return rowIndex / expandedFields.GetLength(0);
            if (logicalRowStarts == null)
                return rowIndex;

            int index = Array.BinarySearch(logicalRowStarts, rowIndex);
            return index < 0 ? ~index - 1 : index;
        }

        private void SetLogicalRowSelected(int rowIndex, bool selected)
        {
            if (!HasLogicalRows || !MultiSelect || expandingRowSelection || rowIndex < 0 || rowIndex >= DataRowCount)
                return;

            int record = GetLogicalRowIndex(rowIndex);
            int first = expandedData != null ? record * expandedFields.GetLength(0) : logicalRowStarts[record];
            int end = expandedData != null ? first + expandedFields.GetLength(0) :
                record + 1 < logicalRowStarts.Length ? logicalRowStarts[record + 1] : DataRowCount;
            expandingRowSelection = true;
            try
            {
                for (int i = first; i < end; i++)
                {
                    if (Rows[i].Visible && Rows[i].Selected != selected)
                        Rows[i].Selected = selected;
                }
            }
            finally
            {
                expandingRowSelection = false;
            }
        }

        protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.RowIndex >= 0)
            {
                if (SelectionMode == DataGridViewSelectionMode.FullRowSelect ||
                    (e.ColumnIndex < 0 && SelectionMode == DataGridViewSelectionMode.RowHeaderSelect))
                {
                    SetLogicalRowSelected(e.RowIndex, Rows[e.RowIndex].Selected);
                }
                if (e.ColumnIndex >= 0 && TryGetMerge(e.ColumnIndex, e.RowIndex, out var range) &&
                    IsCovered(range, e.ColumnIndex, e.RowIndex))
                {
                    var anchor = this[range.X, range.Y];
                    if (anchor.Visible && (ModifierKeys & (Keys.Control | Keys.Shift)) == Keys.None)
                        CurrentCell = anchor;
                }
            }
            base.OnCellMouseClick(e);
        }

        /// <summary>Merges a rectangle of data cells. Column arguments are collection indexes.</summary>
        public void MergeCells(int columnIndex, int rowIndex, int columnCount, int rowCount, bool clearCoveredValues = false)
        {
            if (columnIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(columnIndex));
            if (rowIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(rowIndex));
            AddMerge(columnIndex, rowIndex, columnCount, rowCount, clearCoveredValues);
        }

        public void MergeRowHeaders(int rowIndex, int rowCount, bool clearCoveredValues = false)
        {
            if (rowIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(rowIndex));
            AddMerge(-1, rowIndex, 1, rowCount, clearCoveredValues);
        }

        public void MergeColumnHeaders(int columnIndex, int columnCount, bool clearCoveredValues = false)
        {
            if (columnIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(columnIndex));
            AddMerge(columnIndex, -1, columnCount, 1, clearCoveredValues);
        }

        private void AddMerge(int column, int row, int width, int height, bool clearCoveredValues)
        {
            if (width < 1 || (column >= 0 && width > Columns.Count - column))
                throw new ArgumentOutOfRangeException(nameof(width));
            if (height < 1 || (row >= 0 && height > DataRowCount - row))
                throw new ArgumentOutOfRangeException(nameof(height));
            if (width == 1 && height == 1)
                throw new ArgumentException("結合には2つ以上のセルが必要です。");
            if (HasLogicalRows && row >= 0 && GetLogicalRowIndex(row) != GetLogicalRowIndex(row + height - 1))
                throw new ArgumentException("論理データ行の境界は結合できません。");

            var range = new Rectangle(column, row, width, height);
            if (!IsMergeLayoutValid(range))
                throw new ArgumentException("結合する列は表示順で連続し、固定境界を跨がない必要があります。");
            if (mergedRanges.Exists(existing => existing.IntersectsWith(range)))
                throw new ArgumentException("既存の結合範囲と重複しています。");
            if (clearCoveredValues)
                ClearCoveredValues(range);

            mergedRanges.Add(range);
            Invalidate();
        }

        private void ClearCoveredValues(Rectangle range)
        {
            if (range.X >= 0 && range.Y >= 0 && expandedData != null &&
                (!string.IsNullOrEmpty(expandedData.Sort) || !string.IsNullOrEmpty(expandedData.RowFilter)))
                throw new InvalidOperationException("展開元の並べ替えやフィルターを解除してから値をクリアしてください。");

            var cells = new List<DataGridViewCell>();
            for (int row = range.Top; row < range.Bottom; row++)
            {
                for (int column = range.Left; column < range.Right; column++)
                {
                    if (!IsCovered(range, column, row))
                        continue;
                    if (row < 0)
                    {
                        cells.Add(Columns[column].HeaderCell);
                        continue;
                    }
                    if (column < 0)
                    {
                        cells.Add(Rows[row].HeaderCell);
                        continue;
                    }

                    var cell = this[column, row];
                    DataColumn field = null;
                    if (expandedData != null)
                    {
                        string name = GetExpandedField(column, row);
                        if (name == null)
                            continue;
                        field = expandedData.Table.Columns[name];
                    }
                    else if (cell.OwningColumn.IsDataBound && cell.OwningRow.DataBoundItem is DataRowView record)
                    {
                        field = record.Row.Table.Columns[cell.OwningColumn.DataPropertyName];
                    }
                    if (cell.ReadOnly || (field != null && (!field.AllowDBNull || field.ReadOnly ||
                        (expandedData != null && !expandedData.AllowEdit))))
                        throw new InvalidOperationException("結合範囲に値をクリアできないセルがあります。");
                    cells.Add(cell);
                }
            }

            foreach (var cell in cells)
            {
                if (cell.RowIndex < 0)
                    Columns[cell.ColumnIndex].HeaderText = string.Empty;
                else if (cell.ColumnIndex < 0)
                    cell.Value = null;
                else if (expandedData != null)
                    cell.Value = DBNull.Value;
                else if (cell.OwningColumn.IsDataBound)
                    cell.Value = cell.InheritedStyle.DataSourceNullValue;
                else
                    cell.Value = null;
            }
        }

        /// <summary>Removes the merge containing the specified cell; use -1 for a header index.</summary>
        public bool Unmerge(int columnIndex, int rowIndex)
        {
            int index = mergedRanges.FindIndex(range => range.Contains(columnIndex, rowIndex));
            if (index < 0)
                return false;

            mergedRanges.RemoveAt(index);
            Invalidate();
            return true;
        }

        public void ClearMerges()
        {
            if (mergedRanges == null || mergedRanges.Count == 0)
                return;
            mergedRanges.Clear();
            Invalidate();
        }

        private bool IsMergeLayoutValid(Rectangle range)
        {
            if (range.X >= 0)
            {
                var first = Columns[range.X];
                for (int x = range.X + 1; x < range.Right; x++)
                {
                    if (Columns[x].DisplayIndex != first.DisplayIndex + x - range.X || Columns[x].Frozen != first.Frozen)
                        return false;
                }
            }
            if (range.Y >= 0)
            {
                const DataGridViewElementStates frozen = DataGridViewElementStates.Frozen;
                var state = Rows.GetRowState(range.Y) & frozen;
                for (int y = range.Y + 1; y < range.Bottom; y++)
                {
                    if ((Rows.GetRowState(y) & frozen) != state)
                        return false;
                }
            }
            return true;
        }

        private bool TryGetMerge(int column, int row, out Rectangle range)
        {
            if (mergedRanges != null)
            {
                foreach (var candidate in mergedRanges)
                {
                    if (candidate.Contains(column, row) && IsMergeLayoutValid(candidate))
                    {
                        range = candidate;
                        return true;
                    }
                }
            }
            range = Rectangle.Empty;
            return false;
        }

        private static bool IsCovered(Rectangle range, int column, int row) => range.X != column || range.Y != row;

        private bool IsCoveredByMerge(int column, int row)
        {
            return TryGetMerge(column, row, out var range) && IsCovered(range, column, row);
        }

        private Rectangle GetMergedDisplayBounds(int column, int row, Rectangle range, Rectangle bounds)
        {
            for (int x = range.Left; x < range.Right; x++)
            {
                var part = GetCellDisplayRectangle(x, row, true);
                if (part.Width > 0 && part.Height > 0)
                    bounds = Rectangle.Union(bounds, part);
            }
            for (int y = range.Top; y < range.Bottom; y++)
            {
                var part = GetCellDisplayRectangle(column, y, true);
                if (part.Width > 0 && part.Height > 0)
                    bounds = Rectangle.Union(bounds, part);
            }
            return bounds;
        }

        private void DrawMergedBorder(Graphics graphics, Pen border, Rectangle bounds, Rectangle range, int column, int row)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            const DataGridViewElementStates visible = DataGridViewElementStates.Visible;
            const DataGridViewElementStates none = DataGridViewElementStates.None;
            bool firstColumn = true;
            bool lastColumn = true;
            if (column >= 0)
            {
                var previous = Columns.GetPreviousColumn(Columns[column], visible, none);
                var next = Columns.GetNextColumn(Columns[column], visible, none);
                firstColumn = previous == null || previous.Index < range.Left || previous.Index >= range.Right;
                lastColumn = next == null || next.Index < range.Left || next.Index >= range.Right;
            }
            if (RightToLeft == RightToLeft.Yes)
            {
                bool swap = firstColumn;
                firstColumn = lastColumn;
                lastColumn = swap;
            }

            int right = bounds.Right - 1;
            int bottom = bounds.Bottom - 1;
            if (firstColumn)
                graphics.DrawLine(border, bounds.Left, bounds.Top, bounds.Left, bottom);
            if (lastColumn)
                graphics.DrawLine(border, right, bounds.Top, right, bottom);
            if (row < 0 || Rows.GetPreviousRow(row, visible, none) < range.Top)
                graphics.DrawLine(border, bounds.Left, bounds.Top, right, bounds.Top);
            int nextRow = row < 0 ? -1 : Rows.GetNextRow(row, visible, none);
            if (nextRow < 0 || nextRow >= range.Bottom)
                graphics.DrawLine(border, bounds.Left, bottom, right, bottom);
        }

        private bool PaintMergedCell(DataGridViewCellPaintingEventArgs e, bool uniformCornerColor)
        {
            bool merged = TryGetMerge(e.ColumnIndex, e.RowIndex, out var range);
            if (expandedHeaderLayout && e.RowIndex == -1)
            {
                if (!merged)
                    range = new Rectangle(e.ColumnIndex, -1, 1, 1);
                PaintExpandedColumnHeader(e, range, uniformCornerColor);
                return true;
            }

            var recordRange = Rectangle.Empty;
            bool expandedRowHeader = e.ColumnIndex == -1 && TryGetExpandedRowHeader(e.RowIndex, out recordRange);
            if (expandedRowHeader)
                range = recordRange;
            else if (!merged)
                return false;

            var cellBounds = GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, true);
            var clip = Rectangle.Intersect(cellBounds, e.ClipBounds);
            if (clip.Width <= 0 || clip.Height <= 0)
                return true;
            var bounds = GetMergedDisplayBounds(e.ColumnIndex, e.RowIndex, range, cellBounds);

            bool header = range.X < 0 || range.Y < 0;
            var anchor = range.Y < 0 ? Columns[range.X].HeaderCell :
                range.X < 0 ? Rows[range.Y].HeaderCell : this[range.X, range.Y];
            var style = anchor.InheritedStyle;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0 || anchor.Selected;
            var backColor = uniformCornerColor ? CornerSelectionBackColor : selected ? style.SelectionBackColor : style.BackColor;
            var foreColor = uniformCornerColor ? CornerSelectionForeColor : selected ? style.SelectionForeColor : style.ForeColor;
            var state = e.Graphics.Save();
            try
            {
                e.Graphics.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                using (var background = new SolidBrush(backColor))
                    e.Graphics.FillRectangle(background, clip);
                using (var border = new Pen(GridColor))
                    DrawMergedBorder(e.Graphics, border, GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false),
                        range, e.ColumnIndex, e.RowIndex);

                string label = expandedRowHeader ? GetExpandedRowHeaderText(range.Y) :
                    header ? GetHeaderLabel(range.X, range.Y) : null;
                string text = label ?? Convert.ToString(anchor.FormattedValue, style.FormatProvider);
                var textBounds = Rectangle.Inflate(bounds, -4, -1);
                if (textBounds.Width > 0 && textBounds.Height > 0)
                {
                    var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping;
                    if (header || style.Alignment == DataGridViewContentAlignment.MiddleCenter ||
                        style.Alignment == DataGridViewContentAlignment.TopCenter || style.Alignment == DataGridViewContentAlignment.BottomCenter)
                        flags |= TextFormatFlags.HorizontalCenter;
                    else if (style.Alignment == DataGridViewContentAlignment.MiddleRight ||
                        style.Alignment == DataGridViewContentAlignment.TopRight || style.Alignment == DataGridViewContentAlignment.BottomRight)
                        flags |= TextFormatFlags.Right;
                    flags |= style.WrapMode == DataGridViewTriState.True ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine;
                    TextRenderer.DrawText(e.Graphics, text, style.Font ?? Font, textBounds, foreColor, flags);
                }
                if (!header && Focused && range.Contains(CurrentCellAddress) &&
                    (e.PaintParts & DataGridViewPaintParts.Focus) != 0)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -2, -2));
            }
            finally
            {
                e.Graphics.Restore(state);
            }
            return true;
        }

        protected override void OnScroll(ScrollEventArgs e)
        {
            base.OnScroll(e);
            if (expandedHeaderLayout || (mergedRanges != null && mergedRanges.Count > 0))
                Invalidate();
        }

        protected override void OnRowsAdded(DataGridViewRowsAddedEventArgs e)
        {
            ClearRowOutlines();
            logicalRowStarts = null;
            ClearMerges();
            base.OnRowsAdded(e);
        }

        protected override void OnRowsRemoved(DataGridViewRowsRemovedEventArgs e)
        {
            ClearRowOutlines();
            logicalRowStarts = null;
            ClearMerges();
            base.OnRowsRemoved(e);
        }

        protected override void OnColumnAdded(DataGridViewColumnEventArgs e)
        {
            ClearMerges();
            if (HasLogicalRows || (rowOutlines != null && rowOutlines.Count != 0))
                UseDoubleClickSort(e.Column);
            base.OnColumnAdded(e);
        }

        protected override void OnDataSourceChanged(EventArgs e)
        {
            ClearRowOutlines();
            if (DataSource != null && expandedData != null)
            {
                DetachExpandedData();
                VirtualMode = false;
            }
            logicalRowStarts = null;
            ClearMerges();
            base.OnDataSourceChanged(e);
        }

        protected override void OnSorted(EventArgs e)
        {
            ClearRowOutlines();
            logicalRowStarts = null;
            ClearMerges();
            base.OnSorted(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DetachExpandedData(restoreHeaders: false);
            base.Dispose(disposing);
        }
    }
}
