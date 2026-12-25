using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using ComBuy.Shopping;

namespace ComBuy.Catalog
{
    internal static class CatalogGraphics
    {
        public static readonly Color Navy = Color.FromArgb(0, 40, 105);
        public static readonly Color NavyDeep = Color.FromArgb(0, 27, 74);
        public static readonly Color Teal = Color.FromArgb(0, 106, 97);
        public static readonly Color TealHover = Color.FromArgb(0, 128, 117);
        public static readonly Color Mint = Color.FromArgb(112, 238, 207);
        public static readonly Color MintSoft = Color.FromArgb(219, 247, 236);
        public static readonly Color Pale = Color.FromArgb(235, 242, 251);
        public static readonly Color PaleHover = Color.FromArgb(219, 232, 248);
        public static readonly Color PageBg = Color.FromArgb(247, 249, 252);
        public static readonly Color Heading = Color.FromArgb(25, 28, 30);
        public static readonly Color Muted = Color.FromArgb(73, 90, 110);
        public static readonly Color Border = Color.FromArgb(217, 226, 238);
        public static readonly Color OrangeBadge = Color.FromArgb(234, 88, 12);
        public static readonly Color Danger = Color.FromArgb(185, 28, 28);
        public static readonly Color DangerSoft = Color.FromArgb(254, 226, 226);
        public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private static readonly Color[] CategoryAccents = new[]
        {
            Color.FromArgb(0, 106, 97),
            Color.FromArgb(0, 68, 148),
            Color.FromArgb(180, 83, 9),
            Color.FromArgb(124, 58, 237),
            Color.FromArgb(190, 24, 93),
            Color.FromArgb(15, 118, 110),
            Color.FromArgb(29, 78, 216),
            Color.FromArgb(185, 28, 28),
            Color.FromArgb(101, 163, 13),
            Color.FromArgb(194, 65, 12)
        };

        public static Color GetCategoryAccent(int categoryId)
        {
            int idx = Math.Abs(categoryId) % CategoryAccents.Length;
            return CategoryAccents[idx];
        }

