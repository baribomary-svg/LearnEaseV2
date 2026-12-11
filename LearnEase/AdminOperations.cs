using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminOperations : Form
    {
        public AdminOperations()
        {
            InitializeComponent();
            ConfigureCapacityGrid();
            PortalRuntime.Attach(this);
        }

        private void ConfigureCapacityGrid()
        {
            dgvProgramCapacity.AccessibleName = "Enrolled learner capacity by program, with a limit of eight per program";
            dgvProgramCapacity.AllowUserToAddRows = false;
            dgvProgramCapacity.AllowUserToDeleteRows = false;
            dgvProgramCapacity.AllowUserToResizeRows = false;
            dgvProgramCapacity.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgvProgramCapacity.BackgroundColor = Color.FromArgb(224, 234, 245);
            dgvProgramCapacity.BorderStyle = BorderStyle.None;
            dgvProgramCapacity.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvProgramCapacity.ColumnHeadersHeight = 46;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.BackColor = Color.Navy;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.Font = new Font("Bahnschrift", 10F, FontStyle.Bold);
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgvProgramCapacity.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 0, 0);
            dgvProgramCapacity.DefaultCellStyle.BackColor = Color.White;
            dgvProgramCapacity.DefaultCellStyle.Font = new Font("Bahnschrift", 11F, FontStyle.Bold);
            dgvProgramCapacity.DefaultCellStyle.ForeColor = Color.Navy;
            dgvProgramCapacity.DefaultCellStyle.Padding = new Padding(16, 8, 12, 8);
            dgvProgramCapacity.DefaultCellStyle.SelectionBackColor = Color.White;
            dgvProgramCapacity.DefaultCellStyle.SelectionForeColor = Color.Navy;
            dgvProgramCapacity.EnableHeadersVisualStyles = false;
            dgvProgramCapacity.GridColor = Color.FromArgb(224, 234, 245);
            dgvProgramCapacity.MultiSelect = false;
            dgvProgramCapacity.ReadOnly = true;
            dgvProgramCapacity.RowHeadersVisible = false;
            dgvProgramCapacity.RowTemplate.Height = 88;
            dgvProgramCapacity.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgvProgramCapacity.CellPainting += PaintCapacityCell;
        }

        private static void PaintCapacityCell(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex != 1 || e.Graphics is not Graphics graphics) return;

            e.Handled = true;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var cardBounds = Rectangle.Inflate(e.CellBounds, -6, -5);
            using var cardPath = RoundedRectangle(cardBounds, 12);
            using var cardBrush = new SolidBrush(Color.White);
            using var cardOutline = new Pen(Color.FromArgb(220, 229, 239));
            graphics.FillPath(cardBrush, cardPath);
            graphics.DrawPath(cardOutline, cardPath);

            var value = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "0 / 8";
            var countText = value.Split('/')[0].Trim();
            var count = int.TryParse(countText, out var parsedCount) ? Math.Max(0, parsedCount) : 0;
            const int capacity = 8;
            var available = Math.Max(0, capacity - count);
            var textBounds = new Rectangle(cardBounds.X + 14, cardBounds.Y + 8, cardBounds.Width - 28, 22);
            using var countFont = new Font("Bahnschrift", 10F, FontStyle.Bold);
            using var detailFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            TextRenderer.DrawText(graphics, $"{count} / {capacity} enrolled", countFont,
                textBounds, Color.Navy, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var availabilityText = count > capacity
                ? $"{count - capacity} over capacity"
                : count == capacity ? "At capacity" : $"{available} spot{(available == 1 ? "" : "s")} available";
            var detailBounds = new Rectangle(textBounds.X, textBounds.Bottom + 1, textBounds.Width, 18);
            var fillColor = count >= capacity ? Color.FromArgb(194, 75, 75)
                : count >= 6 ? Color.FromArgb(221, 151, 46)
                : Color.FromArgb(54, 124, 184);
            TextRenderer.DrawText(graphics, availabilityText, detailFont,
                detailBounds, Color.FromArgb(87, 105, 127), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            var track = new Rectangle(textBounds.X, cardBounds.Bottom - 19, textBounds.Width, 7);
            using var trackPath = RoundedRectangle(track, 4);
            using var trackBrush = new SolidBrush(Color.FromArgb(230, 237, 244));
            graphics.FillPath(trackBrush, trackPath);
            var filledWidth = (int)Math.Round(track.Width * Math.Min(count, capacity) / (double)capacity);
            if (filledWidth > 0)
            {
                var fill = new Rectangle(track.X, track.Y, filledWidth, track.Height);
                using var fillPath = RoundedRectangle(fill, 4);
                using var fillBrush = new SolidBrush(fillColor);
                graphics.FillPath(fillBrush, fillPath);
            }
        }

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var diameter = radius * 2;
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
