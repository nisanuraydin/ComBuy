using System;
using System.ComponentModel;
using System.Data.SqlClient;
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
        private const string LocalDb = @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=ComBuyDB;Integrated Security=True;Connect Timeout=5";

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

        public ProductRecommendationsControl() : this(LocalDb)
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
            var title = new GroupBox { Text = "Ürün önerileri", Dock = DockStyle.Fill, Padding = new Padding(12) };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var productLabel = new Label { Text = "Ürün", AutoSize = true, Anchor = AnchorStyles.Left };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            buttons.Controls.AddRange(new Control[] { reload, export, import });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Önerilen ürün", DataPropertyName = nameof(SuggestionView.ProductName), FillWeight = 45
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Kategori", DataPropertyName = nameof(SuggestionView.Category), FillWeight = 25
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Öneri türü", DataPropertyName = nameof(SuggestionView.Method), FillWeight = 30
            });

            layout.Controls.Add(productLabel, 0, 0);
            layout.Controls.Add(productPicker, 1, 0);
            layout.Controls.Add(buttons, 0, 1);
            layout.SetColumnSpan(buttons, 2);
            layout.Controls.Add(grid, 0, 2);
            layout.SetColumnSpan(grid, 2);
            layout.Controls.Add(status, 0, 3);
            layout.SetColumnSpan(status, 2);
            title.Controls.Add(layout);
            Controls.Add(title);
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
