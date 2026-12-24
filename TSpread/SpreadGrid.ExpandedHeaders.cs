using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace TSpread
{
    public partial class SpreadGrid
    {
        private bool expandedHeaderLayout;
        private int originalColumnHeaderHeight;
        private DataGridViewColumnHeadersHeightSizeMode originalColumnHeaderSizeMode;

        private int GetExpandedHeaderHeight(int levels)
        {
            if (levels == 1)
                return ColumnHeadersHeight;

            int bandHeight = Math.Max(ColumnHeadersHeight, (ColumnHeadersDefaultCellStyle.Font ?? Font).Height + 6);
            if (levels > 32768 / bandHeight)
                throw new ArgumentException("展開行数が列ヘッダーの高さの上限を超えています。");
            return levels * bandHeight;
        }

        private void SetExpandedHeaderLayout(int levels, int height)
        {
            if (levels <= 1)
                return;

            originalColumnHeaderHeight = ColumnHeadersHeight;
            originalColumnHeaderSizeMode = ColumnHeadersHeightSizeMode;
            expandedHeaderLayout = true;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            ColumnHeadersHeight = height;
        }

        private void RestoreExpandedHeaderLayout(bool restoreSize)
        {
            if (!expandedHeaderLayout)
                return;

            expandedHeaderLayout = false;
            if (restoreSize)
            {
                ColumnHeadersHeight = originalColumnHeaderHeight;
                ColumnHeadersHeightSizeMode = originalColumnHeaderSizeMode;
            }
        }

        private bool TryGetExpandedRowHeader(int rowIndex, out Rectangle range)
        {
            range = Rectangle.Empty;
            if (!expandedHeaderLayout || rowIndex < 0 || rowIndex >= DataRowCount)
                return false;

            int levels = expandedFields.GetLength(0);
            int first = rowIndex / levels * levels;
            int height = Math.Min(levels, DataRowCount - first);
            range = new Rectangle(-1, first, 1, height);
            return height > 1 && IsMergeLayoutValid(range);
        }

        private string GetExpandedRowHeaderText(int first)
        {
            if (HeaderNotation == SpreadHeaderNotation.Custom && Rows[first].HeaderCell.Value != null)
                return Convert.ToString(Rows[first].HeaderCell.Value, CultureInfo.CurrentCulture);

            return (GetLogicalRowIndex(first) + 1).ToString(CultureInfo.InvariantCulture);
        }

        private string GetExpandedHeaderField(int column, int level)
        {
            string field = column < expandedFields.GetLength(1) ? expandedFields[level, column] : null;
            return field == null ? null : expandedData.Table.Columns[field]?.ColumnName;
        }

        private ListSortDescription GetExpandedHeaderSort()
        {
            var descriptions = ((IBindingListView)expandedData).SortDescriptions;
            return descriptions.Count == 1 ? descriptions[0] : null;
        }

        private void SortExpandedHeader(int column, int y)
        {
            int height = ColumnHeadersHeight;
            if (y < 0 || y >= height)
                return;

            if (TryGetMerge(column, -1, out var range))
                column = range.X;

            int level = (int)(((long)(y + 1) * expandedFields.GetLength(0) - 1) / height);
            string field = GetExpandedHeaderField(column, level);
            if (field == null || field.IndexOf(',') >= 0)
                return;

            var sort = GetExpandedHeaderSort();
            var property = ((ITypedList)expandedData).GetItemProperties(null).Find(field, false);
            if (property == null || !EndEdit())
                return;

            var direction = sort?.PropertyDescriptor.Name == field && sort.SortDirection == ListSortDirection.Ascending
                ? ListSortDirection.Descending : ListSortDirection.Ascending;
            ((IBindingList)expandedData).ApplySort(property, direction);
            Invalidate();
        }

        private void PaintExpandedColumnHeader(DataGridViewCellPaintingEventArgs e, Rectangle range, bool uniformCornerColor)
        {
            var cellBounds = GetCellDisplayRectangle(e.ColumnIndex, -1, true);
            var clip = Rectangle.Intersect(cellBounds, e.ClipBounds);
            if (clip.Width <= 0 || clip.Height <= 0)
                return;

            var bounds = GetMergedDisplayBounds(e.ColumnIndex, -1, range, cellBounds);
            var style = e.CellStyle;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            var backColor = uniformCornerColor ? CornerSelectionBackColor : selected ? style.SelectionBackColor : style.BackColor;
            var foreColor = uniformCornerColor ? CornerSelectionForeColor : selected ? style.SelectionForeColor : style.ForeColor;
            var sort = GetExpandedHeaderSort();
            var state = e.Graphics.Save();
            try
            {
                e.Graphics.SetClip(clip, CombineMode.Intersect);
                using (var background = new SolidBrush(backColor))
                    e.Graphics.FillRectangle(background, clip);
                using (var border = new Pen(GridColor))
                {
                    var fullCell = GetCellDisplayRectangle(e.ColumnIndex, -1, false);
                    int levels = expandedFields.GetLength(0);
                    for (int level = 0; level < levels; level++)
                    {
                        int top = bounds.Top + (int)((long)bounds.Height * level / levels);
                        int bottom = bounds.Top + (int)((long)bounds.Height * (level + 1) / levels);
                        if (bottom <= top)
                            continue;

                        var band = Rectangle.FromLTRB(bounds.Left, top, bounds.Right, bottom);
                        var cellBand = Rectangle.FromLTRB(fullCell.Left, top, fullCell.Right, bottom);
                        DrawMergedBorder(e.Graphics, border, cellBand, range, e.ColumnIndex, -1);
                        string field = GetExpandedHeaderField(range.X, level);
                        var textBounds = Rectangle.Inflate(band, -4, -1);
                        if (field == null || textBounds.Width <= 0 || textBounds.Height <= 0)
                            continue;
                        string caption = expandedData.Table.Columns[field]?.Caption ?? field;
                        if (sort?.PropertyDescriptor.Name == field && textBounds.Width >= 16 && textBounds.Height >= 7)
                        {
                            bool rtl = RightToLeft == RightToLeft.Yes;
                            int x = rtl ? textBounds.Left + 4 : textBounds.Right - 5;
                            int y = textBounds.Top + textBounds.Height / 2;
                            int tip = sort.SortDirection == ListSortDirection.Ascending ? -3 : 3;
                            using (var glyph = new SolidBrush(foreColor))
                                e.Graphics.FillPolygon(glyph,
                                    new[] { new Point(x - 4, y - tip), new Point(x + 4, y - tip), new Point(x, y + tip) });
                            if (rtl)
                                textBounds.X += 11;
                            textBounds.Width -= 11;
                        }
                        TextRenderer.DrawText(e.Graphics, caption, style.Font ?? Font, textBounds, foreColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
                    }
                }
            }
            finally
            {
                e.Graphics.Restore(state);
            }
        }
    }
}
