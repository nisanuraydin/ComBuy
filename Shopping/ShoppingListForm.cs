using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ComBuy.Catalog;
using ComBuy.Pricing;
using ComBuy.Recommendations;

namespace ComBuy.Shopping
{
    /// <summary>
    /// Alışveriş listelerini yönetir: liste oluştur/düzenle/sil, ürün ekle, adet ve "alındı"
    /// durumunu güncelle. Fiyatlar Pricing modülündeki güncel tekliflerden okunur ve sepet
    /// tutarı market bazında karşılaştırılır.
    /// </summary>
    public partial class ShoppingListForm : Form, IHistoryPage
    {
        private const int MaxProductChoices = 1000;

        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        private static readonly Color PrimaryColor = Color.FromArgb(0, 40, 105);
        private static readonly Color AccentColor = Color.FromArgb(0, 106, 97);
        private static readonly Color DangerColor = Color.FromArgb(185, 28, 28);
        private static readonly Color NeutralBg = Color.FromArgb(234, 239, 246);
        private static readonly Color PageBg = Color.FromArgb(247, 249, 252);
        private static readonly Color HeadingColor = Color.FromArgb(25, 28, 30);
        private static readonly Color MutedColor = Color.FromArgb(68, 70, 81);
        private static readonly Color BorderColor = Color.FromArgb(215, 222, 232);
        private static readonly Color MissingRowColor = Color.FromArgb(254, 226, 226);
        private static readonly Color MissingRowSelectedColor = Color.FromArgb(252, 202, 202);
        private static readonly Color MissingListColor = Color.FromArgb(255, 245, 245);

        private static readonly Font StrikeFont = new Font("Segoe UI", 9.5F, FontStyle.Strikeout);
        private static readonly Font BoldFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);

        private readonly ShoppingListRepository _lists;
        private readonly CatalogRepository _catalog;
        private readonly Timer _searchTimer;

        private Dictionary<int, List<MarketOffer>> _offers = new Dictionary<int, List<MarketOffer>>();
        private bool _loading;

        // Durum çubuğu
        private Label _statusLabel;

        // Başlık: liste seçimi
        private ComboBox _cmbLists;
        private Button _btnEditList;
        private Button _btnCompleteList;
        private Button _btnDeleteList;
        private Label _lblListInfo;

        // Seçili listenin çalışma alanı (liste yokken devre dışı kalır)
        private Control _addCard;
        private Control _itemsCard;
        private Control _workArea;
        private Control _emptyState;

        private TextBox _txtSearch;
        private ComboBox _cmbProduct;
        private Label _lblSearchHint;
        private NumericUpDown _nudQuantity;

        private DataGridView _gridItems;
        private DataGridViewCheckBoxColumn _colPurchased;
        private DataGridViewTextBoxColumn _colProduct;
        private DataGridViewTextBoxColumn _colQuantity;
        private DataGridViewButtonColumn _colDecrease;
        private DataGridViewButtonColumn _colIncrease;
        private Button _btnRemoveItem;
        private Button _btnTogglePurchased;

        private Label _lblBasketValue;
        private Label _lblBestMarketValue;
        private Label _lblBudgetValue;
        private DataGridView _gridMarkets;
        private Label _lblMissingTitle;
        private ListBox _lstMissing;
        private Label _lblMissingMessage;

        // Seçili marketin eksik ürünleri: ana listede vurgulanır.
        private string _selectedMarket;
        private HashSet<int> _highlightProductIds;
        private bool _updatingMarkets;

        public ShoppingListForm()
            : this(new ShoppingListRepository(), new CatalogRepository())
        {
        }

