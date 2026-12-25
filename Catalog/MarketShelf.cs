using System;
using System.IO;
using System.Net.Http;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ComBuy
{
    public partial class MainForm
    {
        internal void GoToPricesFromShelf() => _navigationButtons["Fiyat Karşılaştırma"].PerformClick();
    }
}

namespace ComBuy.Catalog
{
    public partial class UrunMarketForm
    {
        private WebView2 shelf;
        private Panel loading;
        private Label loadingText;
        private ProgressBar loadingProgress;
        private string lastPayload;
        private bool shelfReady, shelfLoaded;
        private string shelfState = "{}";
        private static readonly HttpClient FoodClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly string LocalFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComBuy");
        private const string ShelfUrl = "https://shelf.example/index.html";

        private void FitShelf()
        {
            if (shelf == null || shelf.IsDisposed) return;
            var host = Parent as Panel;
            if (host != null && shelfReady)
                host.AutoScrollMinSize = _adminView.Visible ? new Size(0,660) : Size.Empty;
            var zoom = shelf.Width < 980 ? .82 : .95;
            if (Math.Abs(shelf.ZoomFactor - zoom) > .01) shelf.ZoomFactor = zoom;
        }

        private async Task OpenShelf()
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(LocalFolder,"ShelfWeb"));
                if (IsDisposed || Disposing) return;
                await shelf.EnsureCoreWebView2Async(env);
                if (IsDisposed || Disposing) return;
                var core = shelf.CoreWebView2;
                var root = Path.GetDirectoryName(typeof(UrunMarketForm).Assembly.Location);
                core.SetVirtualHostNameToFolderMapping("shelf.example", Path.Combine(root,"Catalog","Shelf"), CoreWebView2HostResourceAccessKind.Deny);
                core.SetVirtualHostNameToFolderMapping("products.example", Path.Combine(root,"Assets","Products"), CoreWebView2HostResourceAccessKind.DenyCors);
                var photos = Path.Combine(LocalFolder,"Photos");
                Directory.CreateDirectory(photos);
                core.SetVirtualHostNameToFolderMapping("localproducts.example", photos, CoreWebView2HostResourceAccessKind.DenyCors);
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.NavigationStarting += (o,e) => e.Cancel = e.Uri != ShelfUrl;
                core.NewWindowRequested += (o,e) => e.Handled = true;
                core.WebMessageReceived += ShelfMessage;
                core.NavigationCompleted += (o,e) => { if (!e.IsSuccess) UseClassicCatalog(); };
                core.Navigate(ShelfUrl);
            }
            catch (Exception ex) { AppSupport.Log(ex); UseClassicCatalog(); }
        }

        private void UseClassicCatalog()
        {
            if (IsDisposed || Disposing) return;
            classicMode = true;
            loading.Hide();
            shelfReady = false;
            shelf.Visible = false;
            if (Parent is Panel host) host.AutoScrollMinSize = new Size(0,660);
            _heroBanner.Visible = _contentHost.Visible = true;
            if (shelfLoaded) LoadInitialCatalog();
            SetStatus("Klasik görünüm açık. Yeni katalog için WebView2 ve katalog dosyalarını kontrol edin.", true);
        }

        private void SendShelf(object value)
        {
            if (shelfReady && !IsDisposed && !Disposing && !shelf.IsDisposed)
                shelf.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(value));
        }

        private void RefreshShelf(bool restore = false)
        {
            if (!shelfReady || !shelfLoaded) return;
            var markets = _allMarkets.Select(m => new { id=m.MarketID, name=m.MarketName, city=m.City }).ToArray();
            var items = _allCatalogProducts.Select((v,i) => new {
                key=i, id=v.Product.ProductID, code=v.Product.Barcode, name=v.Product.ProductName,
                brand=v.Product.Brand, category=v.Product.CategoryName, amount=v.FormattedAmount,
                local = !string.IsNullOrEmpty(v.Product.Barcode) && v.Product.Barcode.All(char.IsDigit) &&
                    File.Exists(Path.Combine(LocalFolder,"Photos",v.Product.Barcode+".jpg")),
                offers=v.Offers.Select(f => new { market=f.MarketID, price=f.Price, sale=f.IsDiscounted }).ToArray()
            }).ToArray();
            var json = new JavaScriptSerializer();
            var payload = json.Serialize(new { markets, items });
            if (payload == lastPayload)
            {
                if (restore) SendShelf(new { kind = "restore", state = shelfState });
                return;
            }
            shelf.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { kind = "catalog", markets, items, state = shelfState }));
            lastPayload = payload;
        }

        private void ShelfMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != ShelfUrl || IsDisposed) return;
            string message = e.TryGetWebMessageAsString();
            if (message == "painted") { loading.Hide(); return; }
            if (message == "ready") { shelfReady=true; FitShelf(); RefreshShelf(); return; }
            if (message.StartsWith("state:")) { shelfState=message.Substring(6); return; }
            if (message == "step") { SaveCatalogStep(); return; }
            if (message == "back") { (TopLevelControl as MainForm)?.Back(); return; }
            if (message == "prices")
            {
                BeginInvoke(new Action(() => { if (!IsDisposed) (TopLevelControl as MainForm)?.GoToPricesFromShelf(); }));
                return;
            }
            var parts = message.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1],out var index) || index < 0 || index >= _allCatalogProducts.Count) return;
            var item = _allCatalogProducts[index];
            if (parts[0]=="add" && item.Product.ProductID>0)
                BeginInvoke(new Action(() => { if (!IsDisposed) ExecuteAction(() => PickShelfList(item)); }));
            if (parts[0]=="food") _ = ReadFood(item.Product.Barcode);
        }

        private void PickShelfList(CatalogProductView item)
        {
            var lists = _shoppingRepo.GetLists().Where(x=>!x.IsCompleted).ToList();
            if (lists.Count == 0)
            {
                MessageBox.Show(this, "Önce Alışveriş Listem ekranından bir liste oluştur veya tamamlanmış bir listeyi yeniden aç.", "Açık liste yok");
                return;
            }
            using (var dialog = new Form { Text="Listeye ekle", ClientSize=new Size(424,200),
                FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
                MaximizeBox=false, MinimizeBox=false, ShowInTaskbar=false, BackColor=Color.White, Font=Font })
            {
                var choice=new ComboBox { Bounds=new Rectangle(20,88,384,32), DropDownStyle=ComboBoxStyle.DropDownList,
                    DisplayMember="ListName", AccessibleName="Açık alışveriş listesi" };
                choice.Items.AddRange(lists.Cast<object>().ToArray());
                choice.SelectedIndex=Math.Max(0,lists.FindIndex(x=>x.ListID==_activeListId));
                var ok=CreateButton("Listeye ekle",_accentColor,Color.White);
                var cancel=CreateButton("Vazgeç",_neutralBg,_primaryColor);
                ok.Location=new Point(282,141);
                cancel.Location=new Point(20,141);
                ok.DialogResult=DialogResult.OK;
                cancel.DialogResult=DialogResult.Cancel;
                dialog.AcceptButton=ok;
                dialog.CancelButton=cancel;
                dialog.Controls.AddRange(new Control[]{choice,ok,cancel,
                    new Label {Text=item.Product.ProductName,Bounds=new Rectangle(20,15,384,42),
                        ForeColor=_primaryColor,Font=new Font("Segoe UI",11,FontStyle.Bold),AutoEllipsis=true},
                    new Label {Text="Alışveriş listesi seç",Bounds=new Rectangle(20,63,384,23)}});
                if (dialog.ShowDialog(this)!=DialogResult.OK || !(choice.SelectedItem is Shopping.ShoppingListModel list)) return;
                _shoppingRepo.AddItem(list.ListID,item.Product.ProductID,1);
                _activeListId=list.ListID;
                SetStatus(item.Product.ProductName+" → "+list.ListName+" listesine eklendi.",false);
            }
        }

        private async Task ReadFood(string code)
        {
            if (string.IsNullOrEmpty(code) || !System.Text.RegularExpressions.Regex.IsMatch(code, @"^[0-9]{8,14}$"))
            { SendShelf(new {kind="food",code, data=""}); return; }
            string json = "", cache = Path.Combine(LocalFolder, "Nutrition",code+".json");
            bool cached = false;
            try
            {
                var bundled = Path.Combine(Path.GetDirectoryName(typeof(UrunMarketForm).Assembly.Location), "Catalog","Shelf","Food",code+".json");
                if (File.Exists(bundled))
                {
                    json=File.ReadAllText(bundled);
                    cached=true;
                }
                else if (File.Exists(cache) && File.GetLastWriteTimeUtc(cache)>DateTime.UtcNow.AddDays(-7))
                {
                    json=File.ReadAllText(cache);
                    cached=true;
                }
                else
                {
                    using (var req=new HttpRequestMessage(HttpMethod.Get,
                        "https://world.openfoodfacts.org/api/v2/product/"+code+".json?fields=ingredients_text_tr,ingredients_text,allergens_tags,nutriments,nutriscore_grade"))
                    {
                        req.Headers.UserAgent.ParseAdd("ComBuy/1.0 (https://github.com/nisanuraydin/ComBuy)");
                        using (var res=await FoodClient.SendAsync(req))
                        {
                            res.EnsureSuccessStatusCode();
                            var response=await res.Content.ReadAsStringAsync();
                            var result=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(response);
                            if (result != null && result.ContainsKey("product") && response.Length < 150000)
                            {
                                json=response;
                                Directory.CreateDirectory(Path.GetDirectoryName(cache));
                                File.WriteAllText(cache,json,Encoding.UTF8);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppSupport.Log(ex);
                if (json.Length==0 && File.Exists(cache))
                {
                    try { json=File.ReadAllText(cache); cached=true; }
                    catch (Exception err) { AppSupport.Log(err); }
                }
            }
            SendShelf(new { kind="food", code, data=json, cached });
        }
    }
}
