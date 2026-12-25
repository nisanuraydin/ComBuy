using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace ComBuy
{
    internal interface IHistoryPage
    {
        object CaptureView();
        void RestoreView(object state);
    }

    public partial class MainForm : Form
    {
        private readonly Color _navColor = Color.FromArgb(0, 40, 105);
        private readonly Color _navDeepColor = Color.FromArgb(0, 27, 74);
        private readonly Color _navActiveColor = Color.FromArgb(25, 61, 121);
        private readonly Color _accentColor = Color.FromArgb(0, 106, 97);
        private readonly Color _accentLightColor = Color.FromArgb(134, 242, 228);
        private readonly Color _pageColor = Color.FromArgb(247, 249, 252);
        private readonly Color _headingColor = Color.FromArgb(25, 28, 30);
        private readonly Color _mutedColor = Color.FromArgb(68, 70, 81);
        private readonly Color _outlineColor = Color.FromArgb(197, 197, 211);

        private Panel _pageHost;
        private Label _pageTitle;
        private Label _pageSubtitle;
        private TableLayoutPanel _headerLayout;
        private Button _backButton;
        private Button _forwardButton;
        private readonly Stack<Visit> _forwardHistory = new Stack<Visit>();
        private Button _activeNavButton;
        private Form _activeChildForm;
        private PictureBox _brandLogoPictureBox;
        private Image _brandLogoImage;
        private readonly Dictionary<string, Image> _assetImages =
            new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private string _currentPageKey;
        private readonly Dictionary<string, Button> _navigationButtons =
            new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Func<Form>> _pageFactories =
            new Dictionary<string, Func<Form>>(StringComparer.OrdinalIgnoreCase);
        private readonly Stack<Visit> _navigationHistory = new Stack<Visit>();

        public MainForm()
        {
            InitializeComponent();
            BuildShell();
            ShowHome();
            AppSupport.TabOrder(this);
        }

        private void BuildShell()
        {
            Text = "ComBuy - Alışveriş Asistanı";
            MinimumSize = new Size(900, 600);
            Size = new Size(1180, 740);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = _pageColor;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);

            var shell = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = _pageColor
            };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 264F));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Controls.Add(shell);

            var sidebar = BuildSidebar();
            shell.Controls.Add(sidebar, 0, 0);

            var workspace = BuildWorkspace();
            shell.Controls.Add(workspace, 1, 0);
        }

        private Control BuildSidebar()
        {
            var sidebar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _navColor,
                Padding = new Padding(24, 22, 24, 18)
            };
            sidebar.Paint += (sender, args) =>
            {
                if (sidebar.ClientSize.Width <= 0 || sidebar.ClientSize.Height <= 0)
                    return;
                using (var gradient = new LinearGradientBrush(sidebar.ClientRectangle, _navColor, _navDeepColor, LinearGradientMode.Vertical))
                    args.Graphics.FillRectangle(gradient, sidebar.ClientRectangle);
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = _navColor
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));
            sidebar.Controls.Add(layout);

            var brandPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            var logoTile = new RoundedPanel
            {
                Size = new Size(60, 60),
                Location = new Point(0, 0),
                BackColor = Color.White,
                CornerRadius = 8,
                BorderColor = Color.Transparent
            };
            _brandLogoImage = LoadBrandMark();
            _brandLogoPictureBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                SizeMode = PictureBoxSizeMode.CenterImage,
                Image = _brandLogoImage
            };
            logoTile.Controls.Add(_brandLogoPictureBox);
            var brand = new Label
            {
                Text = "ComBuy",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 20F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(76, 5),
                BackColor = Color.Transparent
            };
            var brandCaption = new Label
            {
                Text = "COMPARE AND BUY",
                AutoSize = true,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(214, 226, 255),
                Location = new Point(78, 40),
                BackColor = Color.Transparent
            };
            brandPanel.Controls.Add(logoTile);
            brandPanel.Controls.Add(brand);
            brandPanel.Controls.Add(brandCaption);
            brandPanel.AccessibleName = "ComBuy – Genel Bakış";
            BindCardAction(brandPanel, (sender, args) => _navigationButtons["Genel Bakış"].PerformClick());
            layout.Controls.Add(brandPanel, 0, 0);

            var navigation = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = new Padding(0, 4, 0, 0)
            };
            var menuLabel = new Label
            {
                Text = "ÇALIŞMA ALANI",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(214, 226, 255),
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 0),
                BackColor = Color.Transparent
            };
            layout.Controls.Add(menuLabel, 0, 1);
            layout.Controls.Add(navigation, 0, 2);

            AddNavigationButton(navigation, "▦", "Genel Bakış", "Alışverişine genel bakış", "Özet ekranı");
            AddNavigationButton(navigation, "▣", "Market Kataloğu", "Market seç, ürünleri ve indirimleri keşfet", "Market Kataloğu");
            AddNavigationButton(navigation, "◎", "Yakındaki Marketler", GetNavigationSubtitle("Yakındaki Marketler"), "Yakındaki Marketler");
            AddNavigationButton(navigation, "↔", "Fiyat Karşılaştırma", "Market fiyatlarını yan yana gör", "Fiyat karşılaştırma ekranı");
            AddNavigationButton(navigation, "☷", "Alışveriş Listem", "Listeni ve sepetini planla", "Alışveriş listesi ekranı");
            AddNavigationButton(navigation, "✦", "Ürün Önerileri", "Birlikte alınan ürünleri keşfet", "Ürün önerileri ekranı");

            var footer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 12, 0, 0),
                Margin = Padding.Empty
            };
            footer.Paint += (sender, args) =>
            {
                using (var pen = new Pen(Color.FromArgb(76, 214, 226, 255)))
                    args.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };
            footer.Controls.Add(new Label
            {
                Text = "COMBUY DESKTOP  •  Alışveriş asistanın",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(214, 226, 255),
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                BackColor = Color.Transparent
            });
            layout.Controls.Add(footer, 0, 3);

            return sidebar;
        }

        private Control BuildWorkspace()
        {
            var workspace = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = _pageColor,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
            workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(32, 10, 28, 10),
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty
            };
            _headerLayout = header;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132F));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _backButton = new Button
            {
                Text = "← Geri",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 14, 12, 14),
                BackColor = Color.FromArgb(242, 244, 247),
                ForeColor = _navColor,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Enabled = false,
                Visible = false
            };
            _backButton.FlatAppearance.BorderSize = 0;
            _backButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(218, 246, 240);
            _backButton.Click += (sender, args) => MoveInHistory(_navigationHistory, _forwardHistory);
            var history = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1 };
            history.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            history.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            _forwardButton = new Button
            {
                Text = "İleri →", Dock = DockStyle.Fill, Margin = _backButton.Margin,
                BackColor = _backButton.BackColor, ForeColor = _navColor, Font = _backButton.Font,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            _forwardButton.FlatAppearance.BorderSize = 0;
            _forwardButton.FlatAppearance.MouseOverBackColor = _backButton.FlatAppearance.MouseOverBackColor;
            _forwardButton.Click += (sender, args) => MoveInHistory(_forwardHistory, _navigationHistory);
            history.Controls.Add(_backButton, 0, 0);
            history.Controls.Add(_forwardButton, 1, 0);
            header.Controls.Add(history, 0, 0);

            var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            _pageTitle = new Label
            {
                Text = "Alışverişini planla",
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 34,
                ForeColor = _headingColor,
                Font = new Font("Georgia", 20F, FontStyle.Bold)
            };
            _pageSubtitle = new Label
            {
                Text = "Fiyatları karşılaştır, alışverişini daha kolay yönet.",
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 22,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular)
            };
            titleStack.Controls.Add(_pageSubtitle);
            titleStack.Controls.Add(_pageTitle);
            header.Controls.Add(titleStack, 1, 0);
            var readyBadge = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(218, 246, 240),
                CornerRadius = 16,
                BorderColor = Color.Transparent,
                Margin = new Padding(8, 14, 0, 14)
            };
            readyBadge.Controls.Add(new Label
            {
                Text = "●  COMBUY",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(0, 55, 50),
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                BackColor = Color.Transparent
            });
            header.Controls.Add(readyBadge, 2, 0);
            header.Paint += (sender, args) =>
            {
                using (var pen = new Pen(Color.FromArgb(220, _outlineColor)))
                    args.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            workspace.Controls.Add(header, 0, 0);

            _pageHost = new Panel
            {
                Name = "pnlContent",
                Dock = DockStyle.Fill,
                BackColor = _pageColor,
                Padding = new Padding(32, 24, 32, 20),
                AutoScroll = true
            };
            _pageHost.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            workspace.Controls.Add(_pageHost, 0, 1);

            var statusPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _pageColor,
                Padding = new Padding(0, 0, 24, 0),
                Margin = Padding.Empty
            };
            statusPanel.Paint += (sender, args) =>
            {
                using (var pen = new Pen(Color.FromArgb(225, _outlineColor)))
                    args.Graphics.DrawLine(pen, 32, 0, statusPanel.Width - 32, 0);
            };
            statusPanel.Controls.Add(new Label
            {
                Text = "ComBuy v" + typeof(MainForm).Assembly.GetName().Version.ToString(3) + "  |  Alışveriş asistanı",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = _mutedColor,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                BackColor = Color.Transparent
            });
            workspace.Controls.Add(statusPanel, 0, 2);

            return workspace;
        }

        private Image LoadBrandMark()
        {
            var logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "combuy_logo.jpeg");
            if (!File.Exists(logoPath))
                return null;

            using (var source = Image.FromFile(logoPath))
            {
                var crop = new Rectangle(
                    (int)(source.Width * 0.27),
                    (int)(source.Height * 0.22),
                    (int)(source.Width * 0.47),
                    (int)(source.Height * 0.41));
                var mark = new Bitmap(56, 56);
                using (var graphics = Graphics.FromImage(mark))
                {
                    graphics.Clear(Color.White);
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(source, new Rectangle(2, 2, 52, 52), crop, GraphicsUnit.Pixel);
                }
                return mark;
            }
        }

        private Image LoadAssetImage(string fileName)
        {
            Image cachedImage;
            if (_assetImages.TryGetValue(fileName, out cachedImage))
                return cachedImage;

            var imagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", fileName);
            if (!File.Exists(imagePath))
                return null;

            using (var stream = new MemoryStream(File.ReadAllBytes(imagePath)))
            using (var source = Image.FromStream(stream))
            {
                var image = new Bitmap(source);
                _assetImages.Add(fileName, image);
                return image;
            }
        }

        private void AddNavigationButton(FlowLayoutPanel navigation, string icon, string text, string subtitle, string placeholder)
        {
            var button = new Button
            {
                Text = "  " + icon + "   " + text,
                Width = 216,
                Height = 48,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(6, 0, 6, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(214, 226, 255),
                BackColor = _navColor,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = _navActiveColor;
            button.Click += (sender, args) => Navigate(button, text, subtitle, placeholder);
            navigation.Controls.Add(button);
            _navigationButtons[text] = button;

            if (_activeNavButton == null)
            {
                _activeNavButton = button;
                SetActiveButton(button);
            }
        }

        private void Navigate(Button button, string title, string subtitle, string placeholder, bool recordHistory = true)
        {
            if (recordHistory && title == _currentPageKey) return;
            if (recordHistory && !string.IsNullOrEmpty(_currentPageKey))
            {
                _navigationHistory.Push(CurrentVisit());
                _forwardHistory.Clear();
            }

            if (_activeNavButton != null)
            {
                _activeNavButton.BackColor = _navColor;
                _activeNavButton.ForeColor = Color.FromArgb(214, 226, 255);
                _activeNavButton.FlatAppearance.BorderSize = 0;
            }

            _activeNavButton = button;
            SetActiveButton(button);
            _currentPageKey = title;
            _pageTitle.Text = title;
            _pageSubtitle.Text = subtitle;
            UpdateBackButtonState();

            if (title == "Genel Bakış")
                ShowHome();
            else if (_pageFactories.TryGetValue(title, out var pageFactory))
                ShowChildForm(pageFactory());
            else
                ShowIntegrationPlaceholder(placeholder);
        }

        private sealed class Visit
        {
            public string Page;
            public object State;
            public Point Scroll;
        }

        private bool _restoring;

        private Visit CurrentVisit()
        {
            var offset = _pageHost.AutoScrollPosition;
            return new Visit
            {
                Page = _currentPageKey,
                State = (_activeChildForm as IHistoryPage)?.CaptureView(),
                Scroll = new Point(-offset.X, -offset.Y)
            };
        }

        internal void RecordStep(Form page, object before = null)
        {
            if (_restoring || page != _activeChildForm || !page.Visible) return;
            var visit = CurrentVisit();
            if (before != null) visit.State = before;
            _navigationHistory.Push(visit);
            _forwardHistory.Clear();
            UpdateBackButtonState();
        }

        internal void Back() => MoveInHistory(_navigationHistory, _forwardHistory);

        private void MoveInHistory(Stack<Visit> source, Stack<Visit> destination)
        {
            if (_restoring || source.Count == 0) return;
            _restoring = true;
            try
            {
                destination.Push(CurrentVisit());
                var target = source.Pop();
                if (target.Page != _currentPageKey)
                    Navigate(_navigationButtons[target.Page], target.Page, GetNavigationSubtitle(target.Page),
                        target.Page + " ekranı", false);
                if (target.State != null && _activeChildForm is IHistoryPage page)
                    page.RestoreView(target.State);
                _pageHost.AutoScrollPosition = target.Scroll;
            }
            finally
            {
                _restoring = false;
                UpdateBackButtonState();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.Left) || keyData == Keys.BrowserBack)
            {
                Back();
                return true;
            }
            if (keyData == (Keys.Alt | Keys.Right) || keyData == Keys.BrowserForward)
            {
                MoveInHistory(_forwardHistory, _navigationHistory);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void UpdateBackButtonState()
        {
            var canGoBack = _navigationHistory.Count > 0;
            if (_backButton != null)
            {
                _backButton.Enabled = canGoBack;
                _backButton.Visible = true;
                _forwardButton.Enabled = _forwardHistory.Count > 0;
            }
            if (_headerLayout != null && _headerLayout.ColumnStyles.Count > 0)
                _headerLayout.ColumnStyles[0].Width = 164F;
        }

        private void SetActiveButton(Button button)
        {
            button.BackColor = _navActiveColor;
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(120, 214, 226, 255);
        }

        private void ShowHome()
        {
            _currentPageKey = "Genel Bakış";
            UpdateBackButtonState();
            _pageTitle.Text = "Genel Bakış";
            _pageSubtitle.Text = "Fiyatları karşılaştır, alışverişini daha kolay yönet.";
            ClearPageHost();

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = _pageColor,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 208F));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var hero = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = _navColor,
                CornerRadius = 18,
                BorderColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 2)
            };
            hero.Paint += (sender, args) =>
            {
                var graphics = args.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.SetClip(hero.Region, CombineMode.Intersect);
                using (var ring = new Pen(Color.FromArgb(32, 255, 255, 255), 1.2F))
                    graphics.DrawEllipse(ring, hero.Width - 228, -74, 256, 256);
                using (var glow = new SolidBrush(Color.FromArgb(34, 134, 242, 228)))
                    graphics.FillEllipse(glow, hero.Width - 166, hero.Height - 112, 204, 204);
            };
            var heroLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(32, 18, 24, 18),
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            heroLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            heroLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224F));
            heroLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            var heroText = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            heroText.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            heroText.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            heroText.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
            heroText.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            heroText.Controls.Add(new Label
            {
                Text = "COMBUY  /  AKILLI ALIŞVERİŞ",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = _accentLightColor,
                BackColor = Color.Transparent
            }, 0, 0);
            heroText.Controls.Add(new Label
            {
                Text = "Alışverişini daha akıllı planla.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Georgia", 25F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent
            }, 0, 1);
            heroText.Controls.Add(new Label
            {
                Text = "Fiyatları karşılaştır, sepetini kolayca hazırla.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = Color.FromArgb(214, 226, 255),
                BackColor = Color.Transparent
            }, 0, 2);
            heroLayout.Controls.Add(heroText, 0, 0);
            var actionCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(32, 65, 120),
                CornerRadius = 16,
                BorderColor = Color.FromArgb(54, 214, 226, 255),
                Padding = new Padding(10),
                Margin = Padding.Empty
            };
            var actionLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            actionLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            actionLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var heroPicture = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = LoadAssetImage("home_hero_cart.png"),
                Margin = new Padding(0, 0, 0, 6)
            };
            actionLayout.Controls.Add(heroPicture, 0, 0);
            actionCard.Controls.Add(actionLayout);
            heroLayout.Controls.Add(actionCard, 1, 0);
            hero.Controls.Add(heroLayout);
            content.Controls.Add(hero, 0, 0);

            var section = new Label
            {
                Text = "Keşfetmeye başla",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Georgia", 16F, FontStyle.Bold),
                ForeColor = _headingColor,
                Padding = new Padding(1, 4, 0, 0)
            };
            content.Controls.Add(section, 0, 1);

            var cards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = true,
                BackColor = _pageColor,
                Margin = Padding.Empty,
                Padding = new Padding(0, 2, 0, 2)
            };
            cards.Controls.Add(CreateFeatureCard("Market Kataloğu", "Ürün kataloğunu ve alışveriş yaptığın marketleri görüntüle.", "01", "home_card_products.png", "Market Kataloğu"));
            cards.Controls.Add(CreateFeatureCard("Fiyat karşılaştırma", "Farklı marketlerdeki ürün fiyatlarını tek ekranda incele.", "02", "home_card_compare.png", "Fiyat Karşılaştırma"));
            cards.Controls.Add(CreateFeatureCard("Alışveriş listeleri", "Ürünlerini listene ekle ve sepetini planla.", "03", "home_card_list.png", "Alışveriş Listem"));
            cards.Controls.Add(CreateFeatureCard("Ürün önerileri", "Birlikte alınan ürün önerilerini keşfet.", "04", "home_card_recommendations.png", "Ürün Önerileri"));
            cards.SizeChanged += (sender, args) => LayoutFeatureCards(cards);
            content.Controls.Add(cards, 0, 2);

            _pageHost.Controls.Add(content);
            LayoutFeatureCards(cards);
        }

        private void LayoutFeatureCards(FlowLayoutPanel cards)
        {
            if (cards == null || cards.ClientSize.Width <= 0)
                return;

            var availableWidth = cards.ClientSize.Width - cards.Padding.Horizontal;
            var columns = availableWidth >= 660 ? 4 : availableWidth >= 330 ? 2 : 1;
            const int cellMargin = 14;
            var cardWidth = (availableWidth / columns) - cellMargin;
            if (columns == 1)
                cardWidth = Math.Min(480, availableWidth - cellMargin);
            cardWidth = Math.Max(150, cardWidth);

            foreach (Control card in cards.Controls)
                card.Width = cardWidth;
        }

        private Control CreateFeatureCard(string title, string description, string number, string imageFile, string navigationTitle)
        {
            var card = new RoundedPanel
            {
                Width = 250,
                Height = 244,
                Margin = new Padding(7),
                Padding = Padding.Empty,
                BackColor = Color.White,
                CornerRadius = 14,
                BorderColor = Color.FromArgb(205, _outlineColor)
            };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(13, 11, 13, 9),
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            var numberBadge = new RoundedPanel
            {
                Size = new Size(30, 20),
                Dock = DockStyle.Left,
                BackColor = Color.FromArgb(218, 246, 240),
                CornerRadius = 5,
                BorderColor = Color.Transparent
            };
            numberBadge.Controls.Add(new Label
            {
                Text = number,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 55, 50),
                BackColor = Color.Transparent
            });
            layout.Controls.Add(numberBadge, 0, 0);

            var imageTile = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(242, 244, 247),
                CornerRadius = 8,
                BorderColor = Color.Transparent,
                Margin = new Padding(0, 4, 0, 5)
            };
            imageTile.Controls.Add(new PictureBox
            {
                Image = LoadAssetImage(imageFile),
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Margin = new Padding(3)
            });
            layout.Controls.Add(imageTile, 0, 1);

            var textLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 2, 0, 0)
            };
            textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            var heading = new Label
            {
                Text = title,
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI Semibold", 11.5F, FontStyle.Bold),
                ForeColor = _headingColor,
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };
            var detail = new Label
            {
                Text = description,
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = _mutedColor,
                BackColor = Color.Transparent
            };
            textLayout.Controls.Add(heading, 0, 0);
            textLayout.Controls.Add(detail, 0, 1);
            layout.Controls.Add(textLayout, 0, 2);

            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 1F));
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            footer.Controls.Add(new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(235, 238, 242),
                Margin = Padding.Empty
            }, 0, 0);
            var openLabel = new Label
            {
                Text = "EKRANI AÇ  ›",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = _accentColor,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft
            };
            EventHandler openPage = (sender, args) => Navigate(_navigationButtons[navigationTitle], navigationTitle, GetNavigationSubtitle(navigationTitle), navigationTitle + " ekranı");
            footer.Controls.Add(openLabel, 0, 1);
            layout.Controls.Add(footer, 0, 3);
            card.Controls.Add(layout);
            BindCardAction(card, openPage);
            return card;
        }

        private void BindCardAction(Control control, EventHandler action)
        {
            control.Cursor = Cursors.Hand;
            control.Click += action;
            foreach (Control child in control.Controls)
                BindCardAction(child, action);
        }

        private void ShowIntegrationPlaceholder(string screenName)
        {
            ClearPageHost();

            var panel = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(30, 26, 30, 24),
                Margin = Padding.Empty,
                CornerRadius = 12,
                BorderColor = Color.FromArgb(205, _outlineColor)
            };
            var accent = new Panel
            {
                Dock = DockStyle.Top,
                Height = 4,
                BackColor = _accentColor
            };
            var eyebrow = new Label
            {
                Text = "SAYFA BAĞLANTISI",
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = _accentColor
            };
            var title = new Label
            {
                Text = screenName,
                Dock = DockStyle.Top,
                Height = 44,
                Font = new Font("Segoe UI Semibold", 18F, FontStyle.Bold),
                ForeColor = _headingColor
            };
            var message = new Label
            {
                Text = "Bu alan ana arayüze hazır. Takım arkadaşının formu RegisterPage ile bağlandığında burada açılacak.",
                Dock = DockStyle.Top,
                Height = 48,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = _mutedColor
            };
            panel.Controls.Add(message);
            panel.Controls.Add(title);
            panel.Controls.Add(eyebrow);
            panel.Controls.Add(accent);
            _pageHost.Controls.Add(panel);
        }

        /// <summary>
        /// Takım arkadaşlarının hazırladığı formu soldaki mevcut bir menü seçeneğine bağlar.
        /// Örnek: mainForm.RegisterPage("Market Kataloğu", () => new ProductMarketForm());
        /// </summary>
        public void RegisterPage(string navigationTitle, Func<Form> formFactory)
        {
            if (string.IsNullOrWhiteSpace(navigationTitle))
                throw new ArgumentException("Menü başlığı boş olamaz.", nameof(navigationTitle));
            if (formFactory == null)
                throw new ArgumentNullException(nameof(formFactory));
            if (!_navigationButtons.ContainsKey(navigationTitle))
                throw new ArgumentException("Bu başlık için ana menüde bir sayfa bulunamadı.", nameof(navigationTitle));
            if (string.Equals(navigationTitle, "Genel Bakış", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Genel Bakış sayfası bir alt form ile değiştirilemez.", nameof(navigationTitle));

            _pageFactories[navigationTitle] = formFactory;

            if (string.Equals(_currentPageKey, navigationTitle, StringComparison.OrdinalIgnoreCase))
            {
                var button = _navigationButtons[navigationTitle];
                Navigate(button, navigationTitle, GetNavigationSubtitle(navigationTitle), navigationTitle + " ekranı");
            }
        }

        private string GetNavigationSubtitle(string navigationTitle)
        {
            switch (navigationTitle)
            {
                case "Market Kataloğu": return "Market seç, ürünleri ve indirimleri keşfet";
                case "Yakındaki Marketler": return "Demo bölgesi: Bandırma  •  Mahalle ara veya konumunu kullan";
                case "Fiyat Karşılaştırma": return "Market fiyatlarını yan yana gör";
                case "Alışveriş Listem": return "Listeni ve sepetini planla";
                case "Ürün Önerileri": return "Birlikte alınan ürünleri keşfet";
                default: return string.Empty;
            }
        }

        private Catalog.UrunMarketForm cachedCatalog;
        private NearbyMarketsForm cachedNearby;

        internal Form GetNearbyMarkets()
        {
            if (cachedNearby == null || cachedNearby.IsDisposed)
                cachedNearby = new NearbyMarketsForm();
            return cachedNearby;
        }

        private bool RetainPage(Control page) => page == cachedCatalog || page == cachedNearby;

        internal Form GetCatalog()
        {
            if (cachedCatalog == null || cachedCatalog.IsDisposed)
                cachedCatalog = new Catalog.UrunMarketForm();
            return cachedCatalog;
        }

        internal void WarmCatalog()
        {
            if (IsDisposed || Disposing || cachedCatalog != null) return;
            try
            {
                var page = GetCatalog();
                page.TopLevel = false;
                page.FormBorderStyle = FormBorderStyle.None;
                page.Dock = DockStyle.Fill;
                _pageHost.Controls.Add(page);
                cachedCatalog.PrepareCatalog();
            }
            catch (Exception ex) { AppSupport.Log(ex); }
        }

        private void ClearPageHost()
        {
            if (_pageHost == null)
                return;

            _pageHost.SuspendLayout();
            if (_activeChildForm != null)
            {
                if (RetainPage(_activeChildForm))
                    _activeChildForm.Hide();
                else
                {
                    _pageHost.Controls.Remove(_activeChildForm);
                    _activeChildForm.Dispose();
                }
                _activeChildForm = null;
            }
            for (int i = _pageHost.Controls.Count - 1; i >= 0; i--)
                if (!RetainPage(_pageHost.Controls[i])) _pageHost.Controls.RemoveAt(i);
            _pageHost.AutoScrollMinSize = Size.Empty;
            _pageHost.ResumeLayout(true);
        }

        /// <summary>
        /// Bir WinForms formunu ana arayüzün içerik alanında, üst form olmadan gösterir.
        /// </summary>
        public void ShowChildForm(Form childForm)
        {
            if (childForm == null)
                throw new ArgumentNullException(nameof(childForm));
            if (childForm.IsDisposed)
                throw new ObjectDisposedException(nameof(childForm));
            if (childForm == this)
                throw new ArgumentException("Ana form kendi içerik alanına eklenemez.", nameof(childForm));
            if (childForm.Visible)
                throw new InvalidOperationException("Ana forma eklemeden önce alt formu gizleyin.");

            ClearPageHost();
            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            if (childForm is Catalog.UrunMarketForm)
                _pageHost.AutoScrollMinSize = new Size(0, 660);
            else if (childForm is Shopping.ShoppingListForm)
                _pageHost.AutoScrollMinSize = new Size(860, 690);
            childForm.Dock = DockStyle.Fill;
            childForm.Margin = Padding.Empty;
            if (childForm.Parent != _pageHost) _pageHost.Controls.Add(childForm);
            _activeChildForm = childForm;
            childForm.Show();
            if (childForm == cachedCatalog) cachedCatalog.ResumeCatalog();
            AppSupport.TabOrder(childForm);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ClearPageHost();
            cachedCatalog?.Dispose();
            cachedNearby?.Dispose();
            if (_brandLogoPictureBox != null)
                _brandLogoPictureBox.Image = null;
            foreach (var assetImage in _assetImages.Values)
            {
                if (!ReferenceEquals(assetImage, _brandLogoImage))
                    assetImage.Dispose();
            }
            _assetImages.Clear();
            if (_brandLogoImage != null)
            {
                _brandLogoImage.Dispose();
                _brandLogoImage = null;
            }
            base.OnFormClosed(e);
        }
    }

    internal sealed class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; }
        public Color BorderColor { get; set; }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRoundedRegion();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (BorderColor == Color.Transparent || Width < 2 || Height < 2)
                return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = CreateRoundedPath(bounds, CornerRadius))
            using (var pen = new Pen(BorderColor))
                e.Graphics.DrawPath(pen, path);
        }

        private void UpdateRoundedRegion()
        {
            if (Width < 1 || Height < 1)
                return;

            var previousRegion = Region;
            using (var path = CreateRoundedPath(new Rectangle(0, 0, Width, Height), CornerRadius))
                Region = new Region(path);
            if (previousRegion != null)
                previousRegion.Dispose();
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width < 1 || bounds.Height < 1)
                return path;

            var diameter = Math.Max(0, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            if (diameter < 2)
            {
                path.AddRectangle(bounds);
                return path;
            }

            var arc = new Rectangle(bounds.Left, bounds.Top, diameter, diameter);
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