        public ShoppingListForm(ShoppingListRepository lists, CatalogRepository catalog)
        {
            _lists = lists ?? throw new ArgumentNullException(nameof(lists));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            InitializeComponent();

            _searchTimer = new Timer(components) { Interval = 300 };
            _searchTimer.Tick += (s, e) =>
            {
                _searchTimer.Stop();
                ExecuteAction(LoadProductChoices);
            };

            BuildLayout();
            _txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { _txtSearch.Clear(); e.SuppressKeyPress = true; }
            };
            Load += OnFormLoad;
        }

        private bool fetching;
        private object pending;

        private async void OnFormLoad(object sender, EventArgs e)
        {
            fetching = true;
            Enabled = false;
            SetStatus("Listeler yükleniyor…", false);
            try
            {
                var data = await System.Threading.Tasks.Task.Run(() =>
                {
                    var offers = new Dictionary<int, List<MarketOffer>>();
                    SuggestionCatalog suggestions = null;
                    try { offers = OfferQuery.Latest(); }
                    catch (SqlException ex) { AppSupport.Log(ex); }
                    try { suggestions = new SuggestionStore(DatabaseConfig.GetConnectionString()).Load(); }
                    catch (Exception ex) { AppSupport.Log(ex); }
                    return (Offers: offers, Suggestions: suggestions, Products: _catalog.SearchProducts());
                });
                if (IsDisposed || Disposing) return;
                _offers = data.Offers;
                _recommendations = data.Suggestions;
                BindChoices(data.Products);
                SetStatus("Hazır.", false);
                fetching = false;
                if (pending != null)
                {
                    var view = pending;
                    pending = null;
                    ((IHistoryPage)this).RestoreView(view);
                }
                else RefreshLists(null, null);
            }
            catch (Exception ex) { if (!IsDisposed) SetStatus(AppSupport.Error(ex), true); }
            finally { fetching = false; if (!IsDisposed) Enabled = true; }
        }

        #region Layout

        private void BuildLayout()
        {
            BackColor = PageBg;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            Padding = new Padding(12);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = PageBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            Controls.Add(root);

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = PageBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280F));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            content.Controls.Add(BuildDetailPanel(), 0, 0);
            content.Controls.Add(BuildSummaryCard(), 1, 0);
            root.Controls.Add(content, 0, 0);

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
                ForeColor = MutedColor,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Hazır."
            };
            statusBar.Controls.Add(_statusLabel);
            root.Controls.Add(statusBar, 0, 1);
        }

        private SuggestionCatalog _recommendations;
        private Services.ProductPhotos _photos;
        private List<CatalogProduct> _choices = new List<CatalogProduct>();
        private int _choiceIndex;
        private readonly TableLayoutPanel _cards = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, RowCount = 1, Margin = Padding.Empty
        };
        private Button _previous, _next;
        private readonly RowStyle _suggestionRow = new RowStyle(SizeType.Absolute, 0);

        private int VisibleChoices => Math.Min(_choices.Count,
            Math.Max(1, _cards.ClientSize.Width / Math.Max(1, (int)(345 * Font.SizeInPoints / 9.5f))));

        private void ShowChoice(int index)
        {
            var count = VisibleChoices;
            _choiceIndex = count == 0 || count == _choices.Count ? 0 :
                (index + _choices.Count) % _choices.Count;
            _previous.Enabled = _next.Enabled = count < _choices.Count;
            _cards.SuspendLayout();
            try
            {
                while (_cards.Controls.Count > 0) _cards.Controls[0].Dispose();
                _cards.ColumnStyles.Clear();
                _cards.ColumnCount = Math.Max(1, count);
                for (int i = 0; i < count; i++)
                {
                    int position = (_choiceIndex + i) % _choices.Count;
                    _cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / count));
                    _cards.Controls.Add(BuildChoiceCard(_choices[position], position), i, 0);
                }
            }
            finally { _cards.ResumeLayout(true); }
        }

        private Control BuildChoiceCard(CatalogProduct product, int position)
        {
            var card = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2,
                BackColor = Color.White, Margin = new Padding(4, 5, 4, 5)
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var image = new PictureBox
            {
                Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(4),
                Image = _photos.Get(product.Barcode), AccessibleName = product.Name
            };
            card.Controls.Add(image, 0, 0);
            card.SetRowSpan(image, 2);
            card.Controls.Add(new Label
            {
                Text = $"Önerilen   {position + 1} / {_choices.Count}", Font = BoldFont,
                ForeColor = AccentColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
            }, 1, 0);
            card.Controls.Add(new Label
            {
                Text = product.Name, Dock = DockStyle.Fill, ForeColor = PrimaryColor,
                AutoEllipsis = true, UseMnemonic = false
            }, 1, 1);
            var add = CreateButton("+ Ekle", AccentColor, Color.White);
            add.AutoSize = false;
            add.MinimumSize = Size.Empty;
            add.Padding = Padding.Empty;
            add.Size = new Size(68, 34);
            add.Anchor = AnchorStyles.None;
            add.AccessibleName = product.Name + " listeye ekle";
            add.Click += (sender, args) => ExecuteAction(() =>
            {
                var list = SelectedList();
                if (list == null || list.IsCompleted) return;
                var id = _lists.AddItem(list.ListID, product.Id, 1);
                RefreshLists(list.ListID, id);
                SetStatus(product.Name + " listeye eklendi.", false);
            });
            card.Controls.Add(add, 2, 0);
            card.SetRowSpan(add, 2);
            return card;
        }

        private Control BuildSuggestions()
        {
            _photos = new Services.ProductPhotos(this);
            var strip = new TableLayoutPanel
            {
                ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(225, 245, 240), Margin = new Padding(0, 0, 0, 6)
            };
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            _previous = Arrow("‹", "Önceki öneri", -1);
            _next = Arrow("›", "Sonraki öneri", 1);
            strip.Controls.Add(_previous, 0, 0);
            strip.Controls.Add(_cards, 1, 0);
            strip.Controls.Add(_next, 2, 0);
            _cards.SizeChanged += (sender, args) =>
            {
                if (!_cards.Disposing && _cards.Controls.Count != VisibleChoices)
                    ShowChoice(_choiceIndex);
            };
            return strip;
        }

        private Button Arrow(string text, string name, int offset)
        {
            var button = new Button
            {
                Text = text, AccessibleName = name, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 20F, FontStyle.Bold), ForeColor = PrimaryColor,
                Dock = DockStyle.Fill, Margin = new Padding(3, 10, 3, 10)
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (sender, args) => ShowChoice(_choiceIndex + offset);
            return button;
        }

        private void UpdateSuggestions(List<ItemRow> rows, bool editable)
        {
            _suggestionRow.Height = 0;
            _choices.Clear();
            ShowChoice(0);
            if (!editable || rows.Count == 0) return;
            try
            {
                if (_recommendations == null)
                    _recommendations = new SuggestionStore(DatabaseConfig.GetConnectionString()).Load();
                var ids = new HashSet<int>(rows.Select(r => r.ProductID));
                var available = _recommendations.Products.Where(p => !ids.Contains(p.Id))
                    .ToLookup(p => (p.Name, p.Category));
                var choices = ids.SelectMany(id => _recommendations.Suggestions[id])
                    .GroupBy(s => (s.ProductName, s.Category))
                    .OrderByDescending(group => group.Count())
                    .Select(group => available[group.Key].FirstOrDefault())
                    .Where(p => p != null).ToList();
                _choices = choices;
                if (choices.Count > 0)
                {
                    _suggestionRow.Height = 92;
                    ShowChoice(0);
                }
            }
            catch (Exception ex) when (ex is SqlException || ex is System.IO.IOException ||
                ex is System.IO.InvalidDataException || ex is FormatException)
            {
                SetStatus("Öneriler yüklenemedi. " + AppSupport.Error(ex), true);
            }
        }

        private Control BuildDetailPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = PageBg,
                Margin = new Padding(0, 0, 10, 0),
                Padding = Padding.Empty
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 112F));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var work = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = PageBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            work.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            work.RowStyles.Add(new RowStyle(SizeType.Absolute, 84F));
            work.RowCount = 3;
            work.RowStyles.Add(_suggestionRow);
            work.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _addCard = BuildAddCard();
            _itemsCard = BuildItemsCard();
            work.Controls.Add(_addCard, 0, 0);
            work.Controls.Add(BuildSuggestions(), 0, 1);
            work.Controls.Add(_itemsCard, 0, 2);
            _workArea = work;

            // Liste yokken ürün ekleme ve kalem alanları yerine gösterilir.
            _emptyState = BuildEmptyState();

            var body = new Panel { Dock = DockStyle.Fill, BackColor = PageBg, Margin = Padding.Empty };
            body.Controls.Add(work);
            body.Controls.Add(_emptyState);

            panel.Controls.Add(BuildHeaderCard(), 0, 0);
            panel.Controls.Add(body, 0, 1);
            return panel;
        }

        private Control BuildEmptyState()
        {
            var card = CreateCardPanel();
            card.Margin = Padding.Empty;

            var layout = new TableLayoutPanel
            {
                Anchor = AnchorStyles.None,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.White
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var title = new Label
            {
                Text = "Henüz alışveriş listen yok",
                AutoSize = true,
                ForeColor = HeadingColor,
                Font = new Font("Segoe UI Semibold", 15F, FontStyle.Bold),
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, 6)
            };
            var hint = new Label
            {
                Text = "Ürün eklemek, adet belirlemek ve sepet tutarını görmek için önce bir liste oluştur.",
                AutoSize = true,
                ForeColor = MutedColor,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, 16)
            };
            var create = CreateButton("Alışveriş listesi oluştur", AccentColor, Color.White);
            create.Anchor = AnchorStyles.None;
            create.MinimumSize = new Size(200, 38);
            create.Margin = Padding.Empty;
            create.Click += (s, e) => ExecuteAction(OnNewList);

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(hint, 0, 1);
            layout.Controls.Add(create, 0, 2);

            // Kart yeniden boyutlanınca içerik ortada kalır.
            card.Controls.Add(layout);
            card.Resize += (s, e) =>
                layout.Location = new Point(
                    Math.Max(0, (card.ClientSize.Width - layout.Width) / 2),
                    Math.Max(0, (card.ClientSize.Height - layout.Height) / 2));
            layout.SizeChanged += (s, e) =>
                layout.Location = new Point(
                    Math.Max(0, (card.ClientSize.Width - layout.Width) / 2),
                    Math.Max(0, (card.ClientSize.Height - layout.Height) / 2));
            return card;
        }

        private Control BuildHeaderCard()
        {
            var card = CreateCardPanel();
            card.Margin = new Padding(0, 0, 0, 8);
            card.Padding = new Padding(12, 6, 12, 4);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            // 1. satır: liste seçimi, 2. satır: düğmeler (dar pencerede üst üste binmesin), 3. satır: bilgi.
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            card.Controls.Add(layout);

            var listLabel = CreateInlineLabel("Liste:");
            listLabel.Anchor = AnchorStyles.Left;
            listLabel.Margin = new Padding(0, 0, 6, 0);
            layout.Controls.Add(listLabel, 0, 0);

            _cmbLists = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList,
                DisplayMember = "DisplayName",
                Font = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold),
                MinimumSize = new Size(120, 0),
                Margin = new Padding(0, 0, 0, 0)
            };
            _cmbLists.SelectedIndexChanged += (s, e) =>
            {
                if (!_loading)
                    ExecuteAction(ShowSelectedList);
            };
            layout.Controls.Add(_cmbLists, 1, 0);

            var btnNew = CreateButton("Yeni", AccentColor, Color.White);
            btnNew.Anchor = AnchorStyles.Left;
            btnNew.MinimumSize = new Size(60, 30);
            btnNew.Click += (s, e) => ExecuteAction(OnNewList);
            _btnEditList = CreateButton("Düzenle", NeutralBg, PrimaryColor);
            _btnEditList.Anchor = AnchorStyles.Left;
            _btnEditList.MinimumSize = new Size(72, 30);
            _btnEditList.Click += (s, e) => ExecuteAction(OnEditList);
            _btnDeleteList = CreateButton("Sil", DangerColor, Color.White);
            _btnDeleteList.Anchor = AnchorStyles.Left;
            _btnDeleteList.MinimumSize = new Size(52, 30);
            _btnDeleteList.Margin = Padding.Empty;
            _btnDeleteList.Click += (s, e) => ExecuteAction(OnDeleteList);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = false,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            btnNew.Margin = new Padding(0, 2, 8, 4);
            _btnDeleteList.Margin = new Padding(0, 2, 0, 4);
            buttons.Controls.AddRange(new Control[] { btnNew, _btnEditList, _btnDeleteList });
            layout.Controls.Add(buttons, 0, 1);
            layout.SetColumnSpan(buttons, 2);

            _lblListInfo = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = MutedColor,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty
            };
            layout.Controls.Add(_lblListInfo, 0, 2);
            layout.SetColumnSpan(_lblListInfo, 2);
            return card;
        }

        private Control BuildAddCard()
        {
            var card = CreateCardPanel();
            card.Margin = new Padding(0, 0, 0, 8);
            card.Padding = new Padding(12, 6, 12, 6);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            card.Controls.Add(layout);

            var searchLabel = CreateInlineLabel("Ürün ara:");
            searchLabel.Anchor = AnchorStyles.Left;
            searchLabel.Margin = new Padding(0, 0, 6, 0);
            layout.Controls.Add(searchLabel, 0, 0);

            _txtSearch = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 12, 0) };
            _txtSearch.TextChanged += (s, e) =>
            {
                _searchTimer.Stop();
                _searchTimer.Start();
            };
            _txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    _searchTimer.Stop();
                    ExecuteAction(LoadProductChoices);
                    _cmbProduct.Focus();
                }
            };
            layout.Controls.Add(_txtSearch, 1, 0);

            _lblSearchHint = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = MutedColor,
                Font = new Font("Segoe UI", 8.5F),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty
            };
            layout.Controls.Add(_lblSearchHint, 2, 0);
            layout.SetColumnSpan(_lblSearchHint, 3);

            var productLabel = CreateInlineLabel("Ürün:");
            productLabel.Anchor = AnchorStyles.Left;
            productLabel.Margin = new Padding(0, 0, 6, 0);
            layout.Controls.Add(productLabel, 0, 1);

            _cmbProduct = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList,
                DropDownWidth = 520,
                Margin = new Padding(0, 0, 12, 0)
            };
            layout.Controls.Add(_cmbProduct, 1, 1);

            var quantityLabel = CreateInlineLabel("Adet:");
            quantityLabel.Anchor = AnchorStyles.Left;
            quantityLabel.Margin = new Padding(0, 0, 4, 0);
            layout.Controls.Add(quantityLabel, 2, 1);

            _nudQuantity = new NumericUpDown
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Minimum = 1,
                Maximum = ShoppingListRepository.MaxQuantity,
                Value = 1,
                Margin = new Padding(0, 0, 10, 0)
            };
            layout.Controls.Add(_nudQuantity, 3, 1);

            var btnAdd = CreateButton("Listeye Ekle", AccentColor, Color.White);
            btnAdd.Anchor = AnchorStyles.Left;
            btnAdd.Margin = Padding.Empty;
            btnAdd.Click += (s, e) => ExecuteAction(OnAddItem);
            layout.Controls.Add(btnAdd, 4, 1);

            return card;
        }

        private readonly ComboBox _itemOrder = new ComboBox
        {
            Width = 158, DropDownStyle = ComboBoxStyle.DropDownList,
            AccessibleName = "Liste sıralaması", Margin = new Padding(3, 5, 3, 0)
        };
        private int _sortIndex;

        private Control BuildItemsCard()
        {
            var card = CreateCardPanel();
            card.Margin = Padding.Empty;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.White
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Controls.Add(layout);

            _gridItems = CreateStyledGrid();
            _gridItems.ReadOnly = false;
            _gridItems.EditMode = DataGridViewEditMode.EditOnEnter;

            _colPurchased = new DataGridViewCheckBoxColumn
            {
                HeaderText = "Alındı",
                DataPropertyName = "IsPurchased",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 66,
                Resizable = DataGridViewTriState.False
            };
            _colProduct = new DataGridViewTextBoxColumn
            {
                HeaderText = "Ürün",
                DataPropertyName = "ProductText",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 46F,
                MinimumWidth = 110
            };
            _colQuantity = new DataGridViewTextBoxColumn
            {
                HeaderText = "Adet",
                DataPropertyName = "Quantity",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 48,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
            };

            _gridItems.Columns.Add(_colPurchased);
            _gridItems.RowTemplate.Height = 56;
            _gridItems.Columns.Add(Services.ProductPhotos.Column(64));
            _gridItems.Columns.Add(_colProduct);
            _colDecrease = QuantityButtonColumn("\u2212", "Adedi azalt");
            _colIncrease = QuantityButtonColumn("+", "Adedi artır");

            _gridItems.Columns.Add(_colDecrease);
            _gridItems.Columns.Add(_colQuantity);
            _gridItems.Columns.Add(_colIncrease);
            _gridItems.Columns.Add(RightAlignedColumn("Fiyat", "UnitPriceText", 16F, 76, "Bu ürünün en düşük güncel birim fiyatı"));
            _gridItems.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Market",
                ToolTipText = "Bu ürünün en ucuz olduğu market",
                DataPropertyName = "MarketText",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 20F,
                MinimumWidth = 80
            });
            _gridItems.Columns.Add(RightAlignedColumn("Tutar", "LineTotalText", 18F, 96, "Adet × en düşük birim fiyat"));

            _gridItems.CurrentCellDirtyStateChanged += OnItemsDirtyStateChanged;
            _gridItems.CellBeginEdit += OnItemCellBeginEdit;
            _gridItems.CellValidating += OnItemCellValidating;
            _gridItems.CellValueChanged += OnItemCellValueChanged;
            _gridItems.CellFormatting += OnItemCellFormatting;
            // MouseUp: art arda hızlı tıklamaların her biri sayılır (CellClick ikinci tıklamayı atlar).
            _gridItems.CellMouseUp += OnItemCellMouseUp;
            _gridItems.DataError += (s, e) => e.ThrowException = false;
            _gridItems.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete && !_gridItems.IsCurrentCellInEditMode)
                {
                    e.Handled = true;
                    ExecuteAction(OnRemoveItem);
                }
            };
            _gridItems.SelectionChanged += (s, e) => UpdateItemButtons();
            layout.Controls.Add(_gridItems, 0, 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.White,
                Margin = new Padding(0, 8, 0, 0)
            };
            // Alınan ürün silinmez; üstü çizilir. "Alındı İşaretle" seçili ürünün durumunu değiştirir.
            _btnTogglePurchased = CreateButton("Alındı İşaretle", AccentColor, Color.White);
            _btnTogglePurchased.MinimumSize = new Size(130, 32);
            _btnTogglePurchased.Click += (s, e) => ExecuteAction(OnTogglePurchased);
            _btnRemoveItem = CreateButton("Seçili Ürünü Sil", DangerColor, Color.White);
            _btnRemoveItem.Click += (s, e) => ExecuteAction(OnRemoveItem);
            _itemOrder.Items.AddRange(new[] { "Varsayılan sıra", "Artan fiyat", "Azalan fiyat",
                "Ürün adı A–Z", "Ürün adı Z–A", "Artan tutar", "Azalan tutar" });
            _itemOrder.SelectedIndex = 0;
            _itemOrder.SelectionChangeCommitted += (s, e) =>
            {
                if (_sortIndex == _itemOrder.SelectedIndex) return;
                (TopLevelControl as MainForm)?.RecordStep(this);
                _sortIndex = _itemOrder.SelectedIndex;
                ShowItems(SelectedItem()?.ListItemID);
            };
            var orderBar = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            _itemOrder.Dock = DockStyle.Right;
            orderBar.Controls.Add(CreateSectionTitle("Listedeki ürünler"));
            orderBar.Controls.Add(_itemOrder);
            layout.Controls.Add(orderBar, 0, 0);
            buttons.Controls.Add(_btnTogglePurchased);
            buttons.Controls.Add(_btnRemoveItem);

            // Listeyi bitirme düğmesi sağ altta, ürün düğmelerinden ayrı durur.
            _btnCompleteList = CreateButton("Listeyi Tamamla", AccentColor, Color.White);
            _btnCompleteList.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnCompleteList.MinimumSize = new Size(140, 32);
            _btnCompleteList.Margin = new Padding(8, 10, 0, 4);
            _btnCompleteList.Click += (s, e) => ExecuteAction(OnToggleCompleted);

            var bottomBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomBar.Controls.Add(buttons, 0, 0);
            bottomBar.Controls.Add(_btnCompleteList, 1, 0);
            layout.Controls.Add(bottomBar, 0, 2);

            return card;
        }

        private Control BuildSummaryCard()
        {
            var card = CreateCardPanel();
            card.Margin = Padding.Empty;
            card.Padding = new Padding(12, 10, 12, 10);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 11,
                BackColor = Color.White
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            for (var i = 0; i < 3; i++)
            {
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
                // Değer satırı uzun metinde (ör. "Hiçbir market tüm ürünleri sunmuyor") kaydırılır.
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            card.Controls.Add(layout);

            layout.Controls.Add(CreateSectionTitle("Sepet özeti"), 0, 0);
            _lblBasketValue = AddKpi(layout, 1, "Her ürün en ucuz marketten");
            _lblBestMarketValue = AddKpi(layout, 3, "En uygun tek market");
            _lblBudgetValue = AddKpi(layout, 5, "Bütçe durumu");

            var marketTitle = CreateSectionTitle("Market bazında sepet");
            marketTitle.Margin = new Padding(0, 6, 0, 0);
            layout.Controls.Add(marketTitle, 0, 7);

            _gridMarkets = CreateStyledGrid();
            _gridMarkets.ColumnHeadersHeight = 28;
            _gridMarkets.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
            _gridMarkets.RowTemplate.Height = 24;
            _gridMarkets.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Market",
                DataPropertyName = "Market",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 64
            });
            _gridMarkets.Columns.Add(RightAlignedColumn("Toplam", "TotalText", 60F, 78, "Listedeki tüm ürünlerin bu marketteki toplamı"));
            _gridMarkets.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Eksik",
                ToolTipText = "Bu markette fiyatı bulunmayan ürün sayısı",
                DataPropertyName = "MissingText",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 60,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
            _gridMarkets.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0)
                    return;
                var row = _gridMarkets.Rows[e.RowIndex].DataBoundItem as MarketTotalRow;
                if (row != null && row.IsBest)
                {
                    e.CellStyle.Font = BoldFont;
                }
            };
            _gridMarkets.DataError += (s, e) => e.ThrowException = false;
            // Tıklanan (veya klavyeyle seçilen) market için eksik ürünler gösterilir.
            _gridMarkets.CurrentCellChanged += (s, e) =>
            {
                if (_updatingMarkets)
                    return;
                var selected = SelectedMarketRow();
                _selectedMarket = selected == null ? null : selected.Market;
                ApplyMissingSelection();
            };
            layout.Controls.Add(_gridMarkets, 0, 8);

            _lblMissingTitle = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 4, 0),
                Margin = new Padding(0, 8, 0, 0)
            };
            layout.Controls.Add(_lblMissingTitle, 0, 9);

            var missingHost = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = new Padding(8, 5, 6, 4)
            };
            _lstMissing = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = MissingListColor,
                ForeColor = Color.FromArgb(123, 32, 32),
                Font = BoldFont,
                IntegralHeight = false,
                SelectionMode = SelectionMode.None,
                HorizontalScrollbar = true
            };
            _lblMissingMessage = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8, 0, 8, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };
            _lblMissingMessage.Font = BoldFont;
            missingHost.Controls.Add(_lstMissing);
            missingHost.Controls.Add(_lblMissingMessage);
            layout.Controls.Add(missingHost, 0, 10);
            ApplyMissingSelection();

            return card;
        }

        private Label AddKpi(TableLayoutPanel table, int row, string caption)
        {
            table.Controls.Add(new Label
            {
                Text = caption,
                Dock = DockStyle.Fill,
                ForeColor = MutedColor,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.BottomLeft
            }, 0, row);

            // AutoSize + MaximumSize: metin sığmazsa kesilmez, alt satıra kaydırılır.
            var value = new Label
            {
                Text = "—",
                AutoSize = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                ForeColor = HeadingColor,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Margin = new Padding(0, 2, 0, 4)
            };
            table.Controls.Add(value, 0, row + 1);
            table.SizeChanged += (s, e) => value.MaximumSize = new Size(Math.Max(40, table.ClientSize.Width), 0);
            value.MaximumSize = new Size(Math.Max(40, table.ClientSize.Width), 0);
            return value;
        }

        private static DataGridViewButtonColumn QuantityButtonColumn(string text, string toolTip)
        {
            return new DataGridViewButtonColumn
            {
                HeaderText = string.Empty,
                ToolTipText = toolTip,
                Text = text,
                UseColumnTextForButtonValue = true,
                FlatStyle = FlatStyle.Flat,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 32,
                Resizable = DataGridViewTriState.False,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = DataGridViewContentAlignment.MiddleCenter,
                    Font = BoldFont,
                    Padding = new Padding(2, 4, 2, 4)
                }
            };
        }

        private static DataGridViewTextBoxColumn RightAlignedColumn(string header, string property, float fillWeight, int minWidth, string toolTip = null)
        {
            return new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                ToolTipText = toolTip,
                DataPropertyName = property,
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = fillWeight,
                MinimumWidth = minWidth,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            };
        }

        #endregion

        #region Data loading

        private void LoadProductChoices()
        {
            var term = _txtSearch.Text.Trim();
            var found = _catalog.SearchProducts(term.Length == 0 ? null : term);
            BindChoices(found);
        }

        private void BindChoices(List<ProductModel> found)
        {
            var choices = found.Take(MaxProductChoices).Select(p => new ProductChoice(p)).ToList();

            _cmbProduct.DataSource = choices;
            _cmbProduct.SelectedIndex = choices.Count > 0 ? 0 : -1;

            if (found.Count == 0)
                _lblSearchHint.Text = "Eşleşen ürün yok";
            else if (found.Count > MaxProductChoices)
                _lblSearchHint.Text = found.Count + " üründen ilk " + MaxProductChoices + " gösteriliyor";
            else
                _lblSearchHint.Text = found.Count + " ürün";
        }

        /// <summary>Listeleri yeniden okur; mümkünse verilen liste ve kalemi seçili tutar.</summary>
        private void RefreshLists(int? selectListId, int? selectItemId)
        {
            var listId = selectListId ?? CurrentListId();
            var itemId = selectItemId ?? CurrentItemId();

            _loading = true;
            try
            {
                var data = _lists.GetLists();
                _cmbLists.DataSource = data;

                var index = listId.HasValue ? data.FindIndex(l => l.ListID == listId.Value) : -1;
                if (index < 0 && data.Count > 0)
                    index = 0;
                _cmbLists.SelectedIndex = index;
            }
            finally
            {
                _loading = false;
            }

            ShowItems(itemId);
        }

        private int? _displayedList;

        object IHistoryPage.CaptureView() => pending ?? (object)(_displayedList, _choiceIndex, _txtSearch.Text, _sortIndex);

        void IHistoryPage.RestoreView(object state)
        {
            if (fetching) { pending = state; return; }
            var view = ((int? List, int Choice, string Query, int Sort))state;
            _itemOrder.SelectedIndex = _sortIndex = view.Sort;
            _txtSearch.Text = view.Query;
            RefreshLists(view.List, null);
            ShowChoice(view.Choice);
        }

        private void ShowSelectedList()
        {
            if (_displayedList != CurrentListId()) (TopLevelControl as MainForm)?.RecordStep(this);
            ShowItems(null);
        }

        private void ShowItems(int? selectItemId)
        {
            var list = SelectedList();
            _displayedList = list?.ListID;
            var hasList = list != null;

            // Tamamlanan liste salt okunurdur: ürün eklenemez, adet ve alındı durumu değişmez.
            var editable = hasList && !list.IsCompleted;
            _addCard.Enabled = editable;
            _itemsCard.Enabled = hasList;
            _workArea.Visible = hasList;
            _emptyState.Visible = !hasList;
            if (!hasList)
                _emptyState.BringToFront();
            _btnEditList.Enabled = editable;
            // Tamamlanan listede düzenlenecek bir şey olmadığı için düğme tamamen gizlenir.
            _btnEditList.Visible = !(hasList && list.IsCompleted);
            _btnCompleteList.Enabled = hasList;
            _btnCompleteList.Text = hasList && list.IsCompleted ? "Tekrar aç" : "Listeyi Tamamla";
            _btnDeleteList.Enabled = hasList;

            var rows = new List<ItemRow>();
            if (hasList)
            {
                foreach (var item in _lists.GetItems(list.ListID))
                    rows.Add(CreateRow(item));

                _lblListInfo.Text = "Oluşturulma: " + list.CreatedAt.ToString("d MMMM yyyy", Tr) + "   •   Bütçe: " +
                                    (list.Budget.HasValue ? FormatMoney(list.Budget.Value) : "belirlenmedi") +
                                    "   •   " + list.PurchasedCount + " / " + list.ItemCount + " ürün alındı" +
                                    (list.IsCompleted ? "   •   Tamamlandı (salt okunur)" : string.Empty);
            }
            else
            {
                _lblListInfo.Text = "Henüz alışveriş listesi yok. \"Yeni\" düğmesiyle ilk listeni oluştur.";
            }

            _loading = true;
            try
            {
                UpdateSuggestions(rows, editable);
                _gridItems.DataSource = new BindingList<ItemRow>(SortedItems(rows));
                _gridItems.ClearSelection();
                _gridItems.CurrentCell = null;
                if (selectItemId.HasValue)
                {
                    foreach (DataGridViewRow gridRow in _gridItems.Rows)
                    {
                        if (((ItemRow)gridRow.DataBoundItem).ListItemID == selectItemId.Value)
                        {
                            _gridItems.CurrentCell = gridRow.Cells[_colProduct.Index];
                            gridRow.Selected = true;
                            break;
                        }
                    }
                }
            }
            finally
            {
                _loading = false;
            }

            UpdateItemButtons();
            UpdateSummary(list, rows);
        }

        private List<ItemRow> SortedItems(List<ItemRow> rows)
        {
            if (_sortIndex == 0) return rows;
            var names = StringComparer.Create(Tr, true);
            if (_sortIndex == 3) return rows.OrderBy(r => r.ProductText, names).ToList();
            if (_sortIndex == 4) return rows.OrderByDescending(r => r.ProductText, names).ToList();
            int direction = _sortIndex == 2 || _sortIndex == 6 ? -1 : 1;
            return rows.OrderBy(r => !r.BestPrice.HasValue)
                .ThenBy(r => direction * r.BestPrice * (_sortIndex >= 5 ? r.Quantity : 1))
                .ThenBy(r => r.ProductText, names).ToList();
        }

        private ItemRow CreateRow(ShoppingListItemModel item)
        {
            var row = new ItemRow
            {
                ListItemID = item.ListItemID,
                ProductID = item.ProductID,
                Photo = _photos.Get(item.Barcode),
                IsPurchased = item.IsPurchased,
                Quantity = item.Quantity,
                ProductText = item.ProductName +
                              (string.IsNullOrWhiteSpace(item.Brand) ? string.Empty : " — " + item.Brand) +
                              "  (" + FormatPackage(item.PackageSize, item.Unit) + ")",
                UnitPriceText = "—",
                MarketText = "—",
                LineTotalText = "—"
            };

            var best = CheapestOffer(item.ProductID);
            if (best != null)
            {
                row.BestPrice = best.Price;
                row.UnitPriceText = FormatMoney(best.Price);
                row.MarketText = best.Market;
                row.LineTotalText = FormatMoney(best.Price * item.Quantity);
            }
            return row;
        }

        private MarketOffer CheapestOffer(int productId)
        {
            List<MarketOffer> offers;
            if (!_offers.TryGetValue(productId, out offers) || offers.Count == 0)
                return null;
            return offers.OrderBy(o => o.Price).ThenBy(o => o.Market, StringComparer.CurrentCultureIgnoreCase).First();
        }

        private void UpdateSummary(ShoppingListModel list, List<ItemRow> rows)
        {
            var marketRows = new List<MarketTotalRow>();
            var totals = new Dictionary<string, MarketTotalRow>(StringComparer.CurrentCultureIgnoreCase);
            decimal mixedTotal = 0m;
            var unpriced = 0;

            foreach (var row in rows)
            {
                var best = CheapestOffer(row.ProductID);
                if (best == null)
                {
                    unpriced++;
                    continue;
                }

                mixedTotal += best.Price * row.Quantity;
                foreach (var offer in _offers[row.ProductID])
                {
                    MarketTotalRow total;
                    if (!totals.TryGetValue(offer.Market, out total))
                    {
                        total = new MarketTotalRow { Market = offer.Market };
                        totals[offer.Market] = total;
                    }
                    total.Total += offer.Price * row.Quantity;
                    total.Covered++;
                    total.CoveredProductIds.Add(row.ProductID);
                }
            }

            foreach (var total in totals.Values)
            {
                total.Missing = rows.Count - total.Covered;
                foreach (var row in rows)
                {
                    if (!total.CoveredProductIds.Contains(row.ProductID))
                    {
                        total.MissingProductIds.Add(row.ProductID);
                        total.MissingNames.Add(row.ProductText);
                    }
                }
                total.TotalText = FormatMoney(total.Total);
                total.MissingText = total.Missing == 0 ? "—" : total.Missing.ToString(Tr);
                marketRows.Add(total);
            }
            marketRows = marketRows.OrderBy(m => m.Missing).ThenBy(m => m.Total)
                .ThenBy(m => m.Market, StringComparer.CurrentCultureIgnoreCase).ToList();

            var bestSingle = marketRows.FirstOrDefault(m => m.Missing == 0);
            if (bestSingle != null)
                bestSingle.IsBest = true;

            _updatingMarkets = true;
            try
            {
                _gridMarkets.DataSource = new BindingList<MarketTotalRow>(marketRows);
                _gridMarkets.ClearSelection();
                _gridMarkets.CurrentCell = null;

                // Önceden seçilen market hâlâ listede ise seçimi koru; yoksa en uygun (ilk) market
                // seçilir. DataGridView ilk gösterimde zaten ilk satırı seçtiği için davranış tutarlı kalır.
                var keep = _selectedMarket == null ? -1 : marketRows.FindIndex(m =>
                    string.Equals(m.Market, _selectedMarket, StringComparison.CurrentCultureIgnoreCase));
                if (keep < 0 && marketRows.Count > 0)
                    keep = 0;
                if (keep >= 0)
                {
                    _gridMarkets.CurrentCell = _gridMarkets.Rows[keep].Cells[0];
                    _gridMarkets.Rows[keep].Selected = true;
                    _selectedMarket = marketRows[keep].Market;
                }
                else
                {
                    _selectedMarket = null;
                }
            }
            finally
            {
                _updatingMarkets = false;
            }
            ApplyMissingSelection();

            if (list == null || rows.Count == 0)
            {
                SetKpi(_lblBasketValue, "—", HeadingColor);
                SetKpi(_lblBestMarketValue, "—", HeadingColor);
                SetKpi(_lblBudgetValue, list != null && list.Budget.HasValue ? "Liste boş" : "—", HeadingColor);
                return;
            }

            SetKpi(_lblBasketValue,
                FormatMoney(mixedTotal) + (unpriced > 0 ? "  (" + unpriced + " ürünün fiyatı yok)" : string.Empty),
                HeadingColor);

            SetKpi(_lblBestMarketValue,
                bestSingle != null
                    ? bestSingle.Market + " — " + bestSingle.TotalText
                    : "Hiçbir market tüm ürünleri sunmuyor",
                bestSingle != null ? AccentColor : MutedColor);

            if (!list.Budget.HasValue)
            {
                SetKpi(_lblBudgetValue, "Bütçe belirlenmedi", MutedColor);
            }
            else
            {
                var reference = bestSingle != null ? bestSingle.Total : mixedTotal;
                var difference = list.Budget.Value - reference;
                if (difference >= 0m)
                    SetKpi(_lblBudgetValue, FormatMoney(difference) + " bütçe kalır", AccentColor);
                else
                    SetKpi(_lblBudgetValue, FormatMoney(-difference) + " bütçeyi aşıyor", DangerColor);
            }
        }

        private MarketTotalRow SelectedMarketRow()
        {
            var row = _gridMarkets.CurrentRow;
            return row == null ? null : row.DataBoundItem as MarketTotalRow;
        }

        /// <summary>
        /// Seçili marketin eksik ürünlerini alt listede gösterir ve ana listede bu ürünlerin
        /// satırlarını vurgular. Market seçili değilse vurgu kalkar.
        /// </summary>
        private void ApplyMissingSelection()
        {
            var market = SelectedMarketRow();
            _lstMissing.BeginUpdate();
            _lstMissing.Items.Clear();
            bool missing = market != null && market.MissingNames.Count > 0;
            _lblMissingTitle.BackColor = market == null ? PrimaryColor : missing ? DangerColor : AccentColor;
            _lstMissing.Parent.BackColor = market == null ? NeutralBg :
                missing ? MissingListColor : Color.FromArgb(225, 245, 240);

            if (market == null)
            {
                _highlightProductIds = null;
                _lblMissingTitle.Text = "Eksik ürünler";
                ShowMissingMessage("Yukarıdan bir market seçin.", MutedColor);
            }
            else
            {
                _highlightProductIds = market.MissingProductIds;
                _lblMissingTitle.Text = missing
                    ? "⚠  " + market.MissingNames.Count.ToString(Tr) + " eksik ürün  ·  " + market.Market
                    : "✓  Liste tam  ·  " + market.Market;
                if (market.MissingNames.Count == 0)
                {
                    ShowMissingMessage("Bu markette tüm ürünler var", AccentColor);
                }
                else
                {
                    foreach (var name in market.MissingNames)
                        _lstMissing.Items.Add("•  " + name);
                    _lstMissing.Visible = true;
                    _lblMissingMessage.Visible = false;
                }
            }

            _lstMissing.EndUpdate();
            _gridItems.Invalidate();
        }

        private void ShowMissingMessage(string text, Color color)
        {
            _lstMissing.Visible = false;
            _lblMissingMessage.Text = text;
            _lblMissingMessage.ForeColor = color;
            _lblMissingMessage.Visible = true;
        }

        private static void SetKpi(Label label, string text, Color color)
        {
            label.Text = text;
            label.ForeColor = color;
        }

        #endregion

        #region Selection helpers

        private ShoppingListModel SelectedList()
        {
            return _cmbLists.SelectedItem as ShoppingListModel;
        }

        private int? CurrentListId()
        {
            var list = SelectedList();
            return list == null ? (int?)null : list.ListID;
        }

        private bool IsSelectedListCompleted()
        {
            var list = SelectedList();
            return list != null && list.IsCompleted;
        }

        private ItemRow SelectedItem()
        {
            var row = _gridItems.CurrentRow;
            return row == null ? null : row.DataBoundItem as ItemRow;
        }

        private int? CurrentItemId()
        {
            var item = SelectedItem();
            return item == null ? (int?)null : item.ListItemID;
        }

        #endregion

        #region List actions

        private void OnNewList()
        {
            using (var dialog = new ListEditDialog("Yeni Alışveriş Listesi", string.Empty, null))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                var id = _lists.CreateList(dialog.ListName, dialog.Budget);
                RefreshLists(id, null);
                SetStatus("\"" + dialog.ListName + "\" listesi oluşturuldu. Şimdi ürün ekleyebilirsin.", false);
                _txtSearch.Focus();
            }
        }

        private void OnEditList()
        {
            var list = SelectedList();
            if (list == null)
                return;

            using (var dialog = new ListEditDialog("Listeyi Düzenle", list.ListName, list.Budget))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                _lists.UpdateList(list.ListID, dialog.ListName, dialog.Budget);
                RefreshLists(list.ListID, null);
                SetStatus("Liste güncellendi.", false);
            }
        }

        private void OnToggleCompleted()
        {
            var list = SelectedList();
            if (list == null)
                return;

            var complete = !list.IsCompleted;
            _lists.SetListCompleted(list.ListID, complete);
            RefreshLists(list.ListID, null);
            SetStatus(complete
                ? "\"" + list.ListName + "\" tamamlandı: tüm ürünler alındı olarak işaretlendi, liste artık salt okunur."
                : "\"" + list.ListName + "\" tekrar açıldı: alındı işaretleri geri alındı.", false);
        }

        private void OnDeleteList()
        {
            var list = SelectedList();
            if (list == null)
                return;

            var message = "\"" + list.ListName + "\" listesi" +
                          (list.ItemCount > 0 ? " ve içindeki " + list.ItemCount + " ürün" : string.Empty) +
                          " silinecek. Bu işlem geri alınamaz.\n\nDevam edilsin mi?";
            if (MessageBox.Show(this, message, "Listeyi Sil", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            _lists.DeleteList(list.ListID);
            RefreshLists(null, null);
            SetStatus("Liste silindi.", false);
        }

        #endregion

        #region Item actions

        private void OnAddItem()
        {
            var list = SelectedList();
            if (list == null)
            {
                SetStatus("Önce bir liste seçin veya oluşturun.", true);
                return;
            }

            if (list.IsCompleted)
            {
                SetStatus("Tamamlanan listeye ürün eklenemez. Önce \"Tekrar aç\" düğmesini kullanın.", true);
                return;
            }

            var choice = _cmbProduct.SelectedItem as ProductChoice;
            if (choice == null)
            {
                SetStatus("Eklemek için bir ürün seçin. Gerekirse yukarıdan arama yapın.", true);
                return;
            }

            var itemId = _lists.AddItem(list.ListID, choice.Product.ProductID, (int)_nudQuantity.Value);
            RefreshLists(list.ListID, itemId);
            SetStatus(choice.Product.ProductName + " listeye eklendi.", false);

            _nudQuantity.Value = 1;
            _txtSearch.Focus();
            _txtSearch.SelectAll();
        }

        private void OnRemoveItem()
        {
            if (IsSelectedListCompleted())
            {
                SetStatus("Tamamlanan liste salt okunurdur. Değiştirmek için önce \"Tekrar aç\" düğmesini kullanın.", true);
                return;
            }

            var item = SelectedItem();
            if (item == null)
            {
                SetStatus("Çıkarmak için listeden bir ürün seçin.", true);
                return;
            }

            _lists.RemoveItem(item.ListItemID);
            RefreshLists(null, null);
            SetStatus("Ürün listeden çıkarıldı.", false);
        }

        private void OnTogglePurchased()
        {
            if (IsSelectedListCompleted())
            {
                SetStatus("Tamamlanan liste salt okunurdur. Değiştirmek için önce \"Tekrar aç\" düğmesini kullanın.", true);
                return;
            }

            var item = SelectedItem();
            if (item == null)
            {
                SetStatus("İşaretlemek için listeden bir ürün seçin.", true);
                return;
            }

            _lists.SetItemPurchased(item.ListItemID, !item.IsPurchased);
            RefreshLists(null, item.ListItemID);
            SetStatus(item.IsPurchased ? "Ürün \"alınmadı\" olarak geri alındı." : "Ürün alındı olarak işaretlendi.", false);
        }

        /// <summary>Seçili ürüne göre ürün düğmelerinin durumunu ve yazısını günceller.</summary>
        private void UpdateItemButtons()
        {
            var list = SelectedList();
            var item = SelectedItem();
            var enabled = list != null && !list.IsCompleted && item != null;
            _btnRemoveItem.Enabled = enabled;
            _btnTogglePurchased.Enabled = enabled;
            _btnTogglePurchased.Text = item != null && item.IsPurchased ? "Alındıyı Geri Al" : "Alındı İşaretle";
        }

        private void OnItemsDirtyStateChanged(object sender, EventArgs e)
        {
            // Onay kutusu değişikliği hemen işlensin; aksi halde hücre terk edilene kadar beklenir.
            if (_gridItems.IsCurrentCellDirty && _gridItems.CurrentCell != null &&
                _gridItems.CurrentCell.ColumnIndex == _colPurchased.Index)
            {
                _gridItems.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        /// <summary>
        /// Yalnızca "Alındı" ve "Adet" hücreleri düzenlenebilir; tamamlanan listede hiçbir hücre düzenlenemez.
        /// (DataGridView.ReadOnly özelliği kolonlardaki tek tek salt okunur ayarını sıfırladığı için
        /// kilitleme burada, düzenleme başlarken yapılır.)
        /// </summary>
        private void OnItemCellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            var editableColumn = e.ColumnIndex == _colPurchased.Index || e.ColumnIndex == _colQuantity.Index;
            if (!editableColumn || IsSelectedListCompleted())
                e.Cancel = true;
        }

        private void OnItemCellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != _colQuantity.Index)
                return;

            int quantity;
            var text = Convert.ToString(e.FormattedValue, Tr).Trim();
            if (!int.TryParse(text, NumberStyles.None, Tr, out quantity) ||
                quantity < 1 || quantity > ShoppingListRepository.MaxQuantity)
            {
                e.Cancel = true;
                SetStatus("Adet 1 ile " + ShoppingListRepository.MaxQuantity + " arasında bir tam sayı olmalı. Esc ile vazgeçebilirsin.", true);
            }
        }

        private void OnItemCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_loading || e.RowIndex < 0)
                return;

            var item = _gridItems.Rows[e.RowIndex].DataBoundItem as ItemRow;
            if (item == null)
                return;

            Action persist;
            if (e.ColumnIndex == _colPurchased.Index)
                persist = () => _lists.SetItemPurchased(item.ListItemID, item.IsPurchased);
            else if (e.ColumnIndex == _colQuantity.Index)
                persist = () => _lists.SetItemQuantity(item.ListItemID, item.Quantity);
            else
                return;

            // Hücre olayı içinde ızgarayı yeniden bağlamak yeniden giriş hatası verir, bu yüzden ertelenir.
            BeginInvoke(new Action(() =>
            {
                ExecuteAction(persist);
                // Başarılı da olsa başarısız da olsa ekranı veritabanındaki gerçek duruma getirir.
                ExecuteAction(() => RefreshLists(null, item.ListItemID));
            }));
        }

        private void OnItemCellMouseUp(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 ||
                (e.ColumnIndex != _colDecrease.Index && e.ColumnIndex != _colIncrease.Index))
                return;

            var item = _gridItems.Rows[e.RowIndex].DataBoundItem as ItemRow;
            if (item == null)
                return;

            var step = e.ColumnIndex == _colIncrease.Index ? 1 : -1;
            var listItemId = item.ListItemID;
            // Izgara olayı içinde yeniden bağlama yapılamadığı için işlem ertelenir.
            BeginInvoke(new Action(() => ExecuteAction(() => ChangeQuantity(listItemId, step))));
        }

        private void ChangeQuantity(int listItemId, int step)
        {
            if (IsSelectedListCompleted())
            {
                SetStatus("Tamamlanan liste salt okunurdur. Değiştirmek için önce \"Tekrar aç\" düğmesini kullanın.", true);
                return;
            }

            // Adet, tıklama anındaki değil ekrandaki en güncel değer üzerinden hesaplanır.
            var item = _gridItems.Rows.Cast<DataGridViewRow>()
                .Select(r => (ItemRow)r.DataBoundItem)
                .FirstOrDefault(r => r.ListItemID == listItemId);
            if (item == null)
                return;

            var quantity = item.Quantity + step;
            if (quantity < 1)
            {
                SetStatus("Adet en az 1 olabilir. Ürünü çıkarmak için \"Seçili Ürünü Sil\" düğmesini kullanın.", true);
                return;
            }
            if (quantity > ShoppingListRepository.MaxQuantity)
            {
                SetStatus("Bir üründen listede en fazla " + ShoppingListRepository.MaxQuantity + " adet olabilir.", true);
                return;
            }

            // Yeniden bağlama kaydırmayı sıfırlar; düğme farenin altından kaymasın diye konum korunur.
            var firstRow = _gridItems.FirstDisplayedScrollingRowIndex;
            _lists.SetItemQuantity(listItemId, quantity);
            RefreshLists(null, listItemId);
            if (firstRow >= 0 && firstRow < _gridItems.RowCount)
                _gridItems.FirstDisplayedScrollingRowIndex = firstRow;
            SetStatus("Adet güncellendi: " + quantity, false);
        }

        private void OnItemCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            var item = _gridItems.Rows[e.RowIndex].DataBoundItem as ItemRow;
            if (item == null)
                return;

            // Seçili markette fiyatı olmayan ürünler açık kırmızı arka planla vurgulanır.
            if (_highlightProductIds != null && _highlightProductIds.Contains(item.ProductID))
            {
                e.CellStyle.BackColor = MissingRowColor;
                e.CellStyle.SelectionBackColor = MissingRowSelectedColor;
            }

            // Kullanılamayan artı/eksi düğmeleri soluk görünür.
            if ((e.ColumnIndex == _colDecrease.Index || e.ColumnIndex == _colIncrease.Index) &&
                (IsSelectedListCompleted() ||
                 (e.ColumnIndex == _colDecrease.Index && item.Quantity <= 1) ||
                 (e.ColumnIndex == _colIncrease.Index && item.Quantity >= ShoppingListRepository.MaxQuantity)))
            {
                e.CellStyle.ForeColor = Color.FromArgb(175, 180, 192);
                e.CellStyle.SelectionForeColor = Color.FromArgb(175, 180, 192);
            }

            if (!item.IsPurchased)
                return;

            if (e.ColumnIndex != _colDecrease.Index && e.ColumnIndex != _colIncrease.Index)
                e.CellStyle.ForeColor = Color.FromArgb(130, 135, 148);
            if (e.ColumnIndex == _colProduct.Index)
                e.CellStyle.Font = StrikeFont;
        }

        #endregion

        #region UI helpers

        private void ExecuteAction(Action action)
        {
            try
            {
                action();
            }
            catch (InvalidOperationException ex)
            {
                SetStatus(ex.Message, true);
                MessageBox.Show(this, ex.Message, "İşlem Yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (ArgumentException ex)
            {
                SetStatus(ex.Message, true);
                MessageBox.Show(this, ex.Message, "Geçersiz Giriş", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (SqlException ex)
            {
                var message = AppSupport.Error(ex);
                SetStatus(message, true);
                MessageBox.Show(this, message,
                    "Veritabanı Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                var message = AppSupport.Error(ex);
                SetStatus(message, true);
                MessageBox.Show(this, message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetStatus(string message, bool isError)
        {
            if (_statusLabel == null)
                return;
            _statusLabel.Text = message;
            _statusLabel.ForeColor = isError ? DangerColor : MutedColor;
        }

        private static string FormatMoney(decimal value)
        {
            return value.ToString("N2", Tr) + " TL";
        }

        private static string FormatPackage(decimal size, string unit)
        {
            return size.ToString("0.###", Tr) + " " + unit;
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

        private static void DrawSubtleBorder(object sender, PaintEventArgs e)
        {
            var control = sender as Control;
            if (control == null)
                return;
            using (var pen = new Pen(BorderColor))
                e.Graphics.DrawRectangle(pen, 0, 0, control.Width - 1, control.Height - 1);
        }

        private static DataGridView CreateStyledGrid()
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
                BackColor = PrimaryColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Padding = new Padding(6, 8, 6, 8)
            };
            grid.ColumnHeadersHeight = 36;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White,
                ForeColor = HeadingColor,
                SelectionBackColor = Color.FromArgb(223, 236, 250),
                SelectionForeColor = PrimaryColor,
                Padding = new Padding(6, 4, 6, 4)
            };
            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 250, 253)
            };
            grid.RowTemplate.Height = 32;
            return grid;
        }

        private static Label CreateSectionTitle(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = PrimaryColor,
                Margin = new Padding(0, 0, 0, 8)
            };
        }

        private static Label CreateInlineLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = HeadingColor,
                Margin = new Padding(0, 7, 4, 4)
            };
        }

        private static Button CreateButton(string text, Color backColor, Color foreColor)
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

        #region View models

        internal sealed class ProductChoice
        {
            public ProductChoice(ProductModel product)
            {
                Product = product;
            }

            public ProductModel Product { get; private set; }

            public override string ToString()
            {
                var text = Product.ProductName;
                if (!string.IsNullOrWhiteSpace(Product.Brand))
                    text += " — " + Product.Brand;
                return text + "  (" + FormatPackage(Product.PackageSize, Product.Unit) + ")";
            }
        }

        internal sealed class ItemRow
        {
            public int ListItemID { get; set; }
            public int ProductID { get; set; }
            public Image Photo { get; set; }
            public bool IsPurchased { get; set; }
            public int Quantity { get; set; }
            public string ProductText { get; set; }
            public string UnitPriceText { get; set; }
            public string MarketText { get; set; }
            public string LineTotalText { get; set; }
            public decimal? BestPrice { get; set; }
        }

        internal sealed class MarketTotalRow
        {
            public string Market { get; set; }
            public decimal Total { get; set; }
            public int Covered { get; set; }
            public int Missing { get; set; }
            public string TotalText { get; set; }
            public string MissingText { get; set; }
            public bool IsBest { get; set; }

            // Eksik ürün hesabı için: bu markette fiyatı bulunan / bulunmayan ürünler.
            internal readonly HashSet<int> CoveredProductIds = new HashSet<int>();
            internal readonly HashSet<int> MissingProductIds = new HashSet<int>();
            internal readonly List<string> MissingNames = new List<string>();
        }

        #endregion
    }
}
