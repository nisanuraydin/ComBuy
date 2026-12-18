using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using ComBuy.Catalog;
using ComBuy.Services;

namespace ComBuy.Pricing
{
    public sealed class PriceComparisonForm : Form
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
        private readonly CheckBox deals = new CheckBox { Text = "İndirimliler", AutoSize = true, ForeColor = Color.White };
        private readonly Label count = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Muted };

        private List<ProductModel> products = new List<ProductModel>();
        private Dictionary<int, List<MarketOffer>> offers = new Dictionary<int, List<MarketOffer>>();
        private int category;
        private readonly Label note = new Label { AutoSize=true, ForeColor=Muted, Text="Demo fiyatlar içerir" };

        private sealed class SearchBar : TableLayoutPanel
        {
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Width<1 || Height<1) return;
                using(var brush=new LinearGradientBrush(ClientRectangle, Navy, Color.FromArgb(9,94,134),0f))
                    e.Graphics.FillRectangle(brush,ClientRectangle);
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
            search.Margin = new Padding(3,6,8,0);
            bar.Controls.Add(search,0,1);
            var go = ActionButton("Ara", Color.FromArgb(112,238,207), Navy);
            go.Click += (s,e) => Filter();
            search.KeyDown += (s,e) => { if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true; Filter(); } };
            bar.Controls.Add(go,1,1);
            var reset = ActionButton("Temizle", Pale, Navy);
            reset.Click += (s,e) => ShowAll();
            bar.Controls.Add(reset,2,1);
            deals.BackColor = Color.Transparent; deals.Margin = new Padding(10,9,0,0);
            deals.CheckedChanged += (s,e) => Filter();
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

        private void Reload()
        {
            try
            {
                var repo = new CatalogRepository();
                products = repo.SearchProducts();
                offers = OfferQuery.Latest();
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
                    note.Text="Demo fiyatlar içerir";
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException ||
                    ex is System.Runtime.Serialization.SerializationException)
                {
                    note.Text="API listesi okunamadı";
                }
                ClearControls(categories);
                AddCategory(0,"Tümü");
                foreach(var c in repo.GetCategories()) AddCategory(c.CategoryID,c.CategoryName);
                var refresh = ActionButton("Yenile",Pale,Green);
                refresh.Click += (s,e) => Reload();
                categories.Controls.Add(refresh);
                Filter();
            }
            catch (System.Data.SqlClient.SqlException)
            {
                count.Text="Veritabanı bağlantısını kontrol edin.";
                if(categories.Controls.Count==0)
                {
                    var retry=ActionButton("Tekrar dene",Pale,Navy);
                    retry.Click += (s,e) => Reload();
                    categories.Controls.Add(retry);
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

        private void Filter()
        {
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
            count.Text=matches.Count+" ürün"+(deals.Checked ? "  •  İndirimli" : "");
            cards.SuspendLayout();
            ClearControls(cards);
            cards.AutoScrollPosition=Point.Empty;
            foreach(var p in matches)
            {
                offers.TryGetValue(p.ProductID,out var list);
                var card = new ProductCard(p,list);
                card.Click += (s,e) => ShowOffers(p,list);
                cards.Controls.Add(card);
            }
            if(matches.Count==0) cards.Controls.Add(new Label { AutoSize=true, ForeColor=Muted,
                Text="Ürün bulunamadı. Aramayı veya filtreleri temizleyin.", Margin=new Padding(12) });
            ResizeCards();
            cards.ResumeLayout(true);
            cards.AutoScrollPosition=Point.Empty;
        }

        private void ResizeCards()
        {
            int width=Math.Max(200,cards.Width-SystemInformation.VerticalScrollBarWidth-4);
            int cols=Math.Max(1,Math.Min(5,width/218));
            foreach(Control c in cards.Controls)
                if(c is ProductCard)
                {
                    bool compact = cards.Height < 290;
                    c.Size = compact ? new Size(width/Math.Max(1,width/460)-12,130)
                        : new Size(width/cols-12,270);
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

            private static GraphicsPath Rounded(Rectangle r,int radius)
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
                    g.DrawImage(photo,(108-w)/2,(Height-h)/2,w,h);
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

        private void ShowOffers(ProductModel p,List<MarketOffer> list)
        {
            ClearControls(detail);
            var back=ActionButton("←  Ürünlere dön",Pale,Navy);
            back.Dock=DockStyle.Top;
            back.TextAlign=ContentAlignment.MiddleLeft;
            back.Click+=(s,e)=> { detail.Visible=false; browse.Visible=true; };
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
                Text="Yeni kayıt olmayan günlerde son bilinen fiyat gösterilir. Demo fiyatlar örnektir." };
            content.Controls.Add(note);
            content.Controls.Add(graph);
            content.Controls.Add(table);
            content.Controls.Add(summary);
            content.Controls.Add(product);
            content.SizeChanged+=(s,e)=>graph.Height=Math.Max(240,
                content.ClientSize.Height-product.Height-summary.Height-table.Height-note.Height);
            graph.Height=240;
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
