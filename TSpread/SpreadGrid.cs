using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TSpread
{
    public enum SpreadHeaderNotation
    {
        Custom,
        Excel,
        Numeric
    }

    public partial class SpreadGrid : DataGridView
    {
        private static readonly Color CornerSelectionBackColor = Color.FromArgb(205, 223, 213);
        private static readonly Color CornerSelectionForeColor = Color.FromArgb(32, 32, 32);
        private readonly HashSet<DataGridViewColumn> doubleClickSortColumns = new HashSet<DataGridViewColumn>();
        private readonly Dictionary<DataGridViewColumn, DataGridViewAutoSizeColumnMode> frozenColumnSizing =
            new Dictionary<DataGridViewColumn, DataGridViewAutoSizeColumnMode>();
        private SpreadHeaderNotation headerNotation;
        private Point markedCell = new Point(-1, -1);
        private bool autoSizeRowsForWrap;
        private Point? paneHeaderMarker;
        private Point? paneCellMarker;
        private HashSet<int> paneSelectedRows;
        private HashSet<int> paneSelectedColumns;
        private bool paneAllHeadersMarked;
        private bool cornerPressed;
        private bool cornerSelection;
        private bool processingCornerSelection;
        private bool trackPaneHeaderGesture;
        private bool paneHeaderPressed;
        private bool processingPaneHeaderGesture;
        // [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] 属性を追加して、
        // デザイナによるシリアライズ対象外とし、WFO1000 警告を抑制します。
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Func<MouseEventArgs, bool> PaneMouseWheel { get; set; }
        internal event EventHandler CornerSelectionChanged;

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (PaneMouseWheel?.Invoke(e) == true)
                return;

            base.OnMouseWheel(e);
        }

        internal void SetTrackPaneHeaderGesture(bool track)
        {
            trackPaneHeaderGesture = track;
            if (!track)
                paneHeaderPressed = false;
        }

        internal bool IsProcessingPaneHeaderGesture() => processingPaneHeaderGesture;

        internal void SetPaneMarkers(Point address, bool showCellMarker)
        {
            if (paneHeaderMarker != address)
            {
                var previous = paneHeaderMarker ?? CurrentCellAddress;
                paneHeaderMarker = address;
                InvalidateHeaderMarkers(previous);
                InvalidateHeaderMarkers(address);
            }

            Point? next = showCellMarker && address.X >= 0 && address.Y >= 0 ? address : (Point?)null;
            if (paneCellMarker != next)
            {
                var previous = paneCellMarker;
                paneCellMarker = next;
                InvalidatePaneCellMarker(previous);
                InvalidatePaneCellMarker(next);
            }
        }

        private void InvalidatePaneCellMarker(Point? marker)
        {
            if (marker.HasValue && marker.Value.X < Columns.Count && marker.Value.Y < Rows.Count)
                InvalidateCell(marker.Value.X, marker.Value.Y);
        }

        internal bool HasCornerSelection() => cornerSelection;

        internal void SetPaneSelectionMarkers(HashSet<int> selectedRows, HashSet<int> selectedColumns, bool allHeaders)
        {
            if (paneAllHeadersMarked == allHeaders && SameSelectionMarkers(paneSelectedRows, selectedRows) &&
                SameSelectionMarkers(paneSelectedColumns, selectedColumns))
                return;

            paneSelectedRows = selectedRows;
            paneSelectedColumns = selectedColumns;
            paneAllHeadersMarked = allHeaders;
            Invalidate();
        }

        private static bool SameSelectionMarkers(HashSet<int> previous, HashSet<int> next)
        {
            return previous == next || (previous != null && next != null && previous.SetEquals(next));
        }

        public SpreadGrid()
        {
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            MultiSelect = true;
            SelectionMode = DataGridViewSelectionMode.CellSelect;

            if (!SystemInformation.HighContrast)
            {
                EnableHeadersVisualStyles = false;
                var headerBackground = Color.FromArgb(242, 242, 242);
                RowHeadersDefaultCellStyle.BackColor = headerBackground;
                ColumnHeadersDefaultCellStyle.BackColor = headerBackground;
            }
        }

        [Category("動作")]
        [Description("行ヘッダーと列ヘッダーのどちらからでも、行全体または列全体を選択できるようにします。")]
        [DefaultValue(true)]
        public bool SelectRowsAndColumnsByHeader { get; set; } = true;


        /// <summary>Freezes rows above and columns visually before the specified cell.</summary>
        public void FreezePanes(DataGridViewCell cell)
        {
            if (cell == null)
                throw new ArgumentNullException(nameof(cell));
            if (cell.DataGridView != this || cell.RowIndex < 0 || cell.ColumnIndex < 0)
                throw new ArgumentException("The cell must belong to this grid.", nameof(cell));

            var columns = Columns.Cast<DataGridViewColumn>().OrderBy(column => column.DisplayIndex).ToArray();
            int rowIndex = cell.RowIndex;
            int displayIndex = cell.OwningColumn.DisplayIndex;
            UnfreezePanes();

            foreach (var column in columns)
            {
                if (column.DisplayIndex >= displayIndex)
                    break;

                // WinForms does not allow a visible frozen column to use Fill sizing.
                if (column.InheritedAutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
                {
                    frozenColumnSizing.Add(column, column.AutoSizeMode);
                    int width = column.Width;
                    column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    column.Width = width;
                }
                column.Frozen = true;
            }

            for (int i = 0; i < rowIndex; i++)
                Rows[i].Frozen = true;
        }

        /// <summary>Releases frozen rows and columns and restores Fill sizing.</summary>
        public void UnfreezePanes()
        {
            for (int i = Rows.Count - 1; i >= 0; i--)
            {
                if ((Rows.GetRowState(i) & DataGridViewElementStates.Frozen) != 0)
                    Rows[i].Frozen = false;
            }

            foreach (var column in Columns.Cast<DataGridViewColumn>().OrderByDescending(item => item.DisplayIndex))
            {
                if (column.Frozen)
                    column.Frozen = false;
            }

            foreach (var entry in frozenColumnSizing)
                entry.Key.AutoSizeMode = entry.Value;
            frozenColumnSizing.Clear();
        }

        [Category("表示")]
        [Description("行と列のヘッダーの表記を選択します。")]
        [DefaultValue(SpreadHeaderNotation.Custom)]
        public SpreadHeaderNotation HeaderNotation
        {
            get => headerNotation;
            set
            {
                if (!Enum.IsDefined(typeof(SpreadHeaderNotation), value))
                    throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(SpreadHeaderNotation));
                if (headerNotation == value)
                    return;

                headerNotation = value;
                Invalidate();
            }
        }

        [Category("表示")]
        [Description("セルの内容を列幅に合わせて折り返します。")]
        [DefaultValue(false)]
        public bool WrapCellText
        {
            get => DefaultCellStyle.WrapMode == DataGridViewTriState.True;
            set
            {
                DefaultCellStyle.WrapMode = value ? DataGridViewTriState.True : DataGridViewTriState.False;
                const DataGridViewAutoSizeRowsMode wrapSizing = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
                if (value && AutoSizeRowsMode == DataGridViewAutoSizeRowsMode.None)
                {
                    AutoSizeRowsMode = wrapSizing;
                    autoSizeRowsForWrap = true;
                }
                else if (!value && autoSizeRowsForWrap)
                {
                    if (AutoSizeRowsMode == wrapSizing)
                        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
                    autoSizeRowsForWrap = false;
                }
            }
        }

        protected override void OnCurrentCellChanged(EventArgs e)
        {
            var previous = markedCell;
            markedCell = CurrentCellAddress;
            InvalidateHeaderMarkers(previous);
            InvalidateHeaderMarkers(markedCell);
            base.OnCurrentCellChanged(e);
        }

        protected override void OnSelectionChanged(EventArgs e)
        {
            if (cornerSelection && !processingCornerSelection)
                SetCornerSelection(false);

            base.OnSelectionChanged(e);
        }

        private void SetCornerSelection(bool selected)
        {
            if (cornerSelection == selected)
                return;

            cornerSelection = selected;
            Invalidate();
            CornerSelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private void InvalidateHeaderMarkers(Point address)
        {
            if (ColumnHeadersVisible && address.X >= 0 && address.X < Columns.Count)
                InvalidateCell(address.X, -1);
            if (RowHeadersVisible && address.Y >= 0 && address.Y < Rows.Count)
                InvalidateCell(-1, address.Y);
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            if (e.Handled || (e.RowIndex < 0 && e.ColumnIndex < 0))
                return;

            var address = paneHeaderMarker ?? CurrentCellAddress;
            bool allHeaders = cornerSelection || paneAllHeadersMarked;
            bool isRowHeader = e.ColumnIndex == -1;
            bool columnMarker = e.RowIndex == -1 && e.ColumnIndex == address.X;
            bool rowMarker = isRowHeader && e.RowIndex == address.Y;
            bool selectedColumnHeader = allHeaders && e.RowIndex == -1;
            bool selectedRowHeader = allHeaders && e.ColumnIndex == -1;
            bool cellMarker = paneCellMarker == new Point(e.ColumnIndex, e.RowIndex);
            bool highContrast = SystemInformation.HighContrast;
            bool uniformCornerColor = !highContrast && (selectedColumnHeader || selectedRowHeader);
            bool paneRowSelection = e.RowIndex >= 0 && paneSelectedRows?.Contains(e.RowIndex) == true;
            bool paneColumnSelection = e.ColumnIndex >= 0 && paneSelectedColumns?.Contains(e.ColumnIndex) == true;
            bool paneSelection = paneRowSelection || paneColumnSelection;
            bool overlay = !highContrast && !uniformCornerColor &&
                (paneSelection ||
                 (e.RowIndex >= 0 && (Rows.GetRowState(e.RowIndex) & DataGridViewElementStates.Selected) != 0) ||
                 (e.ColumnIndex >= 0 && Columns[e.ColumnIndex].Selected));
            var headerLabel = GetHeaderLabel(e.ColumnIndex, e.RowIndex);
            bool merged = PaintMergedCell(e, uniformCornerColor);
            RowOutline outline = null;
            if (isRowHeader)
                rowOutlines.TryGetValue(e.RowIndex, out outline);
            bool drawColumnLine = columnMarker || (highContrast && (selectedColumnHeader || paneRowSelection));
            bool drawRowLine = rowMarker || (highContrast && (selectedRowHeader || paneColumnSelection));
            if (!isRowHeader && !merged && !uniformCornerColor && !overlay && !drawColumnLine && !drawRowLine && !cellMarker && headerLabel == null)
                return;

            if (!merged)
                PaintCellContent(e, headerLabel, uniformCornerColor);
            if (overlay)
            {
                using (var tint = new SolidBrush(Color.FromArgb(48, Color.SeaGreen)))
                    e.Graphics.FillRectangle(tint, Rectangle.Intersect(e.CellBounds, e.ClipBounds));
            }

            if (drawColumnLine)
            {
                var marker = e.CellBounds;
                marker.Height = Math.Min(3, marker.Height);
                marker.Y = e.CellBounds.Bottom - marker.Height;

                using (var brush = new SolidBrush(highContrast ? SystemColors.Highlight : Color.SeaGreen))
                    e.Graphics.FillRectangle(brush, Rectangle.Intersect(marker, e.ClipBounds));
            }

            if (drawRowLine)
            {
                var marker = e.CellBounds;
                marker.Width = Math.Min(3, marker.Width);
                if (RightToLeft != RightToLeft.Yes)
                    marker.X = e.CellBounds.Right - marker.Width;

                using (var brush = new SolidBrush(highContrast ? SystemColors.Highlight : Color.SeaGreen))
                    e.Graphics.FillRectangle(brush, Rectangle.Intersect(marker, e.ClipBounds));
            }

            if (cellMarker)
            {
                var bounds = Rectangle.Inflate(e.CellBounds, -1, -1);
                if (bounds.Width > 0 && bounds.Height > 0)
                {
                    var state = e.Graphics.Save();
                    try
                    {
                        e.Graphics.SetClip(Rectangle.Intersect(e.CellBounds, e.ClipBounds), CombineMode.Intersect);
                        using (var pen = new Pen(highContrast ? SystemColors.Highlight : Color.SeaGreen, 2))
                            e.Graphics.DrawRectangle(pen, bounds);
                    }
                    finally
                    {
                        e.Graphics.Restore(state);
                    }
                }
            }

            if (outline != null)
                PaintRowOutlineButton(e, outline);

            e.Handled = true;
        }

        private void PaintCellContent(DataGridViewCellPaintingEventArgs e, string headerLabel, bool uniformCornerColor)
        {
            var parts = e.PaintParts;
            if (e.ColumnIndex == -1)
                parts &= ~DataGridViewPaintParts.ContentBackground;
            if (headerLabel != null)
            {
                parts &= ~DataGridViewPaintParts.ContentForeground;
                if (e.RowIndex == -1)
                    parts &= ~DataGridViewPaintParts.ContentBackground;
            }

            var style = e.CellStyle;
            var foreColor = style.ForeColor;
            var selectionForeColor = style.SelectionForeColor;
            try
            {
                if (uniformCornerColor)
                {
                    using (var background = new SolidBrush(CornerSelectionBackColor))
                        e.Graphics.FillRectangle(background, Rectangle.Intersect(e.CellBounds, e.ClipBounds));
                    parts &= ~(DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground);
                    style.ForeColor = CornerSelectionForeColor;
                    style.SelectionForeColor = CornerSelectionForeColor;
                }

                e.Paint(e.ClipBounds, parts);
                if (headerLabel != null && (e.PaintParts & DataGridViewPaintParts.ContentForeground) != 0)
                    PaintHeaderLabel(e, headerLabel);
            }
            finally
            {
                if (uniformCornerColor)
                {
                    style.ForeColor = foreColor;
                    style.SelectionForeColor = selectionForeColor;
                }
            }
        }

        protected virtual void PaintHeaderLabel(DataGridViewCellPaintingEventArgs e, string label)
        {
            var bounds = Rectangle.Inflate(e.CellBounds, -3, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            var state = e.Graphics.Save();
            try
            {
                e.Graphics.SetClip(Rectangle.Intersect(e.CellBounds, e.ClipBounds), CombineMode.Intersect);
                Color color = (e.State & DataGridViewElementStates.Selected) != 0 && !EnableHeadersVisualStyles
                    ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
                if (e.RowIndex == -1)
                {
                    var direction = Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection;
                    if (direction != SortOrder.None && bounds.Width > 12)
                    {
                        bool rtl = RightToLeft == RightToLeft.Yes;
                        int x = rtl ? bounds.Left + 4 : bounds.Right - 5;
                        int y = bounds.Top + bounds.Height / 2;
                        int tip = direction == SortOrder.Ascending ? -2 : 2;
                        using (var glyph = new SolidBrush(color))
                            e.Graphics.FillPolygon(glyph, new[] { new Point(x - 4, y - tip),
                                new Point(x + 4, y - tip), new Point(x, y + tip) });
                        if (rtl)
                            bounds.X += 11;
                        bounds.Width -= 11;
                    }
                }

                TextRenderer.DrawText(e.Graphics, label, e.CellStyle.Font, bounds, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
            }
            finally
            {
                e.Graphics.Restore(state);
            }
        }

        private string GetHeaderLabel(int columnIndex, int rowIndex)
        {
            if (HeaderNotation == SpreadHeaderNotation.Custom)
                return null;
            if (columnIndex == -1 && rowIndex >= 0)
                return (rowIndex + 1).ToString(CultureInfo.InvariantCulture);
            if (rowIndex != -1 || columnIndex < 0)
                return null;

            int position = Columns[columnIndex].DisplayIndex + 1;
            if (HeaderNotation == SpreadHeaderNotation.Numeric)
                return position.ToString(CultureInfo.InvariantCulture);

            string label = "";
            while (position > 0)
            {
                position--;
                label = (char)('A' + position % 26) + label;
                position /= 26;
            }
            return label;
        }

        protected override void OnColumnDisplayIndexChanged(DataGridViewColumnEventArgs e)
        {
            base.OnColumnDisplayIndexChanged(e);
            if (HeaderNotation != SpreadHeaderNotation.Custom && ColumnHeadersVisible)
                Invalidate(new Rectangle(0, 0, ClientSize.Width, ColumnHeadersHeight + 2));
        }

        public void SetSelectionMode(DataGridViewSelectionMode mode)
        {
            if (IsColumnSelectionMode(mode))
            {
                foreach (DataGridViewColumn column in Columns)
                    UseDoubleClickSort(column);
            }

            SelectionMode = mode;
        }

        private static bool IsColumnSelectionMode(DataGridViewSelectionMode mode)
        {
            return mode == DataGridViewSelectionMode.ColumnHeaderSelect || mode == DataGridViewSelectionMode.FullColumnSelect;
        }

        private void UseDoubleClickSort(DataGridViewColumn column)
        {
            if (column.SortMode != DataGridViewColumnSortMode.Automatic)
                return;

            column.SortMode = DataGridViewColumnSortMode.Programmatic;
            doubleClickSortColumns.Add(column);
        }

        protected override void WndProc(ref Message m)
        {
            const int wmMouseMove = 0x0200;
            const int wmLeftButtonDown = 0x0201;
            const int wmLeftButtonUp = 0x0202;
            const int wmLeftButtonDoubleClick = 0x0203;
            const int mkLeftButton = 0x0001;

            int message = m.Msg;
            bool pressed = message == wmLeftButtonDown || message == wmLeftButtonDoubleClick;
            if (pressed)
            {
                var hit = HitTestMouseMessage(m);
                cornerPressed = MultiSelect && Rows.Count > 0 && Columns.Count > 0 &&
                    hit == DataGridViewHitTestType.TopLeftHeader;
                paneHeaderPressed = trackPaneHeaderGesture && (cornerPressed ||
                    hit == DataGridViewHitTestType.RowHeader || hit == DataGridViewHitTestType.ColumnHeader);
            }

            bool wasProcessingCorner = processingCornerSelection;
            bool wasProcessingHeader = processingPaneHeaderGesture;
            bool gestureMessage = pressed || message == wmLeftButtonUp ||
                (message == wmMouseMove && (m.WParam.ToInt64() & mkLeftButton) != 0);
            processingCornerSelection |= cornerPressed && gestureMessage;
            processingPaneHeaderGesture |= paneHeaderPressed && gestureMessage;
            try
            {
                base.WndProc(ref m);
                if (pressed && cornerPressed)
                    SetCornerSelection(true);
            }
            finally
            {
                processingCornerSelection = wasProcessingCorner;
                processingPaneHeaderGesture = wasProcessingHeader;
                if (message == wmLeftButtonUp)
                {
                    paneHeaderPressed = false;
                    cornerPressed = false;
                }
            }
        }

        private DataGridViewHitTestType HitTestMouseMessage(Message message)
        {
            long position = message.LParam.ToInt64();
            return HitTest(unchecked((short)position), unchecked((short)(position >> 16))).Type;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (TryToggleRowOutline(e.Location))
                    return;

                var hit = HitTest(e.X, e.Y);
                if (hit.Type == DataGridViewHitTestType.ColumnHeader)
                {
                    UseDoubleClickSort(Columns[hit.ColumnIndex]);
                    if (SelectRowsAndColumnsByHeader && SelectionMode != DataGridViewSelectionMode.ColumnHeaderSelect)
                        SetSelectionMode(DataGridViewSelectionMode.ColumnHeaderSelect);
                }
                else if (hit.Type == DataGridViewHitTestType.RowHeader && SelectRowsAndColumnsByHeader &&
                         SelectionMode != DataGridViewSelectionMode.RowHeaderSelect)
                {
                    SetSelectionMode(DataGridViewSelectionMode.RowHeaderSelect);
                }
            }

            base.OnMouseDown(e);
        }

        protected override void OnColumnHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.ColumnIndex >= 0)
            {
                var column = Columns[e.ColumnIndex];
                if (expandedHeaderLayout)
                {
                    SortExpandedHeader(e.ColumnIndex, e.Y);
                }
                else if (column.SortMode == DataGridViewColumnSortMode.Programmatic &&
                    doubleClickSortColumns.Contains(column) && CanSortWithHeader(column))
                {
                    bool descending = SortedColumn == column && SortOrder == SortOrder.Ascending;
                    Sort(column, descending ? ListSortDirection.Descending : ListSortDirection.Ascending);
                    column.HeaderCell.SortGlyphDirection = descending ? SortOrder.Descending : SortOrder.Ascending;
                }
            }

            base.OnColumnHeaderMouseDoubleClick(e);
        }

        private bool CanSortWithHeader(DataGridViewColumn column)
        {
            if (HasLogicalRows || rowOutlines.Count != 0)
                return false;

            if (DataSource == null)
                return !VirtualMode;

            return column.IsDataBound && BindingContext != null &&
                BindingContext[DataSource, DataMember] is CurrencyManager manager &&
                manager.List is IBindingList list && list.SupportsSorting;
        }

        protected override void OnColumnRemoved(DataGridViewColumnEventArgs e)
        {
            ClearMerges();
            doubleClickSortColumns.Remove(e.Column);
            frozenColumnSizing.Remove(e.Column);
            base.OnColumnRemoved(e);
        }

        public DataGridViewColumn AddTypedColumn(string name, string headerText,
            SpreadCellType cellType = SpreadCellType.Text, string format = null)
        {
            DataGridViewColumn column;
            switch (cellType)
            {
                case SpreadCellType.Text:
                    column = new DataGridViewTextBoxColumn { ValueType = typeof(string) };
                    break;
                case SpreadCellType.Button:
                    column = new DataGridViewButtonColumn { ReadOnly = true };
                    break;
                case SpreadCellType.CheckBox:
                    column = new DataGridViewCheckBoxColumn();
                    break;
                case SpreadCellType.ComboBox:
                    column = new DataGridViewComboBoxColumn();
                    break;
                case SpreadCellType.Date:
                    column = new SpreadDateColumn();
                    break;
                case SpreadCellType.Number:
                    column = new SpreadNumberColumn();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(cellType));
            }

            column.Name = name;
            column.HeaderText = headerText;
            if (format != null)
                column.DefaultCellStyle.Format = format;
            if (IsColumnSelectionMode(SelectionMode))
                UseDoubleClickSort(column);

            Columns.Add(column);
            return column;
        }

        [Category("動作")]
        [Description("コピー、貼り付け、切り取りの対象に非表示列を含めます。")]
        [DefaultValue(false)]
        public bool IncludeHiddenColumnsInClipboard { get; set; }

        public override DataObject GetClipboardContent()
        {
            if (ClipboardCopyMode == DataGridViewClipboardCopyMode.Disable ||
                (!IncludeHiddenColumnsInClipboard && mergedRanges.Count == 0))
                return base.GetClipboardContent();

            return GetClipboardContent(GetClipboardCells());
        }

        public int PasteText(string text)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));

            var start = CurrentCell;
            if (start == null || ReadOnly || IsCurrentCellInEditMode)
                return 0;

            var columns = Columns.Cast<DataGridViewColumn>()
                .Where(column => (column.Visible || IncludeHiddenColumnsInClipboard) &&
                                 column.DisplayIndex >= start.OwningColumn.DisplayIndex)
                .OrderBy(column => column.DisplayIndex)
                .ToArray();
            var changes = new List<KeyValuePair<DataGridViewCell, object>>();
            int rowIndex = start.RowIndex;

            foreach (var values in ParseTabSeparatedText(text))
            {
                while (rowIndex < Rows.Count && !Rows[rowIndex].Visible)
                    rowIndex++;
                if (rowIndex >= Rows.Count || rowIndex == NewRowIndex)
                    break;

                for (int i = 0; i < values.Count && i < columns.Length; i++)
                {
                    var cell = Rows[rowIndex].Cells[columns[i].Index];
                    if (cell.ReadOnly || IsCoveredByMerge(cell.ColumnIndex, cell.RowIndex) ||
                        !CanEditExpandedCell(cell.ColumnIndex, cell.RowIndex))
                        continue;

                    var style = cell.InheritedStyle;
                    object formattedValue = values[i];
                    if (!cell.FormattedValueType.IsInstanceOfType(formattedValue))
                    {
                        var culture = style.FormatProvider as CultureInfo ?? CultureInfo.CurrentCulture;
                        formattedValue = TypeDescriptor.GetConverter(cell.FormattedValueType)
                            .ConvertFrom(null, culture, formattedValue);
                    }
                    var value = cell.ParseFormattedValue(formattedValue, style, null, null);
                    changes.Add(new KeyValuePair<DataGridViewCell, object>(cell, value));
                }
                rowIndex++;
            }

            foreach (var change in changes)
                change.Key.Value = change.Value;

            return changes.Count;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool cut = keyData == (Keys.Control | Keys.X);
            if ((!cut && keyData != (Keys.Control | Keys.V)) || ReadOnly || IsCurrentCellInEditMode ||
                (cut ? ClipboardCopyMode == DataGridViewClipboardCopyMode.Disable : CurrentCell == null))
                return base.ProcessCmdKey(ref msg, keyData);

            try
            {
                if (cut)
                {
                    var cells = GetClipboardCells();
                    var content = GetClipboardContent(cells);
                    if (content != null)
                    {
                        Clipboard.SetDataObject(content, true);
                        foreach (var cell in cells)
                        {
                            if (cell.DataGridView == this && !cell.ReadOnly && !cell.OwningRow.IsNewRow &&
                                !IsCoveredByMerge(cell.ColumnIndex, cell.RowIndex) &&
                                CanEditExpandedCell(cell.ColumnIndex, cell.RowIndex))
                            {
                                cell.Value = cell.OwningColumn.IsDataBound && cell.OwningRow.DataBoundItem is DataRowView
                                    ? cell.InheritedStyle.DataSourceNullValue
                                    : null;
                            }
                        }
                    }
                }
                else if (Clipboard.ContainsText())
                    PasteText(Clipboard.GetText());
            }
            catch (Exception ex) when (ex is ExternalException || ex is FormatException ||
                                       ex is ArgumentException || ex is InvalidOperationException ||
                                       ex is NotSupportedException || ex is OverflowException)
            {
                MessageBox.Show(this, ex.Message, cut ? "切り取りエラー" : "貼り付けエラー",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return true;
        }

        private HashSet<DataGridViewCell> GetClipboardCells()
        {
            var cells = new HashSet<DataGridViewCell>(SelectedCells.Cast<DataGridViewCell>()
                .Where(cell => cell.OwningRow.Visible && cell.OwningColumn.Visible));
            if (!IncludeHiddenColumnsInClipboard || cells.Count == 0)
                return cells;

            var hiddenColumns = Columns.Cast<DataGridViewColumn>().Where(column => !column.Visible).ToArray();
            foreach (var row in cells.GroupBy(cell => cell.OwningRow).ToArray())
            {
                int first = row.Min(cell => cell.OwningColumn.DisplayIndex);
                int last = row.Max(cell => cell.OwningColumn.DisplayIndex);
                foreach (var column in hiddenColumns)
                {
                    if (row.Key.Selected || (column.DisplayIndex >= first && column.DisplayIndex <= last))
                        cells.Add(row.Key.Cells[column.Index]);
                }
            }
            return cells;
        }

        private DataObject GetClipboardContent(HashSet<DataGridViewCell> cells)
        {
            if (!cells.Any(cell => !cell.OwningColumn.Visible || IsCoveredByMerge(cell.ColumnIndex, cell.RowIndex)))
                return base.GetClipboardContent();

            int firstColumn = cells.Min(cell => cell.OwningColumn.DisplayIndex);
            int lastColumn = cells.Max(cell => cell.OwningColumn.DisplayIndex);
            var columns = Columns.Cast<DataGridViewColumn>()
                .Where(column => (column.Visible || IncludeHiddenColumnsInClipboard) &&
                                 column.DisplayIndex >= firstColumn && column.DisplayIndex <= lastColumn)
                .OrderBy(column => column.DisplayIndex).ToArray();
            int firstRow = cells.Min(cell => cell.RowIndex);
            int lastRow = cells.Max(cell => cell.RowIndex);
            bool alwaysHeaders = ClipboardCopyMode == DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
            bool autoHeaders = ClipboardCopyMode == DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;
            bool columnHeaders = alwaysHeaders || (autoHeaders && columns.Any(column => column.Selected));
            bool rowHeaders = alwaysHeaders || (autoHeaders && cells.Any(cell => cell.OwningRow.Selected));
            var lines = new List<string>();

            if (columnHeaders)
                lines.Add((rowHeaders ? "\t" : "") + string.Join("\t", columns.Select(column => QuoteClipboardField(column.HeaderText))));

            for (int i = firstRow; i <= lastRow; i++)
            {
                var row = Rows[i];
                if (!row.Visible)
                    continue;

                var values = columns.Select(column =>
                {
                    var cell = row.Cells[column.Index];
                    return cells.Contains(cell) && !IsCoveredByMerge(column.Index, i)
                        ? QuoteClipboardField(cell.EditedFormattedValue) : "";
                });
                lines.Add((rowHeaders ? QuoteClipboardField(row.HeaderCell.EditedFormattedValue) + "\t" : "") +
                    string.Join("\t", values));
            }

            string text = string.Join("\r\n", lines);
            var content = new DataObject();
            content.SetData(DataFormats.UnicodeText, text);
            return content;
        }

        private static string QuoteClipboardField(object value)
        {
            string text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
            return text.IndexOfAny(new[] { '\t', '\r', '\n', '"' }) >= 0
                ? "\"" + text.Replace("\"", "\"\"") + "\""
                : text;
        }

        private static IEnumerable<List<string>> ParseTabSeparatedText(string text)
        {
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            bool fieldStarted = false;

            for (int i = 0; i < text.Length; i++)
            {
                char character = text[i];
                if (quoted)
                {
                    if (character != '"')
                        field.Append(character);
                    else if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                        quoted = false;
                }
                else if (character == '"' && !fieldStarted)
                {
                    quoted = true;
                    fieldStarted = true;
                }
                else if (character == '\t' || character == '\r' || character == '\n')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    fieldStarted = false;
                    if (character != '\t')
                    {
                        if (character == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                            i++;
                        yield return row;
                        row = new List<string>();
                    }
                }
                else
                {
                    field.Append(character);
                    fieldStarted = true;
                }
            }

            if (quoted)
                throw new FormatException("貼り付けデータの引用符が閉じられていません。");

            if (fieldStarted || row.Count > 0 || text.Length == 0)
            {
                row.Add(field.ToString());
                yield return row;
            }
        }
    }

}
