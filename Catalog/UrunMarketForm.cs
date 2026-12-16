using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ComBuy.Catalog
{
    public partial class UrunMarketForm : Form
    {
        private readonly Color _primaryColor = Color.FromArgb(0, 40, 105);
        private readonly Color _accentColor = Color.FromArgb(0, 106, 97);
        private readonly Color _dangerColor = Color.FromArgb(185, 28, 28);
        private readonly Color _neutralBg = Color.FromArgb(234, 239, 246);
        private readonly Color _pageBg = Color.FromArgb(247, 249, 252);
        private readonly Color _headingColor = Color.FromArgb(25, 28, 30);
        private readonly Color _mutedColor = Color.FromArgb(68, 70, 81);
        private readonly Color _borderColor = Color.FromArgb(215, 222, 232);

        private readonly CatalogRepository _repository;
        private readonly ErrorProvider _errorProvider;

        private readonly BindingSource _productsBindingSource = new BindingSource();
        private readonly BindingSource _categoriesBindingSource = new BindingSource();
        private readonly BindingSource _marketsBindingSource = new BindingSource();

        private Label _statusLabel;

        // Products controls
        private TextBox _txtProductSearch;
        private ComboBox _cmbFilterCategory;
        private DataGridView _dgvProducts;
        private TextBox _txtProductName;
        private TextBox _txtBarcode;
        private TextBox _txtBrand;
        private ComboBox _cmbProductCategory;
        private ComboBox _cmbUnit;
        private NumericUpDown _nudPackageSize;
        private int _selectedProductId;

        // Categories controls
        private DataGridView _dgvCategories;
        private TextBox _txtCategoryName;
        private int _selectedCategoryId;

        // Markets controls
        private DataGridView _dgvMarkets;
        private TextBox _txtMarketName;
        private TextBox _txtMarketCity;
        private int _selectedMarketId;

        private bool _suppressSelectionEvents;

        public UrunMarketForm()
            : this(new CatalogRepository())
        {
        }

        public UrunMarketForm(CatalogRepository repository)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            InitializeComponent();

            _errorProvider = new ErrorProvider(this.components)
            {
                BlinkStyle = ErrorBlinkStyle.NeverBlink
            };

            BuildLayout();
            Load += OnFormLoad;
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            RefreshAllData();
        }

        private void BuildLayout()
        {
            BackColor = _pageBg;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            Padding = new Padding(12);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = _pageBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            Controls.Add(root);

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Padding = new Point(14, 6)
            };
            tabs.TabPages.Add(BuildProductsTab());
            tabs.TabPages.Add(BuildCategoriesTab());
            tabs.TabPages.Add(BuildMarketsTab());
            root.Controls.Add(tabs, 0, 0);

            var statusBar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(12, 6, 12, 4),
                Margin = new Padding(0, 6, 0, 0)
            };
            statusBar.Paint += DrawSubtleBorder;
            _statusLabel = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = _mutedColor,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Hazır."
            };
            statusBar.Controls.Add(_statusLabel);
            root.Controls.Add(statusBar, 0, 1);
        }

        #region Tab Builders

        private TabPage BuildProductsTab()
        {
            var page = new TabPage("Ürünler ve Arama")
            {
                BackColor = _pageBg,
                Padding = new Padding(10)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = _pageBg
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            page.Controls.Add(layout);

            // Search bar panel
            var searchCard = CreateCardPanel();
            searchCard.Margin = new Padding(0, 0, 0, 10);
            searchCard.Padding = new Padding(12, 10, 12, 10);
            searchCard.AutoSize = true;

            var searchFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.White,
                Margin = Padding.Empty
            };

            searchFlow.Controls.Add(CreateInlineLabel("Ara (Ad / Barkod / Marka):"));
            _txtProductSearch = new TextBox
            {
                Width = 220,
                Margin = new Padding(4, 4, 12, 4)
            };
            _txtProductSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    LoadProducts();
                }
            };
            searchFlow.Controls.Add(_txtProductSearch);

            searchFlow.Controls.Add(CreateInlineLabel("Kategori:"));
            _cmbFilterCategory = new ComboBox
            {
                Width = 170,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(4, 4, 12, 4)
            };
            _cmbFilterCategory.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressSelectionEvents)
                    LoadProducts();
            };
            searchFlow.Controls.Add(_cmbFilterCategory);

            var btnSearch = CreateButton("Ara", _primaryColor, Color.White);
            btnSearch.Click += (s, e) => LoadProducts();
            searchFlow.Controls.Add(btnSearch);

            var btnResetSearch = CreateButton("Temizle", _neutralBg, _headingColor);
            btnResetSearch.Click += (s, e) =>
            {
                _suppressSelectionEvents = true;
                _txtProductSearch.Clear();
                if (_cmbFilterCategory.Items.Count > 0)
                    _cmbFilterCategory.SelectedIndex = 0;
                _suppressSelectionEvents = false;
                LoadProducts();
            };
            searchFlow.Controls.Add(btnResetSearch);

            var btnRefresh = CreateButton("Yenile", _neutralBg, _headingColor);
            btnRefresh.Click += (s, e) => RefreshAllData();
            searchFlow.Controls.Add(btnRefresh);

            searchCard.Controls.Add(searchFlow);
            layout.Controls.Add(searchCard, 0, 0);

            // Body: Grid + Form Editor
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _pageBg,
                Margin = Padding.Empty
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.Controls.Add(body, 0, 1);

            // Products DataGridView card
            var gridCard = CreateCardPanel();
            gridCard.Margin = new Padding(0, 0, 10, 0);
            _dgvProducts = CreateStyledGrid();
            _dgvProducts.DataSource = _productsBindingSource;
            ConfigureProductGridColumns();
            _dgvProducts.SelectionChanged += OnProductGridSelectionChanged;
            gridCard.Controls.Add(_dgvProducts);
            body.Controls.Add(gridCard, 0, 0);

            // Product Editor card
            var editorCard = CreateCardPanel();
            editorCard.Padding = new Padding(16);
            editorCard.AutoScroll = true;

            var formTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 15,
                BackColor = Color.White
            };
            formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            var title = CreateSectionTitle("Ürün Bilgileri");
            formTable.Controls.Add(title, 0, 0);

            _txtProductName = new TextBox { Dock = DockStyle.Fill, MaxLength = 200 };
            _txtBarcode = new TextBox { Dock = DockStyle.Fill, MaxLength = 20 };
            _txtBrand = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
            _cmbProductCategory = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbUnit = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbUnit.Items.AddRange(new object[] { "kg", "L", "adet" });
            _cmbUnit.SelectedIndex = 0;

            _nudPackageSize = new NumericUpDown
            {
                Dock = DockStyle.Fill,
                DecimalPlaces = 3,
                Minimum = 0.001M,
                Maximum = 100000M,
                Increment = 0.5M,
                Value = 1.000M
            };

            AddFieldRow(formTable, 1, "Ürün Adı *", _txtProductName);
            AddFieldRow(formTable, 3, "Barkod (opsiyonel)", _txtBarcode);
            AddFieldRow(formTable, 5, "Marka", _txtBrand);
            AddFieldRow(formTable, 7, "Kategori *", _cmbProductCategory);
            AddFieldRow(formTable, 9, "Birim *", _cmbUnit);
            AddFieldRow(formTable, 11, "Paket Boyutu *", _nudPackageSize);

            var btnFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 14, 0, 0),
                BackColor = Color.White
            };

            var btnAdd = CreateButton("Ekle", _primaryColor, Color.White);
            btnAdd.Click += OnAddProductClick;
            var btnUpdate = CreateButton("Güncelle", _accentColor, Color.White);
            btnUpdate.Click += OnUpdateProductClick;
            var btnDelete = CreateButton("Sil", _dangerColor, Color.White);
            btnDelete.Click += OnDeleteProductClick;
            var btnClear = CreateButton("Yeni / Temizle", _neutralBg, _headingColor);
            btnClear.Click += (s, e) => ClearProductForm();

            btnFlow.Controls.AddRange(new Control[] { btnAdd, btnUpdate, btnDelete, btnClear });
            formTable.Controls.Add(btnFlow, 0, 13);

            editorCard.Controls.Add(formTable);
            body.Controls.Add(editorCard, 1, 0);

            return page;
        }

        private TabPage BuildCategoriesTab()
        {
            var page = new TabPage("Kategoriler")
            {
                BackColor = _pageBg,
                Padding = new Padding(10)
            };

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _pageBg
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            page.Controls.Add(body);

            var gridCard = CreateCardPanel();
            gridCard.Margin = new Padding(0, 0, 10, 0);
            _dgvCategories = CreateStyledGrid();
            _dgvCategories.DataSource = _categoriesBindingSource;
            _dgvCategories.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(CategoryModel.CategoryID),
                HeaderText = "ID",
                Width = 70
            });
            _dgvCategories.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(CategoryModel.CategoryName),
                HeaderText = "Kategori Adı",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            });
            _dgvCategories.SelectionChanged += OnCategoryGridSelectionChanged;
            gridCard.Controls.Add(_dgvCategories);
            body.Controls.Add(gridCard, 0, 0);

            var editorCard = CreateCardPanel();
            editorCard.Padding = new Padding(16);

            var formTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.White
            };
            formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            formTable.Controls.Add(CreateSectionTitle("Kategori Bilgileri"), 0, 0);

            _txtCategoryName = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
            AddFieldRow(formTable, 1, "Kategori Adı *", _txtCategoryName);

            var btnFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 14, 0, 0),
                BackColor = Color.White
            };

            var btnAdd = CreateButton("Ekle", _primaryColor, Color.White);
            btnAdd.Click += OnAddCategoryClick;
            var btnUpdate = CreateButton("Güncelle", _accentColor, Color.White);
            btnUpdate.Click += OnUpdateCategoryClick;
            var btnDelete = CreateButton("Sil", _dangerColor, Color.White);
            btnDelete.Click += OnDeleteCategoryClick;
            var btnClear = CreateButton("Yeni / Temizle", _neutralBg, _headingColor);
            btnClear.Click += (s, e) => ClearCategoryForm();

            btnFlow.Controls.AddRange(new Control[] { btnAdd, btnUpdate, btnDelete, btnClear });
            formTable.Controls.Add(btnFlow, 0, 3);

            editorCard.Controls.Add(formTable);
            body.Controls.Add(editorCard, 1, 0);

            return page;
        }

        private TabPage BuildMarketsTab()
        {
            var page = new TabPage("Marketler")
            {
                BackColor = _pageBg,
                Padding = new Padding(10)
            };

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _pageBg
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            page.Controls.Add(body);

            var gridCard = CreateCardPanel();
            gridCard.Margin = new Padding(0, 0, 10, 0);
            _dgvMarkets = CreateStyledGrid();
            _dgvMarkets.DataSource = _marketsBindingSource;
            _dgvMarkets.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MarketModel.MarketID),
                HeaderText = "ID",
                Width = 70
            });
            _dgvMarkets.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MarketModel.MarketName),
                HeaderText = "Market Adı",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            });
            _dgvMarkets.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MarketModel.City),
                HeaderText = "Şehir",
                Width = 160
            });
            _dgvMarkets.SelectionChanged += OnMarketGridSelectionChanged;
            gridCard.Controls.Add(_dgvMarkets);
            body.Controls.Add(gridCard, 0, 0);

            var editorCard = CreateCardPanel();
            editorCard.Padding = new Padding(16);

            var formTable = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 7,
                BackColor = Color.White
            };
            formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            formTable.Controls.Add(CreateSectionTitle("Market Bilgileri"), 0, 0);

            _txtMarketName = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
            _txtMarketCity = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
            AddFieldRow(formTable, 1, "Market Adı *", _txtMarketName);
            AddFieldRow(formTable, 3, "Şehir", _txtMarketCity);

            var btnFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 14, 0, 0),
                BackColor = Color.White
            };

            var btnAdd = CreateButton("Ekle", _primaryColor, Color.White);
            btnAdd.Click += OnAddMarketClick;
            var btnUpdate = CreateButton("Güncelle", _accentColor, Color.White);
            btnUpdate.Click += OnUpdateMarketClick;
            var btnDelete = CreateButton("Sil", _dangerColor, Color.White);
            btnDelete.Click += OnDeleteMarketClick;
            var btnClear = CreateButton("Yeni / Temizle", _neutralBg, _headingColor);
            btnClear.Click += (s, e) => ClearMarketForm();

            btnFlow.Controls.AddRange(new Control[] { btnAdd, btnUpdate, btnDelete, btnClear });
            formTable.Controls.Add(btnFlow, 0, 5);

            editorCard.Controls.Add(formTable);
            body.Controls.Add(editorCard, 1, 0);

            return page;
        }

        private void ConfigureProductGridColumns()
        {
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.ProductID),
                HeaderText = "ID",
                Width = 52
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.Barcode),
                HeaderText = "Barkod",
                Width = 115
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.ProductName),
                HeaderText = "Ürün Adı",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.Brand),
                HeaderText = "Marka",
                Width = 110
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.CategoryName),
                HeaderText = "Kategori",
                Width = 120
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.Unit),
                HeaderText = "Birim",
                Width = 60
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.PackageSize),
                HeaderText = "Paket",
                Width = 75,
                DefaultCellStyle = new DataGridViewCellStyle { Format = "0.###" }
            });
        }

        #endregion

        #region Data Loading

        public void RefreshAllData()
        {
            try
            {
                LoadCategories();
                LoadMarkets();
                LoadProducts();
                SetStatus("Veriler ComBuyDB veritabanından yüklendi.", false);
            }
            catch (SqlException ex)
            {
                SetStatus("Veritabanına bağlanılamadı: " + ex.Message, true);
                MessageBox.Show(
                    "ComBuyDB veritabanına bağlanılamadı.\n\nLütfen SQL Server LocalDB servisinin çalıştığından ve Database\\ComBuyDB_Schema.sql betiğinin çalıştırıldığından emin olun.\n\nDetay: " + ex.Message,
                    "Veritabanı Bağlantı Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                SetStatus("Hata: " + ex.Message, true);
                MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadCategories()
        {
            var categories = _repository.GetCategories();
            _suppressSelectionEvents = true;
            try
            {
                var previousFilterId = GetSelectedFilterCategoryId();
                var previousEditorId = GetSelectedEditorCategoryId();

                _categoriesBindingSource.DataSource = categories;
                _dgvCategories.ClearSelection();

                // Update filter combo (includes "Tümü")
                var filterItems = new List<CategoryModel>
                {
                    new CategoryModel { CategoryID = 0, CategoryName = "(Tüm Kategoriler)" }
                };
                filterItems.AddRange(categories);
                _cmbFilterCategory.DisplayMember = nameof(CategoryModel.CategoryName);
                _cmbFilterCategory.ValueMember = nameof(CategoryModel.CategoryID);
                _cmbFilterCategory.DataSource = filterItems;

                if (previousFilterId.HasValue && filterItems.Any(c => c.CategoryID == previousFilterId.Value))
                    _cmbFilterCategory.SelectedValue = previousFilterId.Value;
                else
                    _cmbFilterCategory.SelectedIndex = 0;

                // Update product editor category combo
                var editorItems = categories.ToList();
                _cmbProductCategory.DisplayMember = nameof(CategoryModel.CategoryName);
                _cmbProductCategory.ValueMember = nameof(CategoryModel.CategoryID);
                _cmbProductCategory.DataSource = editorItems;

                if (previousEditorId.HasValue && editorItems.Any(c => c.CategoryID == previousEditorId.Value))
                    _cmbProductCategory.SelectedValue = previousEditorId.Value;
                else if (editorItems.Count > 0)
                    _cmbProductCategory.SelectedIndex = 0;
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
        }

        private void LoadMarkets()
        {
            var markets = _repository.GetMarkets();
            _suppressSelectionEvents = true;
            try
            {
                _marketsBindingSource.DataSource = markets;
                _dgvMarkets.ClearSelection();
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
        }

        private void LoadProducts()
        {
            try
            {
                var search = _txtProductSearch.Text;
                var categoryId = GetSelectedFilterCategoryId();
                var products = _repository.SearchProducts(search, categoryId);

                _suppressSelectionEvents = true;
                try
                {
                    _productsBindingSource.DataSource = products;
                    _dgvProducts.ClearSelection();
                }
                finally
                {
                    _suppressSelectionEvents = false;
                }

                SetStatus(string.Format("{0} ürün listelendi.", products.Count), false);
            }
            catch (Exception ex)
            {
                SetStatus("Ürünler yüklenemedi: " + ex.Message, true);
            }
        }

        private int? GetSelectedFilterCategoryId()
        {
            if (_cmbFilterCategory.SelectedItem is CategoryModel selected && selected.CategoryID > 0)
                return selected.CategoryID;
            return null;
        }

        private int? GetSelectedEditorCategoryId()
        {
            if (_cmbProductCategory.SelectedItem is CategoryModel selected && selected.CategoryID > 0)
                return selected.CategoryID;
            return null;
        }

        #endregion

        #region Product Events

        private void OnProductGridSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelectionEvents || _dgvProducts.CurrentRow == null)
                return;

            if (!(_dgvProducts.CurrentRow.DataBoundItem is ProductModel product))
                return;

            _errorProvider.Clear();
            _selectedProductId = product.ProductID;
            _txtProductName.Text = product.ProductName;
            _txtBarcode.Text = product.Barcode;
            _txtBrand.Text = product.Brand;
            _cmbProductCategory.SelectedValue = product.CategoryID;
            _cmbUnit.SelectedItem = product.Unit;
            _nudPackageSize.Value = Math.Max(_nudPackageSize.Minimum, Math.Min(_nudPackageSize.Maximum, product.PackageSize));
        }

        private void OnAddProductClick(object sender, EventArgs e)
        {
            if (!ValidateProductInputs(out var model))
                return;

            ExecuteAction(() =>
            {
                _repository.AddProduct(model);
                LoadProducts();
                ClearProductForm();
                SetStatus("Yeni ürün eklendi: " + model.ProductName, false);
            });
        }

        private void OnUpdateProductClick(object sender, EventArgs e)
        {
            if (_selectedProductId <= 0)
            {
                MessageBox.Show("Güncellemek için listeden bir ürün seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!ValidateProductInputs(out var model))
                return;

            model.ProductID = _selectedProductId;
            ExecuteAction(() =>
            {
                _repository.UpdateProduct(model);
                LoadProducts();
                ClearProductForm();
                SetStatus("Ürün güncellendi: " + model.ProductName, false);
            });
        }

        private void OnDeleteProductClick(object sender, EventArgs e)
        {
            if (_selectedProductId <= 0)
            {
                MessageBox.Show("Silmek için listeden bir ürün seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                string.Format("'{0}' ürününü silmek istediğinize emin misiniz?", _txtProductName.Text.Trim()),
                "Silme Onayı",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var idToDelete = _selectedProductId;
            ExecuteAction(() =>
            {
                _repository.DeleteProduct(idToDelete);
                LoadProducts();
                ClearProductForm();
                SetStatus("Ürün silindi.", false);
            });
        }

        private bool ValidateProductInputs(out ProductModel model)
        {
            _errorProvider.Clear();
            model = null;
            var valid = true;

            if (string.IsNullOrWhiteSpace(_txtProductName.Text))
            {
                _errorProvider.SetError(_txtProductName, "Ürün adı zorunludur.");
                valid = false;
            }

            var selectedCategoryId = GetSelectedEditorCategoryId();
            if (!selectedCategoryId.HasValue)
            {
                _errorProvider.SetError(_cmbProductCategory, "Lütfen önce bir kategori seçin.");
                valid = false;
            }

            if (_cmbUnit.SelectedItem == null)
            {
                _errorProvider.SetError(_cmbUnit, "Lütfen bir birim seçin.");
                valid = false;
            }

            if (_nudPackageSize.Value <= 0)
            {
                _errorProvider.SetError(_nudPackageSize, "Paket boyutu 0'dan büyük olmalıdır.");
                valid = false;
            }

            if (!valid)
                return false;

            model = new ProductModel
            {
                ProductName = _txtProductName.Text.Trim(),
                Barcode = _txtBarcode.Text.Trim(),
                Brand = _txtBrand.Text.Trim(),
                CategoryID = selectedCategoryId.Value,
                Unit = _cmbUnit.SelectedItem.ToString(),
                PackageSize = _nudPackageSize.Value
            };
            return true;
        }

        private void ClearProductForm()
        {
            _errorProvider.Clear();
            _selectedProductId = 0;
            _txtProductName.Clear();
            _txtBarcode.Clear();
            _txtBrand.Clear();
            if (_cmbProductCategory.Items.Count > 0)
                _cmbProductCategory.SelectedIndex = 0;
            _cmbUnit.SelectedIndex = 0;
            _nudPackageSize.Value = 1.000M;
            _dgvProducts.ClearSelection();
        }

        #endregion

        #region Category Events

        private void OnCategoryGridSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelectionEvents || _dgvCategories.CurrentRow == null)
                return;

            if (!(_dgvCategories.CurrentRow.DataBoundItem is CategoryModel category))
                return;

            _errorProvider.Clear();
            _selectedCategoryId = category.CategoryID;
            _txtCategoryName.Text = category.CategoryName;
        }

        private void OnAddCategoryClick(object sender, EventArgs e)
        {
            _errorProvider.Clear();
            if (string.IsNullOrWhiteSpace(_txtCategoryName.Text))
            {
                _errorProvider.SetError(_txtCategoryName, "Kategori adı zorunludur.");
                return;
            }

            var name = _txtCategoryName.Text.Trim();
            ExecuteAction(() =>
            {
                _repository.AddCategory(name);
                LoadCategories();
                LoadProducts();
                ClearCategoryForm();
                SetStatus("Yeni kategori eklendi: " + name, false);
            });
        }

        private void OnUpdateCategoryClick(object sender, EventArgs e)
        {
            _errorProvider.Clear();
            if (_selectedCategoryId <= 0)
            {
                MessageBox.Show("Güncellemek için listeden bir kategori seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(_txtCategoryName.Text))
            {
                _errorProvider.SetError(_txtCategoryName, "Kategori adı zorunludur.");
                return;
            }

            var id = _selectedCategoryId;
            var name = _txtCategoryName.Text.Trim();
            ExecuteAction(() =>
            {
                _repository.UpdateCategory(id, name);
                LoadCategories();
                LoadProducts();
                ClearCategoryForm();
                SetStatus("Kategori güncellendi: " + name, false);
            });
        }

        private void OnDeleteCategoryClick(object sender, EventArgs e)
        {
            if (_selectedCategoryId <= 0)
            {
                MessageBox.Show("Silmek için listeden bir kategori seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                string.Format("'{0}' kategorisini silmek istediğinize emin misiniz?", _txtCategoryName.Text.Trim()),
                "Silme Onayı",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var id = _selectedCategoryId;
            ExecuteAction(() =>
            {
                _repository.DeleteCategory(id);
                LoadCategories();
                LoadProducts();
                ClearCategoryForm();
                SetStatus("Kategori silindi.", false);
            });
        }

        private void ClearCategoryForm()
        {
            _errorProvider.Clear();
            _selectedCategoryId = 0;
            _txtCategoryName.Clear();
            _dgvCategories.ClearSelection();
        }

        #endregion

        #region Market Events

        private void OnMarketGridSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelectionEvents || _dgvMarkets.CurrentRow == null)
                return;

            if (!(_dgvMarkets.CurrentRow.DataBoundItem is MarketModel market))
                return;

            _errorProvider.Clear();
            _selectedMarketId = market.MarketID;
            _txtMarketName.Text = market.MarketName;
            _txtMarketCity.Text = market.City;
        }

        private void OnAddMarketClick(object sender, EventArgs e)
        {
            _errorProvider.Clear();
            if (string.IsNullOrWhiteSpace(_txtMarketName.Text))
            {
                _errorProvider.SetError(_txtMarketName, "Market adı zorunludur.");
                return;
            }

            var name = _txtMarketName.Text.Trim();
            var city = _txtMarketCity.Text.Trim();
            ExecuteAction(() =>
            {
                _repository.AddMarket(name, city);
                LoadMarkets();
                ClearMarketForm();
                SetStatus("Yeni market eklendi: " + name, false);
            });
        }

        private void OnUpdateMarketClick(object sender, EventArgs e)
        {
            _errorProvider.Clear();
            if (_selectedMarketId <= 0)
            {
                MessageBox.Show("Güncellemek için listeden bir market seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(_txtMarketName.Text))
            {
                _errorProvider.SetError(_txtMarketName, "Market adı zorunludur.");
                return;
            }

            var id = _selectedMarketId;
            var name = _txtMarketName.Text.Trim();
            var city = _txtMarketCity.Text.Trim();
            ExecuteAction(() =>
            {
                _repository.UpdateMarket(id, name, city);
                LoadMarkets();
                ClearMarketForm();
                SetStatus("Market güncellendi: " + name, false);
            });
        }

        private void OnDeleteMarketClick(object sender, EventArgs e)
        {
            if (_selectedMarketId <= 0)
            {
                MessageBox.Show("Silmek için listeden bir market seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                string.Format("'{0}' marketini silmek istediğinize emin misiniz?", _txtMarketName.Text.Trim()),
                "Silme Onayı",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var id = _selectedMarketId;
            ExecuteAction(() =>
            {
                _repository.DeleteMarket(id);
                LoadMarkets();
                ClearMarketForm();
                SetStatus("Market silindi.", false);
            });
        }

        private void ClearMarketForm()
        {
            _errorProvider.Clear();
            _selectedMarketId = 0;
            _txtMarketName.Clear();
            _txtMarketCity.Clear();
            _dgvMarkets.ClearSelection();
        }

        #endregion

        #region UI Helpers

        private void ExecuteAction(Action action)
        {
            try
            {
                action();
            }
            catch (InvalidOperationException ex)
            {
                SetStatus(ex.Message, true);
                MessageBox.Show(ex.Message, "İşlem Yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (ArgumentException ex)
            {
                SetStatus(ex.Message, true);
                MessageBox.Show(ex.Message, "Geçersiz Giriş", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (SqlException ex)
            {
                SetStatus("Veritabanı hatası: " + ex.Message, true);
                MessageBox.Show("Veritabanı işlemi sırasında hata oluştu:\n" + ex.Message, "Veritabanı Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                SetStatus("Beklenmeyen hata: " + ex.Message, true);
                MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetStatus(string message, bool isError)
        {
            if (_statusLabel == null)
                return;
            _statusLabel.Text = message;
            _statusLabel.ForeColor = isError ? _dangerColor : _mutedColor;
        }

        private Panel CreateCardPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10)
            };
            panel.Paint += DrawSubtleBorder;
            return panel;
        }

        private void DrawSubtleBorder(object sender, PaintEventArgs e)
        {
            if (!(sender is Control ctrl))
                return;
            using (var pen = new Pen(_borderColor))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, ctrl.Width - 1, ctrl.Height - 1);
            }
        }

        private DataGridView CreateStyledGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                EnableHeadersVisualStyles = false,
                GridColor = Color.FromArgb(232, 236, 242)
            };

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = _primaryColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Padding = new Padding(6, 8, 6, 8)
            };
            grid.ColumnHeadersHeight = 36;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White,
                ForeColor = _headingColor,
                SelectionBackColor = Color.FromArgb(223, 236, 250),
                SelectionForeColor = _primaryColor,
                Padding = new Padding(6, 4, 6, 4)
            };
            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 250, 253)
            };
            grid.RowTemplate.Height = 32;
            return grid;
        }

        private Label CreateSectionTitle(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = _primaryColor,
                Margin = new Padding(0, 0, 0, 10)
            };
        }

        private Label CreateInlineLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = _headingColor,
                Margin = new Padding(0, 7, 4, 4)
            };
        }

        private void AddFieldRow(TableLayoutPanel table, int labelRow, string labelText, Control input)
        {
            var lbl = new Label
            {
                Text = labelText,
                AutoSize = true,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, 6, 0, 2)
            };
            input.Margin = new Padding(0, 0, 20, 4);
            table.Controls.Add(lbl, 0, labelRow);
            table.Controls.Add(input, 0, labelRow + 1);
        }

        private Button CreateButton(string text, Color backColor, Color foreColor)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(88, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = foreColor,
                Cursor = Cursors.Hand,
                Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(0, 2, 8, 4)
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        #endregion
    }
}
