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
        private readonly Button export = new Button { AutoSize = true, Text = "Kataloğu CSV’ye aktar" };
        private readonly Button import = new Button { AutoSize = true, Text = "Önerileri CSV’den yenile" };
        private SuggestionCatalog data;
        private bool initialized;
        private bool busy;

        public ProductRecommendationsControl() : this(Catalog.DatabaseConfig.GetConnectionString())
        {
        }

        public ProductRecommendationsControl(string connectionString)
        {
            store = new SuggestionStore(connectionString);
            AutoScaleMode = AutoScaleMode.Dpi;
            BuildLayout();
            productPicker.SelectedIndexChanged += (sender, args) => ShowSelectedProduct();
            reload.Click += async (sender, args) => await ReloadAsync();
            export.Click += async (sender, args) => await ExportAsync();
            import.Click += async (sender, args) => await ImportAsync();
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
                ColumnCount = 2, RowCount = 3,
                BackColor = Color.White, Padding = new Padding(20), Margin = new Padding(0, 0, 0, 16)
            };
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var productLabel = new Label
            {
                Text = "Öneri görmek istediğin ürün", AutoSize = true, ForeColor = primary,
                Font = new Font("Segoe UI Semibold", 11F), Margin = new Padding(0, 0, 0, 12)
            };
            productPicker.Margin = new Padding(0, 4, 12, 4);
            productPicker.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            productPicker.Dock = DockStyle.None;
            productPicker.FlatStyle = FlatStyle.Flat;
            productPicker.BackColor = Color.FromArgb(247, 249, 252);
            productPicker.DropDownHeight = 320;

            StyleButton(reload, primary, Color.White);
            StyleButton(export, Color.FromArgb(234, 239, 246), primary);
            StyleButton(import, accent, Color.White);
            reload.Margin = Padding.Empty;
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, 12, 0, 0), Padding = Padding.Empty
            };
            buttons.Controls.AddRange(new Control[] { export, import });
            selection.Controls.Add(productLabel, 0, 0);
            selection.SetColumnSpan(productLabel, 2);
            selection.Controls.Add(productPicker, 0, 1);
            selection.Controls.Add(reload, 1, 1);
            selection.Controls.Add(buttons, 0, 2);
            selection.SetColumnSpan(buttons, 2);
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
                BackColor = primary, ForeColor = Color.White,
                SelectionBackColor = primary, SelectionForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 10F), Padding = new Padding(16, 8, 16, 8)
            };
            grid.ColumnHeadersHeight = 44;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White, ForeColor = ForeColor,
                SelectionBackColor = Color.FromArgb(223, 236, 250), SelectionForeColor = primary,
                Padding = new Padding(16, 12, 16, 12), WrapMode = DataGridViewTriState.True,
                Font = Font
            };
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 253);
            grid.RowTemplate.MinimumHeight = 52;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Önerilen ürün", DataPropertyName = nameof(SuggestionView.ProductName), FillWeight = 50,
                MinimumWidth = 160
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Kategori", DataPropertyName = nameof(SuggestionView.Category), FillWeight = 24,
                MinimumWidth = 120, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = muted }
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Öneri türü", DataPropertyName = nameof(SuggestionView.Method), FillWeight = 26,
                MinimumWidth = 160, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = accent }
            });

            var gridCard = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1), Margin = Padding.Empty
            };
            gridCard.Controls.Add(grid);
            gridCard.Paint += DrawCardBorder;
            status.ForeColor = muted;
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

        private async Task ReloadAsync(string csvPath = null)
        {
            await RunAsync(async () =>
            {
                SuggestionCatalog fresh = await Task.Run(() =>
                {
                    if (csvPath != null)
                    {
                        store.ReplaceSuggestions(csvPath);
                    }
                    return store.Load();
                });
                if (!IsDisposed && !Disposing)
                {
                    Bind(fresh);
                    if (csvPath != null)
                    {
                        status.Text = "Öneriler yenilendi. " + status.Text;
                    }
                }
            });
        }

        private void Bind(SuggestionCatalog fresh)
        {
            var selected = productPicker.SelectedItem as CatalogProduct;
            data = fresh;
            productPicker.DataSource = data.Products;
            if (selected != null)
            {
                int index = data.Products.FindIndex(product => product.Id == selected.Id);
                if (index >= 0)
                {
                    productPicker.SelectedIndex = index;
                }
            }
            ShowSelectedProduct();
        }

        private void ShowSelectedProduct()
        {
            if (data == null || !(productPicker.SelectedItem is CatalogProduct product))
            {
                grid.DataSource = null;
                status.Text = "Katalogda ürün bulunamadı.";
                return;
            }

            SuggestionView[] rows = data.Suggestions[product.Id].Take(3).ToArray();
            grid.DataSource = rows;
            status.Text = rows.Length == 0 ? "Bu ürün için öneri yok." : $"{rows.Length} öneri";
        }

        private async Task ExportAsync()
        {
            using (var dialog = new SaveFileDialog { Filter = "CSV dosyası (*.csv)|*.csv", FileName = "catalog.csv" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                string path = dialog.FileName;
                await RunAsync(async () =>
                {
                    await Task.Run(() => store.ExportCatalog(path));
                    if (!IsDisposed && !Disposing)
                    {
                        status.Text = "Ürün kataloğu CSV’ye aktarıldı.";
                    }
                });
            }
        }

        private async Task ImportAsync()
        {
            using (var dialog = new OpenFileDialog { Filter = "CSV dosyası (*.csv)|*.csv" })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    await ReloadAsync(dialog.FileName);
                }
            }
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
                    status.Text = "ComBuyDB işlemi başarısız. " + error.Message;
                }
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException ||
                error is UnauthorizedAccessException || error is MalformedLineException || error is DecoderFallbackException)
            {
                if (!IsDisposed && !Disposing)
                {
                    status.Text = "CSV işlemi başarısız. " + error.Message;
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
            productPicker.Enabled = reload.Enabled = export.Enabled = import.Enabled = !value;
        }
    }
}
