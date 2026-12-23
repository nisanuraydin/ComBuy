using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ComBuy.Shopping;

namespace ComBuy.Catalog
{
    public partial class UrunMarketForm : Form
    {
        private const int PageBatchSize = 60;

        // Shared palette fields (also referenced by partial class Pricing/PriceManagement.cs)
        private readonly Color _primaryColor = Color.FromArgb(0, 40, 105);
        private readonly Color _accentColor = Color.FromArgb(0, 106, 97);
        private readonly Color _dangerColor = Color.FromArgb(185, 28, 28);
        private readonly Color _neutralBg = Color.FromArgb(234, 239, 246);
        private readonly Color _pageBg = Color.FromArgb(247, 249, 252);
        private readonly Color _headingColor = Color.FromArgb(25, 28, 30);
        private readonly Color _mutedColor = Color.FromArgb(68, 70, 81);
        private readonly Color _borderColor = Color.FromArgb(215, 222, 232);

        private readonly CatalogRepository _repository;
        private readonly ShoppingListRepository _shoppingRepo;
        private readonly ErrorProvider _errorProvider;
        private readonly Timer _liveSearchTimer;

        // Views: Products Catalog (default), Markets Catalog, Admin/Price Management (secondary)
        private Panel _viewHost;
        private Panel _catalogView;
        private Panel _marketsView;
        private Panel _adminView;
        private Label _statusLabel;

        // Hero header & active shopping list bar
        private CatalogPillButton _btnModeProducts;
        private CatalogPillButton _btnModeMarkets;
        private ComboBox _cmbActiveList;
        private Label _lblActiveListBadge;
        private TextBox _txtCatalogSearch;

        // Product catalog filter controls
        private FlowLayoutPanel _flpMarketChips;
        private FlowLayoutPanel _flpCategoryChips;
        private ComboBox _cmbBrandFilter;
        private ComboBox _cmbUnitFilter;
        private TextBox _txtMinPrice;
        private TextBox _txtMaxPrice;
        private CatalogPillButton _pillDiscountOnly;
        private CatalogPillButton _pillPricedOnly;
        private CatalogPillButton _pillInListOnly;
        private ComboBox _cmbSortOrder;
        private Label _lblCatalogCount;
        private Button _btnResetAllFilters;
        private FlowLayoutPanel _flpProductCards;
        private CatalogPillButton _btnLoadMoreCards;

        // Market catalog controls
        private TextBox _txtMarketSearch;
        private ComboBox _cmbMarketCityFilter;
        private ComboBox _cmbMarketSort;
        private Label _lblMarketsCount;
        private FlowLayoutPanel _flpMarketCards;

        // Catalog in-memory state
        private List<CategoryModel> _allCategories = new List<CategoryModel>();
        private List<MarketModel> _allMarkets = new List<MarketModel>();
        private List<CatalogProductView> _allCatalogProducts = new List<CatalogProductView>();
        private List<CatalogProductView> _filteredCatalogProducts = new List<CatalogProductView>();
        private List<MarketCatalogSummary> _marketSummaries = new List<MarketCatalogSummary>();
        private Dictionary<int, List<CatalogMarketOffer>> _offersByProduct = new Dictionary<int, List<CatalogMarketOffer>>();
        private readonly List<CatalogProductCard> _cardPool = new List<CatalogProductCard>();
        private readonly Dictionary<string, Image> _thumbnails = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        private int? _filterMarketId;
        private int? _filterCategoryId;
        private int _visibleCardLimit = PageBatchSize;
        private bool _suppressCatalogFilterEvents;

        // Active shopping list state
        private List<ShoppingListModel> _openShoppingLists = new List<ShoppingListModel>();
        private int _activeListId;
        private readonly Dictionary<int, ShoppingListItemModel> _activeListItemsByProduct =
            new Dictionary<int, ShoppingListItemModel>();
        private bool _suppressListComboEvents;

        // Secondary Admin / Backoffice controls (preserved for PriceManagement.cs & API import)
        private readonly BindingSource _productsBindingSource = new BindingSource();
        private readonly BindingSource _categoriesBindingSource = new BindingSource();
        private readonly BindingSource _marketsBindingSource = new BindingSource();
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
        private CheckBox _apiOnly;
        private PictureBox _productPhoto;
        private Label _photoCaption;
        private readonly Dictionary<ProductModel, string> _apiAmounts = new Dictionary<ProductModel, string>();
        private DataGridView _dgvCategories;
        private TextBox _txtCategoryName;
        private int _selectedCategoryId;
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
            _shoppingRepo = new ShoppingListRepository(_repository.ConnectionString);
            InitializeComponent();

            _errorProvider = new ErrorProvider(this.components)
            {
                BlinkStyle = ErrorBlinkStyle.NeverBlink
            };

            _liveSearchTimer = new Timer(this.components) { Interval = 180 };
            _liveSearchTimer.Tick += (s, e) =>
            {
                _liveSearchTimer.Stop();
                _visibleCardLimit = PageBatchSize;
                ApplyCatalogFiltersAndRender();
            };

            BuildLayout();
            Load += OnFormLoad;
            Disposed += (s, e) => ClearThumbnails();
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            RefreshAllData();
        }

        #region Shell & View Switching

        private void BuildLayout()
        {
            BackColor = _pageBg;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            Padding = new Padding(10, 8, 10, 8);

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
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            Controls.Add(root);

            _viewHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _pageBg,
                Margin = Padding.Empty
            };

            _catalogView = BuildCatalogDiscoveryView();
            _marketsView = BuildMarketsCatalogView();
            _adminView = BuildAdminManagementView();

            _marketsView.Visible = false;
            _adminView.Visible = false;

            _viewHost.Controls.Add(_catalogView);
            _viewHost.Controls.Add(_marketsView);
            _viewHost.Controls.Add(_adminView);
            root.Controls.Add(_viewHost, 0, 0);

