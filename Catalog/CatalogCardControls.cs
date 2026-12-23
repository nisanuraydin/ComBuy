using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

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
        public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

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
        public Color SelectedBackColor { get; set; } = CatalogGraphics.Navy;
        public Color SelectedForeColor { get; set; } = Color.White;
        public Color UnselectedBackColor { get; set; } = CatalogGraphics.Pale;
        public Color UnselectedForeColor { get; set; } = CatalogGraphics.Navy;
        public int CornerRadius { get; set; } = 15;

        public CatalogPillButton(string text)
        {
            Text = text;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimumSize = new Size(56, 31);
            Height = 31;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Padding = new Padding(11, 4, 11, 4);
            Margin = new Padding(0, 2, 6, 4);
            Font = new Font("Segoe UI", 9F, FontStyle.Bold);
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
            g.Clear(Parent?.BackColor ?? Color.White);
            if (Width < 4 || Height < 4)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bg = IsSelected ? SelectedBackColor : UnselectedBackColor;
            if (_hover && Enabled)
                bg = IsSelected ? ControlPaint.Light(bg, 0.12f) : CatalogGraphics.PaleHover;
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

    internal sealed class CatalogProductCard : Control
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

        private static readonly Font BadgeFont = new Font("Segoe UI", 11F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font BrandFont = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font TitleFont = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font PriceFont = new Font("Segoe UI", 19F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font UnitPriceFont = new Font("Segoe UI", 11.5F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font MarketFont = new Font("Segoe UI", 11.5F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font ButtonFont = new Font("Segoe UI", 12.5F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font StepperSymbolFont = new Font("Segoe UI", 16F, FontStyle.Bold, GraphicsUnit.Pixel);

        private HitZone _hoverZone = HitZone.None;

        public CatalogProductView Item { get; private set; }
        public Image ProductImage { get; private set; }
        public int? SelectedMarketId { get; private set; }
        public int BasketQuantity { get; private set; }

        public event EventHandler QuickAddClicked;
        public event EventHandler IncrementClicked;
        public event EventHandler DecrementClicked;
        public event EventHandler ChooseListClicked;
        public event EventHandler DetailsClicked;

        public CatalogProductCard()
        {
            Size = new Size(228, 316);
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

        public void Bind(CatalogProductView item, Image thumbnail, int? selectedMarketId, int basketQuantity)
        {
            Item = item;
            ProductImage = thumbnail;
            SelectedMarketId = selectedMarketId;
            BasketQuantity = Math.Max(0, basketQuantity);
            AccessibleName = item?.Product?.ProductName ?? "Ürün kartı";
            Invalidate();
        }

        public void SetBasketQuantity(int quantity)
        {
            var normalized = Math.Max(0, quantity);
            if (BasketQuantity == normalized)
                return;
            BasketQuantity = normalized;
            Invalidate();
        }

        private void GetActionRectangles(
            out Rectangle primaryRect,
            out Rectangle minusRect,
            out Rectangle plusRect,
            out Rectangle chooseListRect)
        {
            int pad = 10;
            int btnHeight = 34;
            int y = Height - btnHeight - 10;
            int totalWidth = Math.Max(60, Width - pad * 2);
            int gap = 6;
            int chooseWidth = Math.Max(68, Math.Min(84, (int)(totalWidth * 0.36)));
            int primaryWidth = Math.Max(70, totalWidth - chooseWidth - gap);

            primaryRect = new Rectangle(pad, y, primaryWidth, btnHeight);
            chooseListRect = new Rectangle(pad + primaryWidth + gap, y, chooseWidth, btnHeight);

            int stepBtnWidth = Math.Min(34, primaryWidth / 3);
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
                if (BasketQuantity > 0 && !Item.IsApiOnly)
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
            bool inBasket = BasketQuantity > 0;

            var cardBounds = new Rectangle(1, 1, Width - 3, Height - 3);
            var borderColor = cardHovered
                ? CatalogGraphics.Teal
                : (inBasket ? Color.FromArgb(110, 200, 182) : CatalogGraphics.Border);
            float borderWidth = (cardHovered || inBasket) ? 1.8f : 1f;

            using (var cardPath = CatalogGraphics.RoundedRect(cardBounds, 14))
            using (var borderPen = new Pen(borderColor, borderWidth))
            {
                g.FillPath(Brushes.White, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // Image container area
            var imgBox = new Rectangle(10, 10, Width - 20, 108);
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
                var badgeRect = new Rectangle(14, 14, 72, 22);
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

            // Top-right "In Basket" badge
            if (inBasket)
            {
                var basketText = "✓ " + BasketQuantity + " adet";
                int bw = Math.Min(82, TextRenderer.MeasureText(basketText, BadgeFont).Width + 14);
                var bRect = new Rectangle(Width - 14 - bw, 14, bw, 22);
                using (var bPath = CatalogGraphics.RoundedRect(bRect, 11))
                using (var brush = new SolidBrush(CatalogGraphics.MintSoft))
                {
                    g.FillPath(brush, bPath);
                }
                TextRenderer.DrawText(
                    g,
                    basketText,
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
                new Rectangle(12, 124, Width - 24, 18),
                CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Product title (2 lines)
            TextRenderer.DrawText(
                g,
                p.ProductName,
                TitleFont,
                new Rectangle(12, 143, Width - 24, 40),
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
                    new Rectangle(12, 188, Width - 24, 28),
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
                            new Rectangle(unitX, 192, Width - unitX - 10, 24),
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
                    new Rectangle(12, 218, Width - 24, 20),
                    subtitleColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(
                    g,
                    Item.IsApiOnly ? "Open Food Facts" : "Fiyat kaydı yok",
                    TitleFont,
                    new Rectangle(12, 190, Width - 24, 26),
                    CatalogGraphics.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(
                    g,
                    !string.IsNullOrWhiteSpace(p.CategoryName) ? p.CategoryName : "Kataloğa eklenebilir",
                    MarketFont,
                    new Rectangle(12, 218, Width - 24, 20),
                    CatalogGraphics.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Category chip above buttons
            if (!string.IsNullOrWhiteSpace(p.CategoryName))
            {
                TextRenderer.DrawText(
                    g,
                    p.CategoryName + (!string.IsNullOrWhiteSpace(p.Barcode) ? "  •  #" + p.Barcode : ""),
                    UnitPriceFont,
                    new Rectangle(12, 241, Width - 24, 18),
                    Color.FromArgb(120, 134, 152),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Bottom Action Buttons: Primary ("+ Sepete Ekle" or "- N +") + Secondary ("Liste Seç")
            GetActionRectangles(out var primaryRect, out var minusRect, out var plusRect, out var chooseListRect);

            if (Item.IsApiOnly)
            {
                bool hov = _hoverZone == HitZone.QuickAdd;
                using (var path = CatalogGraphics.RoundedRect(primaryRect, 9))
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
            else if (!inBasket)
            {
                bool hov = _hoverZone == HitZone.QuickAdd;
                using (var path = CatalogGraphics.RoundedRect(primaryRect, 9))
                using (var brush = new SolidBrush(hov ? CatalogGraphics.TealHover : CatalogGraphics.Teal))
                {
                    g.FillPath(brush, path);
                }
                TextRenderer.DrawText(
                    g,
                    "+ Sepete Ekle",
                    ButtonFont,
                    primaryRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                // Trendyol Go style quantity stepper: [ - ]  N  [ + ]
                using (var path = CatalogGraphics.RoundedRect(primaryRect, 9))
                using (var bgBrush = new SolidBrush(CatalogGraphics.MintSoft))
                using (var pen = new Pen(CatalogGraphics.Teal, 1.5f))
                {
                    g.FillPath(bgBrush, path);
                    g.DrawPath(pen, path);
                }

                if (_hoverZone == HitZone.StepperMinus)
                {
                    using (var mPath = CatalogGraphics.RoundedRect(minusRect, 8))
                    using (var mBrush = new SolidBrush(CatalogGraphics.Teal))
                        g.FillPath(mBrush, mPath);
                }
                if (_hoverZone == HitZone.StepperPlus)
                {
                    using (var pPath = CatalogGraphics.RoundedRect(plusRect, 8))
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
                    BasketQuantity.ToString(CatalogGraphics.Tr),
                    ButtonFont,
                    qtyRect,
                    CatalogGraphics.Navy,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }

            // Secondary Button: "Liste Seç"
            bool chooseHover = _hoverZone == HitZone.ChooseList && !Item.IsApiOnly;
            using (var cPath = CatalogGraphics.RoundedRect(chooseListRect, 9))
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

    internal sealed class CatalogMarketCard : Control
    {
        private enum MarketHit
        {
            None,
            Body,
            ViewProducts,
            ViewDiscounts
        }

        private static readonly Font AvatarFont = new Font("Segoe UI", 18F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font NameFont = new Font("Segoe UI", 16F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font CityFont = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font StatValueFont = new Font("Segoe UI", 15F, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font StatLabelFont = new Font("Segoe UI", 11F, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly Font BtnFont = new Font("Segoe UI", 12.5F, FontStyle.Bold, GraphicsUnit.Pixel);

        private MarketHit _hover = MarketHit.None;
        public MarketCatalogSummary Summary { get; private set; }

        public event EventHandler BrowseMarketClicked;
        public event EventHandler BrowseDiscountsClicked;

        public CatalogMarketCard()
        {
            Size = new Size(286, 206);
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
            int y = Height - 44;
            int totalW = Math.Max(80, Width - pad * 2);
            int gap = 8;
            int discW = Math.Max(92, (int)(totalW * 0.38));
            int prodW = Math.Max(90, totalW - discW - gap);
            productsBtn = new Rectangle(pad, y, prodW, 32);
            discountsBtn = new Rectangle(pad + prodW + gap, y, discW, 32);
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
            if (Width < 120 || Height < 140 || Summary?.Market == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var m = Summary.Market;
            bool active = _hover != MarketHit.None;

            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = CatalogGraphics.RoundedRect(bounds, 14))
            using (var pen = new Pen(active ? CatalogGraphics.Teal : CatalogGraphics.Border, active ? 1.8f : 1f))
            {
                g.FillPath(Brushes.White, path);
                g.DrawPath(pen, path);
            }

            // Avatar tile
            var avatarRect = new Rectangle(14, 14, 46, 46);
            using (var avPath = CatalogGraphics.RoundedRect(avatarRect, 12))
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
                new Rectangle(70, 14, Width - 84, 24),
                CatalogGraphics.Navy,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            string cityText = string.IsNullOrWhiteSpace(m.City) ? "Şehir belirtilmedi" : ("📍 " + m.City);
            TextRenderer.DrawText(
                g,
                cityText,
                CityFont,
                new Rectangle(70, 38, Width - 84, 20),
                CatalogGraphics.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // 3 Metric boxes
            int statY = 74;
            int statH = 68;
            int pad = 14;
            int gap = 6;
            int colW = (Width - pad * 2 - gap * 2) / 3;

            DrawStatTile(g, new Rectangle(pad, statY, colW, statH),
                Summary.ProductCount.ToString(CatalogGraphics.Tr), "Kayıtlı Ürün", CatalogGraphics.Pale, CatalogGraphics.Navy);
            DrawStatTile(g, new Rectangle(pad + colW + gap, statY, colW, statH),
                Summary.DiscountedCount.ToString(CatalogGraphics.Tr), "İndirimli", Color.FromArgb(255, 243, 232), CatalogGraphics.OrangeBadge);
            DrawStatTile(g, new Rectangle(pad + (colW + gap) * 2, statY, colW, statH),
                Summary.CheapestWinCount.ToString(CatalogGraphics.Tr), "En Ucuz", CatalogGraphics.MintSoft, CatalogGraphics.Teal);

            GetButtons(out var prodBtn, out var discBtn);

            bool prodHover = _hover == MarketHit.ViewProducts || _hover == MarketHit.Body;
            using (var pPath = CatalogGraphics.RoundedRect(prodBtn, 9))
            using (var pBrush = new SolidBrush(prodHover ? CatalogGraphics.TealHover : CatalogGraphics.Teal))
            {
                g.FillPath(pBrush, pPath);
            }
            TextRenderer.DrawText(
                g,
                "Ürünleri Gör  →",
                BtnFont,
                prodBtn,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            bool discHover = _hover == MarketHit.ViewDiscounts;
            using (var dPath = CatalogGraphics.RoundedRect(discBtn, 9))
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
                new Rectangle(rect.Left, rect.Top + 8, rect.Width, 26),
                accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(
                g,
                label,
                StatLabelFont,
                new Rectangle(rect.Left + 2, rect.Top + 36, rect.Width - 4, 24),
                CatalogGraphics.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }
}
