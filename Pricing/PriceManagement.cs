using System;
using System.Drawing;

using System.Windows.Forms;
using ComBuy.Pricing;

namespace ComBuy.Catalog
{
    public partial class UrunMarketForm
    {
        private readonly PriceRepository priceRepo = new PriceRepository();
        private readonly ComboBox priceProduct = new ComboBox();
        private readonly ComboBox priceMarket = new ComboBox();
        private readonly NumericUpDown priceAmount = new NumericUpDown
        {
            DecimalPlaces = 2, Maximum = 99999999.99m, Increment = 0.5m, ThousandsSeparator = true
        };
        private readonly DateTimePicker priceTime = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy HH:mm:ss"
        };
        private readonly CheckBox discounted = new CheckBox { Text = "İndirimli", AutoSize = true };
        private DataGridView priceHistory;
        private Button savePrice, editPrice, resetPrice;
        private Label priceHint;
        private bool loadingPrices;
        private int editingPriceId;

        private TabPage BuildPriceTab()
        {
            var page = new TabPage("Fiyat Yönetimi") { BackColor = _pageBg, Padding = new Padding(8), AutoScroll = true };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
                MinimumSize = new Size(500,345), Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,132));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            page.Controls.Add(layout);
            var input = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=4, RowCount=4,
                BackColor=Color.White, Padding=new Padding(8,3,8,4) };
            foreach(int w in new[]{32,15,28,25}) input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,w));
            foreach(int h in new[]{25,33,25,33}) input.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            layout.Controls.Add(input,0,0);
            foreach(var pair in new[]{priceProduct,priceMarket})
            {
                pair.DropDownStyle=ComboBoxStyle.DropDownList;
                pair.AutoCompleteSource=AutoCompleteSource.ListItems;
                pair.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
                pair.IntegralHeight=false;
                pair.DropDownHeight=250;
                pair.SelectedIndexChanged+=(s,e)=> { if(!loadingPrices) LoadPriceHistory(); };
            }
            priceProduct.DropDownWidth=480;
            AddPriceField(input,"Ürün",priceProduct,0,0,2);
            AddPriceField(input,"Market",priceMarket,2,0,2);
            AddPriceField(input,"Paket fiyatı (TL)",priceAmount,0,2,1);
            AddPriceField(input,"Fiyat tarihi",priceTime,1,2,2);
            discounted.Anchor=AnchorStyles.Left;
            input.Controls.Add(discounted,3,3);

            var actions=new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=false, AutoScroll=true };
            savePrice=CreateButton("Fiyat ekle",_accentColor,Color.White);
            editPrice=CreateButton("Kaydı düzelt",_primaryColor,Color.White);
            resetPrice=CreateButton("Temizle",_neutralBg,_headingColor);
            savePrice.EnabledChanged+=(s,e)=>savePrice.BackColor=savePrice.Enabled?_accentColor:_neutralBg;
            editPrice.EnabledChanged+=(s,e)=>editPrice.BackColor=editPrice.Enabled?_primaryColor:_neutralBg;
            savePrice.Click+=(s,e)=>SavePriceRecord();
            resetPrice.Click+=(s,e)=>ResetPriceEntry();
            editPrice.Click+=(s,e)=>BeginCorrection();
            actions.Controls.AddRange(new Control[]{savePrice,editPrice,resetPrice});
            layout.Controls.Add(actions,0,1);
            var panel=CreateCardPanel();
            priceHint=new Label { Dock=DockStyle.Top, Height=32, ForeColor=_primaryColor, AutoEllipsis=true };
            priceHistory=CreateStyledGrid();
            foreach(var title in new[]{"Tarih","Paket fiyatı","Durum","Kayıt türü"})
                priceHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText=title,
                    AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill, FillWeight=title=="Tarih"?160:100,
                    SortMode=DataGridViewColumnSortMode.NotSortable });
            priceHistory.SelectionChanged+=(s,e)=>editPrice.Enabled=editingPriceId==0 && priceHistory.SelectedRows.Count==1;
            panel.Controls.Add(priceHistory);
            panel.Controls.Add(priceHint);
            layout.Controls.Add(panel,0,2);
            page.VisibleChanged+=(s,e)=> { if(page.Visible && editingPriceId==0) RefreshPriceChoices(); };
            return page;
        }

        private void AddPriceField(TableLayoutPanel panel,string text,Control field,int col,int row,int span)
        {
            var label=new Label { Text=text, Dock=DockStyle.Fill, ForeColor=_primaryColor, TextAlign=ContentAlignment.MiddleLeft };
            field.Dock=DockStyle.Fill;
            panel.Controls.Add(label,col,row);
            panel.Controls.Add(field,col,row+1);
            panel.SetColumnSpan(label,span);
            panel.SetColumnSpan(field,span);
        }

        private void RefreshPriceChoices()
        {
            int productId=_selectedProductId>0 ? _selectedProductId : (priceProduct.SelectedItem as ProductModel)?.ProductID ?? 0;
            int marketId=(priceMarket.SelectedItem as MarketModel)?.MarketID ?? 0;
            loadingPrices=true;
            try
            {
                var products=_repository.SearchProducts();
                var markets=_repository.GetMarkets();
                priceProduct.Items.Clear();
                priceMarket.Items.Clear();
                priceProduct.FormattingEnabled=true;
                priceProduct.Format-=FormatPriceProduct;
                priceProduct.Format+=FormatPriceProduct;
                priceProduct.Items.AddRange(products.ToArray());
                priceMarket.Items.AddRange(markets.ToArray());
                priceProduct.SelectedIndex=products.FindIndex(x=>x.ProductID==productId);
                priceMarket.SelectedIndex=markets.FindIndex(x=>x.MarketID==marketId);
            }
            catch(System.Data.SqlClient.SqlException ex) { SetStatus(AppSupport.Error(ex),true); return; }
            finally { loadingPrices=false; }
            LoadPriceHistory();
        }

        private void FormatPriceProduct(object sender,ListControlConvertEventArgs e)
        {
            if(e.ListItem is ProductModel p)
                e.Value=$"{p.ProductName} · {p.Brand} · {p.PackageSize:0.###} {p.Unit}";
        }

        private void ResetPriceEntry()
        {
            editingPriceId=0;
            priceProduct.Enabled=priceMarket.Enabled=true;
            priceHistory.Enabled=true;
            priceHistory.ClearSelection();
            priceHistory.CurrentCell=null;
            priceAmount.Value=0;
            discounted.Checked=false;
            priceTime.Value=DateTime.Now;
            savePrice.Text="Fiyat ekle";
            resetPrice.Text="Temizle";
            editPrice.Enabled=false;
            savePrice.Enabled=priceProduct.SelectedIndex>=0 && priceMarket.SelectedIndex>=0;
            priceHint.Text=savePrice.Enabled ? "Fiyat geçmişi   •   Düzeltmek için bir satır seçin." : "Ürün ve market seçin.";
            SetStatus("Yeni fiyat eklediğinizde önceki fiyatlar korunur.",false);
        }

        private void LoadPriceHistory()
        {
            priceHistory.Rows.Clear();
            ResetPriceEntry();
            if(!(priceProduct.SelectedItem is ProductModel p) || !(priceMarket.SelectedItem is MarketModel m)) return;
            try
            {
                foreach(var entry in priceRepo.GetHistory(p.ProductID,m.MarketID))
                {
                    int row=priceHistory.Rows.Add(entry.PriceDate.ToString("dd.MM.yyyy HH:mm:ss"),
                        entry.Price.ToString("N2",System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))+" TL",
                        entry.IsDiscounted?"İndirimli":"Normal",entry.Source=="Demo"?"Demo":"Manuel");
                    priceHistory.Rows[row].Tag=entry;
                }
                priceHistory.ClearSelection();
                priceHistory.CurrentCell=null;
                if(priceHistory.Rows.Count==0) priceHint.Text="Bu markette henüz fiyat yok. İlk fiyatı ekleyebilirsiniz.";
            }
            catch(System.Data.SqlClient.SqlException ex) { savePrice.Enabled=false; SetStatus(AppSupport.Error(ex),true); }
        }

        private void BeginCorrection()
        {
            if(priceHistory.SelectedRows.Count!=1 || !(priceHistory.SelectedRows[0].Tag is MarketPriceModel entry)) return;
            editingPriceId=entry.PriceID;
            priceProduct.Enabled=priceMarket.Enabled=priceHistory.Enabled=editPrice.Enabled=false;
            priceAmount.Value=entry.Price;
            priceTime.Value=entry.PriceDate;
            discounted.Checked=entry.IsDiscounted;
            savePrice.Text="Düzeltmeyi kaydet";
            resetPrice.Text="Vazgeç";
            priceHint.Text="Seçilen kaydı düzenliyorsunuz. Yeni bir fiyat eklenmeyecek.";
            SetStatus("Gerçek fiyat değişikliği için Vazgeç ardından Fiyat ekle seçeneğini kullanın.",false);
        }

        private void SavePriceRecord()
        {
            if(!(priceProduct.SelectedItem is ProductModel p) || !(priceMarket.SelectedItem is MarketModel m)) return;
            _errorProvider.SetError(priceTime, "");
            if(priceTime.Value>DateTime.Now) { _errorProvider.SetError(priceTime, "Gelecek tarihli fiyat girilemez."); SetStatus("Gelecek tarihli fiyat girilemez.",true); return; }
            var record=new MarketPriceModel { PriceID=editingPriceId,ProductID=p.ProductID,MarketID=m.MarketID,
                Price=priceAmount.Value,PriceDate=priceTime.Value,IsDiscounted=discounted.Checked };
            bool correction=editingPriceId>0;
            try
            {
                if(correction)
                {
                    if(!priceRepo.UpdatePrice(record)) { SetStatus("Kayıt bulunamadı. Listeyi yenileyin.",true); return; }
                }
                else priceRepo.AddPrice(record);
            }
            catch(Exception ex) when(ex is ArgumentException || ex is System.Data.SqlClient.SqlException)
            {
                SetStatus(ex is ArgumentException ? ex.Message : AppSupport.Error(ex),true);
                return;
            }
            LoadPriceHistory();
            if(savePrice.Enabled) SetStatus(correction?"Fiyat kaydı düzeltildi.":"Yeni fiyat eklendi. Önceki fiyatlar korundu.",false);
        }
    }
}