            var statusBar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(12, 5, 12, 4),
                Margin = new Padding(0, 6, 0, 0)
            };
            statusBar.Paint += DrawSubtleBorder;
            _statusLabel = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = _mutedColor,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Text = "Hazır."
            };
            statusBar.Controls.Add(_statusLabel);
            root.Controls.Add(statusBar, 0, 1);
        }

        private void SwitchPrimaryMode(bool showMarkets)
        {
            _adminView.Visible = false;
            _catalogView.Visible = !showMarkets;
            _marketsView.Visible = showMarkets;

            _btnModeProducts.IsSelected = !showMarkets;
            _btnModeMarkets.IsSelected = showMarkets;
            _btnModeProducts.Invalidate();
            _btnModeMarkets.Invalidate();

            if (showMarkets)
                RenderMarketCards();
            else
                ResizeProductCards();
        }

        private void ShowAdminManagementView()
        {
            _catalogView.Visible = false;
            _marketsView.Visible = false;
            _adminView.Visible = true;
            SetStatus("Yönetim paneli açık. Katalog görünümüne dönmek için üstteki düğmeyi kullanın.", false);
        }

        private void ReturnFromAdminToCatalog()
        {
            _adminView.Visible = false;
            _marketsView.Visible = false;
            _catalogView.Visible = true;
            RefreshAllData();
        }

        #endregion

        #region Primary View 1: Trendyol Go Product Catalog & Rich Filtering

        private Panel BuildCatalogDiscoveryView()
        {
            var container = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _pageBg
            };

            // 1) Gradient Hero Banner (Mode switch + Active Shopping List selector + Instant Search)
            var hero = new GradientBannerPanel
            {
                Dock = DockStyle.Top,
                Height = 108,
                Padding = new Padding(16, 10, 16, 12)
            };

            var heroTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            heroTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            heroTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            heroTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            heroTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            hero.Controls.Add(heroTable);

            // Top-left: Mode switcher pills
            var modeFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };

            _btnModeProducts = new CatalogPillButton("🛍  Ürün Kataloğu")
            {
                IsSelected = true,
                SelectedBackColor = CatalogGraphics.Mint,
                SelectedForeColor = CatalogGraphics.Navy,
                UnselectedBackColor = Color.FromArgb(28, 72, 134),
                UnselectedForeColor = Color.White
            };
            _btnModeProducts.Click += (s, e) => SwitchPrimaryMode(false);

            _btnModeMarkets = new CatalogPillButton("🏪  Market Kataloğu")
            {
                IsSelected = false,
                SelectedBackColor = CatalogGraphics.Mint,
                SelectedForeColor = CatalogGraphics.Navy,
                UnselectedBackColor = Color.FromArgb(28, 72, 134),
                UnselectedForeColor = Color.White
            };
            _btnModeMarkets.Click += (s, e) => SwitchPrimaryMode(true);

            modeFlow.Controls.Add(_btnModeProducts);
            modeFlow.Controls.Add(_btnModeMarkets);
            heroTable.Controls.Add(modeFlow, 0, 0);

            // Top-right: Active Shopping List Quick Target + New List + Discreet Management button
            var listBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };

            var lblTarget = new Label
            {
                Text = "☷ Aktif Liste:",
                AutoSize = true,
                ForeColor = Color.FromArgb(222, 235, 255),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, 7, 4, 0),
                BackColor = Color.Transparent
            };
            listBar.Controls.Add(lblTarget);

            _cmbActiveList = new ComboBox
            {
                Width = 178,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                Margin = new Padding(0, 4, 6, 0),
                AccessibleName = "Aktif alışveriş listesi"
            };
            _cmbActiveList.SelectedIndexChanged += OnActiveShoppingListChanged;
            listBar.Controls.Add(_cmbActiveList);

            _lblActiveListBadge = new Label
            {
                Text = "0 ürün",
                AutoSize = true,
                BackColor = Color.FromArgb(20, 92, 118),
                ForeColor = CatalogGraphics.Mint,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Padding = new Padding(7, 4, 7, 4),
                Margin = new Padding(0, 5, 6, 0)
            };
            listBar.Controls.Add(_lblActiveListBadge);

            var btnQuickNewList = new CatalogPillButton("+ Yeni Liste")
            {
                IsSelected = true,
                SelectedBackColor = Color.White,
                SelectedForeColor = CatalogGraphics.Navy,
                Height = 28,
                MinimumSize = new Size(76, 28),
                Margin = new Padding(0, 2, 6, 0)
            };
            btnQuickNewList.Click += (s, e) => PromptCreateNewShoppingList();
            listBar.Controls.Add(btnQuickNewList);

            var btnAdmin = new CatalogPillButton("⚙ Yönetim")
            {
                IsSelected = false,
                UnselectedBackColor = Color.FromArgb(20, 58, 114),
                UnselectedForeColor = Color.FromArgb(215, 228, 250),
                Height = 28,
                MinimumSize = new Size(72, 28),
                Margin = new Padding(0, 2, 0, 0)
            };
            btnAdmin.Click += (s, e) => ShowAdminManagementView();
            listBar.Controls.Add(btnAdmin);

            heroTable.Controls.Add(listBar, 1, 0);

            // Row 2: Instant Search Bar
            var searchRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 6, 0, 0)
            };
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var searchBoxHost = new RoundedInputHost
            {
                Dock = DockStyle.Fill,
                Height = 36,
                Margin = new Padding(0, 1, 8, 0),
                Padding = new Padding(14, 7, 14, 4)
            };
            _txtCatalogSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Regular),
                AccessibleName = "Ürün, marka, kategori veya barkod ara"
            };
            _txtCatalogSearch.TextChanged += (s, e) =>
            {
                if (_suppressCatalogFilterEvents)
                    return;
                _liveSearchTimer.Stop();
                _liveSearchTimer.Start();
            };
            _txtCatalogSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    _liveSearchTimer.Stop();
                    _visibleCardLimit = PageBatchSize;
                    ApplyCatalogFiltersAndRender();
                }
            };
            searchBoxHost.Controls.Add(_txtCatalogSearch);
            searchBoxHost.Click += (s, e) => _txtCatalogSearch.Focus();
            searchRow.Controls.Add(searchBoxHost, 0, 0);

            var btnHeroSearch = new CatalogPillButton("Ara")
            {
                IsSelected = true,
                SelectedBackColor = CatalogGraphics.Mint,
                SelectedForeColor = CatalogGraphics.Navy,
                Height = 35,
                MinimumSize = new Size(74, 35),
                Margin = new Padding(0, 1, 6, 0)
            };
            btnHeroSearch.Click += (s, e) =>
            {
                _liveSearchTimer.Stop();
                _visibleCardLimit = PageBatchSize;
                ApplyCatalogFiltersAndRender();
            };
            searchRow.Controls.Add(btnHeroSearch, 1, 0);

            var btnHeroClear = new CatalogPillButton("Temizle")
            {
                IsSelected = true,
                SelectedBackColor = CatalogGraphics.Pale,
                SelectedForeColor = CatalogGraphics.Navy,
                Height = 35,
                MinimumSize = new Size(86, 35),
                Margin = new Padding(0, 1, 0, 0)
            };
            btnHeroClear.Click += (s, e) => ResetAllCatalogFilters();
            searchRow.Controls.Add(btnHeroClear, 2, 0);

            heroTable.Controls.Add(searchRow, 0, 1);
            heroTable.SetColumnSpan(searchRow, 2);

            // 2) Quick Market & Category Chips + Advanced Filter Bar
            var filtersStack = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                BackColor = _pageBg,
                Padding = new Padding(0, 8, 0, 4)
            };

            _flpMarketChips = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                BackColor = _pageBg,
                Padding = new Padding(2, 0, 2, 2),
                Margin = Padding.Empty
            };

            _flpCategoryChips = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                BackColor = _pageBg,
                Padding = new Padding(2, 2, 2, 4),
                Margin = Padding.Empty
            };

            var advBar = CreateCardPanel();
            advBar.Dock = DockStyle.Top;
            advBar.AutoSize = true;
            advBar.Padding = new Padding(10, 6, 10, 6);

            var advFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.White,
                Margin = Padding.Empty
            };

            advFlow.Controls.Add(CreateFilterLabel("Marka:"));
            _cmbBrandFilter = new ComboBox
            {
                Width = 138,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(2, 4, 10, 4)
            };
            _cmbBrandFilter.SelectedIndexChanged += (s, e) => OnFilterControlChanged();
            advFlow.Controls.Add(_cmbBrandFilter);

            advFlow.Controls.Add(CreateFilterLabel("Birim:"));
            _cmbUnitFilter = new ComboBox
            {
                Width = 108,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(2, 4, 10, 4)
            };
            _cmbUnitFilter.Items.AddRange(new object[] { "Tümü", "kg / g", "L / ml", "adet" });
            _cmbUnitFilter.SelectedIndex = 0;
            _cmbUnitFilter.SelectedIndexChanged += (s, e) => OnFilterControlChanged();
            advFlow.Controls.Add(_cmbUnitFilter);

            advFlow.Controls.Add(CreateFilterLabel("Fiyat (TL):"));
            _txtMinPrice = new TextBox
            {
                Width = 56,
                Margin = new Padding(2, 5, 3, 4),
                AccessibleName = "En düşük fiyat"
            };
            _txtMinPrice.TextChanged += (s, e) =>
            {
                if (!_suppressCatalogFilterEvents)
                {
                    _liveSearchTimer.Stop();
                    _liveSearchTimer.Start();
                }
            };
            advFlow.Controls.Add(_txtMinPrice);
            advFlow.Controls.Add(new Label
            {
                Text = "–",
                AutoSize = true,
                ForeColor = _mutedColor,
                Margin = new Padding(0, 8, 3, 4)
            });
            _txtMaxPrice = new TextBox
            {
                Width = 56,
                Margin = new Padding(0, 5, 10, 4),
                AccessibleName = "En yüksek fiyat"
            };
            _txtMaxPrice.TextChanged += (s, e) =>
            {
                if (!_suppressCatalogFilterEvents)
                {
                    _liveSearchTimer.Stop();
                    _liveSearchTimer.Start();
                }
            };
            advFlow.Controls.Add(_txtMaxPrice);

            _pillDiscountOnly = new CatalogPillButton("% İndirimliler")
            {
                SelectedBackColor = CatalogGraphics.OrangeBadge,
                SelectedForeColor = Color.White,
                Height = 29,
                MinimumSize = new Size(96, 29)
            };
            _pillDiscountOnly.Click += (s, e) =>
            {
                _pillDiscountOnly.IsSelected = !_pillDiscountOnly.IsSelected;
                _pillDiscountOnly.Invalidate();
                OnFilterControlChanged();
            };
            advFlow.Controls.Add(_pillDiscountOnly);

            _pillPricedOnly = new CatalogPillButton("Fiyatı Olanlar")
            {
                SelectedBackColor = CatalogGraphics.Teal,
                SelectedForeColor = Color.White,
                Height = 29,
                MinimumSize = new Size(96, 29)
            };
            _pillPricedOnly.Click += (s, e) =>
            {
                _pillPricedOnly.IsSelected = !_pillPricedOnly.IsSelected;
                _pillPricedOnly.Invalidate();
                OnFilterControlChanged();
            };
            advFlow.Controls.Add(_pillPricedOnly);

            _pillInListOnly = new CatalogPillButton("✓ Listemdekiler")
            {
                SelectedBackColor = CatalogGraphics.Teal,
                SelectedForeColor = Color.White,
                Height = 29,
                MinimumSize = new Size(106, 29)
            };
            _pillInListOnly.Click += (s, e) =>
            {
                _pillInListOnly.IsSelected = !_pillInListOnly.IsSelected;
                _pillInListOnly.Invalidate();
                OnFilterControlChanged();
            };
            advFlow.Controls.Add(_pillInListOnly);

            advFlow.Controls.Add(CreateFilterLabel("Sırala:"));
            _cmbSortOrder = new ComboBox
            {
                Width = 158,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(2, 4, 4, 4)
            };
            _cmbSortOrder.Items.AddRange(new object[]
            {
                "Önerilen Sıralama",
                "Fiyat: En Ucuz",
                "Fiyat: En Pahalı",
                "Birim Fiyat: En Ekonomik",
                "İndirimliler Önce",
                "Ürün Adı (A → Z)"
            });
            _cmbSortOrder.SelectedIndex = 0;
            _cmbSortOrder.SelectedIndexChanged += (s, e) => OnFilterControlChanged();
            advFlow.Controls.Add(_cmbSortOrder);

            advBar.Controls.Add(advFlow);

            // Dock order inside filtersStack (reverse add order for DockStyle.Top)
            filtersStack.Controls.Add(advBar);
            filtersStack.Controls.Add(_flpCategoryChips);
            filtersStack.Controls.Add(_flpMarketChips);

            // 3) Result Summary Bar
            var summaryRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = _pageBg,
                Padding = new Padding(4, 2, 4, 2)
            };
            _lblCatalogCount = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = _primaryColor,
                AutoEllipsis = true
            };
            var rightActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                BackColor = _pageBg,
                Margin = Padding.Empty
            };
            _btnResetAllFilters = new Button
            {
                Text = "✕ Filtreleri Sıfırla",
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(254, 226, 226),
                ForeColor = _dangerColor,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Visible = false,
                Margin = new Padding(0, 1, 6, 0)
            };
            _btnResetAllFilters.FlatAppearance.BorderSize = 0;
            _btnResetAllFilters.Click += (s, e) => ResetAllCatalogFilters();

            var btnQuickRefresh = new Button
            {
                Text = "↻ Yenile",
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                BackColor = CatalogGraphics.Pale,
                ForeColor = _primaryColor,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnQuickRefresh.FlatAppearance.BorderSize = 0;
            btnQuickRefresh.Click += (s, e) => RefreshAllData();

            rightActions.Controls.Add(_btnResetAllFilters);
            rightActions.Controls.Add(btnQuickRefresh);
            summaryRow.Controls.Add(_lblCatalogCount);
            summaryRow.Controls.Add(rightActions);

            // 4) Scrollable Product Cards Grid
            _flpProductCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                BackColor = _pageBg,
                Padding = new Padding(0, 2, 0, 12)
            };
            _flpProductCards.SizeChanged += (s, e) => ResizeProductCards();

            _btnLoadMoreCards = new CatalogPillButton("Daha Fazla Ürün Göster")
            {
                IsSelected = true,
                SelectedBackColor = CatalogGraphics.Navy,
                SelectedForeColor = Color.White,
                Height = 36,
                MinimumSize = new Size(220, 36),
                Visible = false,
                Margin = new Padding(8, 12, 8, 16)
            };
            _btnLoadMoreCards.Click += (s, e) =>
            {
                _visibleCardLimit += PageBatchSize;
                RenderProductCards(false);
            };

            container.Controls.Add(_flpProductCards);
            container.Controls.Add(summaryRow);
            container.Controls.Add(filtersStack);
            container.Controls.Add(hero);
            return container;
        }

        private Label CreateFilterLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = _headingColor,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                Margin = new Padding(2, 8, 2, 4)
            };
        }

        private void OnFilterControlChanged()
        {
            if (_suppressCatalogFilterEvents)
                return;
            _visibleCardLimit = PageBatchSize;
            ApplyCatalogFiltersAndRender();
        }

        private void ResetAllCatalogFilters()
        {
            _suppressCatalogFilterEvents = true;
            try
            {
                _filterMarketId = null;
                _filterCategoryId = null;
                _txtCatalogSearch.Clear();
                if (_cmbBrandFilter.Items.Count > 0)
                    _cmbBrandFilter.SelectedIndex = 0;
                if (_cmbUnitFilter.Items.Count > 0)
                    _cmbUnitFilter.SelectedIndex = 0;
                _txtMinPrice.Clear();
                _txtMaxPrice.Clear();
                _pillDiscountOnly.IsSelected = false;
                _pillDiscountOnly.Invalidate();
                _pillPricedOnly.IsSelected = false;
                _pillPricedOnly.Invalidate();
                _pillInListOnly.IsSelected = false;
                _pillInListOnly.Invalidate();
                if (_cmbSortOrder.Items.Count > 0)
                    _cmbSortOrder.SelectedIndex = 0;
            }
            finally
            {
                _suppressCatalogFilterEvents = false;
            }

            UpdateChipSelectionStates();
            _visibleCardLimit = PageBatchSize;
            ApplyCatalogFiltersAndRender();
        }

        #endregion

        #region Primary View 2: Market Catalog Cards

        private Panel BuildMarketsCatalogView()
        {
            var container = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _pageBg
            };

            var header = new GradientBannerPanel
            {
                Dock = DockStyle.Top,
                Height = 96,
                Padding = new Padding(16, 10, 16, 10)
            };

            var headerTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            headerTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            headerTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            header.Controls.Add(headerTable);

            var modeFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            var btnBackToProducts = new CatalogPillButton("🛍  Ürün Kataloğu")
            {
                IsSelected = false,
                UnselectedBackColor = Color.FromArgb(28, 72, 134),
                UnselectedForeColor = Color.White
            };
            btnBackToProducts.Click += (s, e) => SwitchPrimaryMode(false);

            var btnMarketsActive = new CatalogPillButton("🏪  Market Kataloğu")
            {
                IsSelected = true,
                SelectedBackColor = CatalogGraphics.Mint,
                SelectedForeColor = CatalogGraphics.Navy
            };
            modeFlow.Controls.Add(btnBackToProducts);
            modeFlow.Controls.Add(btnMarketsActive);
            headerTable.Controls.Add(modeFlow, 0, 0);

            var btnAdminFromMarkets = new CatalogPillButton("⚙ Yönetim")
            {
                IsSelected = false,
                UnselectedBackColor = Color.FromArgb(20, 58, 114),
                UnselectedForeColor = Color.FromArgb(215, 228, 250),
                Height = 28,
                MinimumSize = new Size(72, 28)
            };
            btnAdminFromMarkets.Click += (s, e) => ShowAdminManagementView();
            headerTable.Controls.Add(btnAdminFromMarkets, 1, 0);

            var filterFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 4, 0, 0)
            };

            var searchHost = new RoundedInputHost
            {
                Width = 280,
                Height = 33,
                Padding = new Padding(12, 6, 12, 4),
                Margin = new Padding(0, 1, 10, 0)
            };
            _txtMarketSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.75F),
                AccessibleName = "Market veya şehir ara"
            };
            _txtMarketSearch.TextChanged += (s, e) => RenderMarketCards();
            searchHost.Controls.Add(_txtMarketSearch);
            filterFlow.Controls.Add(searchHost);

            filterFlow.Controls.Add(new Label
            {
                Text = "Şehir:",
                AutoSize = true,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, 8, 4, 0),
                BackColor = Color.Transparent
            });

            _cmbMarketCityFilter = new ComboBox
            {
                Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 5, 10, 0)
            };
            _cmbMarketCityFilter.SelectedIndexChanged += (s, e) => RenderMarketCards();
            filterFlow.Controls.Add(_cmbMarketCityFilter);

            filterFlow.Controls.Add(new Label
            {
                Text = "Sırala:",
                AutoSize = true,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(0, 8, 4, 0),
                BackColor = Color.Transparent
            });

            _cmbMarketSort = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 5, 8, 0)
            };
            _cmbMarketSort.Items.AddRange(new object[]
            {
                "Ürün Çeşidi (Çoktan Aza)",
                "İndirimli Ürün Sayısı",
                "En Ucuz Fiyat Liderliği",
                "Market Adı (A → Z)"
            });
            _cmbMarketSort.SelectedIndex = 0;
            _cmbMarketSort.SelectedIndexChanged += (s, e) => RenderMarketCards();
            filterFlow.Controls.Add(_cmbMarketSort);

            headerTable.Controls.Add(filterFlow, 0, 1);
            headerTable.SetColumnSpan(filterFlow, 2);

            var infoPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 34,
                BackColor = _pageBg,
                Padding = new Padding(6, 6, 6, 2)
            };
            _lblMarketsCount = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = _primaryColor,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            infoPanel.Controls.Add(_lblMarketsCount);

            _flpMarketCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                BackColor = _pageBg,
                Padding = new Padding(0, 4, 0, 12)
            };
            _flpMarketCards.SizeChanged += (s, e) => ResizeMarketCards();

            container.Controls.Add(_flpMarketCards);
            container.Controls.Add(infoPanel);
            container.Controls.Add(header);
            return container;
        }

        private void RenderMarketCards()
        {
            if (_flpMarketCards == null)
                return;

            string query = (_txtMarketSearch?.Text ?? string.Empty).Trim();
            string selectedCity = _cmbMarketCityFilter?.SelectedItem as string;
            bool filterCity = !string.IsNullOrWhiteSpace(selectedCity) && selectedCity != "(Tüm Şehirler)";

            var matches = _marketSummaries.Where(ms =>
            {
                if (ms?.Market == null)
                    return false;
                if (filterCity && !string.Equals(ms.Market.City ?? string.Empty, selectedCity, StringComparison.CurrentCultureIgnoreCase))
                    return false;
                if (query.Length > 0 &&
                    !ContainsTr(ms.Market.MarketName, query) &&
                    !ContainsTr(ms.Market.City, query))
                    return false;
                return true;
            }).ToList();

            switch (_cmbMarketSort?.SelectedIndex ?? 0)
            {
                case 1:
                    matches = matches.OrderByDescending(m => m.DiscountedCount).ThenByDescending(m => m.ProductCount).ToList();
                    break;
                case 2:
                    matches = matches.OrderByDescending(m => m.CheapestWinCount).ThenByDescending(m => m.ProductCount).ToList();
                    break;
                case 3:
                    matches = matches.OrderBy(m => m.Market.MarketName, StringComparer.Create(CatalogGraphics.Tr, true)).ToList();
                    break;
                default:
                    matches = matches.OrderByDescending(m => m.ProductCount).ThenBy(m => m.Market.MarketName).ToList();
                    break;
            }

            _lblMarketsCount.Text = matches.Count + " market listeleniyor  •  Bir market seçerek o marketteki tüm ürünleri ve indirimleri filtreleyebilirsiniz.";

            _flpMarketCards.SuspendLayout();
            while (_flpMarketCards.Controls.Count > 0)
                _flpMarketCards.Controls[0].Dispose();

            foreach (var summary in matches)
            {
                var card = new CatalogMarketCard();
                card.Bind(summary);
                var marketId = summary.Market.MarketID;
                card.BrowseMarketClicked += (s, e) => JumpToMarketCatalog(marketId, false);
                card.BrowseDiscountsClicked += (s, e) => JumpToMarketCatalog(marketId, true);
                _flpMarketCards.Controls.Add(card);
            }

            if (matches.Count == 0)
            {
                _flpMarketCards.Controls.Add(new Label
                {
                    AutoSize = true,
                    ForeColor = _mutedColor,
                    Font = new Font("Segoe UI", 10F),
                    Text = "Aramanıza uygun market bulunamadı.",
                    Margin = new Padding(12)
                });
            }

            ResizeMarketCards();
            _flpMarketCards.ResumeLayout(true);
        }

        private void ResizeMarketCards()
        {
            if (_flpMarketCards == null || _flpMarketCards.Controls.Count == 0)
                return;
            int avail = Math.Max(260, _flpMarketCards.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);
            int cols = Math.Max(1, Math.Min(4, avail / 280));
            int cardW = Math.Max(250, (avail / cols) - 16);
            foreach (Control ctrl in _flpMarketCards.Controls)
            {
                if (ctrl is CatalogMarketCard)
                    ctrl.Size = new Size(cardW, 206);
            }
        }

        private void JumpToMarketCatalog(int marketId, bool onlyDiscounts)
        {
            _suppressCatalogFilterEvents = true;
            try
            {
                _filterMarketId = marketId;
                _pillDiscountOnly.IsSelected = onlyDiscounts;
                _pillDiscountOnly.Invalidate();
            }
            finally
            {
                _suppressCatalogFilterEvents = false;
            }

            UpdateChipSelectionStates();
            SwitchPrimaryMode(false);
            _visibleCardLimit = PageBatchSize;
            ApplyCatalogFiltersAndRender();
        }

        #endregion

        #region Catalog Data Loading, Filtering & Rendering

        public void RefreshAllData()
        {
            try
            {
                LoadShoppingListsState(null);
                LoadCategories();
                LoadMarkets();
                LoadProducts();
                BuildCatalogDataset();
                RebuildQuickFilterChips();
                ApplyCatalogFiltersAndRender();
                if (_marketsView.Visible)
                    RenderMarketCards();
                SetStatus("Katalog hazır: " + _allCatalogProducts.Count + " ürün ve " + _allMarkets.Count + " market yüklendi.", false);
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

        private void BuildCatalogDataset()
        {
            var dbProducts = _repository.SearchProducts(null, null);
            _offersByProduct = _repository.GetLatestProductOffers();
            _marketSummaries = _repository.BuildMarketSummaries(_allMarkets, _offersByProduct);

            var catalog = new List<CatalogProductView>(dbProducts.Count + 8);
            var seenBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in dbProducts)
            {
                if (!string.IsNullOrWhiteSpace(p.Barcode))
                    seenBarcodes.Add(p.Barcode);

                _offersByProduct.TryGetValue(p.ProductID, out var offers);
                catalog.Add(new CatalogProductView
                {
                    Product = p,
                    Offers = offers ?? new List<CatalogMarketOffer>()
                });
            }

            try
            {
                foreach (var apiItem in Services.SavedApiProducts.Load())
                {
                    if (string.IsNullOrWhiteSpace(apiItem?.Barcode) || !seenBarcodes.Add(apiItem.Barcode))
                        continue;

                    Services.ApiProductModel.TryGetPackage(apiItem.Quantity, out var unit, out var size);
                    catalog.Add(new CatalogProductView
                    {
                        Product = new ProductModel
                        {
                            ProductID = 0,
                            Barcode = apiItem.Barcode,
                            ProductName = string.IsNullOrWhiteSpace(apiItem.Name) ? apiItem.Barcode : apiItem.Name,
                            Brand = apiItem.Brands ?? string.Empty,
                            CategoryID = 0,
                            CategoryName = "Open Food Facts",
                            Unit = unit ?? string.Empty,
                            PackageSize = size
                        },
                        RawApiQuantity = apiItem.Quantity,
                        Offers = new List<CatalogMarketOffer>()
                    });
                }
            }
            catch
            {
                // Local API JSON optional; SQL catalog always remains primary.
            }

            _allCatalogProducts = catalog;

            if (_btnModeProducts != null)
                _btnModeProducts.Text = "🛍  Ürün Kataloğu (" + _allCatalogProducts.Count + ")";
            if (_btnModeMarkets != null)
                _btnModeMarkets.Text = "🏪  Market Kataloğu (" + _allMarkets.Count + ")";

            PopulateBrandFilterChoices();
            PopulateMarketCityChoices();
        }

        private void PopulateBrandFilterChoices()
        {
            if (_cmbBrandFilter == null)
                return;

            var previous = _cmbBrandFilter.SelectedItem as string;
            var brands = _allCatalogProducts
                .Select(x => (x.Product?.Brand ?? string.Empty).Trim())
                .Where(b => b.Length > 0)
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(b => b, StringComparer.Create(CatalogGraphics.Tr, true))
                .ToList();

            _suppressCatalogFilterEvents = true;
            try
            {
                _cmbBrandFilter.Items.Clear();
                _cmbBrandFilter.Items.Add("(Tüm Markalar)");
                foreach (var b in brands)
                    _cmbBrandFilter.Items.Add(b);

                int idx = !string.IsNullOrWhiteSpace(previous) ? _cmbBrandFilter.Items.IndexOf(previous) : 0;
                _cmbBrandFilter.SelectedIndex = idx >= 0 ? idx : 0;
            }
            finally
            {
                _suppressCatalogFilterEvents = false;
            }
        }

        private void PopulateMarketCityChoices()
        {
            if (_cmbMarketCityFilter == null)
                return;

            var cities = _allMarkets
                .Select(m => (m.City ?? string.Empty).Trim())
                .Where(c => c.Length > 0)
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(c => c, StringComparer.Create(CatalogGraphics.Tr, true))
                .ToList();

            _cmbMarketCityFilter.Items.Clear();
            _cmbMarketCityFilter.Items.Add("(Tüm Şehirler)");
            foreach (var city in cities)
                _cmbMarketCityFilter.Items.Add(city);
            _cmbMarketCityFilter.SelectedIndex = 0;
        }

        private void RebuildQuickFilterChips()
        {
            // Market chips
            _flpMarketChips.SuspendLayout();
            while (_flpMarketChips.Controls.Count > 0)
                _flpMarketChips.Controls[0].Dispose();

            _flpMarketChips.Controls.Add(new Label
            {
                Text = "Market:",
                AutoSize = true,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                Margin = new Padding(2, 8, 6, 4)
            });

            var allMktBtn = CreateChipButton("Tüm Marketler", null, true);
            _flpMarketChips.Controls.Add(allMktBtn);

            foreach (var summary in _marketSummaries)
            {
                if (summary?.Market == null)
                    continue;
                string label = summary.ProductCount > 0
                    ? string.Format("{0} ({1})", summary.Market.MarketName, summary.ProductCount)
                    : summary.Market.MarketName;
                var chip = CreateChipButton(label, summary.Market.MarketID, true);
                _flpMarketChips.Controls.Add(chip);
            }
            _flpMarketChips.ResumeLayout(true);

            // Category chips
            _flpCategoryChips.SuspendLayout();
            while (_flpCategoryChips.Controls.Count > 0)
                _flpCategoryChips.Controls[0].Dispose();

            _flpCategoryChips.Controls.Add(new Label
            {
                Text = "Kategori:",
                AutoSize = true,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                Margin = new Padding(2, 8, 6, 4)
            });

            var countsByCategory = _allCatalogProducts
                .Where(x => x.Product != null && x.Product.CategoryID > 0)
                .GroupBy(x => x.Product.CategoryID)
                .ToDictionary(g => g.Key, g => g.Count());

            var allCatBtn = CreateChipButton("Tümü (" + _allCatalogProducts.Count + ")", null, false);
            _flpCategoryChips.Controls.Add(allCatBtn);

            foreach (var cat in _allCategories)
            {
                countsByCategory.TryGetValue(cat.CategoryID, out var cnt);
                var chip = CreateChipButton(string.Format("{0} ({1})", cat.CategoryName, cnt), cat.CategoryID, false);
                _flpCategoryChips.Controls.Add(chip);
            }
            _flpCategoryChips.ResumeLayout(true);

            UpdateChipSelectionStates();
        }

        private CatalogPillButton CreateChipButton(string text, int? id, bool isMarketChip)
        {
            var btn = new CatalogPillButton(text)
            {
                Tag = id,
                Height = 28,
                MinimumSize = new Size(52, 28),
                SelectedBackColor = isMarketChip ? CatalogGraphics.Teal : CatalogGraphics.Navy,
                SelectedForeColor = Color.White,
                UnselectedBackColor = Color.White,
                UnselectedForeColor = CatalogGraphics.Navy,
                Margin = new Padding(0, 2, 5, 3)
            };
            btn.Click += (s, e) =>
            {
                if (isMarketChip)
                    _filterMarketId = id;
                else
                    _filterCategoryId = id;

                UpdateChipSelectionStates();
                _visibleCardLimit = PageBatchSize;
                ApplyCatalogFiltersAndRender();
            };
            return btn;
        }

        private void UpdateChipSelectionStates()
        {
            if (_flpMarketChips != null)
            {
                foreach (Control c in _flpMarketChips.Controls)
                {
                    if (c is CatalogPillButton pill)
                    {
                        var id = pill.Tag as int?;
                        pill.IsSelected = id == _filterMarketId;
                        pill.Invalidate();
                    }
                }
            }

            if (_flpCategoryChips != null)
            {
                foreach (Control c in _flpCategoryChips.Controls)
                {
                    if (c is CatalogPillButton pill)
                    {
                        var id = pill.Tag as int?;
                        pill.IsSelected = id == _filterCategoryId;
                        pill.Invalidate();
                    }
                }
            }
        }

        private static bool ContainsTr(string source, string term)
        {
            if (string.IsNullOrEmpty(term))
                return true;
            if (string.IsNullOrEmpty(source))
                return false;
            return CatalogGraphics.Tr.CompareInfo.IndexOf(source, term, CompareOptions.IgnoreCase) >= 0;
        }

        private static decimal? ParseOptionalPrice(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            var cleaned = text.Trim().Replace(',', '.');
            if (decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var val) && val >= 0m)
                return val;
            return null;
        }

        private void ApplyCatalogFiltersAndRender()
        {
            string term = (_txtCatalogSearch?.Text ?? string.Empty).Trim();
            string brand = _cmbBrandFilter?.SelectedIndex > 0 ? _cmbBrandFilter.SelectedItem as string : null;

            string unitFilter = null;
            if (_cmbUnitFilter != null)
            {
                switch (_cmbUnitFilter.SelectedIndex)
                {
                    case 1: unitFilter = "kg"; break;
                    case 2: unitFilter = "L"; break;
                    case 3: unitFilter = "adet"; break;
                }
            }

            decimal? minPrice = ParseOptionalPrice(_txtMinPrice?.Text);
            decimal? maxPrice = ParseOptionalPrice(_txtMaxPrice?.Text);
            bool onlyDiscount = _pillDiscountOnly != null && _pillDiscountOnly.IsSelected;
            bool onlyPriced = _pillPricedOnly != null && _pillPricedOnly.IsSelected;
            bool onlyInList = _pillInListOnly != null && _pillInListOnly.IsSelected;

            var query = _allCatalogProducts.Where(item =>
            {
                var p = item.Product;
                if (p == null)
                    return false;

                if (_filterCategoryId.HasValue && p.CategoryID != _filterCategoryId.Value)
                    return false;

                var activeOffer = item.GetActiveOffer(_filterMarketId);
                if (_filterMarketId.HasValue && activeOffer == null)
                    return false;

                if (!string.IsNullOrEmpty(brand) &&
                    !string.Equals((p.Brand ?? string.Empty).Trim(), brand, StringComparison.CurrentCultureIgnoreCase))
                    return false;

                if (!string.IsNullOrEmpty(unitFilter) &&
                    !string.Equals(p.Unit, unitFilter, StringComparison.OrdinalIgnoreCase))
                    return false;

                if (term.Length > 0 &&
                    !ContainsTr(p.ProductName, term) &&
                    !ContainsTr(p.Brand, term) &&
                    !ContainsTr(p.Barcode, term) &&
                    !ContainsTr(p.CategoryName, term))
                    return false;

                if (onlyPriced && activeOffer == null)
                    return false;

                if (onlyDiscount && !item.HasDiscount(_filterMarketId))
                    return false;

                if (onlyInList && (p.ProductID <= 0 || !_activeListItemsByProduct.ContainsKey(p.ProductID)))
                    return false;

                if (minPrice.HasValue && (activeOffer == null || activeOffer.Price < minPrice.Value))
                    return false;

                if (maxPrice.HasValue && (activeOffer == null || activeOffer.Price > maxPrice.Value))
                    return false;

                return true;
            });

            var sortMode = (CatalogSortOrder)(_cmbSortOrder?.SelectedIndex ?? 0);
            switch (sortMode)
            {
                case CatalogSortOrder.PriceAsc:
                    query = query
                        .OrderBy(x => x.GetDisplayPrice(_filterMarketId).HasValue ? 0 : 1)
                        .ThenBy(x => x.GetDisplayPrice(_filterMarketId) ?? decimal.MaxValue)
                        .ThenBy(x => x.Product.ProductName, StringComparer.Create(CatalogGraphics.Tr, true));
                    break;
                case CatalogSortOrder.PriceDesc:
                    query = query
                        .OrderBy(x => x.GetDisplayPrice(_filterMarketId).HasValue ? 0 : 1)
                        .ThenByDescending(x => x.GetDisplayPrice(_filterMarketId) ?? 0m)
                        .ThenBy(x => x.Product.ProductName, StringComparer.Create(CatalogGraphics.Tr, true));
                    break;
                case CatalogSortOrder.UnitPriceAsc:
                    query = query
                        .OrderBy(x => x.GetDisplayUnitPrice(_filterMarketId).HasValue ? 0 : 1)
                        .ThenBy(x => x.GetDisplayUnitPrice(_filterMarketId) ?? decimal.MaxValue)
                        .ThenBy(x => x.Product.ProductName, StringComparer.Create(CatalogGraphics.Tr, true));
                    break;
                case CatalogSortOrder.DiscountFirst:
                    query = query
                        .OrderByDescending(x => x.HasDiscount(_filterMarketId))
                        .ThenBy(x => x.GetDisplayPrice(_filterMarketId).HasValue ? 0 : 1)
                        .ThenBy(x => x.GetDisplayPrice(_filterMarketId) ?? decimal.MaxValue);
                    break;
                case CatalogSortOrder.NameAsc:
                    query = query
                        .OrderBy(x => x.Product.ProductName, StringComparer.Create(CatalogGraphics.Tr, true));
                    break;
                default:
                    query = query
                        .OrderByDescending(x => x.GetActiveOffer(_filterMarketId) != null)
                        .ThenByDescending(x => x.HasDiscount(_filterMarketId))
                        .ThenBy(x => x.Product.ProductName, StringComparer.Create(CatalogGraphics.Tr, true));
                    break;
            }

            _filteredCatalogProducts = query.ToList();

            bool anyFilterActive =
                _filterMarketId.HasValue ||
                _filterCategoryId.HasValue ||
                term.Length > 0 ||
                !string.IsNullOrEmpty(brand) ||
                !string.IsNullOrEmpty(unitFilter) ||
                minPrice.HasValue ||
                maxPrice.HasValue ||
                onlyDiscount ||
                onlyPriced ||
                onlyInList;

            if (_btnResetAllFilters != null)
                _btnResetAllFilters.Visible = anyFilterActive;

            UpdateSummaryBanner();
            RenderProductCards(true);
        }

        private void UpdateSummaryBanner()
        {
            if (_lblCatalogCount == null)
                return;

            var parts = new List<string> { _filteredCatalogProducts.Count + " ürün bulundu" };
            if (_filterMarketId.HasValue)
            {
                var mkt = _allMarkets.FirstOrDefault(m => m.MarketID == _filterMarketId.Value);
                if (mkt != null)
                    parts.Add(mkt.MarketName);
            }
            if (_filterCategoryId.HasValue)
            {
                var cat = _allCategories.FirstOrDefault(c => c.CategoryID == _filterCategoryId.Value);
                if (cat != null)
                    parts.Add(cat.CategoryName);
            }
            if (_pillDiscountOnly != null && _pillDiscountOnly.IsSelected)
                parts.Add("İndirimli");
            if (_pillInListOnly != null && _pillInListOnly.IsSelected)
                parts.Add("Aktif Listemde");

            _lblCatalogCount.Text = string.Join("  •  ", parts);
        }

        private void RenderProductCards(bool resetScroll)
        {
            if (_flpProductCards == null)
                return;

            int showCount = Math.Min(_filteredCatalogProducts.Count, _visibleCardLimit);

            _flpProductCards.SuspendLayout();
            try
            {
                if (resetScroll)
                    _flpProductCards.AutoScrollPosition = Point.Empty;

                // Ensure pool has enough cards
                while (_cardPool.Count < showCount)
                {
                    var card = new CatalogProductCard();
                    card.QuickAddClicked += OnCardQuickAddClicked;
                    card.IncrementClicked += OnCardIncrementClicked;
                    card.DecrementClicked += OnCardDecrementClicked;
                    card.ChooseListClicked += OnCardChooseListClicked;
                    card.DetailsClicked += OnCardDetailsClicked;
                    _cardPool.Add(card);
                }

                // Clear non-pooled empty labels / load-more button positioning cleanly
                _flpProductCards.Controls.Clear();

                if (_filteredCatalogProducts.Count == 0)
                {
                    var emptyLabel = new Label
                    {
                        AutoSize = true,
                        ForeColor = _mutedColor,
                        Font = new Font("Segoe UI", 10.5F, FontStyle.Regular),
                        Text = "Seçilen arama veya filtrelere uygun ürün bulunamadı. Filtreleri sıfırlayıp tekrar deneyebilirsiniz.",
                        Margin = new Padding(14, 18, 14, 14)
                    };
                    _flpProductCards.Controls.Add(emptyLabel);
                    _btnLoadMoreCards.Visible = false;
                }
                else
                {
                    var batch = new Control[showCount];
                    for (int i = 0; i < showCount; i++)
                    {
                        var item = _filteredCatalogProducts[i];
                        var card = _cardPool[i];
                        int qty = 0;
                        if (item.Product != null && item.Product.ProductID > 0 &&
                            _activeListItemsByProduct.TryGetValue(item.Product.ProductID, out var listItem))
                        {
                            qty = listItem.Quantity;
                        }

                        card.Bind(item, GetThumbnail(item.Product?.Barcode), _filterMarketId, qty);
                        card.Visible = true;
                        batch[i] = card;
                    }
                    _flpProductCards.Controls.AddRange(batch);

                    int remaining = _filteredCatalogProducts.Count - showCount;
                    if (remaining > 0)
                    {
                        _btnLoadMoreCards.Text = string.Format("Daha Fazla Ürün Göster (+{0} ürün)", remaining);
                        _btnLoadMoreCards.Visible = true;
                        _flpProductCards.Controls.Add(_btnLoadMoreCards);
                    }
                    else
                    {
                        _btnLoadMoreCards.Visible = false;
                    }
                }

                ResizeProductCards();
            }
            finally
            {
                _flpProductCards.ResumeLayout(true);
            }
        }

        private void ResizeProductCards()
        {
            if (_flpProductCards == null || _flpProductCards.Controls.Count == 0)
                return;

            int avail = Math.Max(220, _flpProductCards.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);
            int cols = Math.Max(1, Math.Min(5, avail / 224));
            int cardWidth = Math.Max(198, (avail / cols) - 14);

            foreach (Control ctrl in _flpProductCards.Controls)
            {
                if (ctrl is CatalogProductCard)
                {
                    ctrl.Size = new Size(cardWidth, 314);
                }
            }
        }

        #endregion

        #region Shopping List Integration ("Sepete Ekle", "+ / - Stepper", "Liste Seç")

        private void LoadShoppingListsState(int? preferredListId)
        {
            try
            {
                var allLists = _shoppingRepo.GetLists();
                _openShoppingLists = allLists.Where(l => !l.IsCompleted).ToList();

                int targetId = preferredListId ?? _activeListId;
                var chosen = _openShoppingLists.FirstOrDefault(l => l.ListID == targetId)
                             ?? _openShoppingLists.FirstOrDefault();

                _activeListId = chosen?.ListID ?? 0;

                _suppressListComboEvents = true;
                try
                {
                    _cmbActiveList.Items.Clear();
                    if (_openShoppingLists.Count == 0)
                    {
                        _cmbActiveList.Items.Add("(Henüz açık liste yok)");
                        _cmbActiveList.SelectedIndex = 0;
                    }
                    else
                    {
                        foreach (var list in _openShoppingLists)
                            _cmbActiveList.Items.Add(list);
                        int idx = _openShoppingLists.FindIndex(l => l.ListID == _activeListId);
                        _cmbActiveList.SelectedIndex = idx >= 0 ? idx : 0;
                    }
                }
                finally
                {
                    _suppressListComboEvents = false;
                }

                ReloadActiveListItems();
            }
            catch (Exception ex) when (ex is SqlException || ex is InvalidOperationException)
            {
                _openShoppingLists = new List<ShoppingListModel>();
                _activeListId = 0;
                _activeListItemsByProduct.Clear();
                UpdateActiveListBadge();
            }
        }

        private void ReloadActiveListItems()
        {
            _activeListItemsByProduct.Clear();
            if (_activeListId > 0)
            {
                foreach (var item in _shoppingRepo.GetItems(_activeListId))
                {
                    _activeListItemsByProduct[item.ProductID] = item;
                }
            }
            UpdateActiveListBadge();
        }

        private void UpdateActiveListBadge()
        {
            if (_lblActiveListBadge == null)
                return;
            int distinctCount = _activeListItemsByProduct.Count;
            int totalUnits = _activeListItemsByProduct.Values.Sum(i => i.Quantity);
            _lblActiveListBadge.Text = _activeListId <= 0
                ? "Liste yok"
                : string.Format("{0} çeşit • {1} adet", distinctCount, totalUnits);
        }

        private void OnActiveShoppingListChanged(object sender, EventArgs e)
        {
            if (_suppressListComboEvents)
                return;

            if (_cmbActiveList.SelectedItem is ShoppingListModel selected)
            {
                _activeListId = selected.ListID;
                ExecuteAction(() =>
                {
                    ReloadActiveListItems();
                    RefreshVisibleCardQuantities();
                    if (_pillInListOnly != null && _pillInListOnly.IsSelected)
                        ApplyCatalogFiltersAndRender();
                    SetStatus("Aktif hedef liste değiştirildi: " + selected.ListName, false);
                });
            }
        }

        private bool EnsureActiveShoppingList()
        {
            if (_activeListId > 0 && _openShoppingLists.Any(l => l.ListID == _activeListId))
                return true;

            return PromptCreateNewShoppingList();
        }

        private bool PromptCreateNewShoppingList()
        {
            string suggestedName = _openShoppingLists.Count == 0 ? "Alışveriş Listem" : "";
            using (var dialog = new ListEditDialog("Yeni Alışveriş Listesi", suggestedName, null))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return false;

                int createdId = 0;
                ExecuteAction(() =>
                {
                    createdId = _shoppingRepo.CreateList(dialog.ListName, dialog.Budget);
                    LoadShoppingListsState(createdId);
                    RefreshVisibleCardQuantities();
                    SetStatus("Yeni alışveriş listesi oluşturuldu ve seçildi: " + dialog.ListName, false);
                });
                return createdId > 0;
            }
        }

        private void RefreshVisibleCardQuantities()
        {
            if (_flpProductCards == null)
                return;

            foreach (Control ctrl in _flpProductCards.Controls)
            {
                if (ctrl is CatalogProductCard card && card.Item?.Product != null)
                {
                    int pid = card.Item.Product.ProductID;
                    int qty = (pid > 0 && _activeListItemsByProduct.TryGetValue(pid, out var li)) ? li.Quantity : 0;
                    card.SetBasketQuantity(qty);
                }
            }
        }

        private void OnCardQuickAddClicked(object sender, EventArgs e)
        {
            if (!(sender is CatalogProductCard card) || card.Item?.Product == null)
                return;

            if (card.Item.IsApiOnly)
            {
                PromptSaveApiProductToCatalog(card.Item);
                return;
            }

            if (!EnsureActiveShoppingList())
                return;

            var product = card.Item.Product;
            ExecuteAction(() =>
            {
                _shoppingRepo.AddItem(_activeListId, product.ProductID, 1);
                ReloadActiveListItems();
                int qty = _activeListItemsByProduct.TryGetValue(product.ProductID, out var li) ? li.Quantity : 1;
                card.SetBasketQuantity(qty);
                var listName = _openShoppingLists.FirstOrDefault(l => l.ListID == _activeListId)?.ListName ?? "liste";
                SetStatus(string.Format("✓ '{0}' → {1} listesine eklendi ({2} adet).", product.ProductName, listName, qty), false);
            });
        }

        private void OnCardIncrementClicked(object sender, EventArgs e)
        {
            OnCardQuickAddClicked(sender, e);
        }

        private void OnCardDecrementClicked(object sender, EventArgs e)
        {
            if (!(sender is CatalogProductCard card) || card.Item?.Product == null || _activeListId <= 0)
                return;

            var product = card.Item.Product;
            if (!_activeListItemsByProduct.TryGetValue(product.ProductID, out var existing))
                return;

            ExecuteAction(() =>
            {
                if (existing.Quantity > 1)
                {
                    _shoppingRepo.SetItemQuantity(existing.ListItemID, existing.Quantity - 1);
                }
                else
                {
                    _shoppingRepo.RemoveItem(existing.ListItemID);
                }

                ReloadActiveListItems();
                int newQty = _activeListItemsByProduct.TryGetValue(product.ProductID, out var li) ? li.Quantity : 0;
                card.SetBasketQuantity(newQty);

                if (_pillInListOnly != null && _pillInListOnly.IsSelected && newQty == 0)
                    ApplyCatalogFiltersAndRender();

                SetStatus(
                    newQty > 0
                        ? string.Format("'{0}' adedi {1} olarak güncellendi.", product.ProductName, newQty)
                        : string.Format("'{0}' aktif listeden çıkarıldı.", product.ProductName),
                    false);
            });
        }

        private void OnCardChooseListClicked(object sender, EventArgs e)
        {
            if (!(sender is CatalogProductCard card) || card.Item?.Product == null)
                return;

            if (card.Item.IsApiOnly)
            {
                PromptSaveApiProductToCatalog(card.Item);
                return;
            }

            ShowChooseListDialog(card.Item);
        }

        private void OnCardDetailsClicked(object sender, EventArgs e)
        {
            if (!(sender is CatalogProductCard card) || card.Item == null)
                return;
            ShowProductDetailDialog(card.Item);
        }

        private void ShowChooseListDialog(CatalogProductView item)
        {
            var product = item.Product;
            using (var dialog = new Form
            {
                Text = "Alışveriş Listesi Seç",
                ClientSize = new Size(460, 410),
                Font = new Font("Segoe UI", 9.75F),
                BackColor = Color.White,
                ForeColor = _primaryColor,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.Dpi
            })
            {
                var headerPanel = new Panel
                {
                    Bounds = new Rectangle(18, 14, 424, 62),
                    BackColor = CatalogGraphics.Pale,
                    Padding = new Padding(10, 8, 10, 8)
                };
                var lblTitle = new Label
                {
                    Text = product.ProductName,
                    Dock = DockStyle.Top,
                    Height = 24,
                    Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                    ForeColor = _primaryColor,
                    AutoEllipsis = true
                };
                var best = item.GetActiveOffer(_filterMarketId);
                var lblMeta = new Label
                {
                    Text = (string.IsNullOrWhiteSpace(product.Brand) ? product.CategoryName : product.Brand)
                           + "  •  " + item.FormattedAmount
                           + (best != null ? "  •  " + CatalogGraphics.FormatMoney(best.Price) + " (" + best.MarketName + ")" : ""),
                    Dock = DockStyle.Bottom,
                    Height = 20,
                    ForeColor = _mutedColor,
                    AutoEllipsis = true
                };
                headerPanel.Controls.Add(lblTitle);
                headerPanel.Controls.Add(lblMeta);

                var lblPrompt = new Label
                {
                    Text = "Ürünün ekleneceği açık alışveriş listesini seçin:",
                    Bounds = new Rectangle(18, 84, 424, 22),
                    ForeColor = _headingColor
                };

                var lstPicker = new ListBox
                {
                    Bounds = new Rectangle(18, 110, 424, 140),
                    IntegralHeight = false,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Segoe UI", 9.75F)
                };

                var btnCreateList = CreateButton("+ Yeni Liste Oluştur", CatalogGraphics.Pale, _primaryColor);
                btnCreateList.Location = new Point(18, 258);

                var lblQty = new Label
                {
                    Text = "Eklenecek Adet:",
                    Bounds = new Rectangle(244, 264, 108, 24),
                    ForeColor = _headingColor,
                    TextAlign = ContentAlignment.MiddleRight
                };
                var nudQty = new NumericUpDown
                {
                    Minimum = 1,
                    Maximum = ShoppingListRepository.MaxQuantity,
                    Value = 1,
                    Bounds = new Rectangle(358, 261, 84, 28)
                };

                var chkSetActive = new CheckBox
                {
                    Text = "Seçilen listeyi katalog için aktif hedef liste yap",
                    Checked = true,
                    AutoSize = true,
                    Location = new Point(18, 300),
                    ForeColor = _mutedColor
                };

                var lblError = new Label
                {
                    Bounds = new Rectangle(18, 326, 424, 26),
                    ForeColor = _dangerColor,
                    AutoEllipsis = true
                };

                var btnCancel = CreateButton("Vazgeç", _neutralBg, _headingColor);
                btnCancel.Location = new Point(18, 358);
                btnCancel.DialogResult = DialogResult.Cancel;

                var btnConfirm = CreateButton("Seçili Listeye Ekle", _accentColor, Color.White);
                btnConfirm.Location = new Point(292, 358);
                btnConfirm.MinimumSize = new Size(150, 34);

                dialog.Controls.AddRange(new Control[]
                {
                    headerPanel, lblPrompt, lstPicker, btnCreateList,
                    lblQty, nudQty, chkSetActive, lblError, btnCancel, btnConfirm
                });
                dialog.AcceptButton = btnConfirm;
                dialog.CancelButton = btnCancel;

                var openChoices = new List<ListPickerOption>();

                Action<int> reloadChoices = selectListId =>
                {
                    lblError.Text = string.Empty;
                    try
                    {
                        var lists = _shoppingRepo.GetLists().Where(l => !l.IsCompleted).ToList();
                        openChoices.Clear();
                        foreach (var l in lists)
                        {
                            var items = _shoppingRepo.GetItems(l.ListID);
                            var match = items.FirstOrDefault(i => i.ProductID == product.ProductID);
                            openChoices.Add(new ListPickerOption
                            {
                                List = l,
                                ExistingProductQuantity = match?.Quantity ?? 0
                            });
                        }

                        lstPicker.DataSource = null;
                        lstPicker.DataSource = openChoices;
                        int idx = openChoices.FindIndex(o => o.List.ListID == (selectListId > 0 ? selectListId : _activeListId));
                        if (idx >= 0)
                            lstPicker.SelectedIndex = idx;
                        else if (openChoices.Count > 0)
                            lstPicker.SelectedIndex = 0;

                        lblPrompt.Text = openChoices.Count == 0
                            ? "Henüz açık bir alışveriş listeniz yok. '+ Yeni Liste Oluştur' ile hemen açabilirsiniz."
                            : "Ürünün ekleneceği açık alışveriş listesini seçin:";
                        btnConfirm.Enabled = lstPicker.SelectedItem != null;
                    }
                    catch (Exception ex)
                    {
                        lblError.Text = ex.Message;
                        btnConfirm.Enabled = false;
                    }
                };

                lstPicker.SelectedIndexChanged += (s, e) => btnConfirm.Enabled = lstPicker.SelectedItem != null;

                btnCreateList.Click += (s, e) =>
                {
                    using (var edit = new ListEditDialog("Yeni Alışveriş Listesi", "", null))
                    {
                        if (edit.ShowDialog(dialog) == DialogResult.OK)
                        {
                            try
                            {
                                int newId = _shoppingRepo.CreateList(edit.ListName, edit.Budget);
                                reloadChoices(newId);
                            }
                            catch (Exception ex)
                            {
                                lblError.Text = ex.Message;
                            }
                        }
                    }
                };

                btnConfirm.Click += (s, e) =>
                {
                    if (!(lstPicker.SelectedItem is ListPickerOption option))
                        return;

                    try
                    {
                        int qtyToAdd = (int)nudQty.Value;
                        _shoppingRepo.AddItem(option.List.ListID, product.ProductID, qtyToAdd);
                        int? targetActive = chkSetActive.Checked ? option.List.ListID : (int?)_activeListId;
                        LoadShoppingListsState(targetActive);
                        RefreshVisibleCardQuantities();
                        SetStatus(string.Format("✓ '{0}' ({1} adet) → '{2}' listesine eklendi.",
                            product.ProductName, qtyToAdd, option.List.ListName), false);
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        lblError.Text = ex.Message;
                    }
                };

                dialog.Shown += (s, e) => reloadChoices(_activeListId);
                dialog.ShowDialog(this);
            }
        }

        private sealed class ListPickerOption
        {
            public ShoppingListModel List { get; set; }
            public int ExistingProductQuantity { get; set; }

            public override string ToString()
            {
                string suffix = ExistingProductQuantity > 0
                    ? string.Format("  •  Bu üründen {0} adet var", ExistingProductQuantity)
                    : string.Empty;
                return string.Format("{0} ({1} kalem{2})", List.ListName, List.ItemCount, suffix);
            }
        }

        private void ShowProductDetailDialog(CatalogProductView item)
        {
            var p = item.Product;
            using (var dialog = new Form
            {
                Text = p.ProductName + " — Ürün ve Market Fiyat Özeti",
                ClientSize = new Size(640, 470),
                MinimumSize = new Size(560, 420),
                Font = new Font("Segoe UI", 9.5F),
                BackColor = _pageBg,
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.Dpi
            })
            {
                var topBanner = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 112,
                    BackColor = _primaryColor,
                    Padding = new Padding(14, 12, 14, 12)
                };

                var pic = new PictureBox
                {
                    Dock = DockStyle.Left,
                    Width = 88,
                    BackColor = Color.White,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Image = Services.OpenFoodFactsService.ReadPhoto(p.Barcode)
                };
                pic.Visible = pic.Image != null;
                pic.Disposed += (s, e) => pic.Image?.Dispose();

                var titlePanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 2, 4, 2) };
                var lblName = new Label
                {
                    Text = p.ProductName,
                    Dock = DockStyle.Top,
                    Height = 46,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                    AutoEllipsis = true
                };
                var lblSub = new Label
                {
                    Text = string.Format("Marka: {0}   •   Kategori: {1}   •   Miktar: {2}{3}",
                        string.IsNullOrWhiteSpace(p.Brand) ? "—" : p.Brand,
                        string.IsNullOrWhiteSpace(p.CategoryName) ? "—" : p.CategoryName,
                        item.FormattedAmount,
                        string.IsNullOrWhiteSpace(p.Barcode) ? "" : "   •   Barkod: " + p.Barcode),
                    Dock = DockStyle.Bottom,
                    Height = 36,
                    ForeColor = Color.FromArgb(215, 228, 250),
                    AutoEllipsis = true
                };
                titlePanel.Controls.Add(lblName);
                titlePanel.Controls.Add(lblSub);
                topBanner.Controls.Add(titlePanel);
                topBanner.Controls.Add(pic);

                var gridHost = new Panel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(12, 10, 12, 8),
                    BackColor = _pageBg
                };

                var grid = CreateStyledGrid();
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Market", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 135 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Şehir", Width = 100 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Paket Fiyatı", Width = 108 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Birim Fiyat", Width = 118 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Durum", Width = 92 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tarih", Width = 95 });

                if (item.Offers != null && item.Offers.Count > 0)
                {
                    decimal min = item.Offers[0].Price;
                    foreach (var offer in item.Offers)
                    {
                        string unitStr = p.PackageSize > 0
                            ? (offer.Price / p.PackageSize).ToString("N2", CatalogGraphics.Tr) + " TL/" + p.Unit
                            : "—";
                        int rowIdx = grid.Rows.Add(
                            offer.MarketName,
                            string.IsNullOrWhiteSpace(offer.City) ? "—" : offer.City,
                            CatalogGraphics.FormatMoney(offer.Price),
                            unitStr,
                            offer.IsDiscounted ? "% İndirimli" : "Normal",
                            offer.PriceDate.ToString("dd.MM.yyyy"));

                        if (offer.Price == min)
                        {
                            var row = grid.Rows[rowIdx];
                            row.DefaultCellStyle.BackColor = CatalogGraphics.MintSoft;
                            row.DefaultCellStyle.SelectionBackColor = CatalogGraphics.MintSoft;
                            row.DefaultCellStyle.ForeColor = CatalogGraphics.Teal;
                            row.DefaultCellStyle.SelectionForeColor = CatalogGraphics.Teal;
                            row.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                        }
                    }
                }

                gridHost.Controls.Add(grid);

                var bottomBar = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 54,
                    BackColor = Color.White,
                    Padding = new Padding(12, 10, 12, 10)
                };
                bottomBar.Paint += DrawSubtleBorder;

                var btnClose = CreateButton("Kapat", _neutralBg, _headingColor);
                btnClose.Dock = DockStyle.Left;
                btnClose.Click += (s, e) => dialog.Close();

                var rightFlow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    WrapContents = false,
                    BackColor = Color.White,
                    Margin = Padding.Empty
                };

                if (!item.IsApiOnly)
                {
                    var btnChoose = CreateButton("Liste Seç...", CatalogGraphics.Pale, _primaryColor);
                    btnChoose.Click += (s, e) => ShowChooseListDialog(item);

                    var btnQuickAdd = CreateButton("+ Aktif Listeye Ekle", _accentColor, Color.White);
                    btnQuickAdd.Click += (s, e) =>
                    {
                        if (!EnsureActiveShoppingList())
                            return;
                        ExecuteAction(() =>
                        {
                            _shoppingRepo.AddItem(_activeListId, p.ProductID, 1);
                            ReloadActiveListItems();
                            RefreshVisibleCardQuantities();
                            SetStatus("✓ '" + p.ProductName + "' aktif alışveriş listesine eklendi.", false);
                        });
                    };
                    rightFlow.Controls.Add(btnChoose);
                    rightFlow.Controls.Add(btnQuickAdd);
                }
                else
                {
                    var btnSaveApi = CreateButton("Kataloğa Kaydet", _accentColor, Color.White);
                    btnSaveApi.Click += (s, e) =>
                    {
                        dialog.Close();
                        PromptSaveApiProductToCatalog(item);
                    };
                    rightFlow.Controls.Add(btnSaveApi);
                }

                bottomBar.Controls.Add(rightFlow);
                bottomBar.Controls.Add(btnClose);

                dialog.Controls.Add(gridHost);
                dialog.Controls.Add(bottomBar);
                dialog.Controls.Add(topBanner);
                dialog.ShowDialog(this);
            }
        }

        private void PromptSaveApiProductToCatalog(CatalogProductView apiItem)
        {
            if (_allCategories.Count == 0)
            {
                MessageBox.Show("Kataloğa ürün kaydetmek için önce en az bir kategori bulunmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialog = new Form
            {
                Text = "Open Food Facts Ürününü Kataloğa Kaydet",
                ClientSize = new Size(420, 260),
                Font = new Font("Segoe UI", 9.5F),
                BackColor = Color.White,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false
            })
            {
                var lblName = new Label
                {
                    Text = apiItem.Product.ProductName,
                    Bounds = new Rectangle(18, 14, 384, 40),
                    Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                    ForeColor = _primaryColor,
                    AutoEllipsis = true
                };

                var lblCat = new Label { Text = "Kategori:", Bounds = new Rectangle(18, 62, 110, 24) };
                var cmbCat = new ComboBox
                {
                    Bounds = new Rectangle(134, 60, 268, 28),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    DataSource = _allCategories.ToList(),
                    DisplayMember = nameof(CategoryModel.CategoryName),
                    ValueMember = nameof(CategoryModel.CategoryID)
                };

                var lblUnit = new Label { Text = "Birim:", Bounds = new Rectangle(18, 102, 110, 24) };
                var cmbUnit = new ComboBox
                {
                    Bounds = new Rectangle(134, 100, 120, 28),
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                cmbUnit.Items.AddRange(new object[] { "kg", "L", "adet" });
                cmbUnit.SelectedItem = !string.IsNullOrWhiteSpace(apiItem.Product.Unit) ? apiItem.Product.Unit : "adet";
                if (cmbUnit.SelectedIndex < 0) cmbUnit.SelectedIndex = 2;

                var lblSize = new Label { Text = "Paket Boyutu:", Bounds = new Rectangle(18, 142, 110, 24) };
                var nudSize = new NumericUpDown
                {
                    Bounds = new Rectangle(134, 140, 120, 28),
                    DecimalPlaces = 3,
                    Minimum = 0.001M,
                    Maximum = 100000M,
                    Value = apiItem.Product.PackageSize > 0 ? apiItem.Product.PackageSize : 1.000M
                };

                var btnCancel = CreateButton("Vazgeç", _neutralBg, _headingColor);
                btnCancel.Location = new Point(18, 206);
                btnCancel.DialogResult = DialogResult.Cancel;

                var btnSave = CreateButton("Kataloğa Kaydet", _accentColor, Color.White);
                btnSave.Location = new Point(256, 206);
                btnSave.Click += (s, e) =>
                {
                    if (!(cmbCat.SelectedItem is CategoryModel cat))
                        return;
                    ExecuteAction(() =>
                    {
                        var model = new ProductModel
                        {
                            ProductName = apiItem.Product.ProductName,
                            Barcode = apiItem.Product.Barcode,
                            Brand = apiItem.Product.Brand,
                            CategoryID = cat.CategoryID,
                            Unit = cmbUnit.SelectedItem.ToString(),
                            PackageSize = nudSize.Value
                        };
                        _repository.AddProduct(model);
                        RefreshAllData();
                        SetStatus("Ürün ComBuyDB kataloğuna kaydedildi: " + model.ProductName, false);
                        dialog.DialogResult = DialogResult.OK;
                    });
                };

                dialog.Controls.AddRange(new Control[] { lblName, lblCat, cmbCat, lblUnit, cmbUnit, lblSize, nudSize, btnCancel, btnSave });
                dialog.AcceptButton = btnSave;
                dialog.CancelButton = btnCancel;
                dialog.ShowDialog(this);
            }
        }

        #endregion

        #region Custom Styled Containers

        private sealed class GradientBannerPanel : Panel
        {
            public GradientBannerPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent?.BackColor ?? CatalogGraphics.PageBg);
                if (Width < 8 || Height < 8)
                    return;

                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = CatalogGraphics.RoundedRect(rect, 14))
                using (var brush = new LinearGradientBrush(rect, CatalogGraphics.Navy, Color.FromArgb(9, 94, 134), 0f))
                {
                    e.Graphics.FillPath(brush, path);
                }
            }
        }

        private sealed class RoundedInputHost : Panel
        {
            public RoundedInputHost()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Color.Transparent;
                Cursor = Cursors.IBeam;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = CatalogGraphics.RoundedRect(rect, Math.Min(18, Height / 2)))
                {
                    e.Graphics.FillPath(Brushes.White, path);
                }
            }
        }

        #endregion

        #region Secondary View: Admin / API / Price Management (Backoffice & PriceManagement.cs Compatibility)

        private Panel BuildAdminManagementView()
        {
            var container = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _pageBg
            };

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.White,
                Padding = new Padding(10, 6, 10, 6),
                Margin = new Padding(0, 0, 0, 8)
            };
            topBar.Paint += DrawSubtleBorder;

            var btnBack = CreateButton("←  Ürün ve Market Kataloğuna Dön", CatalogGraphics.Pale, _primaryColor);
            btnBack.Dock = DockStyle.Left;
            btnBack.Click += (s, e) => ReturnFromAdminToCatalog();

            var lblAdminCaption = new Label
            {
                Text = "Katalog, Barkod (Open Food Facts API) ve Fiyat Geçmişi Yönetimi",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Padding = new Padding(10, 0, 4, 0)
            };
            topBar.Controls.Add(lblAdminCaption);
            topBar.Controls.Add(btnBack);

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Padding = new Point(14, 6),
                Multiline = true
            };
            tabs.TabPages.Add(BuildProductsTab());
            tabs.TabPages.Add(BuildCategoriesTab());
            tabs.TabPages.Add(BuildMarketsTab());
            tabs.TabPages.Add(BuildPriceTab());

            container.Controls.Add(tabs);
            container.Controls.Add(topBar);
            return container;
        }

        private TabPage BuildProductsTab()
        {
            var page = new TabPage("Ürün Kayıtları ve API")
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

            _apiOnly = new CheckBox { Text = "Yalnız API ürünleri", AutoSize = true, Margin = new Padding(6, 9, 8, 0) };
            _apiOnly.CheckedChanged += (s, e) =>
            {
                _cmbFilterCategory.Enabled = !_apiOnly.Checked;
                if (!_suppressSelectionEvents) LoadProducts();
            };
            searchFlow.Controls.Add(_apiOnly);

            var import = CreateButton("API’den içe aktar", _accentColor, Color.White);
            import.Click += async (s, e) => await ImportProductsAsync(import);
            searchFlow.Controls.Add(import);

            var btnResetSearch = CreateButton("Temizle", _neutralBg, _headingColor);
            btnResetSearch.Click += (s, e) =>
            {
                _suppressSelectionEvents = true;
                _txtProductSearch.Clear();
                _apiOnly.Checked = false;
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

            var gridCard = CreateCardPanel();
            gridCard.Margin = new Padding(0, 0, 10, 0);
            _dgvProducts = CreateStyledGrid();
            _dgvProducts.DataSource = _productsBindingSource;
            ConfigureProductGridColumns();
            _dgvProducts.CellFormatting += FormatProductCell;
            _dgvProducts.SelectionChanged += OnProductGridSelectionChanged;
            gridCard.Controls.Add(_dgvProducts);
            body.Controls.Add(gridCard, 0, 0);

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
            var header = new Panel { Dock = DockStyle.Top, Height = 98 };
            _productPhoto = new PictureBox
            {
                Dock = DockStyle.Right,
                Width = 98,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White
            };
            _photoCaption = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 8.5F),
                Text = "Görsel için ürün seçin."
            };
            var info = new Panel { Dock = DockStyle.Fill };
            title.Dock = DockStyle.Top;
            info.Controls.Add(_photoCaption);
            info.Controls.Add(title);
            header.Controls.Add(info);
            header.Controls.Add(_productPhoto);
            formTable.Controls.Add(header, 0, 0);
            _productPhoto.Disposed += (s, e) => _productPhoto.Image?.Dispose();

            _txtProductName = new TextBox { Dock = DockStyle.Fill, MaxLength = 200 };
            _txtBarcode = new TextBox { Dock = DockStyle.Fill, MaxLength = 20 };
            _txtBarcode.TextChanged += (s, e) => ShowProductPhoto(_txtBarcode.Text.Trim());
            _txtBrand = new TextBox { Dock = DockStyle.Fill, MaxLength = 100 };
            _cmbProductCategory = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbUnit = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbUnit.Items.AddRange(new object[] { "kg", "L", "adet" });
            _cmbUnit.SelectedIndex = 0;

            _nudPackageSize = new NumericUpDown
            {
                Dock = DockStyle.Fill,
                DecimalPlaces = 3,
                Minimum = 0M,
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
            _dgvProducts.RowTemplate.Height = 62;
            _dgvProducts.Columns.Add(new DataGridViewImageColumn
            {
                Name = "Photo",
                HeaderText = "Görsel",
                Width = 82,
                ImageLayout = DataGridViewImageCellLayout.Zoom,
                DefaultCellStyle = new DataGridViewCellStyle { NullValue = null, Padding = new Padding(5) }
            });
            _dgvProducts.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(ProductModel.ProductName),
                HeaderText = "Ürün Adı",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 135,
                DefaultCellStyle = new DataGridViewCellStyle { WrapMode = DataGridViewTriState.True }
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
                Name = "Amount",
                HeaderText = "Miktar",
                Width = 100
            });
        }

        private void ClearThumbnails()
        {
            foreach (var image in _thumbnails.Values)
                image?.Dispose();
            _thumbnails.Clear();
        }

        private void LoadCategories()
        {
            var categories = _repository.GetCategories();
            _allCategories = categories;
            _suppressSelectionEvents = true;
            try
            {
                var previousFilterId = GetSelectedFilterCategoryId();
                var previousEditorId = GetSelectedEditorCategoryId();

                _categoriesBindingSource.DataSource = categories;
                _dgvCategories.ClearSelection();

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
            _allMarkets = markets;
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
                var categoryId = _apiOnly.Checked ? null : GetSelectedFilterCategoryId();
                var products = _apiOnly.Checked ? new List<ProductModel>() : _repository.SearchProducts(search, categoryId);
                _apiAmounts.Clear();
                if (!categoryId.HasValue)
                {
                    var codes = new HashSet<string>(products.Select(x => x.Barcode));
                    foreach (var item in Services.SavedApiProducts.Load())
                    {
                        if (!Services.SavedApiProducts.Matches(item, search) || !codes.Add(item.Barcode))
                            continue;
                        var row = new ProductModel { ProductName = item.Name, Barcode = item.Barcode, Brand = item.Brands };
                        _apiAmounts[row] = item.Quantity;
                        products.Add(row);
                    }
                }
                _suppressSelectionEvents = true;
                try
                {
                    _productsBindingSource.DataSource = products;
                    _dgvProducts.ClearSelection();
                    _dgvProducts.CurrentCell = null;
                }
                finally
                {
                    _suppressSelectionEvents = false;
                }

                if (_selectedProductId > 0)
                    ClearProductForm();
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

        private void OnProductGridSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelectionEvents || _dgvProducts.SelectedRows.Count == 0)
                return;

            if (!(_dgvProducts.SelectedRows[0].DataBoundItem is ProductModel product))
                return;

            _errorProvider.Clear();
            _selectedProductId = product.ProductID;
            _txtProductName.Text = product.ProductName;
            _txtBarcode.Text = product.Barcode;
            _txtBrand.Text = product.Brand;
            if (string.IsNullOrEmpty(product.Barcode))
                ShowProductPhoto(null);
            if (_apiAmounts.TryGetValue(product, out var amount))
            {
                _cmbProductCategory.SelectedIndex = -1;
                if (Services.ApiProductModel.TryGetPackage(amount, out var unit, out var size))
                {
                    _cmbUnit.SelectedItem = unit;
                    _nudPackageSize.Value = size;
                    SetStatus($"Open Food Facts • {amount} → {size:0.###} {unit}. Kategoriyi seçip bilgileri kontrol edin.", false);
                }
                else
                {
                    _cmbUnit.SelectedIndex = -1;
                    _nudPackageSize.Value = 0;
                    SetStatus("Miktar eksik veya tanınmadı. Birim ve paket boyutunu elle girin.", true);
                }
                return;
            }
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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

        private void ShowProductPhoto(string barcode)
        {
            var old = _productPhoto.Image;
            _productPhoto.Image = Services.OpenFoodFactsService.ReadPhoto(barcode);
            old?.Dispose();
            _productPhoto.Visible = _productPhoto.Image != null;
            _photoCaption.Text = _productPhoto.Image != null
                ? "Fotoğraf: Open Food Facts\nCC BY-SA 3.0"
                : string.IsNullOrEmpty(barcode) ? "Barkod veya görsel yok." : "Kayıtlı görsel yok.";
        }

        private Image GetThumbnail(string barcode)
        {
            if (string.IsNullOrWhiteSpace(barcode))
                return null;
            if (_thumbnails.TryGetValue(barcode, out var image))
                return image;

            using (var source = Services.OpenFoodFactsService.ReadPhoto(barcode))
            {
                if (source != null)
                {
                    double scale = Math.Min(1.0, 128.0 / Math.Max(source.Width, source.Height));
                    image = new Bitmap(
                        source,
                        Math.Max(1, (int)(source.Width * scale)),
                        Math.Max(1, (int)(source.Height * scale)));
                }
            }
            _thumbnails[barcode] = image;
            return image;
        }

        private void FormatProductCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;
            var column = _dgvProducts.Columns[e.ColumnIndex].Name;
            if (column != "Photo" && column != "Amount")
                return;
            if (!(_dgvProducts.Rows[e.RowIndex].DataBoundItem is ProductModel row))
                return;
            if (column == "Photo")
                e.Value = GetThumbnail(row.Barcode);
            else if (_apiAmounts.TryGetValue(row, out var amount))
                e.Value = string.IsNullOrWhiteSpace(amount) ? "—" : amount;
            else if (row.PackageSize < 1m && (row.Unit == "kg" || row.Unit == "L"))
                e.Value = $"{row.PackageSize * 1000m:0.###} " + (row.Unit == "kg" ? "g" : "ml");
            else
                e.Value = $"{row.PackageSize:0.###} {row.Unit}";
            e.FormattingApplied = true;
        }

        private async System.Threading.Tasks.Task ImportProductsAsync(Button button)
        {
            var term = _txtProductSearch.Text.Trim();
            button.Enabled = false;
            try
            {
                var items = await new Services.OpenFoodFactsService().SearchAsync(term);
                if (IsDisposed) return;
                if (items.Length == 0) { SetStatus("Aktarılacak ürün bulunamadı.", false); return; }
                Services.SavedApiProducts.Merge(items);
                var service = new Services.OpenFoodFactsService();
                int loaded = 0;
                foreach (var item in items)
                {
                    if (IsDisposed) return;
                    button.Text = "Fotoğraflar alınıyor…";
                    if (await service.CachePhotoAsync(item)) loaded++;
                }
                if (IsDisposed) return;
                ClearThumbnails();
                button.Text = "API’den içe aktar";
                LoadProducts();
                BuildCatalogDataset();
                RebuildQuickFilterChips();
                ShowProductPhoto(_txtBarcode.Text.Trim());
                SetStatus(loaded + " ürünün fotoğrafı hazır.", false);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) SetStatus("Aktarım tamamlanamadı. " + ex.Message, true);
            }
            finally
            {
                if (!button.IsDisposed)
                {
                    button.Enabled = true;
                    button.Text = "API’den içe aktar";
                }
            }
        }

        private void ClearProductForm()
        {
            _errorProvider.Clear();
            _selectedProductId = 0;
            _txtProductName.Clear();
            _txtBarcode.Clear();
            ShowProductPhoto(null);
            _txtBrand.Clear();
            if (_cmbProductCategory.Items.Count > 0)
                _cmbProductCategory.SelectedIndex = 0;
            _cmbUnit.SelectedIndex = 0;
            _nudPackageSize.Value = 1.000M;
            _dgvProducts.ClearSelection();
        }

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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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
                BuildCatalogDataset();
                RebuildQuickFilterChips();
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

        #region Shared UI Helpers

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
