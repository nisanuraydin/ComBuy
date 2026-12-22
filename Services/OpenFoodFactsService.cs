using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ComBuy.Services
{
    [DataContract]
    public sealed class ApiProductModel
    {
        [DataMember(Name = "image_front_small_url", EmitDefaultValue = false)]
        public string PhotoUrl { get; internal set; }

        [DataMember(Name = "image_small_url", EmitDefaultValue = false)]
        public string OtherPhotoUrl { get; internal set; }

        [DataMember(Name = "code")]
        public string Barcode { get; internal set; }

        [DataMember(Name = "product_name")]
        public string Name { get; internal set; }

        [DataMember(Name = "brands")]
        public string Brands { get; internal set; }

        [DataMember(Name = "quantity")]
        public string Quantity { get; internal set; }

        // SQL paket boyutunu kg, L veya adet olarak üç ondalık basamakla saklar.
        public static bool TryGetPackage(string quantity, out string unit, out decimal size)
        {
            unit = null;
            size = 0m;
            var match = Regex.Match(quantity ?? "",
                @"^\s*(?:(\d{1,5})\s*[x×]\s*)?(\d{1,9}(?:[.,]\d{1,6})?)\s*(kg|g|gr|ml|cl|l|lt|adet)\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success) return false;

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var count = match.Groups[1].Success ? int.Parse(match.Groups[1].Value, culture) : 1;
            var total = count * decimal.Parse(match.Groups[2].Value.Replace(',', '.'), culture);
            string normalized;
            switch (match.Groups[3].Value.ToLowerInvariant())
            {
                case "g": case "gr": total /= 1000m; normalized = "kg"; break;
                case "kg": normalized = "kg"; break;
                case "ml": total /= 1000m; normalized = "L"; break;
                case "cl": total /= 100m; normalized = "L"; break;
                case "l": case "lt": normalized = "L"; break;
                default:
                    if (total != decimal.Truncate(total)) return false;
                    normalized = "adet";
                    break;
            }
            if (total <= 0 || total > 100000m || decimal.Round(total, 3) != total) return false;
            unit = normalized;
            size = total;
            return true;
        }
    }

    public static class SavedApiProducts
    {
        private static readonly string FileName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComBuy", "products.json");

        internal static readonly string BundleRoot = Path.GetDirectoryName(typeof(SavedApiProducts).Assembly.Location);

        private static ApiProductModel[] ReadCatalog(string path)
        {
            if (!File.Exists(path)) return Array.Empty<ApiProductModel>();
            using (var input = File.OpenRead(path))
                return (ApiProductModel[])new DataContractJsonSerializer(typeof(ApiProductModel[])).ReadObject(input);
        }

        public static ApiProductModel[] Load()
        {
            return LoadWithLocalFile(FileName);
        }

        internal static ApiProductModel[] LoadWithLocalFile(string localFile)
        {
            var products = new System.Collections.Generic.Dictionary<string, ApiProductModel>();
            foreach (var path in new[] { Path.Combine(BundleRoot, "Data", "products.json"), localFile })
                foreach (var item in ReadCatalog(path))
                    if (!string.IsNullOrWhiteSpace(item.Barcode)) products[item.Barcode] = item;
            return new System.Collections.Generic.List<ApiProductModel>(products.Values).ToArray();
        }

        public static void Merge(ApiProductModel[] items)
        {
            var products = new System.Collections.Generic.Dictionary<string, ApiProductModel>();
            foreach (var group in new[] { ReadCatalog(FileName), items })
                foreach (var item in group)
                    if (!string.IsNullOrWhiteSpace(item.Barcode)) products[item.Barcode] = item;
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            var temp = FileName + "." + Guid.NewGuid() + ".tmp";
            try
            {
                using (var output = File.Create(temp))
                    new DataContractJsonSerializer(typeof(ApiProductModel[])).WriteObject(output,
                        new System.Collections.Generic.List<ApiProductModel>(products.Values).ToArray());
                if (File.Exists(FileName)) File.Replace(temp, FileName, null);
                else File.Move(temp, FileName);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static bool Matches(ApiProductModel item, string text)
        {
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
            foreach (var value in new[] { item.Name, item.Brands, item.Barcode })
                if (tr.IndexOf(value ?? "", text.Trim(), System.Globalization.CompareOptions.IgnoreCase) >= 0)
                    return true;
            return false;
        }
    }

    public sealed class OpenFoodFactsService
    {
        private static readonly HttpClient Client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 1024 * 1024
        };

        [DataContract]
        private sealed class ProductResponse
        {
            [DataMember(Name = "product")]
            public ApiProductModel Product { get; set; }
        }

        [DataContract]
        private sealed class SearchResponse
        {
            [DataMember(Name = "hits")]
            public SearchHit[] Hits { get; set; }
        }

        [DataContract]
        private sealed class SearchHit
        {
            [DataMember(Name = "code")] public string Code { get; set; }
            [DataMember(Name = "product_name")] public string Name { get; set; }
            [DataMember(Name = "quantity")] public string Quantity { get; set; }
            [DataMember(Name = "brands")] public string[] Brands { get; set; }
        }

        private static string PhotoPath(string barcode)
        {
            if (barcode == null || !Regex.IsMatch(barcode, @"\A(?:[0-9]{8}|[0-9]{12,14})\z"))
                return null;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ComBuy", "Photos", barcode + ".jpg");
        }

        public static System.Drawing.Image ReadPhoto(string barcode)
        {
            var path = PhotoPath(barcode);
            if (path == null) return null;
            return ReadPhotoFile(path);
        }

        internal static System.Drawing.Image ReadPhotoFile(string path)
        {
            if (!File.Exists(path))
                path = Path.Combine(SavedApiProducts.BundleRoot, "Assets", "Products", Path.GetFileName(path));
            if (!File.Exists(path)) return null;
            try
            {
                using (var source = System.Drawing.Image.FromFile(path))
                    return new System.Drawing.Bitmap(source);
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
                ex is UnauthorizedAccessException || ex is OutOfMemoryException) { return null; }
        }

        public async Task<bool> CachePhotoAsync(ApiProductModel item)
        {
            var path = PhotoPath(item.Barcode);
            if (path == null) return false;
            if (File.Exists(path) || File.Exists(Path.Combine(SavedApiProducts.BundleRoot, "Assets", "Products", item.Barcode + ".jpg"))) return true;
            try
            {
                var details = item.PhotoUrl != null || item.OtherPhotoUrl != null
                    ? item : await GetProductAsync(item.Barcode).ConfigureAwait(false);
                if (!Uri.TryCreate(details?.PhotoUrl ?? details?.OtherPhotoUrl, UriKind.Absolute, out var uri)
                    || uri.Scheme != "https" || uri.Host != "images.openfoodfacts.org") return false;

                using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
                {
                    request.Headers.UserAgent.ParseAdd("ComBuy/0.1 (https://github.com/nisanuraydin/ComBuy)");
                    using (var response = await Client.SendAsync(request).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "image/jpeg")
                            return false;
                        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        using (var stream = new MemoryStream(bytes))
                        using (var image = System.Drawing.Image.FromStream(stream, true, true))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(path));
                            File.WriteAllBytes(path, bytes);
                        }
                        return true;
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException ||
                ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is SerializationException) { return false; }
        }

        public async Task<ApiProductModel[]> SearchAsync(string query)
        {
            query = query?.Trim();
            if (string.IsNullOrEmpty(query) || query.Length < 2 || query.Length > 120)
                throw new ArgumentException("Ürün adı veya barkod girin (2–120 karakter).");

            if (Regex.IsMatch(query, @"\A(?:[0-9]{8}|[0-9]{12,14})\z"))
            {
                var product = await GetProductAsync(query).ConfigureAwait(false);
                if (product == null) return Array.Empty<ApiProductModel>();
                product.Barcode = query;
                return new[] { product };
            }

            string url = "https://search.openfoodfacts.org/search?q=" + Uri.EscapeDataString(query)
                + "&fields=code,product_name,brands,quantity&page_size=15";
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                request.Headers.UserAgent.ParseAdd("ComBuy/0.1 (https://github.com/nisanuraydin/ComBuy)");
                using (var response = await Client.SendAsync(request).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        var data = (SearchResponse)new DataContractJsonSerializer(typeof(SearchResponse)).ReadObject(stream);
                        if (data?.Hits == null) throw new SerializationException();
                        var products = new System.Collections.Generic.List<ApiProductModel>();
                        foreach (var hit in data.Hits)
                        {
                            if (string.IsNullOrWhiteSpace(hit?.Name)) continue;
                            var brands = Array.ConvertAll(hit.Brands ?? Array.Empty<string>(),
                                b => Regex.Replace(b ?? "", "^[a-z]{2}:", ""));
                            products.Add(new ApiProductModel { Barcode = hit.Code, Name = hit.Name,
                                Brands = string.Join(", ", brands), Quantity = hit.Quantity });
                        }
                        return products.ToArray();
                    }
                }
            }
        }

        // Ürün bulunamazsa null döner. Bağlantı hatalarını çağıran ekran ele alır.
        public async Task<ApiProductModel> GetProductAsync(string barcode,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            barcode = barcode?.Trim();
            if (string.IsNullOrEmpty(barcode) ||
                !Regex.IsMatch(barcode, @"\A(?:[0-9]{8}|[0-9]{12,14})\z"))
                throw new ArgumentException("Barkod 8, 12, 13 veya 14 rakamdan oluşmalıdır.", nameof(barcode));

            string url = "https://world.openfoodfacts.org/api/v3/product/" + barcode
                + "?fields=product_name,brands,quantity,image_front_small_url,image_small_url";
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                request.Headers.UserAgent.ParseAdd("ComBuy/0.1 (https://github.com/nisanuraydin/ComBuy)");
                using (var response = await Client.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return null;

                    response.EnsureSuccessStatusCode();
                    using (Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(ProductResponse));
                        var result = (ProductResponse)serializer.ReadObject(stream);
                        return result?.Product;
                    }
                }
            }
        }
    }
}
