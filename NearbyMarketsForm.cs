using System.Device.Location;
using System;
using System.IO;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ComBuy
{
    public sealed class NearbyMarketsForm : Form
    {
        private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private const double CenterLat = 40.353, CenterLon = 27.972;
        private readonly Button search = new Button { Text = "Marketleri bul", Width = 135, Height = 34,
            BackColor = Color.Teal, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        private readonly Label status = new Label { Dock = DockStyle.Top, Height = 48, TextAlign = ContentAlignment.MiddleLeft };

        private readonly Microsoft.Web.WebView2.WinForms.WebView2 map = new Microsoft.Web.WebView2.WinForms.WebView2();
        private readonly Panel offline = new Panel { Visible = false, Dock = DockStyle.Fill, BackColor = Color.FromArgb(242,247,251) };
        private readonly ErrorProvider errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        private bool ready, mapFailed, searchFailed, tilesReady;
        private readonly System.Windows.Forms.Timer mapTimeout = new System.Windows.Forms.Timer { Interval = 15000 };
        private readonly ProgressBar progress = new ProgressBar {
            Dock = DockStyle.Top, Height = 5, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 25
        };
        private string payload;
        private Snapshot latest;
        private readonly Button retry = new Button { Text = "Yeniden dene", AutoSize = true, Visible = false,
            Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(218,246,240) };
        private readonly Label heading = new Label { Dock = DockStyle.Top, Height = 54,
            BackColor = Color.FromArgb(220,245,239), Padding = new Padding(12,0,12,0),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(0,89,80) };
        private readonly DataGridView results = new DataGridView {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BorderStyle = BorderStyle.None, BackgroundColor = Color.White, EnableHeadersVisualStyles = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ColumnHeadersHeight = 38,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Color.FromArgb(226,233,241)
        };

        public sealed class Snapshot
        {
            public string Center { get; set; }
            public DateTime SavedUtc { get; set; }
            public Pin[] Stores { get; set; }
        }

        private static string CacheFile => Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "ComBuy", "nearby-v1.json");

        private static Snapshot ReadCache()
        {
            try
            {
                var file = new FileInfo(CacheFile);
                if (!file.Exists || file.Length > 1024 * 1024) return null;
                using (var stream = file.OpenRead())
                {
                    var value = (Snapshot)new DataContractJsonSerializer(typeof(Snapshot)).ReadObject(stream);
                    if (value?.Stores == null || value.Stores.Length == 0 || value.Stores.Length > 50 ||
                        value.SavedUtc == default(DateTime) || string.IsNullOrWhiteSpace(value.Center) ||
                        value.Stores.Any(p => p?.point?.Length != 2 || string.IsNullOrWhiteSpace(p.name)
                            || p.Meters < 0 || p.Meters > 2000)) return null;
                    return value;
                }
            }
            catch (Exception ex) { AppSupport.Log(ex); return null; }
        }

        private static bool SaveCache(Snapshot value)
        {
            string temp = CacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CacheFile));
                using (var stream = File.Create(temp))
                    new DataContractJsonSerializer(typeof(Snapshot)).WriteObject(stream, value);
                if (File.Exists(CacheFile)) File.Replace(temp, CacheFile, null);
                else File.Move(temp, CacheFile);
                return true;
            }
            catch (Exception ex) { AppSupport.Log(ex); return false; }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception ex) { AppSupport.Log(ex); }
            }
        }

        private void BuildResults()
        {
            results.ColumnHeadersDefaultCellStyle.BackColor = ForeColor;
            results.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            results.ColumnHeadersDefaultCellStyle.SelectionBackColor = ForeColor;
            results.DefaultCellStyle.Padding = new Padding(9, 4, 8, 4);
            results.DefaultCellStyle.SelectionBackColor = Color.FromArgb(229,241,252);
            results.DefaultCellStyle.SelectionForeColor = ForeColor;
            results.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            results.RowTemplate.MinimumHeight = 45;
            results.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
            results.Columns.Add("market", "Market");
            results.Columns.Add("address", "Şube adresi");
            results.Columns.Add("distance", "Mesafe");
            results.Columns[1].FillWeight = 225;
            foreach (DataGridViewColumn column in results.Columns)
                column.SortMode = DataGridViewColumnSortMode.NotSortable;
            offline.Controls.Add(results);
            offline.Controls.Add(heading);
            offline.Controls.Add(new Label { Text = "© OpenStreetMap katkıda bulunanlar  •  Photon",
                Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleRight });
        }

        private void WaitForMap()
        {
            tilesReady = false;
            map.Visible = true;
            offline.Visible = true;
            offline.BringToFront();
            retry.Visible = false;
            progress.Visible = true;
            mapTimeout.Stop();
            mapTimeout.Start();
        }

        private void RevealMap()
        {
            if (!tilesReady || mapFailed || searchFailed || IsDisposed) return;
            mapTimeout.Stop();
            progress.Visible = false;
            offline.Visible = false;
            retry.Visible = false;
            map.Visible = true;
            map.BringToFront();
        }

        private void ShowResults(bool loading = false)
        {
            if (IsDisposed || Disposing) return;
            var data = loading ? latest : searchFailed ? ReadCache() ?? latest : latest;
            if (loading)
            {
                if (data == null)
                {
                    data = ReadCache();
                    if (data?.Center != "Bandırma merkezi") data = null;
                }
                offline.Visible = true;
                offline.BringToFront();
            }
            else
            {
                mapTimeout.Stop();
                progress.Visible = false;
                map.Visible = false;
                offline.Visible = true;
                offline.BringToFront();
                retry.Visible = true;
                status.Text = searchFailed ? "Bağlantı kurulamadı. Canlı sonuçlar alınamadı." :
                    "Harita yüklenemedi. Şubeler liste olarak gösteriliyor.";
            }
            results.Rows.Clear();
            if (data == null)
            {
                heading.Text = loading ? "Bandırma haritası hazırlanıyor…" : searchFailed ? "Henüz kayıtlı şube yok. İnternete bağlanıp yeniden dene." :
                    "Şubeler aranıyor…";
                return;
            }
            heading.Text = (searchFailed || latest == null ? "Son kayıt  •  " : "Arama sonucu  •  ") + data.Center +
                "  •  " + data.SavedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm") +
                Environment.NewLine + data.Stores.Length + " şube  •  Arama anındaki merkezden kuş uçuşu mesafe";
            foreach (var store in data.Stores)
                results.Rows.Add(store.name, string.IsNullOrWhiteSpace(store.address) ?
                    string.Format(CultureInfo.InvariantCulture, "{0:F5}, {1:F5}", store.point[0], store.point[1]) :
                    store.address, store.Meters.ToString("N0", CultureInfo.GetCultureInfo("tr-TR")) + " m");
            results.ClearSelection();
        }

        private void MapUnavailable()
        {
            if (IsDisposed) return;
            mapFailed = true;
            ShowResults();
        }

        private void NetworkChanged(object sender, System.Net.NetworkInformation.NetworkAvailabilityEventArgs e)
        {
            if (e.IsAvailable || !IsHandleCreated || IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    searchFailed = true;
                    ShowResults();
                }));
            }
            catch (InvalidOperationException) { /* The page closed during the notification. */ }
        }

        private void SearchUnavailable(Exception error)
        {
            if (IsDisposed || stop.IsCancellationRequested) return;
            AppSupport.Log(error);
            searchFailed = true;
            ShowResults();
        }

        public class Pin
        {
            public string name { get; set; }
            public string address { get; set; }
            public double[] point { get; set; }
            public string label { get; set; }
            public int Meters { get; set; }
        }

        private async Task StartMap()
        {
            try
            {
                var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComBuy", "MapCache");
                var env = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, folder);
                if (IsDisposed) return;
                await map.EnsureCoreWebView2Async(env);
                if (IsDisposed) return;
                var core = map.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("combuy.example",
                    System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(NearbyMarketsForm).Assembly.Location), "MarketMap"),
                    Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Deny);
                core.Settings.UserAgent += " ComBuy/1.0";
                core.NavigationCompleted += (s,e) => { if (!e.IsSuccess) MapUnavailable(); };
                core.WebMessageReceived += (s, e) =>
                {
                    if (e.Source != "https://combuy.example/index.html") return;
                    var value = e.TryGetWebMessageAsString();
                    if (value == "offline") { MapUnavailable(); return; }
                    if (value == "tiles")
                    {
                        tilesReady = true;
                        RevealMap();
                        return;
                    }
                    if (value == "ready")
                    {
                        ready = true;
                        if (payload != null) core.PostWebMessageAsJson(payload);
                    }
                };
                core.Navigate("https://combuy.example/index.html");
            }
            catch (Exception ex)
            {
                AppSupport.Log(ex);
                MapUnavailable();
            }
        }

        private void UpdateMap(double lat, double lon, params Pin[] branches)
        {
            var pins = new[] { new Pin { point = new[] { lat, lon } } }
                .Concat(branches).ToArray();
            using (var buffer = new System.IO.MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Pin[])).WriteObject(buffer, pins);
                payload = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
            }
            if (ready && !mapFailed) map.CoreWebView2.PostWebMessageAsJson(payload);
        }

        private static string ChainName(string name)
        {
            switch (name.Trim().Replace(" ", "").Replace('İ', 'I').Replace('ı', 'I').ToUpperInvariant())
            {
                case "MIGROS": case "MIGROSJET": case "MMIGROS": case "MMMIGROS": case "MMMMIGROS": case "5MMIGROS": return "Migros";
                case "A101": case "A101YENIMAĞAZACILIK": return "A101";
                case "BIM": return "BİM";
                case "ŞOK": case "SOK": case "ŞOKMARKET": return "ŞOK";
                case "CARREFOUR": case "CARREFOURSA": case "CARREFOURSAMINI": return "CarrefourSA";
                default: return null;
            }
        }

        public NearbyMarketsForm()
        {
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            ForeColor = Color.FromArgb(0, 40, 100);
            Padding = new Padding(16);
            var locate = new Button { Text = "Konumumu kullan", Width = 158, Height = 34, BackColor = ForeColor,
                ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            search.Text = "Mahalle ara";
            search.Width = 116;
            actions.Controls.AddRange(new Control[] { district, search, locate, retry });
            retry.Click += async (s, e) =>
            {
                if (mapFailed || searchFailed)
                {
                    ready = mapFailed = false;
                    WaitForMap();
                    if (map.CoreWebView2 != null) map.CoreWebView2.Reload();
                    else await StartMap();
                }
                if (IsDisposed) return;
                if (district.Text.Trim().Length >= 2) await FindDistrict();
                else await LoadMarkets();
            };
            errors.ContainerControl = this;
            errors.SetIconAlignment(district, ErrorIconAlignment.MiddleRight);
            district.TextChanged += (s,e) =>
            {
                errors.SetError(district, "");
                if (status.Text == DistrictHint) status.Text = previousStatus;
            };
            district.KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) { district.Clear(); e.SuppressKeyPress = true; } };
            locate.Click += async (s, e) => await Locate();
            district.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; search.PerformClick(); } };
            status.Height = 38;
            map.DefaultBackgroundColor = offline.BackColor;
            map.Dock = DockStyle.Fill;
            mapTimeout.Tick += (s,e) => { if (Visible) MapUnavailable(); };
            var host = new Panel { Dock = DockStyle.Fill };
            BuildResults();
            offline.Controls.Add(progress);
            host.Controls.Add(offline);
            host.Controls.Add(map);
            ShowResults(true);
            Controls.Add(host);
            UpdateMap(CenterLat, CenterLon);
            Load += async (s, e) =>
            {
                System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += NetworkChanged;
                if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
                {
                    mapFailed = searchFailed = true;
                    ShowResults();
                    return;
                }
                WaitForMap();
                await Task.WhenAll(StartMap(), LoadMarkets());
            };
            Controls.Add(status);
            Controls.Add(actions);
            search.Click += async (s, e) => await FindDistrict();
            Disposed += (s, e) =>
            {
                System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged -= NetworkChanged;
                mapTimeout.Dispose();
                stop.Cancel();
                stop.Dispose();
                errors.Dispose();
            };
        }


        private readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        private readonly TextBox district = new TextBox { Width = 168, MaxLength = 70, AccessibleName = "Bandırma mahallesi", Margin = new Padding(3, 7, 18, 3) };

        private static string Key(string value)
        {
            var text = (value ?? "").Trim().ToLowerInvariant().Replace('ı','i').Replace('ş','s').Replace('ğ','g')
                .Replace('ç','c').Replace('ü','u').Replace('ö','o').Replace("İ","i");
            return System.Text.RegularExpressions.Regex.Replace(text, @"\s+(mahalles[iı]|mah|mh)\.?$", "").Replace(" ", "");
        }

        private const string DistrictHint = "Bandırma’da bir mahalle adı yaz. Örneğin 17 Eylül";
        private string previousStatus = "";

        private async Task FindDistrict()
        {
            var query = district.Text.Trim();
            var key = Key(query);
            if (key.Length < 2) { errors.SetError(district, "En az iki karakter girin."); if (status.Text != DistrictHint) previousStatus = status.Text; status.Text = DistrictHint; return; }
            actions.Enabled = false;
            status.Text = "Mahalle aranıyor…";
            try
            {
                var url = "https://photon.komoot.io/api/?limit=20&lat=40.353&lon=27.972&bbox=27.82,40.23,28.12,40.45&q=" +
                    Uri.EscapeDataString(query + " Bandırma");
                var result = await Fetch(url);
                if (IsDisposed) return;
                var place = result.features.Where(f => f?.geometry?.coordinates?.Length == 2 && f.properties != null)
                    .OrderByDescending(f => f.properties.type == "district" || f.properties.type == "locality")
                    .FirstOrDefault(f => ((f.properties.type == "district" || f.properties.type == "locality") && Key(f.properties.name) == key)
                        || Key(f.properties.locality) == key || Key(f.properties.district) == key);
                if (place == null) { status.Text = "Bandırma’da mahalle bulunamadı. Harita değişmedi."; return; }
                var c = place.geometry.coordinates;
                await LoadMarkets(c[1], c[0], query, key);
            }
            catch (Exception ex) when (NetworkError(ex))
            {
                SearchUnavailable(ex);
            }
            finally { if (!IsDisposed) actions.Enabled = true; }
        }

        private async Task Locate()
        {
            if (MessageBox.Show(this, "Windows konumun bir kez alınacak. Yaklaşık koordinatların Photon’a, harita bölgen OpenStreetMap’e gönderilecek. Şubeler ve hesaplanan mesafeler bu bilgisayarda saklanacak. Devam edilsin mi?",
                "Konumumu kullan", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            actions.Enabled = false;
            status.Text = "Windows konumu bekleniyor…";
            try
            {
                GeoCoordinate position;
                using (var watcher = new GeoCoordinateWatcher(GeoPositionAccuracy.Default))
                {
                    watcher.Start();
                    for (int n = 0; n < 60 && watcher.Status != GeoPositionStatus.Ready &&
                        watcher.Status != GeoPositionStatus.Disabled; n++)
                        await Task.Delay(250, stop.Token);
                    position = watcher.Status == GeoPositionStatus.Ready ? watcher.Position.Location : GeoCoordinate.Unknown;
                }
                if (IsDisposed) return;
                if (position.IsUnknown) { status.Text = "Konum alınamadı. Windows konum iznini kontrol et veya mahalle ara."; return; }
                district.Clear();
                await LoadMarkets(Math.Round(position.Latitude, 3), Math.Round(position.Longitude, 3), "Konumum");
            }
            catch (Exception ex)
            {
                AppSupport.Log(ex);
                if (!IsDisposed) status.Text = "Konum alınamadı. Mahalle adıyla arayabilirsin.";
            }
            finally { if (!IsDisposed) actions.Enabled = true; }
        }

        private static bool NetworkError(Exception ex) => ex is HttpRequestException || ex is OperationCanceledException ||
            ex is System.Runtime.Serialization.SerializationException || ex is System.IO.IOException || ex is System.Xml.XmlException;

        private async Task<Result> Fetch(string url)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                request.Headers.UserAgent.ParseAdd("ComBuy/1.0 (https://github.com/nisanuraydin/ComBuy)");
                using (var response = await Client.SendAsync(request, stop.Token))
                {
                    response.EnsureSuccessStatusCode();
                    using (var stream = await response.Content.ReadAsStreamAsync())
                    {
                        var data = (Result)new DataContractJsonSerializer(typeof(Result)).ReadObject(stream);
                        if (data?.features == null) throw new System.Runtime.Serialization.SerializationException();
                        return data;
                    }
                }
            }
        }

        private async Task LoadMarkets(double lat = CenterLat, double lon = CenterLon, string title = "Bandırma merkezi", string area = null)
        {
            actions.Enabled = false;
            status.Text = "Marketler aranıyor…";
            var url = string.Format(CultureInfo.InvariantCulture,
                "https://photon.komoot.io/reverse?lat={0}&lon={1}&radius=2&limit=50&osm_tag=shop:supermarket&osm_tag=shop:convenience", lat, lon);
            try
            {
                var data = await Fetch(url);
                if (IsDisposed) return;

                var rows = from f in data.features
                           let p = f?.properties
                           let c = f?.geometry?.coordinates
                           where p?.osm_key == "shop" && (p.osm_value == "supermarket" || p.osm_value == "convenience")
                               && !string.IsNullOrWhiteSpace(p.name) && c != null && c.Length == 2
                           where area == null || Key(p.locality) == area || (string.IsNullOrEmpty(p.locality) && Key(p.district) == area)
                           let chain = ChainName(p.name)
                           where chain != null
                           let meters = Distance(lat, lon, c[1], c[0])
                           where meters <= 2000
                           orderby meters
                           select new Pin
                           {
                               point = new[] { c[1], c[0] },
                               name = chain,
                        Meters = (int)Math.Round(meters),
                               label = chain + " · " + meters.ToString("N0") + " m",
                               address = string.Join(" · ", new[] { p.locality, p.street, p.housenumber }.Where(x => !string.IsNullOrWhiteSpace(x)))
                           };
                var items = rows.ToArray();
                latest = new Snapshot { Center = title == "Konumum" ? "Önceki konum araması" : title,
                    SavedUtc = DateTime.UtcNow, Stores = items };
                bool saved = items.Length == 0 || SaveCache(latest);
                searchFailed = false;
                if (mapFailed) { ShowResults(); return; }
                UpdateMap(lat, lon, items);
                if (tilesReady) RevealMap();
                else ShowResults(true);
                status.Text = title + "  ·  " + (items.Length == 0 ? "Eşleşen şube bulunamadı" : items.Length + " şube") +
                    "  ·  2 km içinde, kuş uçuşu" + (saved ? "" : "  •  Kayıt yapılamadı");
            }
            catch (Exception ex) when (NetworkError(ex))
            {
                SearchUnavailable(ex);
            }
            finally { if (!IsDisposed) actions.Enabled = true; }
        }

        private static double Distance(double lat, double lon, double y, double x)
        {
            const double rad = Math.PI / 180;
            double a = Math.Pow(Math.Sin((y - lat) * rad / 2), 2) +
                Math.Cos(lat * rad) * Math.Cos(y * rad) * Math.Pow(Math.Sin((x - lon) * rad / 2), 2);
            return 12742000 * Math.Asin(Math.Sqrt(Math.Min(1, a)));
        }

        public class Result { public Feature[] features { get; set; } }
        public class Feature { public PropertiesData properties { get; set; } public Geometry geometry { get; set; } }
        public class Geometry { public double[] coordinates { get; set; } }
        public class PropertiesData
        {
            public string name { get; set; }
            public string osm_key { get; set; }
            public string osm_value { get; set; }
            public string locality { get; set; }
            public string type { get; set; }
            public string district { get; set; }
            public string street { get; set; }
            public string housenumber { get; set; }
        }
    }
}

