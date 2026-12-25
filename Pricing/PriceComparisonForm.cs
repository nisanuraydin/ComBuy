using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using ComBuy.Catalog;
using ComBuy.Services;
using ComBuy.Shopping;

namespace ComBuy.Pricing
{
    public sealed class PriceComparisonForm : Form, IHistoryPage
    {
        private static readonly Color Navy = Color.FromArgb(0,40,105);
        private static readonly Color Green = Color.FromArgb(0,106,97);
        private static readonly Color Pale = Color.FromArgb(235,242,251);
        private static readonly Color Muted = Color.FromArgb(73,90,110);
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private readonly TextBox search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Ürün, marka veya barkod" };
        private readonly FlowLayoutPanel categories = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        private readonly FlowLayoutPanel cards = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly Panel browse = new Panel { Dock = DockStyle.Fill };
        private readonly Panel detail = new Panel { Dock = DockStyle.Fill, Visible = false };
        private readonly CheckBox deals = new DiscountFilter();
        private readonly Label count = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Muted };

        private List<ProductModel> products = new List<ProductModel>();
        private Dictionary<int, List<MarketOffer>> offers = new Dictionary<int, List<MarketOffer>>();
        private int category;
        private (int Category, string Search, bool Deals, int Sort) applied = (0, "", false, 0);
        private readonly ComboBox sortOrder = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Width = 158, Dock = DockStyle.Right,
            AccessibleName = "Ürün sıralaması"
        };
        private ProductModel selectedProduct;
        private Panel offerContent;
        private bool restoring;
        private bool fetching;
        private View pending;
        private const int PageSize = 20;
        private int pageIndex;
        private readonly Button previous = ActionButton("‹ Önceki", Pale, Navy);
        private readonly Button nextPage = ActionButton("Sonraki ›", Pale, Navy);

        private sealed class View
        {
            public (int Category, string Search, bool Deals, int Sort) Filters;
            public int? ProductId;
            public string Barcode;
            public int ListY, DetailY, Page;
        }

        object IHistoryPage.CaptureView() => pending ?? new View
        {
            Page = pageIndex, Filters = applied, ProductId = selectedProduct?.ProductID, Barcode = selectedProduct?.Barcode,
            ListY = -cards.AutoScrollPosition.Y, DetailY = -(offerContent?.AutoScrollPosition.Y ?? 0)
        };

        void IHistoryPage.RestoreView(object state)
        {
            var view = (View)state;
            if (fetching) { pending = view; return; }
            restoring = true;
            try
            {
                selectedProduct = null;
                detail.Visible = false;
                browse.Visible = true;
                category = view.Filters.Category;
                search.Text = view.Filters.Search;
                deals.Checked = view.Filters.Deals;
                sortOrder.SelectedIndex = view.Filters.Sort;
                if (!applied.Equals(view.Filters) || pageIndex != view.Page)
                {
                    pageIndex = view.Page;
                    Filter();
                }
                cards.AutoScrollPosition = new Point(0, view.ListY);
                if (!view.ProductId.HasValue) return;
                var product = products.FirstOrDefault(p => p.ProductID == view.ProductId &&
                    (p.ProductID > 0 || p.Barcode == view.Barcode));
                if (product == null) return;
                offers.TryGetValue(product.ProductID, out var prices);
                ShowOffers(product, prices);
                offerContent.AutoScrollPosition = new Point(0, view.DetailY);
            }
            finally { restoring = false; }
        }

        private readonly Label note = new Label { AutoSize=true, ForeColor=Muted, Visible=false };

        private sealed class DiscountFilter : CheckBox
        {
            public DiscountFilter()
            {
                Text = AccessibleName = "İndirimliler";
                AutoSize = false;
                Size = new Size(151, 36);
                Margin = new Padding(9, 3, 0, 0);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
                DoubleBuffered = true;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                var fill=Checked ? Color.FromArgb(112,238,207) : Color.White;
                PaintPill(g,this,fill);
                if (Width < 48 || Height < 12) return;
                int d=Height-10;
                using(var badge=new SolidBrush(Green))
                using(var font=new Font("Segoe UI",10,FontStyle.Bold))
                {

                    g.FillEllipse(badge,6,5,d,d);
                    var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
                    TextRenderer.DrawText(g,"%",font,new Rectangle(6,5,d,d),Color.White,flags);
                    TextRenderer.DrawText(g,Text,font,new Rectangle(d+8,0,Width-d-18,Height),Navy,flags);
                    if(Focused && ShowFocusCues)
                        ControlPaint.DrawFocusRectangle(g,new Rectangle(d+11,6,Width-d-24,Height-12),Navy,fill);
                }
            }
        }

        private static void PaintPill(Graphics g, Control control, Color fill)
        {
            var parent=control.Parent;
            if(parent==null || parent.Width<1 || parent.Height<1) return;
            SearchBar.DrawBackground(g,new Rectangle(-control.Left,-control.Top,parent.Width,parent.Height));
            int w=control.Width-2, h=control.Height-2;
            if(w<2 || h<2) return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=ProductCard.Rounded(new Rectangle(1,1,w,h),Math.Min(w,h)/2))
            using(var brush=new SolidBrush(fill)) g.FillPath(brush,path);
        }

        private sealed class SearchField : Panel
        {
            public SearchField() { DoubleBuffered=true; ResizeRedraw=true; }
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                PaintPill(e.Graphics,this,Color.White);
            }
        }

        private sealed class SearchButton : Button
        {
            private bool hover;
            public SearchButton() { DoubleBuffered=true; ResizeRedraw=true; }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var color=hover ? ControlPaint.Light(BackColor,0.25f) : BackColor;
                PaintPill(e.Graphics,this,color);
                TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Navy,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                if(Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-11,-7),Navy,color);
            }
        }

        private static Button FilterButton(string text,Color color,int width)
        {
            return new SearchButton { Text=text, BackColor=color, Size=new Size(width,36),
                Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand };
        }

        private sealed class SearchBar : TableLayoutPanel
        {
            public SearchBar() { DoubleBuffered=true; ResizeRedraw=true; }
            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                Invalidate(true);
            }
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent?.BackColor ?? Color.FromArgb(246,249,253));
                if(Width<4 || Height<4) return;
                DrawBackground(e.Graphics,ClientRectangle);
            }

            internal static void DrawBackground(Graphics g, Rectangle bounds)
            {
                if(bounds.Width<4 || bounds.Height<4) return;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                int radius=Math.Min(Math.Min(bounds.Width,bounds.Height)/2-1,bounds.Height/5);
                using(var brush=new LinearGradientBrush(bounds,Navy,Color.FromArgb(9,94,134),0f))
                using(var path=ProductCard.Rounded(Rectangle.Inflate(bounds,-1,-1),Math.Max(1,radius)))
                    g.FillPath(brush,path);

            }
        }

        public PriceComparisonForm()
        {
            Text = "Fiyat Karşılaştırma";
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.FromArgb(246,249,253);
            Padding = new Padding(10);
            Controls.Add(browse);
            Controls.Add(detail);
            var bar = new SearchBar {
                Dock = DockStyle.Top, Height = 100, BackColor = Navy, Padding = new Padding(16,8,16,9),
                ColumnCount = 4, RowCount = 2
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            for (int i=0;i<3;i++) bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var heading = new Label { Text = "Ürün, marka veya barkod ara", Dock=DockStyle.Fill,
                ForeColor=Color.White, Font=new Font(Font.FontFamily,13,FontStyle.Bold), BackColor=Color.Transparent, TextAlign=ContentAlignment.MiddleLeft };
            bar.Controls.Add(heading,0,0);
            bar.SetColumnSpan(heading,4);
            search.Font = new Font(Font.FontFamily,11);
            var field=new SearchField {
                BackColor=Color.White,Height=36,Margin=new Padding(3,3,8,0),
                Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right
            };
            search.BorderStyle=BorderStyle.None;
            search.Dock=DockStyle.Top;
            field.Padding=new Padding(14,Math.Max(1,(field.Height-search.PreferredHeight)/2),14,0);
            field.Controls.Add(search);
            field.Click+=(s,e)=>search.Focus();
            bar.Controls.Add(field,0,1);
            var go = FilterButton("Ara", Color.FromArgb(112,238,207), 74);
            go.Click += (s,e) => Filter();
            search.KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress=true; ShowAll(); } if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true; Filter(); } };
            bar.Controls.Add(go,1,1);
            var reset = FilterButton("Temizle", Pale, 96);
            reset.Click += (s,e) => ShowAll();
            bar.Controls.Add(reset,2,1);

            deals.CheckedChanged += (s,e) => { if (!restoring) Filter(); };
            bar.Controls.Add(deals,3,1);
            categories.Padding = new Padding(0,6,0,4);
            var info = new Panel { Dock=DockStyle.Top, Height=34, Padding=new Padding(6,0,8,0) };
            count.Font = new Font("Segoe UI",10,FontStyle.Bold);
            count.ForeColor=Navy;
            note.Dock=DockStyle.Right;
            note.AutoSize=false;
            note.Width=154;
            note.TextAlign=ContentAlignment.MiddleRight;
            info.Controls.Add(count);
            sortOrder.Items.AddRange(new[] { "Varsayılan sıra", "Artan fiyat", "Azalan fiyat", "Ürün adı A–Z", "Ürün adı Z–A" });
            sortOrder.SelectedIndex = 0;
            sortOrder.SelectedIndexChanged += (s,e) => { if (!restoring) Filter(); };
            info.Controls.Add(sortOrder);
            previous.Dock = nextPage.Dock = DockStyle.Right;
            previous.Click += (s,e) => SwitchPage(-1);
            nextPage.Click += (s,e) => SwitchPage(1);
            info.Controls.Add(previous);
            info.Controls.Add(nextPage);
            info.Controls.Add(note);
            browse.Controls.Add(cards);
            browse.Controls.Add(info);
            browse.Controls.Add(categories);
            browse.Controls.Add(bar);
            cards.SizeChanged += (s,e) => { cards.SuspendLayout(); ResizeCards(); cards.ResumeLayout(true); };
            Load += (s,e) => Reload();
            Shown += (s,e) => search.Focus();
        }

        private static Button ActionButton(string text, Color bg, Color fg)
        {
            var b = new Button { Text=text, BackColor=bg, ForeColor=fg, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink, MinimumSize=new Size(58,31), Height=31,
                FlatStyle=FlatStyle.Flat, Padding=new Padding(6,0,6,0), Cursor=Cursors.Hand };
            b.FlatAppearance.BorderSize=0;
            return b;
        }

        private static void ClearControls(Control parent)
        {
            while(parent.Controls.Count>0) parent.Controls[0].Dispose();
        }

        private async void Reload()
        {
            if (fetching) return;
            fetching = true;
            browse.Enabled = false;
            count.Text = "Fiyatlar yükleniyor…";
            try
            {
                var repo = new CatalogRepository();
                var data = await System.Threading.Tasks.Task.Run(() =>
                    (Products: repo.SearchProducts(), Offers: OfferQuery.Latest(), Categories: repo.GetCategories()));
                if (IsDisposed || Disposing) return;
                products = data.Products;
                offers = data.Offers;
                // SQL kaydı önceliklidir. Yalnızca yerel listede olan ürüne fiyat uydurmayız.
                var codes = new HashSet<string>(products.Select(p=>p.Barcode));
                try
                {
                    foreach (var item in SavedApiProducts.Load())
                    {
                        if (string.IsNullOrWhiteSpace(item.Barcode) || !codes.Add(item.Barcode)) continue;
                        ApiProductModel.TryGetPackage(item.Quantity,out var unit,out var size);
                        products.Add(new ProductModel { ProductName=item.Name ?? item.Barcode, Brand=item.Brands,
                            Barcode=item.Barcode, Unit=unit, PackageSize=size, CategoryName="Open Food Facts" });
                    }
                    note.Visible=false;
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException ||
                    ex is System.Runtime.Serialization.SerializationException)
                {
                    AppSupport.Log(ex);
                    note.Visible=true; note.Text="API listesi okunamadı";
                }
                ClearControls(categories);
                AddCategory(0,"Tümü");
                foreach(var c in data.Categories) AddCategory(c.CategoryID,c.CategoryName);
                var refresh = ActionButton("Yenile",Pale,Green);
                refresh.Click += (s,e) => Reload();
                categories.Controls.Add(refresh);
                Filter();
            }
            catch (System.Data.SqlClient.SqlException ex)
            {
                AppSupport.Log(ex);
                if (IsDisposed) return;
                count.Text="Veritabanı bağlantısını kontrol edin.";
                if(categories.Controls.Count==0)
                {
                    var retry=ActionButton("Tekrar dene",Pale,Navy);
                    retry.Click += (s,e) => Reload();
                    categories.Controls.Add(retry);
                }
            }
            finally
            {
                fetching = false;
                if (!IsDisposed && !Disposing)
                {
                    browse.Enabled = true;
                    if (pending != null && products.Count > 0)
                    {
                        var view = pending;
                        pending = null;
                        ((IHistoryPage)this).RestoreView(view);
                    }
                }
            }
        }

        private void AddCategory(int id,string name)
        {
            var b=ActionButton(name,Pale,Navy);
            b.Tag=id;
            b.Click += (s,e) => { if(id==0) ShowAll(); else { category=id; Filter(); } };
            categories.Controls.Add(b);
        }

        private void ShowAll()
        {
            category=0;
            search.Clear();
            if (deals.Checked) deals.Checked=false;
            else Filter();
        }

        private void SwitchPage(int step)
        {
            (TopLevelControl as MainForm)?.RecordStep(this);
            pageIndex += step;
            Render();
        }

        private void Filter()
        {
            var next = (category, search.Text, deals.Checked, sortOrder.SelectedIndex);
            if (!restoring && !applied.Equals(next))
                (TopLevelControl as MainForm)?.RecordStep(this);
            if (!restoring && !applied.Equals(next)) pageIndex = 0;
            applied = next;
            foreach(Button b in categories.Controls)
            {
                if(!(b.Tag is int id)) continue;
                b.BackColor=id==category ? Navy : Pale;
                b.ForeColor=id==category ? Color.White : Navy;
            }

            Render();
        }

        private static bool Contains(string value,string term) =>
            Tr.CompareInfo.IndexOf(value ?? "",term,CompareOptions.IgnoreCase)>=0;
        private static string Money(decimal amount) => amount.ToString("N2",Tr)+" TL";
        private static string Amount(ProductModel p) =>
            p.PackageSize <= 0 ? "Miktar yok" : p.PackageSize < 1 && (p.Unit=="kg" || p.Unit=="L")
            ? (p.PackageSize*1000).ToString("0.###",Tr)+(p.Unit=="kg" ? " g" : " ml")
            : p.PackageSize.ToString("0.###",Tr)+" "+p.Unit;

        private void Render()
        {
            string term=search.Text.Trim();
            var matches=products.Where(p => (category==0 || category==p.CategoryID)
                && (Contains(p.ProductName,term)||Contains(p.Brand,term)||Contains(p.Barcode,term))
                && (!deals.Checked || (offers.TryGetValue(p.ProductID,out var list) && list.Any(x=>x.Discount))))
                .OrderByDescending(p=>offers.ContainsKey(p.ProductID))
                .ThenByDescending(p=>!string.IsNullOrEmpty(p.Barcode)).ToList();
            var names = StringComparer.Create(Tr, true);
            int sort = sortOrder.SelectedIndex;
            if (sort == 1 || sort == 2)
            {
                // Use the same lowest offer as the card, before splitting into pages.
                matches = matches.OrderBy(p => !offers.TryGetValue(p.ProductID, out var prices) || prices.Count == 0)
                    .ThenBy(p => offers.TryGetValue(p.ProductID, out var prices) && prices.Count > 0
                        ? (sort == 1 ? prices[0].Price : -prices[0].Price) : 0m)
                    .ThenBy(p => p.ProductName, names).ToList();
            }
            else if (sort == 3) matches = matches.OrderBy(p => p.ProductName, names).ToList();
            else if (sort == 4) matches = matches.OrderByDescending(p => p.ProductName, names).ToList();
            int pages = Math.Max(1, (matches.Count + PageSize - 1) / PageSize);
            pageIndex = Math.Max(0, Math.Min(pageIndex, pages - 1));
            previous.Visible = nextPage.Visible = pages > 1;
            previous.Enabled = pageIndex > 0;
            nextPage.Enabled = pageIndex + 1 < pages;
            count.Text = matches.Count + " ürün" + (deals.Checked ? "  •  İndirimli" : "") +
                (pages > 1 ? $"  •  Sayfa {pageIndex + 1} / {pages}" : "");
            cards.SuspendLayout();
            ClearControls(cards);
            cards.AutoScrollPosition=Point.Empty;
            foreach(var p in matches.Skip(pageIndex * PageSize).Take(PageSize))
            {
                offers.TryGetValue(p.ProductID,out var list);
                var card = new ProductCard(p,list);
                card.Click += (s,e) => ShowOffers(p,list);
                var tile = new Panel { Margin=new Padding(6), BackColor=cards.BackColor };
                var add = new ListActionButton();
                tile.Resize += (s,e) => add.SetBounds(10, tile.Height-40, Math.Max(1,tile.Width-20), 30);
                add.AccessibleName=p.ProductName+" listeye ekle";
                add.Enabled=p.ProductID>0;
                if(!add.Enabled) add.Text="Önce kataloğa kaydet";
                add.Click+=(s,e)=>ChooseList(p,add);
                card.Dock=DockStyle.Fill;
                tile.Controls.Add(card);
                tile.Controls.Add(add);
                add.BringToFront();
                cards.Controls.Add(tile);
            }
            if(matches.Count==0) cards.Controls.Add(new Label { AutoSize=true, ForeColor=Muted,
                Text="Ürün bulunamadı. Aramayı veya filtreleri temizleyin.", Margin=new Padding(12) });
            ResizeCards();
            cards.ResumeLayout(true);
            cards.AutoScrollPosition=Point.Empty;
        }

        private void ChooseList(ProductModel product, Button trigger)
        {
            var listName = ChooseList(this, new ShoppingListRepository(), product.ProductID, product.ProductName);
            if (listName == null) return;
            trigger.Text = "✓  Listeye eklendi";
            trigger.AccessibleDescription = listName;
        }

        internal static string ChooseList(IWin32Window owner, ShoppingListRepository repo, int productId, string productName)
        {
            string addedTo = null;
            using (var dialog = new Form {
                Text = "Listeye ekle", ClientSize = new Size(436,370), Font = new Font("Segoe UI",10),
                BackColor = Color.White, ForeColor = Navy, StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.Dpi })
            {
                var title = new Label { Text = productName, AutoEllipsis = true,
                    Bounds = new Rectangle(20,14,396,48), Font = new Font("Segoe UI",12,FontStyle.Bold) };
                var prompt = new Label { Text = "Alışveriş listeni seç", Bounds = new Rectangle(20,65,390,26) };
                var picker = new ListBox { Bounds = new Rectangle(20,94,396,126), IntegralHeight = false,
                    DisplayMember = nameof(ShoppingListModel.ListName), AccessibleName = "Alışveriş listesi",
                    HorizontalScrollbar = true, BorderStyle = BorderStyle.FixedSingle };
                var create = ActionButton("+ Yeni liste",Pale,Navy);
                create.Location = new Point(20,231);
                var amount = new NumericUpDown { Minimum=1, Maximum=ShoppingListRepository.MaxQuantity,
                    Value=1, Bounds=new Rectangle(329,234,87,30), AccessibleName="Adet" };
                var add = ActionButton("Listeye ekle",Green,Color.White);
                add.Location = new Point(288,316);
                var cancel = ActionButton("Vazgeç",Pale,Navy);
                cancel.Location = new Point(20,316);
                cancel.DialogResult = DialogResult.Cancel;
                var message = new Label { Bounds=new Rectangle(20,272,396,43), ForeColor=Color.Firebrick };
                dialog.Controls.AddRange(new Control[]{picker,amount,create,add,cancel,title,prompt,message,
                    new Label { Text="Adet", Bounds=new Rectangle(279,237,49,25) }});
                AppSupport.TabOrder(dialog);
                dialog.AcceptButton=add;
                dialog.CancelButton=cancel;
                Action<int> refresh = id => {
                    var lists=repo.GetLists().Where(x => !x.IsCompleted).ToList();
                    picker.DataSource=lists;
                    picker.SelectedIndex=lists.FindIndex(x=>x.ListID==id);
                    prompt.Text=lists.Count==0 ? "Henüz listen yok. Önce yeni bir liste oluştur." : "Alışveriş listeni seç";
                    add.Enabled=picker.SelectedItem!=null;
                };
                Action<Action> run = action => {
                    message.Text="";
                    try { action(); }
                    catch (System.Data.SqlClient.SqlException ex) { AppSupport.Log(ex); message.Text="Veritabanına erişilemedi. Tekrar dene."; }
                    catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                    { message.Text=ex.Message; }
                };
                picker.SelectedIndexChanged+=(s,e)=>add.Enabled=picker.SelectedItem!=null;
                create.Click+=(s,e)=> {
                    using(var edit=new ListEditDialog("Yeni alışveriş listesi","",null))
                        if(edit.ShowDialog(dialog)==DialogResult.OK)
                            run(()=>refresh(repo.CreateList(edit.ListName,edit.Budget)));
                };
                add.Click+=(s,e)=>run(()=>{
                    var target=picker.SelectedItem as ShoppingListModel;
                    if(target==null) return;
                    repo.AddItem(target.ListID,productId,(int)amount.Value);
                    addedTo = target.ListName;
                    dialog.DialogResult=DialogResult.OK;
                });
                add.Enabled=false;
                dialog.Shown+=(s,e)=>run(()=>refresh(0));
                dialog.ShowDialog(owner);
                return addedTo;
            }
        }


        private void ResizeCards()
        {
            int width=Math.Max(200,cards.Width-SystemInformation.VerticalScrollBarWidth-4);
            int cols=Math.Max(1,Math.Min(5,width/218));
            foreach(Control c in cards.Controls)
                if(c is Panel)
                {
                    bool compact = cards.Height < 290;
                    c.Size = compact ? new Size(width/Math.Max(1,width/460)-12,166)
                        : new Size(width/cols-12,306);
                }
        }

        private sealed class ListActionButton : Button
        {
            private bool hover;
            public ListActionButton()
            {
                Text = "+  Listeye ekle";
                Cursor = Cursors.Hand;
                DoubleBuffered = true;
                Height = 30;
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 20) return;
                bool active = Enabled && (hover || Focused);
                var g = e.Graphics;
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var shape = ProductCard.Rounded(ClientRectangle, 8))
                using (var brush = new SolidBrush(active ? Navy : Pale))
                    g.FillPath(brush, shape);
                using (var font = new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, "  " + Text, font, new Rectangle(2,0,Width-4,Height),
                        !Enabled ? Muted : active ? Color.White : Navy,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        private sealed class ProductCard : Button
        {
            private readonly ProductModel product;
            private readonly List<MarketOffer> prices;
            private Image photo;
            private bool hover, photoChecked;

            public ProductCard(ProductModel p,List<MarketOffer> list)
            {
                product=p;
                prices=list;

                AccessibleName=p.ProductName+" fiyatlarını karşılaştır";
                BackColor=Color.White;
                Margin=new Padding(6);
                Height=270;
                Cursor=Cursors.Hand;
                DoubleBuffered=true;
            }

            protected override void Dispose(bool disposing)
            {
                if(disposing) photo?.Dispose();
                base.Dispose(disposing);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }

            internal static GraphicsPath Rounded(Rectangle r,int radius)
            {
                var path=new GraphicsPath();
                int d=radius*2;
                path.AddArc(r.Left,r.Top,d,d,180,90);
                path.AddArc(r.Right-d,r.Top,d,d,270,90);
                path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
                path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                path.CloseFigure();
                return path;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if(Width<80) return;
                var g=e.Graphics;
                bool active=hover||Focused;
                g.Clear(Parent?.BackColor ?? Color.White);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var outline=Rounded(new Rectangle(1,1,Width-3,Height-3),13))
                using(var pen=new Pen(active?Green:Color.FromArgb(217,226,238),active?2:1))
                {
                    g.FillPath(Brushes.White,outline);
                    g.DrawPath(pen,outline);
                }
                // Fotoğraflar kart ilk kez görünür olduğunda diskten okunur.
                if(!photoChecked)
                {
                    photo=OpenFoodFactsService.ReadPhoto(product.Barcode);
                    photoChecked=true;
                }
                if (Height < 200)
                {
                    DrawCompact(g,active);
                    return;
                }
                if(photo!=null)
                {
                    double scale=Math.Min((Width-54.0)/photo.Width,98.0/photo.Height);
                    int w=(int)(photo.Width*scale),h=(int)(photo.Height*scale);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(photo,(Width-w)/2,12+(98-h)/2,w,h);
                }
                else DrawLine(g,product.CategoryName,39,27,Muted,13,true);
                if(prices!=null && prices.Any(x=>x.Discount))
                {
                    using(var badge=Rounded(new Rectangle(10,10,72,23),11))
                    using(var bg=new SolidBrush(Green)) g.FillPath(bg,badge);
                    DrawLine(g,"  İndirim",10,23,Color.White,12,true);
                }
                DrawLine(g,(string.IsNullOrWhiteSpace(product.Brand)? product.CategoryName:product.Brand)
                    +"   ·   "+Amount(product),115,19,Muted,12,false);
                DrawLine(g,product.ProductName,135,39,Navy,14,true,true);
                var best=prices?.FirstOrDefault();
                DrawLine(g,best==null ? "Fiyat yok" : Money(best.Price),176,29,Green,21,true);
                DrawLine(g,best==null ? "Kayıt bekleniyor" : best.Market+"   ·   "+prices.Count+" market",204,18,Muted,12,false);
                using(var area=Rounded(new Rectangle(10,229,Width-20,30),8))
                using(var bg=new SolidBrush(active?Navy:Pale)) g.FillPath(bg,area);
                DrawLine(g,prices!=null && prices.Count>1 ? "  Fiyatları karşılaştır   →" : "  Ayrıntılar   →",
                    229,30,active?Color.White:Navy,13,true);
            }

            private void DrawCompact(Graphics g,bool active)
            {
                if(photo!=null)
                {
                    double factor=86.0/Math.Max(photo.Width,photo.Height);
                    int w=(int)(photo.Width*factor), h=(int)(photo.Height*factor);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(photo,(108-w)/2,(Height-36-h)/2,w,h);
                }
                var best=prices?.FirstOrDefault();
                var style=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
                using(var bold=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    TextRenderer.DrawText(g,product.ProductName,bold,new Rectangle(108,10,Width-125,40),Navy,
                        style|TextFormatFlags.WordBreak);
                    TextRenderer.DrawText(g,Amount(product)+"   ·   "+(best==null?"Fiyat yok":best.Market+"   ·   "+prices.Count+" market")
                        +(prices!=null && prices.Any(x=>x.Discount)?"   ·   İndirimli":""),Font,
                        new Rectangle(108,52,Width-124,22),Muted,style|TextFormatFlags.SingleLine);
                    if(best!=null) TextRenderer.DrawText(g,Money(best.Price),bold,new Rectangle(108,82,Width-260,30),Green,style);
                    TextRenderer.DrawText(g,prices!=null && prices.Count>1?"Karşılaştır  →":"Ayrıntılar  →",bold,
                        new Rectangle(Width-150,82,132,30),active?Green:Navy,style|TextFormatFlags.Right);
                }
            }

            private void DrawLine(Graphics g,string text,int y,int h,Color color,int size,bool bold,bool wrap=false)
            {
                using(var font=new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,text,font,new Rectangle(12,y,Width-24,h),color,
                        TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|
                        (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine));
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if (keys == Keys.Escape && detail.Visible && TopLevelControl is MainForm host)
            {
                host.Back();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keys);
        }

        private void ShowOffers(ProductModel p,List<MarketOffer> list)
        {
            if (!restoring) (TopLevelControl as MainForm)?.RecordStep(this);
            selectedProduct = p;
            ClearControls(detail);
            var back=ActionButton("←  Ürünlere dön",Pale,Navy);
            back.Dock=DockStyle.Top;
            back.TextAlign=ContentAlignment.MiddleLeft;
            back.Click += (s,e) =>
            {
                if (TopLevelControl is MainForm host) host.Back();
                else { selectedProduct = null; detail.Visible = false; browse.Visible = true; }
            };
            var product=new Panel { Dock=DockStyle.Top, Height=94, BackColor=Navy, Padding=new Padding(9) };
            var photo=new PictureBox { Width=86, Dock=DockStyle.Left, BackColor=Color.White,
                SizeMode=PictureBoxSizeMode.Zoom, Image=OpenFoodFactsService.ReadPhoto(p.Barcode) };
            photo.Visible=photo.Image!=null;
            photo.Disposed+=(s,e)=>photo.Image?.Dispose();
            var productTitle=new Label { Dock=DockStyle.Fill, ForeColor=Color.White, Padding=new Padding(12,0,0,0),
                Font=new Font(Font.FontFamily,13,FontStyle.Bold), BackColor=Color.Transparent, TextAlign=ContentAlignment.MiddleLeft,
                AutoEllipsis=true, UseMnemonic=false, Text=p.ProductName };
            var meta=new Label { Dock=DockStyle.Bottom, Height=26, ForeColor=Pale, Padding=new Padding(12,0,0,0),
                UseMnemonic=false, AutoEllipsis=true, Text=p.CategoryName+"   •   "+Amount(p) };
            var description=new Panel { Dock=DockStyle.Fill };
            description.Controls.Add(productTitle);
            description.Controls.Add(meta);
            product.Controls.Add(description);
            product.Controls.Add(photo);
            var summary=new Panel { Dock=DockStyle.Top, Height=82, BackColor=Color.White, Padding=new Padding(14,8,14,8) };
            var bestPrice=new Label { Dock=DockStyle.Right, Width=176, ForeColor=Green,
                TextAlign=ContentAlignment.MiddleRight, Font=new Font(Font.FontFamily,19,FontStyle.Bold) };
            var headline=new Label { Dock=DockStyle.Fill, UseMnemonic=false, AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft, ForeColor=Green, Font=new Font(Font.FontFamily,12,FontStyle.Bold),
                Text="Bu ürüne henüz fiyat girilmedi." };
            var caption=new Label { Dock=DockStyle.Bottom, Height=26, ForeColor=Muted, AutoEllipsis=true };
            var details=new Panel { Dock=DockStyle.Fill };
            details.Controls.Add(headline);
            details.Controls.Add(caption);
            summary.Controls.Add(details);
            summary.Controls.Add(bestPrice);
            var table=new DataGridView { Dock=DockStyle.Fill, ReadOnly=true, AllowUserToAddRows=false,
                AllowUserToDeleteRows=false, RowHeadersVisible=false, BackgroundColor=Color.White,
                BorderStyle=BorderStyle.None, AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode=DataGridViewSelectionMode.FullRowSelect, EnableHeadersVisualStyles=false,
                ColumnHeadersHeight=40, GridColor=Pale, CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal };
            table.RowTemplate.Height=46;
            table.ColumnHeadersDefaultCellStyle.BackColor=Pale;
            table.ColumnHeadersDefaultCellStyle.ForeColor=Navy;
            table.DefaultCellStyle.ForeColor=Navy;
            table.DefaultCellStyle.SelectionBackColor=Pale;
            table.DefaultCellStyle.SelectionForeColor=Navy;
            foreach(var title in new[] {"Market","Paket","TL / "+p.Unit,"Fark","Durum","Tarih"})
                table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText=title, MinimumWidth=83,
                    FillWeight=title=="Market" ? 135:100, SortMode=DataGridViewColumnSortMode.NotSortable });
            if(list!=null && list.Count>0)
            {
                decimal min=list[0].Price;
                decimal gap=list.Last().Price-min;
                var winners=list.Where(o=>o.Price==min).ToList();
                bool compare=list.Count>1;
                bestPrice.Text=Money(min);
                headline.Text=!compare ? "Tek fiyat kaydı  ·  "+list[0].Market
                    : winners.Count==1 ? "En ucuz  ·  "+winners[0].Market
                    : "En düşük fiyat "+winners.Count+" markette";
                caption.Text=compare ? list.Count+" market   •   En yüksek fiyatla fark "+Money(gap)
                    : "Karşılaştırma için ikinci bir fiyat gerekiyor.";
                var strong=new Font(Font,FontStyle.Bold);
                table.Disposed+=(s,e)=>strong.Dispose();
                foreach(var o in list)
                {
                    int index=table.Rows.Add(o.Market,Money(o.Price),(o.Price/p.PackageSize).ToString("N2",Tr),
                        o.Price==min ? (list.Count==1 ? "—" : "En ucuz") : "+"+Money(o.Price-min),
                        o.Discount ? "İndirimli" : "Normal",o.Date.ToString("dd.MM.yyyy"));
                    if(compare && o.Price==min)
                    {
                        var row=table.Rows[index];
                        row.Height=54;
                        var style=row.DefaultCellStyle;
                        style.BackColor=style.SelectionBackColor=Color.FromArgb(219,247,236);
                        style.ForeColor=style.SelectionForeColor=Color.FromArgb(0,81,64);
                        style.Font=strong;
                        var badge=row.Cells[0].Style;
                        badge.BackColor=badge.SelectionBackColor=Green;
                        badge.ForeColor=badge.SelectionForeColor=Color.White;
                        badge.Alignment=DataGridViewContentAlignment.MiddleCenter;
                    }
                }
            }
            var content=new Panel { Dock=DockStyle.Fill, AutoScroll=true, BackColor=Color.White };
            table.Dock=DockStyle.Top;
            table.Height=table.ColumnHeadersHeight+table.Rows.GetRowsHeight(DataGridViewElementStates.Visible)
                +SystemInformation.HorizontalScrollBarHeight+2;
            var graph=WeeklyChart.Build(p.ProductID);
            graph.Dock=DockStyle.Top;
            var note=new Label { Dock=DockStyle.Top, Height=44, Padding=new Padding(8,0,8,0),
                TextAlign=ContentAlignment.MiddleLeft, ForeColor=Muted,
                Text="Yeni kayıt olmayan günlerde son bilinen fiyat gösterilir." };
            content.Controls.Add(note);
            content.Controls.Add(graph);
            content.Controls.Add(table);
            content.Controls.Add(summary);
            content.Controls.Add(product);
            content.SizeChanged+=(s,e)=>graph.Height=Math.Max(240,
                content.ClientSize.Height-product.Height-summary.Height-table.Height-note.Height);
            graph.Height=240;
            offerContent = content;
            detail.Controls.Add(content);
            detail.Controls.Add(back);
            browse.Visible=false;
            detail.Visible=true;
            detail.BringToFront();
            table.ClearSelection();
            back.Focus();
        }
    }
}
