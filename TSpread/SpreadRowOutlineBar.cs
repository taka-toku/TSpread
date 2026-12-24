using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TSpread
{
    /// <summary>Displays row outline buttons beside a SpreadGrid. Dock it next to the grid in the same container.</summary>
    [ToolboxItem(false)]
    public sealed class SpreadRowOutlineBar : Control
    {
        private const int LevelWidth = 16;
        private readonly SpreadGrid grid;
        private int levelCount;

        public SpreadRowOutlineBar(SpreadGrid grid)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = SystemColors.Control;
            TabStop = false;
            Dock = grid.RightToLeft == RightToLeft.Yes ? DockStyle.Right : DockStyle.Left;
            grid.RowOutlinesChanged += UpdateOutlineLayout;
            grid.Scroll += RefreshRows;
            grid.Layout += RefreshRows;
            grid.RowHeightChanged += RefreshRows;
            grid.RowStateChanged += RefreshRows;
            grid.ColumnHeadersHeightChanged += RefreshRows;
            grid.LocationChanged += RefreshRows;
            grid.RightToLeftChanged += UpdateOutlineLayout;
            grid.Disposed += OnGridDisposed;
            UpdateOutlineLayout(grid, EventArgs.Empty);
        }

        private void UpdateOutlineLayout(object sender, EventArgs e)
        {
            int depth = grid.GetRowOutlineDepth();
            levelCount = depth == 0 ? 0 : depth + 1;
            Dock = grid.RightToLeft == RightToLeft.Yes ? DockStyle.Right : DockStyle.Left;
            Width = levelCount == 0 ? 0 : levelCount * LevelWidth + 8;
            Invalidate();
        }

        private void RefreshRows(object sender, EventArgs e) => Invalidate();

        private void OnGridDisposed(object sender, EventArgs e) => Dispose();

        private Rectangle GetLevelButtonBounds(int level, int yOffset)
        {
            int height = Math.Min(LevelWidth, grid.ColumnHeadersHeight - 2);
            if (!grid.ColumnHeadersVisible || height <= 0)
                return Rectangle.Empty;

            int x = 4 + (level - 1) * LevelWidth;
            if (grid.RightToLeft == RightToLeft.Yes)
                x = Width - x - LevelWidth;
            return new Rectangle(x, yOffset + (grid.ColumnHeadersHeight - height) / 2, LevelWidth, height);
        }

        private Rectangle GetButtonBounds(int row, int level, int yOffset, out Rectangle clip)
        {
            var full = grid.GetRowDisplayRectangle(row, false);
            var visible = grid.GetRowDisplayRectangle(row, true);
            visible.Offset(0, yOffset);
            clip = Rectangle.Intersect(ClientRectangle, new Rectangle(0, visible.Y, Width, visible.Height));
            int size = Math.Min(12, full.Height - 4);
            if (size < 7 || clip.Height <= 0)
                return Rectangle.Empty;

            int x = 4 + level * LevelWidth;
            if (grid.RightToLeft == RightToLeft.Yes)
                x = Width - x - size;
            return new Rectangle(x, full.Top + yOffset + (full.Height - size) / 2, size, size);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width == 0 || !grid.IsHandleCreated || !grid.Visible)
                return;

            int yOffset = PointToClient(grid.PointToScreen(Point.Empty)).Y;
            for (int level = 1; level <= levelCount; level++)
            {
                var button = GetLevelButtonBounds(level, yOffset);
                if (!button.IntersectsWith(e.ClipRectangle))
                    continue;

                ControlPaint.DrawButton(e.Graphics, button, ButtonState.Flat);
                TextRenderer.DrawText(e.Graphics, level.ToString(), Font, button, SystemColors.ControlText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            const DataGridViewElementStates displayed = DataGridViewElementStates.Displayed;
            for (int row = grid.Rows.GetFirstRow(displayed); row >= 0; row = grid.Rows.GetNextRow(row, displayed))
            {
                if (!grid.TryGetRowOutline(row, out int level, out bool collapsed))
                    continue;

                var button = GetButtonBounds(row, level, yOffset, out var clip);
                if (!button.IntersectsWith(clip) || !button.IntersectsWith(e.ClipRectangle))
                    continue;

                var state = e.Graphics.Save();
                try
                {
                    e.Graphics.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                    ControlPaint.DrawButton(e.Graphics, button, ButtonState.Flat);
                    int x = button.Left + button.Width / 2;
                    int y = button.Top + button.Height / 2;
                    e.Graphics.DrawLine(SystemPens.ControlText, button.Left + 2, y, button.Right - 3, y);
                    if (collapsed)
                        e.Graphics.DrawLine(SystemPens.ControlText, x, button.Top + 2, x, button.Bottom - 3);
                }
                finally
                {
                    e.Graphics.Restore(state);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || !grid.IsHandleCreated || !grid.Visible)
                return;

            int yOffset = PointToClient(grid.PointToScreen(Point.Empty)).Y;
            for (int level = 1; level <= levelCount; level++)
            {
                if (GetLevelButtonBounds(level, yOffset).Contains(e.Location))
                {
                    grid.ShowRowOutlineLevel(level);
                    return;
                }
            }

            const DataGridViewElementStates displayed = DataGridViewElementStates.Displayed;
            for (int row = grid.Rows.GetFirstRow(displayed); row >= 0; row = grid.Rows.GetNextRow(row, displayed))
            {
                if (grid.TryGetRowOutline(row, out int level, out bool collapsed) &&
                    GetButtonBounds(row, level, yOffset, out var clip).Contains(e.Location) && clip.Contains(e.Location))
                {
                    grid.SetRowOutlineCollapsed(row, !collapsed);
                    return;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                grid.RowOutlinesChanged -= UpdateOutlineLayout;
                grid.Scroll -= RefreshRows;
                grid.Layout -= RefreshRows;
                grid.RowHeightChanged -= RefreshRows;
                grid.RowStateChanged -= RefreshRows;
                grid.ColumnHeadersHeightChanged -= RefreshRows;
                grid.LocationChanged -= RefreshRows;
                grid.RightToLeftChanged -= UpdateOutlineLayout;
                grid.Disposed -= OnGridDisposed;
            }
            base.Dispose(disposing);
        }
    }
}
