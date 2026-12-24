using System;
using System.Collections.Generic;
using System.ComponentModel;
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
        private string[] rowOutlineKeys = Array.Empty<string>();
        private bool rebuildingBoundOutlines;
        internal event EventHandler RowOutlinesChanged;

        internal int GetRowOutlineDepth() => rowOutlines.Values.Select(GetOutlineLevel).DefaultIfEmpty(-1).Max() + 1;

        /// <summary>Groups consecutive bound rows by source property names, from outermost to innermost.
        /// The first row of each group is its summary. Null keys do not start groups.
        /// Pass no names to disable automatic grouping.</summary>
        public void SetRowOutlineKeys(params string[] propertyNames)
        {
            if (propertyNames == null)
                throw new ArgumentNullException(nameof(propertyNames));
            if (propertyNames.Any(string.IsNullOrWhiteSpace) ||
                propertyNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != propertyNames.Length)
                throw new ArgumentException("空のキー名や重複するキー名は指定できません。", nameof(propertyNames));
            if (propertyNames.Length > 0 && (VirtualMode || HasLogicalRows))
                throw new InvalidOperationException("アウトラインは仮想モードや論理行レイアウトでは使用できません。");

            var properties = GetOutlineCurrencyManager()?.GetItemProperties();
            if (properties != null && propertyNames.Any(name => properties.Find(name, true) == null))
                throw new ArgumentException("バインド元に存在するキー名を指定してください。", nameof(propertyNames));

            rowOutlineKeys = (string[])propertyNames.Clone();
            if (rowOutlineKeys.Length == 0)
                ClearRowOutlines();
            else
                RebuildBoundRowOutlines(resetState: true);
        }

        /// <summary>Adds an outline to the current row order. For bound grids, call after binding completes.
        /// The first row is the summary and the following rows are details.</summary>
        public void AddRowOutline(int summaryRowIndex, int rowCount)
        {
            if (rowOutlineKeys.Length != 0)
                throw new InvalidOperationException("手動で設定するには、アウトラインキーを解除してください。");
            if (VirtualMode || HasLogicalRows)
                throw new InvalidOperationException("アウトラインは仮想モードや論理行レイアウトでは使用できません。");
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
            RowOutlinesChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Shows or hides the detail rows without changing the state of nested outlines.</summary>
        public void SetRowOutlineCollapsed(int summaryRowIndex, bool collapsed)
        {
            if (!rowOutlines.TryGetValue(summaryRowIndex, out var group))
                throw new ArgumentOutOfRangeException(nameof(summaryRowIndex));

            ApplyRowOutlineState(item => item == group ? collapsed : item.Collapsed);
        }

        /// <summary>Shows the specified outline level. Level 1 shows top-level summaries; depth plus one shows all details.</summary>
        public void ShowRowOutlineLevel(int level)
        {
            if (level < 1 || level > GetRowOutlineDepth() + 1)
                throw new ArgumentOutOfRangeException(nameof(level));

            ApplyRowOutlineState(group => GetOutlineLevel(group) + 1 >= level);
        }

        private void ApplyRowOutlineState(Func<RowOutline, bool> shouldCollapse)
        {
            var groups = rowOutlines.Values.ToArray();
            var collapsedGroups = groups.Where(shouldCollapse).OrderBy(item => item.First).ToArray();
            var collapsedSet = new HashSet<RowOutline>(collapsedGroups);
            if (groups.All(item => item.Collapsed == collapsedSet.Contains(item)))
                return;

            var hidden = new HashSet<DataGridViewRow>();
            int coveredEnd = 0;
            foreach (var item in collapsedGroups)
            {
                for (int i = Math.Max(coveredEnd, item.First + 1); i < item.End; i++)
                    hidden.Add(Rows[i]);
                coveredEnd = Math.Max(coveredEnd, item.End);
            }

            int currentRow = GetRowHiddenByOutline(hidden);
            if (currentRow >= 0)
            {
                if (!EndEdit())
                    return;
                if (!HasSameRowOutlines(groups))
                    return;

                currentRow = GetRowHiddenByOutline(hidden);
                if (currentRow >= 0)
                {
                    int target = collapsedGroups.First(item => item.First < currentRow && currentRow < item.End).First;
                    while (target >= 0 && (!Rows[target].Visible || hidden.Contains(Rows[target])))
                        target--;
                    if (target < 0 && DataSource != null)
                    {
                        for (int i = currentRow + 1; i < DataRowCount && target < 0; i++)
                        {
                            if (Rows[i].Visible && !hidden.Contains(Rows[i]))
                                target = i;
                        }
                    }

                    var column = CurrentCell?.OwningColumn ?? Columns.GetFirstColumn(DataGridViewElementStates.Visible);
                    if (DataSource != null && (target < 0 || column == null))
                        return;

                    CurrentCell = target < 0 || column == null ? null : this[column.Index, target];
                    if (!HasSameRowOutlines(groups))
                        return;
                    var manager = GetOutlineCurrencyManager();
                    if (manager != null && manager.Position >= 0 && manager.Position < DataRowCount &&
                        hidden.Contains(Rows[manager.Position]))
                        manager.Position = target;
                    if (!HasSameRowOutlines(groups) || GetRowHiddenByOutline(hidden) >= 0)
                        return;
                }
            }

            foreach (var group in groups)
                group.Collapsed = collapsedSet.Contains(group);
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
            RowOutlinesChanged?.Invoke(this, EventArgs.Empty);
        }

        private int GetRowHiddenByOutline(HashSet<DataGridViewRow> hidden)
        {
            var cell = CurrentCell;
            if (cell != null && hidden.Contains(cell.OwningRow))
                return cell.RowIndex;

            // A bound grid cannot hide the row at the binding manager's current position.
            var manager = GetOutlineCurrencyManager();
            if (manager != null &&
                manager.Position >= 0 && manager.Position < DataRowCount && hidden.Contains(Rows[manager.Position]))
                return manager.Position;

            return -1;
        }

        private CurrencyManager GetOutlineCurrencyManager() => DataSource == null || BindingContext == null
            ? null : BindingContext[DataSource, DataMember] as CurrencyManager;

        protected override void OnDataBindingComplete(DataGridViewBindingCompleteEventArgs e)
        {
            if (rowOutlineKeys?.Length > 0)
                RebuildBoundRowOutlines(resetState: e.ListChangedType == ListChangedType.Reset ||
                    e.ListChangedType == ListChangedType.ItemMoved);
            else if (e.ListChangedType == ListChangedType.Reset || e.ListChangedType == ListChangedType.ItemMoved)
                ClearRowOutlines();

            base.OnDataBindingComplete(e);
        }

        private void RebuildBoundRowOutlines(bool resetState)
        {
            if (rebuildingBoundOutlines)
                return;

            rebuildingBoundOutlines = true;
            try
            {
                var next = new List<RowOutline>();
                var manager = GetOutlineCurrencyManager();
                if (manager != null && !VirtualMode && !HasLogicalRows && DataRowCount > 1)
                {
                    var properties = manager.GetItemProperties();
                    var keys = rowOutlineKeys.Select(name => properties.Find(name, true)).ToArray();
                    if (keys.All(key => key != null))
                    {
                        var items = new object[DataRowCount];
                        for (int row = 0; row < items.Length; row++)
                            items[row] = Rows[row].DataBoundItem;
                        CollectBoundRowOutlines(items, keys, 0, 0, items.Length, next);
                    }
                }

                if (!resetState && next.Count == rowOutlines.Count && next.All(group =>
                    rowOutlines.TryGetValue(group.First, out var existing) && existing.End == group.End))
                    return;

                ClearRowOutlines();
                if (next.Count == 0)
                    return;

                foreach (DataGridViewColumn column in Columns)
                    UseDoubleClickSort(column);
                foreach (var group in next)
                    rowOutlines.Add(group.First, group);
                Invalidate();
                RowOutlinesChanged?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                rebuildingBoundOutlines = false;
            }
        }

        private static void CollectBoundRowOutlines(object[] items, PropertyDescriptor[] keys, int level,
            int first, int end, List<RowOutline> groups)
        {
            if (level >= keys.Length)
                return;

            var key = keys[level];
            while (first < end - 1)
            {
                var value = items[first] == null ? null : key.GetValue(items[first]);
                int next = first + 1;
                if (value != null && value != DBNull.Value)
                {
                    while (next < end && items[next] != null && Equals(value, key.GetValue(items[next])))
                        next++;

                    if (next - first > 1)
                    {
                        groups.Add(new RowOutline { First = first, End = next });
                        CollectBoundRowOutlines(items, keys, level + 1, first + 1, next, groups);
                    }
                }
                first = next;
            }
        }

        private bool HasSameRowOutlines(RowOutline[] groups)
        {
            return rowOutlines.Count == groups.Length && groups.All(item =>
                rowOutlines.TryGetValue(item.First, out var current) && current == item);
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
            RowOutlinesChanged?.Invoke(this, EventArgs.Empty);
        }

        private int GetOutlineLevel(RowOutline group)
        {
            return rowOutlines.Values.Count(item => item.First < group.First && group.End <= item.End);
        }

        internal bool TryGetRowOutline(int rowIndex, out int level, out bool collapsed)
        {
            bool found = rowOutlines.TryGetValue(rowIndex, out var group);
            level = found ? GetOutlineLevel(group) : 0;
            collapsed = found && group.Collapsed;
            return found;
        }
    }
}
