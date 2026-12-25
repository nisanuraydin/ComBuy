using System;
using System.ComponentModel;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

namespace ComBuy.Recommendations
{
    public sealed class ProductRecommendationsControl : UserControl
    {
        private readonly SuggestionStore store;
        private readonly Shopping.ShoppingListRepository lists;
        private SuggestionView[] visibleRows = Array.Empty<SuggestionView>();
        private readonly Services.ProductPhotos photos;
        private readonly TextBox search = new TextBox { AccessibleName = "Ürün veya kategori ara" };
        private readonly ComboBox productPicker = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            DisplayMember = nameof(CatalogProduct.DisplayName),
            Dock = DockStyle.Fill,
            AccessibleName = "Ürün"
        };
        private readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AccessibleName = "Ürün önerileri"
        };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill };
        private readonly Button reload = new Button { AutoSize = true, Text = "Yenile" };
        private SuggestionCatalog data;
        private (string Query, int? Id)? pending;
        private int? lastSelection;

        internal object CaptureView() => pending ?? (search.Text, lastSelection);

        internal void RestoreView(object state)
        {
            var view = ((string Query, int? Id))state;
            if (data == null) { pending = view; return; }
            search.Text = view.Query;
            var selected = data.Products.FirstOrDefault(p => p.Id == view.Id);
            if (selected != null) productPicker.SelectedItem = selected;
        }

        private bool initialized;
        private bool busy;

        public ProductRecommendationsControl() : this(Catalog.DatabaseConfig.GetConnectionString())
        {
        }

        public ProductRecommendationsControl(string connectionString)
        {
            photos = new Services.ProductPhotos(this);
            store = new SuggestionStore(connectionString);
            lists = new Shopping.ShoppingListRepository(connectionString);
            AutoScaleMode = AutoScaleMode.Dpi;
            BuildLayout();
            search.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { search.Clear(); e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Enter) { productPicker.Focus(); e.SuppressKeyPress = true; }
            };
            search.TextChanged += (sender, args) => FilterProducts();
            productPicker.SelectionChangeCommitted += (sender, args) =>
            {
                if ((productPicker.SelectedItem as CatalogProduct)?.Id != lastSelection && FindForm() is Form page)
                    (TopLevelControl as MainForm)?.RecordStep(page);
            };
            productPicker.SelectedIndexChanged += (sender, args) => ShowSelectedProduct();
            reload.Click += async (sender, args) => await ReloadAsync();
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!initialized && LicenseManager.UsageMode != LicenseUsageMode.Designtime && !DesignMode)
            {
                initialized = true;
                await ReloadAsync();
            }
        }

        private void BuildLayout()
        {
            var primary = Color.FromArgb(0, 40, 105);
            var accent = Color.FromArgb(0, 106, 97);
            var muted = Color.FromArgb(68, 70, 81);
            BackColor = Color.FromArgb(247, 249, 252);
            ForeColor = Color.FromArgb(25, 28, 30);
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            Padding = new Padding(12);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
                Margin = Padding.Empty, Padding = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var selection = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4, RowCount = 3,
                BackColor = primary, Padding = new Padding(20), Margin = new Padding(0, 0, 0, 16)
            };
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var title = new Label
            {
                Text = "Sepetini tamamla", AutoSize = true, ForeColor = Color.White,
                Font = new Font("Georgia", 19F, FontStyle.Bold), Margin = new Padding(0, 0, 0, 12)
            };
            selection.Controls.Add(title, 0, 0);
            selection.SetColumnSpan(title, 3);
            var artwork = new PictureBox
            {
                Size = new Size(252, 104), SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(20, 0, 0, 0), Anchor = AnchorStyles.Right,
                AccessibleName = "Makarna, kaşar ve zeytinyağı"
            };
            string illustration = SuggestionStore.FindAsset("pairing.png");
            if (illustration != null) artwork.ImageLocation = illustration;
            selection.Controls.Add(artwork, 3, 0);
            selection.SetRowSpan(artwork, 3);
            SizeChanged += (sender, args) =>
            {
                title.Visible = Height >= 460;
                artwork.Visible = illustration != null && Width >= 860 && Height >= 460;
            };
            var heading = new Font("Segoe UI Semibold", 10F);
            selection.Controls.Add(new Label
            {
                Text = "Ürün / kategori", AutoSize = true, ForeColor = Color.FromArgb(160, 239, 224),
                Font = heading, Margin = new Padding(0, 0, 8, 8)
            }, 0, 1);
            selection.Controls.Add(new Label
            {
                Text = "Seçilen ürün", AutoSize = true, ForeColor = Color.FromArgb(160, 239, 224),
                Font = heading, Margin = new Padding(0, 0, 0, 8)
            }, 1, 1);
            search.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            search.Margin = new Padding(0, 4, 12, 4);
            selection.Controls.Add(search, 0, 2);
            productPicker.Margin = new Padding(0, 4, 12, 4);
            productPicker.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            productPicker.Dock = DockStyle.None;
            productPicker.FlatStyle = FlatStyle.Flat;
            productPicker.BackColor = Color.FromArgb(247, 249, 252);
            productPicker.DropDownHeight = 320;

            StyleButton(reload, Color.FromArgb(160, 239, 224), primary);
            reload.Margin = Padding.Empty;
            selection.Controls.Add(productPicker, 1, 2);
            selection.Controls.Add(reload, 2, 2);
            selection.Paint += DrawCardBorder;

            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.AllowUserToResizeRows = false;
            grid.MultiSelect = false;
            grid.GridColor = Color.FromArgb(232, 236, 242);
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(228, 244, 241), ForeColor = accent,
                SelectionBackColor = Color.FromArgb(228, 244, 241), SelectionForeColor = accent,
                Font = new Font("Segoe UI Semibold", 10F), Padding = new Padding(16, 8, 16, 8)
            };
            grid.ColumnHeadersHeight = 44;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White, ForeColor = ForeColor,
                SelectionBackColor = Color.FromArgb(223, 236, 250), SelectionForeColor = primary,
                Padding = new Padding(16, 8, 16, 8), WrapMode = DataGridViewTriState.True,
                Font = Font
            };
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 253);
            grid.RowTemplate.MinimumHeight = 72;
            grid.RowTemplate.Height = 72;
            grid.Columns.Add(Services.ProductPhotos.Column(100));
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Yanına yakışanlar", DataPropertyName = nameof(SuggestionView.ProductName), FillWeight = 42,
                MinimumWidth = 160
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Kategori", DataPropertyName = nameof(SuggestionView.Category), FillWeight = 24,
                MinimumWidth = 120, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = muted }
            });
            var addColumn = new DataGridViewButtonColumn
            {
                HeaderText = "Alışveriş listesi", Text = "+ Listeye ekle", UseColumnTextForButtonValue = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = 172,
                FlatStyle = FlatStyle.Flat, SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    ForeColor = Color.White,
                    SelectionForeColor = Color.White, Padding = new Padding(12, 16, 12, 16),
                    Alignment = DataGridViewContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
                }
            };
            grid.Columns.Add(addColumn);
            grid.CellPainting += (sender, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != addColumn.Index) return;
                e.PaintBackground(e.CellBounds, true);
                var bounds = Rectangle.Inflate(e.CellBounds, -12, -16);
                using (var fill = new SolidBrush(accent))
                    e.Graphics.FillRectangle(fill, bounds);
                TextRenderer.DrawText(e.Graphics, addColumn.Text, e.CellStyle.Font, bounds, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                if (grid.Focused && grid.CurrentCellAddress == new Point(e.ColumnIndex, e.RowIndex))
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -3, -3), Color.White, accent);
                e.Handled = true;
            };
            grid.CellContentClick += (sender, e) =>
            {
                if (busy || e.ColumnIndex != addColumn.Index || e.RowIndex < 0 || e.RowIndex >= visibleRows.Length) return;
                var suggestion = visibleRows[e.RowIndex];
                var list = Pricing.PriceComparisonForm.ChooseList(this, lists, suggestion.SuggestedProductId, suggestion.ProductName);
                if (list != null) status.Text = $"✓  {suggestion.ProductName} → {list} listesine eklendi.";
            };
            var gridCard = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1), Margin = Padding.Empty
            };
            gridCard.Controls.Add(grid);
            gridCard.Paint += DrawCardBorder;
            status.ForeColor = accent;
            status.BackColor = Color.White;
            status.Padding = new Padding(16, 12, 16, 12);
            status.Margin = new Padding(0, 12, 0, 0);
            status.Paint += DrawCardBorder;

            layout.Controls.Add(selection, 0, 0);
            layout.Controls.Add(gridCard, 0, 1);
            layout.Controls.Add(status, 0, 2);
            Controls.Add(layout);
        }

        private static void StyleButton(Button button, Color background, Color foreground)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = background;
            button.ForeColor = foreground;
            button.Cursor = Cursors.Hand;
            button.MinimumSize = new Size(96, 36);
            button.Padding = new Padding(12, 4, 12, 4);
            button.Margin = new Padding(0, 0, 8, 0);
            button.UseVisualStyleBackColor = false;
        }

        private static void DrawCardBorder(object sender, PaintEventArgs e)
        {
            var card = (Control)sender;
            using (var pen = new Pen(Color.FromArgb(215, 222, 232)))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            }
        }

        private async Task ReloadAsync()
        {
            await RunAsync(async () =>
            {
                var fresh = await Task.Run(store.Load);
                if (!IsDisposed && !Disposing)
                {
                    Bind(fresh);
                }
            });
        }

        private void Bind(SuggestionCatalog fresh)
        {
            data = fresh;
            FilterProducts();
            if (pending.HasValue)
            {
                var view = pending.Value;
                pending = null;
                RestoreView(view);
            }
        }

        private void FilterProducts()
        {
            if (data == null) return;
            var selected = productPicker.SelectedItem as CatalogProduct;
            var query = search.Text.Trim();
            var compare = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
            var matches = data.Products.Where(p => compare.IndexOf(p.DisplayName, query,
                System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0).ToList();
            productPicker.DataSource = matches;
            int index = matches.FindIndex(p => p.Id == selected?.Id);
            if (index >= 0) productPicker.SelectedIndex = index;
            ShowSelectedProduct();
        }

        private void ShowSelectedProduct()
        {
            if (data == null || !(productPicker.SelectedItem is CatalogProduct product))
            {
                lastSelection = null;
                visibleRows = Array.Empty<SuggestionView>();
                grid.DataSource = null;
                status.Text = search.Text.Trim().Length == 0 ? "Katalogda ürün bulunamadı" : "Eşleşen ürün yok. Başka bir ad veya kategori dene.";
                return;
            }

            lastSelection = product.Id;
            SuggestionView[] rows = data.Suggestions[product.Id].Take(3).ToArray();
            visibleRows = rows;
            grid.DataSource = rows.Select(row => new
            {
                Photo = photos.Get(data.Products.FirstOrDefault(p =>
                    p.Id == row.SuggestedProductId)?.Barcode),
                row.ProductName,
                row.Category
            }).ToArray();
            grid.ClearSelection();
            status.Text = rows.Length == 0 ? "Bu ürün için henüz öneri yok" :
                $"{rows.Length} öneri  •  Aynı sepette sıkça alınan veya birlikte iyi giden ürünler.";
        }

        private async Task RunAsync(Func<Task> operation)
        {
            if (busy)
            {
                return;
            }

            SetBusy(true);
            status.Text = "İşlem sürüyor…";
            try
            {
                await operation();
            }
            catch (SqlException error)
            {
                if (!IsDisposed && !Disposing)
                {
                    status.Text = AppSupport.Error(error);
                }
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException ||
                error is UnauthorizedAccessException || error is MalformedLineException || error is DecoderFallbackException)
            {
                if (!IsDisposed && !Disposing)
                {
                    status.Text = "Öneriler okunamadı. " + AppSupport.Error(error);
                }
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                {
                    SetBusy(false);
                }
            }
        }

        private void SetBusy(bool value)
        {
            busy = value;
            search.Enabled = productPicker.Enabled = reload.Enabled = !value;
        }
    }
}
