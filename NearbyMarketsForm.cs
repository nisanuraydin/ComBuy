using System.Device.Location;
using System;
using System.Diagnostics;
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
        private bool ready;
        private string payload;
        public class Pin
        {
            public string name { get; set; }
            public string address { get; set; }
            public double[] point { get; set; }
            public string label { get; set; }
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
                core.Settings.UserAgent += " ComBuy/0.1";
                core.WebMessageReceived += (s, e) =>
                {
                    if (e.Source != "https://combuy.example/index.html") return;
                    var value = e.TryGetWebMessageAsString();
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
                Debug.WriteLine(ex);
                if (!IsDisposed) map.Visible = false;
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
            if (ready) map.CoreWebView2.PostWebMessageAsJson(payload);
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
            actions.Controls.AddRange(new Control[] { district, search, locate });
            locate.Click += async (s, e) => await Locate();
            district.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; search.PerformClick(); } };
            status.Height = 34;
            map.Dock = DockStyle.Fill;
            var host = new Panel { Dock = DockStyle.Fill };
            host.Controls.Add(map);
            host.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Harita için Edge WebView2 gerekli.", TextAlign = ContentAlignment.MiddleCenter });
            Controls.Add(host);
            UpdateMap(CenterLat, CenterLon);
            Load += async (s, e) => await StartMap();
            Controls.Add(status);
            Controls.Add(actions);
            search.Click += async (s, e) => await FindDistrict();
            Load += async (s, e) => await LoadMarkets();
            Disposed += (s, e) => { stop.Cancel(); stop.Dispose(); };
        }


        private readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        private readonly TextBox district = new TextBox { Width = 168, MaxLength = 70, AccessibleName = "Bandırma mahallesi", Margin = new Padding(3, 7, 3, 3) };

        private static string Key(string value)
        {
            var text = (value ?? "").Trim().ToLowerInvariant().Replace('ı','i').Replace('ş','s').Replace('ğ','g')
                .Replace('ç','c').Replace('ü','u').Replace('ö','o').Replace("İ","i");
            return System.Text.RegularExpressions.Regex.Replace(text, @"\s+(mahalles[iı]|mah|mh)\.?$", "").Replace(" ", "");
        }

        private async Task FindDistrict()
        {
            var query = district.Text.Trim();
            var key = Key(query);
            if (key.Length < 2) { status.Text = "Bandırma’da bir mahalle adı yaz. Örneğin 17 Eylül"; return; }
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
                if (!IsDisposed) status.Text = "Mahalle aranamadı. Bağlantını kontrol et.";
            }
            finally { if (!IsDisposed) actions.Enabled = true; }
        }

        private async Task Locate()
        {
            if (MessageBox.Show(this, "Windows konumun bir kez alınacak. Yaklaşık koordinatların Photon’a, harita bölgen OpenStreetMap’e gönderilecek. Devam edilsin mi?",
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
                Debug.WriteLine(ex);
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
                request.Headers.UserAgent.ParseAdd("ComBuy/0.1 (https://github.com/nisanuraydin/ComBuy)");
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
                               label = chain + " · " + meters.ToString("N0") + " m",
                               address = string.Join(" · ", new[] { p.locality, p.street, p.housenumber }.Where(x => !string.IsNullOrWhiteSpace(x)))
                           };
                var items = rows.ToArray();
                UpdateMap(lat, lon, items);
                status.Text = title + "  ·  " + (items.Length == 0 ? "Eşleşen şube bulunamadı" : items.Length + " şube") +
                    "  ·  2 km içinde, kuş uçuşu";
            }
            catch (Exception ex) when (NetworkError(ex))
            {
                if (!IsDisposed) status.Text = "Marketler alınamadı. Bağlantını kontrol edip tekrar dene.";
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

