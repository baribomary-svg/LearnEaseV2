using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LearnEase
{
    public partial class AdminResources : Form
    {
        private const int CardsPerRow = 3;
        private const int CardRowHeight = 470;
        private List<LearnEaseRecord> visibleResources = new();

        public AdminResources()
        {
            InitializeComponent();
            ConfigureResourceGrid();
            PortalRuntime.Attach(this);
            guna2TextBox1.PlaceholderText = "Search learning resources...";
            guna2TextBox1.TextChanged += (_, _) => RefreshResourceCards();
            dgvResources.CellPainting += dgvResources_CellPainting;
            dgvResources.CellMouseClick += dgvResources_CellMouseClick;
            dgvResources.CellMouseDown += dgvResources_CellMouseDown;
            dgvResources.Resize += (_, _) => RefreshResourceCards();
        }

        private void ConfigureResourceGrid()
        {
            dgvResources.Columns.Clear();
            dgvResources.Rows.Clear();
            dgvResources.ColumnHeadersVisible = false;
            dgvResources.RowHeadersVisible = false;
            dgvResources.AllowUserToAddRows = false;
            dgvResources.AllowUserToDeleteRows = false;
            dgvResources.AllowUserToResizeColumns = false;
            dgvResources.AllowUserToResizeRows = false;
            dgvResources.ReadOnly = true;
            dgvResources.MultiSelect = false;
            dgvResources.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgvResources.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvResources.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgvResources.BackgroundColor = Color.FromArgb(239, 244, 249);
            dgvResources.BorderStyle = BorderStyle.None;
            dgvResources.CellBorderStyle = DataGridViewCellBorderStyle.None;
            dgvResources.GridColor = Color.FromArgb(239, 244, 249);
            dgvResources.ScrollBars = ScrollBars.Vertical;
            dgvResources.RowTemplate.Height = CardRowHeight;
            dgvResources.DefaultCellStyle.Padding = new Padding(7);
            dgvResources.DefaultCellStyle.SelectionBackColor = dgvResources.BackgroundColor;
            dgvResources.DefaultCellStyle.SelectionForeColor = Color.FromArgb(34, 57, 84);
            for (var index = 0; index < CardsPerRow; index++)
                dgvResources.Columns.Add(new DataGridViewTextBoxColumn { Name = $"resourceCard{index}", SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        internal void RefreshResourceCards()
        {
            if (IsDisposed || dgvResources.IsDisposed) return;
            var query = guna2TextBox1.Text.Trim();
            visibleResources = AppServices.GetRecords("Resources")
                .Where(record => string.IsNullOrWhiteSpace(query) || record.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    record.Details.Contains(query, StringComparison.OrdinalIgnoreCase) || record.Status.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

            dgvResources.SuspendLayout();
            dgvResources.Rows.Clear();
            var rowCount = (int)Math.Ceiling(visibleResources.Count / (double)CardsPerRow);
            for (var rowIndex = 0; rowIndex < rowCount; rowIndex++)
            {
                var index = dgvResources.Rows.Add();
                dgvResources.Rows[index].Height = CardRowHeight;
                for (var columnIndex = 0; columnIndex < CardsPerRow; columnIndex++)
                {
                    var resourceIndex = rowIndex * CardsPerRow + columnIndex;
                    if (resourceIndex >= visibleResources.Count) continue;
                    var cell = dgvResources.Rows[index].Cells[columnIndex];
                    cell.Tag = visibleResources[resourceIndex];
                    cell.Value = visibleResources[resourceIndex].Name;
                }
            }
            dgvResources.ResumeLayout();
            dgvResources.Invalidate();
        }

        internal void CreateResource()
        {
            using var dialog = new ResourceEditorDialog();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                AppServices.AddRecord("Resources", dialog.ResourceTitle,
                    $"Category: {dialog.Category.Replace(";", ",")}; Content: {dialog.Content.Replace(";", ",")}", "Published");
                RefreshResourceCards();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                MessageBox.Show(this, $"The resource could not be saved: {ex.Message}", "Save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void dgvResources_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics is not Graphics graphics) return;
            e.Handled = true;
            var bounds = Rectangle.Inflate(e.CellBounds, -7, -7);
            var resource = dgvResources.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag as LearnEaseRecord;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var cardPath = RoundedRectangle(bounds, 22);
            using var cardBrush = new SolidBrush(Color.White);
            graphics.FillPath(cardBrush, cardPath);
            using var outline = new Pen(Color.FromArgb(220, 229, 239), 1);
            graphics.DrawPath(outline, cardPath);

            var headerBounds = new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, 170);
            var palette = (e.ColumnIndex % 3) switch
            {
                1 => Color.FromArgb(238, 237, 248),
                _ => Color.FromArgb(233, 242, 248)
            };
            var graphicsState = graphics.Save();
            graphics.SetClip(cardPath);
            using (var headerBrush = new SolidBrush(palette))
                graphics.FillRectangle(headerBrush, headerBounds);
            using (var iconBrush = new SolidBrush(e.ColumnIndex % 3 == 1 ? Color.FromArgb(222, 219, 239) : Color.FromArgb(216, 231, 240)))
                graphics.FillEllipse(iconBrush, bounds.X + (bounds.Width - 100) / 2, bounds.Y + 40, 100, 100);
            DrawBookIcon(graphics, new Rectangle(bounds.X + (bounds.Width - 46) / 2, bounds.Y + 67, 46, 42),
                e.ColumnIndex % 3 == 1 ? Color.FromArgb(112, 101, 144) : Color.FromArgb(76, 120, 157));
            graphics.Restore(graphicsState);

            if (resource != null)
            {
                var details = ParseResourceDetails(resource.Details);
                var category = details.Category.ToUpperInvariant();
                var content = details.Content;
                var textLeft = bounds.X + 30;
                var textWidth = bounds.Width - 60;
                using var categoryFont = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var titleFont = new Font("Segoe UI", 15F, FontStyle.Bold);
                using var contentFont = new Font("Segoe UI", 10F);
                TextRenderer.DrawText(graphics, category, categoryFont,
                    new Rectangle(textLeft, bounds.Y + 195, textWidth, 24), Color.FromArgb(83, 120, 153),
                    TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(graphics, resource.Name, titleFont,
                    new Rectangle(textLeft, bounds.Y + 228, textWidth, 56), Color.FromArgb(30, 60, 97),
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(graphics, content, contentFont,
                    new Rectangle(textLeft, bounds.Y + 291, textWidth, 68), Color.FromArgb(52, 75, 103),
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            }

            var button = new Rectangle(bounds.X + 30, bounds.Bottom - 82, 170, 52);
            using var buttonPath = RoundedRectangle(button, 14);
            using var buttonBrush = new SolidBrush(Color.White);
            e.Graphics.FillPath(buttonBrush, buttonPath);
            using var buttonOutline = new Pen(Color.FromArgb(220, 229, 239), 1);
            e.Graphics.DrawPath(buttonOutline, buttonPath);
            using var buttonFont = new Font("Segoe UI", 10F, FontStyle.Bold);
            TextRenderer.DrawText(graphics, "Read guide  →", buttonFont, button,
                Color.FromArgb(42, 63, 90), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (resource == null)
            {
                using var emptyFont = new Font("Segoe UI", 10F);
                TextRenderer.DrawText(graphics, "Add a learning resource to fill this card.", emptyFont,
                    new Rectangle(bounds.X + 25, bounds.Y + 230, bounds.Width - 50, 60), Color.FromArgb(110, 125, 143),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            }
        }

        private void dgvResources_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvResources.Rows[e.RowIndex].Cells[e.ColumnIndex].Tag is not LearnEaseRecord resource) return;
            OpenResource(resource);
        }

        private void dgvResources_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var cell = dgvResources.Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (cell.Tag is not LearnEaseRecord resource) return;
            cell.Selected = true;

            var menu = new ContextMenuStrip();
            menu.Items.Add("Read guide", null, (_, _) => OpenResource(resource));
            menu.Items.Add("Edit resource", null, (_, _) => EditResource(resource));
            menu.Items.Add("Delete resource", null, (_, _) => DeleteResource(resource));
            LearnEaseTheme.StyleMenu(menu);
            menu.Show(Cursor.Position);
        }

        private void OpenResource(LearnEaseRecord resource)
        {
            var details = ParseResourceDetails(resource.Details);
            using var preview = new ResourcePreviewDialog(resource.Name, details.Category, details.Content);
            preview.ShowDialog(this);
        }

        private void EditResource(LearnEaseRecord resource)
        {
            var details = ParseResourceDetails(resource.Details);
            using var dialog = new ResourceEditorDialog(resource.Name, details.Category, details.Content, true);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                AppServices.UpdateResource(resource.Id, dialog.ResourceTitle, dialog.Category, dialog.Content);
                RefreshResourceCards();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                MessageBox.Show(this, $"The resource could not be updated: {ex.Message}", "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteResource(LearnEaseRecord resource)
        {
            if (MessageBox.Show(this, $"Delete ‘{resource.Name}’? This cannot be undone.", "Delete resource", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                AppServices.DeleteRecord(resource.Id);
                RefreshResourceCards();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"The resource could not be deleted: {ex.Message}", "Delete failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        internal static (string Category, string Content) ParseResourceDetails(string details)
        {
            var category = "Learning guide";
            var content = details;
            foreach (var part in details.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var separator = part.IndexOf(':');
                if (separator <= 0) continue;
                var key = part[..separator].Trim();
                var value = part[(separator + 1)..].Trim();
                if (key.Equals("Category", StringComparison.OrdinalIgnoreCase)) category = value;
                else if (key.Equals("Content", StringComparison.OrdinalIgnoreCase)) content = value;
            }
            if (content == details && details.Contains('•'))
                category = details.Split('•', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? category;
            return (category, content);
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

        private static void DrawBookIcon(Graphics graphics, Rectangle bounds, Color color)
        {
            using var pen = new Pen(color, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var middle = bounds.X + bounds.Width / 2;
            graphics.DrawLine(pen, middle, bounds.Y + 5, middle, bounds.Bottom - 4);
            graphics.DrawArc(pen, bounds.X + 2, bounds.Y + 4, bounds.Width / 2 - 2, bounds.Height - 8, 205, 310);
            graphics.DrawArc(pen, middle, bounds.Y + 4, bounds.Width / 2 - 2, bounds.Height - 8, 25, 310);
            graphics.DrawLine(pen, bounds.X + 4, bounds.Y + 7, bounds.X + 4, bounds.Bottom - 5);
            graphics.DrawLine(pen, bounds.Right - 4, bounds.Y + 7, bounds.Right - 4, bounds.Bottom - 5);
        }
    }
}