        public static string FormatMoney(decimal amount)
        {
            return amount.ToString("N2", Tr) + " TL";
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return path;

            int d = Math.Max(2, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class CatalogPillButton : Button
    {
        private bool _hover;
        public bool IsSelected { get; set; }
        public bool HasFilterTag { get; set; }
        public Color SelectedBackColor { get; set; } = CatalogGraphics.Navy;
        public Color SelectedForeColor { get; set; } = Color.White;
        public Color UnselectedBackColor { get; set; } = CatalogGraphics.Pale;
        public Color UnselectedForeColor { get; set; } = CatalogGraphics.Navy;
        public int CornerRadius { get; set; } = 18;

        public CatalogPillButton(string text)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            Text = text;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimumSize = new Size(76, 36);
            Height = 36;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Padding = new Padding(15, 6, 15, 6);
            Margin = new Padding(0, 2, 8, 5);
            Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            base.OnPaintBackground(e);
            if (Width < 4 || Height < 4)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bg = IsSelected ? SelectedBackColor : UnselectedBackColor;
            if (_hover && Enabled)
                bg = IsSelected ? ControlPaint.Light(bg, 0.14f) : CatalogGraphics.PaleHover;
            var fg = !Enabled ? CatalogGraphics.Muted : (IsSelected ? SelectedForeColor : UnselectedForeColor);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = CatalogGraphics.RoundedRect(rect, CornerRadius))
            using (var brush = new SolidBrush(bg))
            {
                g.FillPath(brush, path);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class CatalogCategoryCard : UserControl
    {
        private static readonly Font TitleFont = new Font("Segoe UI", 16.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BrandsFont = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BadgeFont = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font PriceHintFont = new Font("Segoe UI", 12.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font CtaFont = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Pixel);

        private bool _hover;
        public CategoryCatalogSummary Summary { get; private set; }
        public Image SampleImage { get; private set; }

        public event EventHandler CategoryClicked;

        public CatalogCategoryCard()
        {
            Size = new Size(276, 214);
            Margin = new Padding(7);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
        }

        public void Bind(CategoryCatalogSummary summary, Image sampleImage)
        {
            Summary = summary;
            SampleImage = sampleImage;
            AccessibleName = summary?.Category?.CategoryName ?? "Kategori kartı";
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && Summary != null)
                CategoryClicked?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && Summary != null)
            {
                CategoryClicked?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? CatalogGraphics.PageBg);
            if (Width < 140 || Height < 150 || Summary?.Category == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var cat = Summary.Category;
            var accent = CatalogGraphics.GetCategoryAccent(cat.CategoryID);
            bool active = _hover || Focused;

            var cardBounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var cardPath = CatalogGraphics.RoundedRect(cardBounds, 16))
            using (var borderPen = new Pen(active ? accent : CatalogGraphics.Border, active ? 2.2f : 1.1f))
            {
                g.FillPath(Brushes.White, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // Top accent pill strip
            var topAccent = new Rectangle(16, 12, 46, 6);
            using (var stripPath = CatalogGraphics.RoundedRect(topAccent, 3))
            using (var stripBrush = new SolidBrush(accent))
            {
                g.FillPath(stripBrush, stripPath);
            }

            // Right product visual box
            int imgBoxSize = 86;
            var imgBox = new Rectangle(Width - imgBoxSize - 14, 16, imgBoxSize, imgBoxSize);
            using (var imgPath = CatalogGraphics.RoundedRect(imgBox, 14))
            using (var imgBrush = new SolidBrush(Color.FromArgb(245, 248, 252)))
            {
                g.FillPath(imgBrush, imgPath);
            }

            if (SampleImage != null)
            {
                double scale = Math.Min((imgBox.Width - 14.0) / SampleImage.Width, (imgBox.Height - 14.0) / SampleImage.Height);
                int w = Math.Max(1, (int)(SampleImage.Width * scale));
                int h = Math.Max(1, (int)(SampleImage.Height * scale));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(SampleImage, imgBox.Left + (imgBox.Width - w) / 2, imgBox.Top + (imgBox.Height - h) / 2, w, h);
            }
            else
            {
                string initial = string.IsNullOrWhiteSpace(cat.CategoryName) ? "K" : cat.CategoryName.Substring(0, 1).ToUpper(CatalogGraphics.Tr);
                using (var bigFont = new Font("Segoe UI", 26F, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    TextRenderer.DrawText(g, initial, bigFont, imgBox, accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            }

            int textW = Math.Max(70, imgBox.Left - 24);

            // Category Title
            TextRenderer.DrawText(
                g,
                cat.CategoryName,
                TitleFont,
                new Rectangle(16, 26, textW, 44),
                CatalogGraphics.Navy,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Brands preview
            string brandsLine = string.IsNullOrWhiteSpace(Summary.BrandsPreview)
                ? "Katalog ürünleri"
                : Summary.BrandsPreview;
            TextRenderer.DrawText(
                g,
                brandsLine,
                BrandsFont,
                new Rectangle(16, 72, textW, 20),
                CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Badges row (Product count + Discounts + Starting price)
            int badgeY = 112;
            string countText = Summary.ProductCount + " Ürün";
            int countW = Math.Max(66, TextRenderer.MeasureText(countText, BadgeFont).Width + 18);
            var countRect = new Rectangle(16, badgeY, countW, 26);
            using (var cPath = CatalogGraphics.RoundedRect(countRect, 13))
            using (var cBrush = new SolidBrush(CatalogGraphics.Pale))
            {
                g.FillPath(cBrush, cPath);
            }
            TextRenderer.DrawText(g, countText, BadgeFont, countRect, CatalogGraphics.Navy,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            int nextX = countRect.Right + 6;
            if (Summary.DiscountedCount > 0)
            {
                string discText = "% " + Summary.DiscountedCount + " İndirim";
                int discW = Math.Max(78, TextRenderer.MeasureText(discText, BadgeFont).Width + 16);
                var discRect = new Rectangle(nextX, badgeY, discW, 26);
                using (var dPath = CatalogGraphics.RoundedRect(discRect, 13))
                using (var dBrush = new SolidBrush(Color.FromArgb(255, 241, 228)))
                {
                    g.FillPath(dBrush, dPath);
                }
                TextRenderer.DrawText(g, discText, BadgeFont, discRect, CatalogGraphics.OrangeBadge,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }

            if (Summary.MinPrice.HasValue)
            {
                TextRenderer.DrawText(
                    g,
                    CatalogGraphics.FormatMoney(Summary.MinPrice.Value) + "'den başlayan fiyatlar",
                    PriceHintFont,
                    new Rectangle(16, 143, Width - 32, 20),
                    CatalogGraphics.Teal,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(
                    g,
                    "Bu kategorideki ürünleri keşfet",
                    BrandsFont,
                    new Rectangle(16, 143, Width - 32, 20),
                    CatalogGraphics.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Large Bottom CTA Button
            var ctaRect = new Rectangle(14, Height - 48, Width - 28, 38);
            using (var ctaPath = CatalogGraphics.RoundedRect(ctaRect, 11))
            using (var ctaBrush = new SolidBrush(active ? accent : CatalogGraphics.Pale))
            {
                g.FillPath(ctaBrush, ctaPath);
            }
            TextRenderer.DrawText(
                g,
                "Kategoriyi İncele   →",
                CtaFont,
                ctaRect,
                active ? Color.White : CatalogGraphics.Navy,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class CatalogProductCard : UserControl
    {
        private enum HitZone
        {
            None,
            CardBody,
            QuickAdd,
            StepperMinus,
            StepperPlus,
            ChooseList
        }

        private static readonly Font BadgeFont = new Font("Segoe UI", 11.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BrandFont = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font TitleFont = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font PriceFont = new Font("Segoe UI", 19.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font UnitPriceFont = new Font("Segoe UI", 11.5F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font MarketFont = new Font("Segoe UI", 11.5F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ButtonFont = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font StepperSymbolFont = new Font("Segoe UI", 17F, FontStyle.Bold, GraphicsUnit.Pixel);

        private HitZone _hoverZone = HitZone.None;

        public CatalogProductView Item { get; private set; }
        public Image ProductImage { get; private set; }
        public int? SelectedMarketId { get; private set; }
        public int ListQuantity { get; private set; }

        public event EventHandler QuickAddClicked;
        public event EventHandler IncrementClicked;
        public event EventHandler DecrementClicked;
        public event EventHandler ChooseListClicked;
        public event EventHandler DetailsClicked;

        public CatalogProductCard()
        {
            Size = new Size(236, 330);
            Margin = new Padding(6);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
        }

        public void Bind(CatalogProductView item, Image thumbnail, int? selectedMarketId, int listQuantity)
        {
            Item = item;
            ProductImage = thumbnail;
            SelectedMarketId = selectedMarketId;
            ListQuantity = Math.Max(0, listQuantity);
            AccessibleName = item?.Product?.ProductName ?? "Ürün kartı";
            Invalidate();
        }

        public void SetListQuantity(int quantity)
        {
            var normalized = Math.Max(0, quantity);
            if (ListQuantity == normalized)
                return;
            ListQuantity = normalized;
            Invalidate();
        }

        private void GetActionRectangles(
            out Rectangle primaryRect,
            out Rectangle minusRect,
            out Rectangle plusRect,
            out Rectangle chooseListRect)
        {
            int pad = 10;
            int btnHeight = 40;
            int y = Height - btnHeight - 10;
            int totalWidth = Math.Max(80, Width - pad * 2);
            int gap = 7;
            int chooseWidth = Math.Max(76, Math.Min(92, (int)(totalWidth * 0.36)));
            int primaryWidth = Math.Max(78, totalWidth - chooseWidth - gap);

            primaryRect = new Rectangle(pad, y, primaryWidth, btnHeight);
            chooseListRect = new Rectangle(pad + primaryWidth + gap, y, chooseWidth, btnHeight);

            int stepBtnWidth = Math.Min(38, primaryWidth / 3);
            minusRect = new Rectangle(primaryRect.Left, primaryRect.Top, stepBtnWidth, btnHeight);
            plusRect = new Rectangle(primaryRect.Right - stepBtnWidth, primaryRect.Top, stepBtnWidth, btnHeight);
        }

        private HitZone HitTest(Point pt)
        {
            if (!ClientRectangle.Contains(pt) || Item == null)
                return HitZone.None;

            GetActionRectangles(out var primaryRect, out var minusRect, out var plusRect, out var chooseListRect);

            if (chooseListRect.Contains(pt))
                return HitZone.ChooseList;

            if (primaryRect.Contains(pt))
            {
                if (ListQuantity > 0 && !Item.IsApiOnly)
                {
                    if (minusRect.Contains(pt))
                        return HitZone.StepperMinus;
                    if (plusRect.Contains(pt))
                        return HitZone.StepperPlus;
                    return HitZone.StepperPlus;
                }
                return HitZone.QuickAdd;
            }

            return HitZone.CardBody;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var zone = HitTest(e.Location);
            if (zone != _hoverZone)
            {
                _hoverZone = zone;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverZone != HitZone.None)
            {
                _hoverZone = HitZone.None;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || Item == null)
                return;

            var zone = HitTest(e.Location);
            switch (zone)
            {
                case HitZone.QuickAdd:
                    QuickAddClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case HitZone.StepperMinus:
                    DecrementClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case HitZone.StepperPlus:
                    IncrementClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case HitZone.ChooseList:
                    ChooseListClicked?.Invoke(this, EventArgs.Empty);
                    break;
                default:
                    DetailsClicked?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Item == null)
                return;
            if (e.KeyCode == Keys.Enter)
            {
                QuickAddClicked?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space)
            {
                DetailsClicked?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? CatalogGraphics.PageBg);
            if (Width < 90 || Height < 160 || Item?.Product == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var p = Item.Product;
            bool cardHovered = _hoverZone != HitZone.None || Focused;
            bool inList = ListQuantity > 0;

            var cardBounds = new Rectangle(1, 1, Width - 3, Height - 3);
            var borderColor = cardHovered
                ? CatalogGraphics.Teal
                : (inList ? Color.FromArgb(110, 200, 182) : CatalogGraphics.Border);
            float borderWidth = (cardHovered || inList) ? 1.9f : 1f;

            using (var cardPath = CatalogGraphics.RoundedRect(cardBounds, 14))
            using (var borderPen = new Pen(borderColor, borderWidth))
            {
                g.FillPath(Brushes.White, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // Image container area
            var imgBox = new Rectangle(10, 10, Width - 20, 112);
            using (var imgBgPath = CatalogGraphics.RoundedRect(imgBox, 10))
            using (var imgBgBrush = new SolidBrush(Color.FromArgb(248, 250, 253)))
            {
                g.FillPath(imgBgBrush, imgBgPath);
            }

            if (ProductImage != null)
            {
                double scale = Math.Min((imgBox.Width - 24.0) / ProductImage.Width, (imgBox.Height - 14.0) / ProductImage.Height);
                int w = Math.Max(1, (int)(ProductImage.Width * scale));
                int h = Math.Max(1, (int)(ProductImage.Height * scale));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(ProductImage, imgBox.Left + (imgBox.Width - w) / 2, imgBox.Top + (imgBox.Height - h) / 2, w, h);
            }
            else
            {
                var catLabel = string.IsNullOrWhiteSpace(p.CategoryName) ? "Katalog Ürünü" : p.CategoryName;
                TextRenderer.DrawText(
                    g,
                    catLabel,
                    TitleFont,
                    imgBox,
                    CatalogGraphics.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Top-left discount badge
            if (Item.HasDiscount(SelectedMarketId))
            {
                var badgeRect = new Rectangle(14, 14, 74, 23);
                using (var badgePath = CatalogGraphics.RoundedRect(badgeRect, 11))
                using (var brush = new SolidBrush(CatalogGraphics.OrangeBadge))
                {
                    g.FillPath(brush, badgePath);
                }
                TextRenderer.DrawText(
                    g,
                    "% İndirim",
                    BadgeFont,
                    badgeRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Top-right "Listede" badge
            if (inList)
            {
                var listText = "✓ Listede: " + ListQuantity;
                int bw = Math.Min(98, TextRenderer.MeasureText(listText, BadgeFont).Width + 14);
                var bRect = new Rectangle(Width - 14 - bw, 14, bw, 23);
                using (var bPath = CatalogGraphics.RoundedRect(bRect, 11))
                using (var brush = new SolidBrush(CatalogGraphics.MintSoft))
                {
                    g.FillPath(brush, bPath);
                }
                TextRenderer.DrawText(
                    g,
                    listText,
                    BadgeFont,
                    bRect,
                    CatalogGraphics.Teal,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Brand / Category + Amount meta row
            string leftMeta = !string.IsNullOrWhiteSpace(p.Brand)
                ? p.Brand
                : (!string.IsNullOrWhiteSpace(p.CategoryName) ? p.CategoryName : "ComBuy");
            string metaLine = leftMeta + "  •  " + Item.FormattedAmount;
            TextRenderer.DrawText(
                g,
                metaLine,
                BrandFont,
                new Rectangle(12, 128, Width - 24, 18),
                CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Product title (2 lines)
            TextRenderer.DrawText(
                g,
                p.ProductName,
                TitleFont,
                new Rectangle(12, 148, Width - 24, 40),
                CatalogGraphics.Navy,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Price & Market block
            var activeOffer = Item.GetActiveOffer(SelectedMarketId);
            var cheapestOffer = Item.CheapestOffer;
            if (activeOffer != null)
            {
                string priceText = CatalogGraphics.FormatMoney(activeOffer.Price);
                var priceSize = TextRenderer.MeasureText(g, priceText, PriceFont, new Size(Width - 24, 28), TextFormatFlags.NoPadding);
                TextRenderer.DrawText(
                    g,
                    priceText,
                    PriceFont,
                    new Rectangle(12, 194, Width - 24, 28),
                    CatalogGraphics.Teal,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                var unitPrice = Item.GetDisplayUnitPrice(SelectedMarketId);
                if (unitPrice.HasValue && !string.IsNullOrWhiteSpace(p.Unit))
                {
                    string unitText = unitPrice.Value.ToString("N2", CatalogGraphics.Tr) + " TL/" + p.Unit;
                    int unitX = Math.Min(Width - 80, 18 + priceSize.Width);
                    if (Width - unitX >= 68)
                    {
                        TextRenderer.DrawText(
                            g,
                            unitText,
                            UnitPriceFont,
                            new Rectangle(unitX, 198, Width - unitX - 10, 24),
                            CatalogGraphics.Muted,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }
                }

                string marketSubtitle;
                Color subtitleColor = CatalogGraphics.Muted;
                if (SelectedMarketId.HasValue && SelectedMarketId.Value > 0)
                {
                    if (cheapestOffer != null && cheapestOffer.Price < activeOffer.Price)
                    {
                        marketSubtitle = activeOffer.MarketName + " • En ucuz: " + CatalogGraphics.FormatMoney(cheapestOffer.Price) + " (" + cheapestOffer.MarketName + ")";
                    }
                    else
                    {
                        marketSubtitle = activeOffer.MarketName + " • En uygun fiyat";
                        subtitleColor = CatalogGraphics.Teal;
                    }
                }
                else
                {
                    marketSubtitle = "En ucuz: " + activeOffer.MarketName
                        + (Item.Offers.Count > 1 ? "  •  " + Item.Offers.Count + " market" : "");
                }

                TextRenderer.DrawText(
                    g,
                    marketSubtitle,
                    MarketFont,
                    new Rectangle(12, 224, Width - 24, 20),
                    subtitleColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(
                    g,
                    Item.IsApiOnly ? "Open Food Facts" : "Fiyat kaydı yok",
                    TitleFont,
                    new Rectangle(12, 196, Width - 24, 26),
                    CatalogGraphics.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(
                    g,
                    !string.IsNullOrWhiteSpace(p.CategoryName) ? p.CategoryName : "Kataloğa eklenebilir",
                    MarketFont,
                    new Rectangle(12, 224, Width - 24, 20),
                    CatalogGraphics.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Category line above buttons
            if (!string.IsNullOrWhiteSpace(p.CategoryName))
            {
                TextRenderer.DrawText(
                    g,
                    p.CategoryName + (!string.IsNullOrWhiteSpace(p.Barcode) ? "  •  #" + p.Barcode : ""),
                    UnitPriceFont,
                    new Rectangle(12, 248, Width - 24, 18),
                    Color.FromArgb(120, 134, 152),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Large Bottom Action Buttons: Primary ("+ Listeye Ekle" or "- N +") + Secondary ("Liste Seç")
            GetActionRectangles(out var primaryRect, out var minusRect, out var plusRect, out var chooseListRect);

            if (Item.IsApiOnly)
            {
                bool hov = _hoverZone == HitZone.QuickAdd;
                using (var path = CatalogGraphics.RoundedRect(primaryRect, 10))
                using (var brush = new SolidBrush(hov ? CatalogGraphics.Navy : CatalogGraphics.Pale))
                {
                    g.FillPath(brush, path);
                }
                TextRenderer.DrawText(
                    g,
                    "Kataloğa Kaydet",
                    ButtonFont,
                    primaryRect,
                    hov ? Color.White : CatalogGraphics.Navy,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else if (!inList)
            {
                bool hov = _hoverZone == HitZone.QuickAdd;
                using (var path = CatalogGraphics.RoundedRect(primaryRect, 10))
                using (var brush = new SolidBrush(hov ? CatalogGraphics.TealHover : CatalogGraphics.Teal))
                {
                    g.FillPath(brush, path);
                }
                TextRenderer.DrawText(
                    g,
                    "+ Listeye Ekle",
                    ButtonFont,
                    primaryRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                // Quantity stepper for active shopping list: [ - ]  N  [ + ]
                using (var path = CatalogGraphics.RoundedRect(primaryRect, 10))
                using (var bgBrush = new SolidBrush(CatalogGraphics.MintSoft))
                using (var pen = new Pen(CatalogGraphics.Teal, 1.6f))
                {
                    g.FillPath(bgBrush, path);
                    g.DrawPath(pen, path);
                }

                if (_hoverZone == HitZone.StepperMinus)
                {
                    using (var mPath = CatalogGraphics.RoundedRect(minusRect, 9))
                    using (var mBrush = new SolidBrush(CatalogGraphics.Teal))
                        g.FillPath(mBrush, mPath);
                }
                if (_hoverZone == HitZone.StepperPlus)
                {
                    using (var pPath = CatalogGraphics.RoundedRect(plusRect, 9))
                    using (var pBrush = new SolidBrush(CatalogGraphics.Teal))
                        g.FillPath(pBrush, pPath);
                }

                TextRenderer.DrawText(
                    g,
                    "−",
                    StepperSymbolFont,
                    minusRect,
                    _hoverZone == HitZone.StepperMinus ? Color.White : CatalogGraphics.Teal,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                TextRenderer.DrawText(
                    g,
                    "+",
                    StepperSymbolFont,
                    plusRect,
                    _hoverZone == HitZone.StepperPlus ? Color.White : CatalogGraphics.Teal,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                var qtyRect = new Rectangle(minusRect.Right, primaryRect.Top, Math.Max(10, plusRect.Left - minusRect.Right), primaryRect.Height);
                TextRenderer.DrawText(
                    g,
                    ListQuantity.ToString(CatalogGraphics.Tr),
                    ButtonFont,
                    qtyRect,
                    CatalogGraphics.Navy,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }

            // Secondary Button: "Liste Seç"
            bool chooseHover = _hoverZone == HitZone.ChooseList && !Item.IsApiOnly;
            using (var cPath = CatalogGraphics.RoundedRect(chooseListRect, 10))
            using (var cBrush = new SolidBrush(chooseHover ? CatalogGraphics.Navy : CatalogGraphics.Pale))
            {
                g.FillPath(cBrush, cPath);
            }
            TextRenderer.DrawText(
                g,
                "Liste Seç",
                ButtonFont,
                chooseListRect,
                Item.IsApiOnly ? CatalogGraphics.Muted : (chooseHover ? Color.White : CatalogGraphics.Navy),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class CatalogMarketCard : UserControl
    {
        private enum MarketHit
        {
            None,
            Body,
            ViewProducts,
            ViewDiscounts
        }

        private static readonly Font AvatarFont = new Font("Segoe UI", 20F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font NameFont = new Font("Segoe UI", 17F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font CityFont = new Font("Segoe UI", 12.5F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font StatValueFont = new Font("Segoe UI", 16F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font StatLabelFont = new Font("Segoe UI", 11.5F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BtnFont = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Pixel);

        private MarketHit _hover = MarketHit.None;
        public MarketCatalogSummary Summary { get; private set; }

        public event EventHandler BrowseMarketClicked;
        public event EventHandler BrowseDiscountsClicked;

        public CatalogMarketCard()
        {
            Size = new Size(300, 224);
            Margin = new Padding(7);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        public void Bind(MarketCatalogSummary summary)
        {
            Summary = summary;
            AccessibleName = summary?.Market?.MarketName ?? "Market kartı";
            Invalidate();
        }

        private void GetButtons(out Rectangle productsBtn, out Rectangle discountsBtn)
        {
            int pad = 14;
            int btnH = 40;
            int y = Height - btnH - 12;
            int totalW = Math.Max(100, Width - pad * 2);
            int gap = 8;
            int discW = Math.Max(104, (int)(totalW * 0.39));
            int prodW = Math.Max(104, totalW - discW - gap);
            productsBtn = new Rectangle(pad, y, prodW, btnH);
            discountsBtn = new Rectangle(pad + prodW + gap, y, discW, btnH);
        }

        private MarketHit HitTest(Point pt)
        {
            if (!ClientRectangle.Contains(pt) || Summary == null)
                return MarketHit.None;
            GetButtons(out var prodBtn, out var discBtn);
            if (discBtn.Contains(pt))
                return MarketHit.ViewDiscounts;
            if (prodBtn.Contains(pt))
                return MarketHit.ViewProducts;
            return MarketHit.Body;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var h = HitTest(e.Location);
            if (h != _hover)
            {
                _hover = h;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != MarketHit.None)
            {
                _hover = MarketHit.None;
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && Summary != null)
            {
                e.SuppressKeyPress = true;
                BrowseMarketClicked?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || Summary == null)
                return;
            var h = HitTest(e.Location);
            if (h == MarketHit.ViewDiscounts)
                BrowseDiscountsClicked?.Invoke(this, EventArgs.Empty);
            else
                BrowseMarketClicked?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? CatalogGraphics.PageBg);
            if (Width < 120 || Height < 150 || Summary?.Market == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var m = Summary.Market;
            bool active = _hover != MarketHit.None;

            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = CatalogGraphics.RoundedRect(bounds, 15))
            using (var pen = new Pen(active ? CatalogGraphics.Teal : CatalogGraphics.Border, active ? 2f : 1f))
            {
                g.FillPath(Brushes.White, path);
                g.DrawPath(pen, path);
            }

            // Avatar tile
            var avatarRect = new Rectangle(14, 14, 52, 52);
            using (var avPath = CatalogGraphics.RoundedRect(avatarRect, 14))
            using (var avBrush = new LinearGradientBrush(avatarRect, CatalogGraphics.Navy, CatalogGraphics.Teal, 45f))
            {
                g.FillPath(avBrush, avPath);
            }
            string initial = string.IsNullOrWhiteSpace(m.MarketName)
                ? "M"
                : m.MarketName.Trim().Substring(0, 1).ToUpper(CatalogGraphics.Tr);
            TextRenderer.DrawText(
                g,
                initial,
                AvatarFont,
                avatarRect,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            // Name & City
            TextRenderer.DrawText(
                g,
                m.MarketName,
                NameFont,
                new Rectangle(76, 15, Width - 90, 26),
                CatalogGraphics.Navy,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            string cityText = string.IsNullOrWhiteSpace(m.City) ? "Şehir belirtilmedi" : ("📍 " + m.City);
            TextRenderer.DrawText(
                g,
                cityText,
                CityFont,
                new Rectangle(76, 42, Width - 90, 20),
                CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // 3 Metric boxes
            int statY = 80;
            int statH = 74;
            int pad = 14;
            int gap = 7;
            int colW = (Width - pad * 2 - gap * 2) / 3;

            DrawStatTile(g, new Rectangle(pad, statY, colW, statH),
                Summary.ProductCount.ToString(CatalogGraphics.Tr), "Kayıtlı Ürün", CatalogGraphics.Pale, CatalogGraphics.Navy);
            DrawStatTile(g, new Rectangle(pad + colW + gap, statY, colW, statH),
                Summary.DiscountedCount.ToString(CatalogGraphics.Tr), "İndirimli", Color.FromArgb(255, 243, 232), CatalogGraphics.OrangeBadge);
            DrawStatTile(g, new Rectangle(pad + (colW + gap) * 2, statY, colW, statH),
                Summary.CheapestWinCount.ToString(CatalogGraphics.Tr), "En Ucuz", CatalogGraphics.MintSoft, CatalogGraphics.Teal);

            GetButtons(out var prodBtn, out var discBtn);

            bool prodHover = _hover == MarketHit.ViewProducts || _hover == MarketHit.Body;
            using (var pPath = CatalogGraphics.RoundedRect(prodBtn, 10))
            using (var pBrush = new SolidBrush(prodHover ? CatalogGraphics.TealHover : CatalogGraphics.Teal))
            {
                g.FillPath(pBrush, pPath);
            }
            TextRenderer.DrawText(
                g,
                "Market Ürünleri  →",
                BtnFont,
                prodBtn,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            bool discHover = _hover == MarketHit.ViewDiscounts;
            using (var dPath = CatalogGraphics.RoundedRect(discBtn, 10))
            using (var dBrush = new SolidBrush(discHover ? CatalogGraphics.Navy : CatalogGraphics.Pale))
            {
                g.FillPath(dBrush, dPath);
            }
            TextRenderer.DrawText(
                g,
                "% İndirimler",
                BtnFont,
                discBtn,
                discHover ? Color.White : CatalogGraphics.Navy,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        private static void DrawStatTile(Graphics g, Rectangle rect, string value, string label, Color bg, Color accent)
        {
            if (rect.Width < 30)
                return;
            using (var path = CatalogGraphics.RoundedRect(rect, 10))
            using (var brush = new SolidBrush(bg))
            {
                g.FillPath(brush, path);
            }
            TextRenderer.DrawText(
                g,
                value,
                StatValueFont,
                new Rectangle(rect.Left, rect.Top + 10, rect.Width, 26),
                accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(
                g,
                label,
                StatLabelFont,
                new Rectangle(rect.Left + 2, rect.Top + 40, rect.Width - 4, 24),
                CatalogGraphics.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class AddedListItemCard : UserControl
    {
        private enum ItemHit
        {
            None,
            TogglePurchased,
            Minus,
            Plus,
            Remove
        }

        private static readonly Font TitleFont = new Font("Segoe UI", 14F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font TitleStrikeFont = new Font("Segoe UI", 14F, FontStyle.Bold | FontStyle.Strikeout, GraphicsUnit.Pixel);
        private static readonly Font MetaFont = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font PriceFont = new Font("Segoe UI", 14.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BtnFont = new Font("Segoe UI", 13F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font StepFont = new Font("Segoe UI", 17F, FontStyle.Bold, GraphicsUnit.Pixel);

        private ItemHit _hover = ItemHit.None;

        public ShoppingListItemModel ListItem { get; private set; }
        public CatalogProductView ProductInfo { get; private set; }
        public Image Thumbnail { get; private set; }

        public event EventHandler TogglePurchasedClicked;
        public event EventHandler IncrementClicked;
        public event EventHandler DecrementClicked;
        public event EventHandler RemoveClicked;

        public AddedListItemCard()
        {
            Size = new Size(560, 88);
            Margin = new Padding(4, 4, 4, 6);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        public void Bind(ShoppingListItemModel item, CatalogProductView productInfo, Image thumbnail)
        {
            ListItem = item;
            ProductInfo = productInfo;
            Thumbnail = thumbnail;
            AccessibleName = item?.ProductName ?? "Liste ürünü";
            Invalidate();
        }

        private void GetRects(
            out Rectangle checkRect,
            out Rectangle minusRect,
            out Rectangle qtyBoxRect,
            out Rectangle plusRect,
            out Rectangle removeRect)
        {
            int centerY = Height / 2;
            checkRect = new Rectangle(12, centerY - 17, 34, 34);
            removeRect = new Rectangle(Width - 88, centerY - 18, 76, 36);
            plusRect = new Rectangle(removeRect.Left - 46, centerY - 18, 36, 36);
            qtyBoxRect = new Rectangle(plusRect.Left - 52, centerY - 18, 52, 36);
            minusRect = new Rectangle(qtyBoxRect.Left - 36, centerY - 18, 36, 36);
        }

        private ItemHit HitTest(Point pt)
        {
            if (!ClientRectangle.Contains(pt) || ListItem == null)
                return ItemHit.None;
            GetRects(out var checkRect, out var minusRect, out _, out var plusRect, out var removeRect);
            if (checkRect.Contains(pt)) return ItemHit.TogglePurchased;
            if (minusRect.Contains(pt)) return ItemHit.Minus;
            if (plusRect.Contains(pt)) return ItemHit.Plus;
            if (removeRect.Contains(pt)) return ItemHit.Remove;
            return ItemHit.None;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var h = HitTest(e.Location);
            if (h != _hover)
            {
                _hover = h;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != ItemHit.None)
            {
                _hover = ItemHit.None;
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && ListItem != null)
            {
                e.SuppressKeyPress = true;
                TogglePurchasedClicked?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || ListItem == null)
                return;

            switch (HitTest(e.Location))
            {
                case ItemHit.TogglePurchased:
                    TogglePurchasedClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case ItemHit.Minus:
                    DecrementClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case ItemHit.Plus:
                    IncrementClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case ItemHit.Remove:
                    RemoveClicked?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? CatalogGraphics.PageBg);
            if (Width < 260 || Height < 64 || ListItem == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool purchased = ListItem.IsPurchased;

            var cardBounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = CatalogGraphics.RoundedRect(cardBounds, 12))
            using (var fill = new SolidBrush(purchased ? Color.FromArgb(245, 250, 248) : Color.White))
            using (var pen = new Pen(purchased ? Color.FromArgb(168, 218, 204) : CatalogGraphics.Border, 1.1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            GetRects(out var checkRect, out var minusRect, out var qtyBoxRect, out var plusRect, out var removeRect);

            // Purchased toggle circle/rounded box
            using (var chkPath = CatalogGraphics.RoundedRect(checkRect, 10))
            using (var chkBrush = new SolidBrush(purchased
                ? CatalogGraphics.Teal
                : (_hover == ItemHit.TogglePurchased ? CatalogGraphics.PaleHover : CatalogGraphics.Pale)))
            {
                g.FillPath(chkBrush, chkPath);
            }
            TextRenderer.DrawText(
                g,
                purchased ? "✓" : "○",
                BtnFont,
                checkRect,
                purchased ? Color.White : CatalogGraphics.Navy,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            // Thumbnail box
            var imgBox = new Rectangle(checkRect.Right + 10, 10, 66, Height - 20);
            using (var imgPath = CatalogGraphics.RoundedRect(imgBox, 10))
            using (var imgBrush = new SolidBrush(Color.FromArgb(248, 250, 253)))
            {
                g.FillPath(imgBrush, imgPath);
            }
            if (Thumbnail != null)
            {
                double scale = Math.Min((imgBox.Width - 10.0) / Thumbnail.Width, (imgBox.Height - 10.0) / Thumbnail.Height);
                int w = Math.Max(1, (int)(Thumbnail.Width * scale));
                int h = Math.Max(1, (int)(Thumbnail.Height * scale));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Thumbnail, imgBox.Left + (imgBox.Width - w) / 2, imgBox.Top + (imgBox.Height - h) / 2, w, h);
            }

            int textX = imgBox.Right + 12;
            int textW = Math.Max(60, minusRect.Left - textX - 14);

            // Title
            TextRenderer.DrawText(
                g,
                ListItem.ProductName,
                purchased ? TitleStrikeFont : TitleFont,
                new Rectangle(textX, 11, textW, 24),
                purchased ? CatalogGraphics.Muted : CatalogGraphics.Navy,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Meta line (Brand + Category + Package)
            string catName = ProductInfo?.Product?.CategoryName;
            string amountText = ProductInfo != null
                ? ProductInfo.FormattedAmount
                : (ListItem.PackageSize.ToString("0.###", CatalogGraphics.Tr) + " " + ListItem.Unit);
            string meta = (!string.IsNullOrWhiteSpace(ListItem.Brand) ? ListItem.Brand + "  •  " : "")
                          + (!string.IsNullOrWhiteSpace(catName) ? catName + "  •  " : "")
                          + amountText;
            TextRenderer.DrawText(
                g,
                meta,
                MetaFont,
                new Rectangle(textX, 35, textW, 18),
                CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Price line
            var best = ProductInfo?.CheapestOffer;
            string priceLine = best != null
                ? string.Format("En uygun: {0} ({1})   •   Satır toplamı: {2}",
                    CatalogGraphics.FormatMoney(best.Price),
                    best.MarketName,
                    CatalogGraphics.FormatMoney(best.Price * ListItem.Quantity))
                : "Kayıtlı market fiyatı bulunmuyor";
            TextRenderer.DrawText(
                g,
                priceLine,
                PriceFont,
                new Rectangle(textX, 55, textW, 22),
                best != null ? CatalogGraphics.Teal : CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Stepper [ - ]  Qty  [ + ]
            var stepperOuter = new Rectangle(minusRect.Left, minusRect.Top, plusRect.Right - minusRect.Left, minusRect.Height);
            using (var stPath = CatalogGraphics.RoundedRect(stepperOuter, 10))
            using (var stBg = new SolidBrush(CatalogGraphics.MintSoft))
            using (var stPen = new Pen(CatalogGraphics.Teal, 1.4f))
            {
                g.FillPath(stBg, stPath);
                g.DrawPath(stPen, stPath);
            }

            if (_hover == ItemHit.Minus)
            {
                using (var mPath = CatalogGraphics.RoundedRect(minusRect, 9))
                using (var mBrush = new SolidBrush(CatalogGraphics.Teal))
                    g.FillPath(mBrush, mPath);
            }
            if (_hover == ItemHit.Plus)
            {
                using (var pPath = CatalogGraphics.RoundedRect(plusRect, 9))
                using (var pBrush = new SolidBrush(CatalogGraphics.Teal))
                    g.FillPath(pBrush, pPath);
            }

            TextRenderer.DrawText(g, "−", StepFont, minusRect,
                _hover == ItemHit.Minus ? Color.White : CatalogGraphics.Teal,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, ListItem.Quantity.ToString(CatalogGraphics.Tr), BtnFont, qtyBoxRect,
                CatalogGraphics.Navy,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, "+", StepFont, plusRect,
                _hover == ItemHit.Plus ? Color.White : CatalogGraphics.Teal,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            // Remove button
            bool remHover = _hover == ItemHit.Remove;
            using (var rPath = CatalogGraphics.RoundedRect(removeRect, 10))
            using (var rBrush = new SolidBrush(remHover ? CatalogGraphics.Danger : CatalogGraphics.DangerSoft))
            {
                g.FillPath(rBrush, rPath);
            }
            TextRenderer.DrawText(g, "Çıkar", BtnFont, removeRect,
                remHover ? Color.White : CatalogGraphics.Danger,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}
