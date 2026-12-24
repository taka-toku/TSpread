using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TSpread
{
    public partial class SpreadGrid
    {
        private sealed class RowOutline
        {
            internal int First;
            internal int End;
            internal bool Collapsed;
        }

        private readonly Dictionary<int, RowOutline> rowOutlines = new Dictionary<int, RowOutline>();
        private readonly HashSet<DataGridViewRow> outlineHiddenRows = new HashSet<DataGridViewRow>();

        /// <summary>Adds an outline whose summary is the first row and whose following rows are details.</summary>
        public void AddRowOutline(int summaryRowIndex, int rowCount)
        {
            if (DataSource != null || VirtualMode || HasLogicalRows)
                throw new InvalidOperationException("アウトラインには通常の未バインド行を使用してください。");
            if (summaryRowIndex < 0 || summaryRowIndex >= DataRowCount)
                throw new ArgumentOutOfRangeException(nameof(summaryRowIndex));
            if (rowCount < 2 || rowCount > DataRowCount - summaryRowIndex)
                throw new ArgumentOutOfRangeException(nameof(rowCount));

            int end = summaryRowIndex + rowCount;
            foreach (var group in rowOutlines.Values)
            {
                if (group.First == summaryRowIndex ||
                    (summaryRowIndex < group.End && group.First < end &&
                    !(summaryRowIndex < group.First && group.End <= end) &&
                    !(group.First < summaryRowIndex && end <= group.End)))
                    throw new ArgumentException("アウトラインは重ねず、独立した範囲または入れ子にしてください。");
            }

            foreach (DataGridViewColumn column in Columns)
                UseDoubleClickSort(column);
            rowOutlines.Add(summaryRowIndex, new RowOutline { First = summaryRowIndex, End = end });
            Invalidate();
        }

        /// <summary>Shows or hides the detail rows without changing the state of nested outlines.</summary>
        public void SetRowOutlineCollapsed(int summaryRowIndex, bool collapsed)
        {
            if (!rowOutlines.TryGetValue(summaryRowIndex, out var group))
                throw new ArgumentOutOfRangeException(nameof(summaryRowIndex));
            if (group.Collapsed == collapsed)
                return;

            var collapsedGroups = rowOutlines.Values.Where(item => item == group ? collapsed : item.Collapsed)
                .OrderBy(item => item.First).ToArray();
            var hidden = new HashSet<DataGridViewRow>();
            int coveredEnd = 0;
            foreach (var item in collapsedGroups)
            {
                for (int i = Math.Max(coveredEnd, item.First + 1); i < item.End; i++)
                    hidden.Add(Rows[i]);
                coveredEnd = Math.Max(coveredEnd, item.End);
            }

            var current = CurrentCell;
            if (current != null && hidden.Contains(current.OwningRow))
            {
                if (!EndEdit())
                    return;
                if (!rowOutlines.TryGetValue(summaryRowIndex, out var activeGroup) || activeGroup != group)
                    return;
                int target = summaryRowIndex;
                while (target >= 0 && (!Rows[target].Visible || hidden.Contains(Rows[target])))
                    target--;
                CurrentCell = target < 0 ? null : this[current.ColumnIndex, target];
                if (CurrentCell != null && hidden.Contains(CurrentCell.OwningRow))
                    return;
            }

            group.Collapsed = collapsed;
            foreach (var row in outlineHiddenRows.ToArray())
            {
                if (!hidden.Contains(row))
                {
                    row.Visible = true;
                    outlineHiddenRows.Remove(row);
                }
            }
            foreach (var row in hidden)
            {
                if (row.Visible)
                {
                    row.Visible = false;
                    outlineHiddenRows.Add(row);
                }
            }
            Invalidate();
        }

        /// <summary>Removes outline definitions and restores only the rows hidden by the outline.</summary>
        public void ClearRowOutlines()
        {
            if (rowOutlines == null || rowOutlines.Count == 0)
                return;

            rowOutlines.Clear();
            var hidden = outlineHiddenRows.ToArray();
            outlineHiddenRows.Clear();
            foreach (var row in hidden)
            {
                if (row.DataGridView == this && row.Index >= 0)
                    row.Visible = true;
            }
            Invalidate();
        }

        private Rectangle GetRowOutlineButton(int rowIndex, RowOutline group)
        {
            var header = GetCellDisplayRectangle(-1, rowIndex, false);
            int size = Math.Min(12, header.Height - 4);
            if (size < 7 || header.Width < size + 8)
                return Rectangle.Empty;

            int depth = rowOutlines.Values.Count(item => item.First < group.First && group.End <= item.End);
            int inset = Math.Min(header.Width - size - 4, 4 + depth * (size + 2));
            int x = RightToLeft == RightToLeft.Yes ? header.Right - inset - size : header.Left + inset;
            return new Rectangle(x, header.Top + (header.Height - size) / 2, size, size);
        }

        private bool TryToggleRowOutline(Point location)
        {
            var hit = HitTest(location.X, location.Y);
            if (hit.Type != DataGridViewHitTestType.RowHeader || !rowOutlines.TryGetValue(hit.RowIndex, out var group) ||
                !GetRowOutlineButton(hit.RowIndex, group).Contains(location))
                return false;

            SetRowOutlineCollapsed(hit.RowIndex, !group.Collapsed);
            return true;
        }

        private void PaintRowOutlineButton(DataGridViewCellPaintingEventArgs e, RowOutline group)
        {
            var bounds = GetRowOutlineButton(e.RowIndex, group);
            var clip = Rectangle.Intersect(e.ClipBounds, GetCellDisplayRectangle(-1, e.RowIndex, true));
            if (bounds.IsEmpty || !bounds.IntersectsWith(clip))
                return;

            var state = e.Graphics.Save();
            try
            {
                e.Graphics.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                e.Graphics.FillRectangle(SystemBrushes.Window, bounds);
                var pen = SystemPens.WindowText;
                int x = bounds.Left + bounds.Width / 2;
                int y = bounds.Top + bounds.Height / 2;
                e.Graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
                e.Graphics.DrawLine(pen, bounds.Left + 2, y, bounds.Right - 3, y);
                if (group.Collapsed)
                    e.Graphics.DrawLine(pen, x, bounds.Top + 2, x, bounds.Bottom - 3);
            }
            finally
            {
                e.Graphics.Restore(state);
            }
        }
    }
}
