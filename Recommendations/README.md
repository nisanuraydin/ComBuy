# ComBuy ürün önerileri

ComBuy, seçilen ürün için katalogdan en fazla üç öneri gösterir. Python ve Pandas, Instacart sepetlerinden önerileri hesaplar ve bir CSV dosyasına yazar. WinForms bu dosyayı `ComBuyDB` içindeki `ProductSuggestions` tablosuna aktarır ve önerileri oradan okur. Hazır demo CSV’siyle ekranı denemek için Python kurmak veya Instacart verisini indirmek gerekmez.

## Hızlı demo

1. Visual Studio’da `ComBuy.slnx` çözümünü açın. Windows Forms projesinin hedefi **.NET Framework 4.8**’dir.
2. İlk veritabanı kurulumunda Visual Studio sorgu penceresi veya SSMS üzerinden `(localdb)\MSSQLLocalDB` sunucusuna bağlanın. Sırayla [ComBuyDB_Schema.sql](../Database/ComBuyDB_Schema.sql) ve [ComBuy_SampleData.sql](../Database/ComBuy_SampleData.sql) dosyalarını çalıştırın. `ComBuyDB` kuruluysa mevcut veritabanını kullanın.
3. ComBuy’u çalıştırın. **Ürün önerileri** ekranında **Önerileri CSV’den yenile** düğmesine basıp [demo_suggestions.csv](demo_suggestions.csv) dosyasını seçin.
4. **Pirinç 1 kg** seçildiğinde sırasıyla **Süt 1 L** ve **Yumurta 10 adet** görünür. **Süt 1 L** seçildiğinde ilk öneri **Yumurta 10 adet** olarak güncellenir.

Demo CSV’si, [Instacart Market Basket Analysis](https://www.kaggle.com/datasets/psparks/instacart-market-basket-analysis) arşivi ve [demo_catalog.csv](demo_catalog.csv) kullanılarak üretildi. İki pirinç kaydı tek grup sayıldığı için katalogdaki dört kayıt üç ürün grubuna karşılık gelir. Veri seti bu katalog için sekiz yönlü öneri üretti. Kategoriye dayalı öneri yolu otomatik testlerde örnek katalogla ayrıca doğrulanır.

## Yeni öneri üretme

PowerShell’i repo kökünde açın. Python 3.11 veya 3.12 ile modülün bağımlılığını ayrı bir ortamda kurabilirsiniz.

```powershell
$veri = Join-Path $env:LOCALAPPDATA 'ComBuy\Recommendations'
New-Item -ItemType Directory -Force -Path $veri | Out-Null
python -m venv "$veri\.venv"
$py = Join-Path $veri '.venv\Scripts\python.exe'
& $py -m pip install -r Recommendations/requirements.txt
```

1. ComBuy’da **Kataloğu CSV’ye aktar** düğmesiyle kataloğu `$veri` klasörüne `catalog.csv` adıyla kaydedin.
2. Yukarıdaki Instacart arşivini aynı dizine `instacart.zip` adıyla kaydedin. Arşivi çıkardıysanız `--instacart` seçeneğine `products.csv`, `aisles.csv` ve `order_products__prior.csv` dosyalarını doğrudan içeren klasörü de verebilirsiniz.
3. Şu komutu çalıştırın. Çıktı, kaç ürün grubunun eşleştiğini ve her öneri türünden kaç satır üretildiğini gösterir.

   ```powershell
   & $py Recommendations/generate.py --instacart "$veri\instacart.zip" --catalog "$veri\catalog.csv" --output "$veri\suggestions.csv"
   ```

4. ComBuy’da **Önerileri CSV’den yenile** düğmesiyle `suggestions.csv` dosyasını yükleyin. Dosya bütünüyle doğrulandıktan sonra tablodaki önceki öneriler tek bir veritabanı işlemiyle değiştirilir. Aynı dosyayı tekrar yüklemek kayıtları çoğaltmaz. Yalnızca başlık içeren geçerli bir CSV, öneri listesini temizler.

Ham Instacart arşivi, dışa aktarılan kişisel kataloglar ve `.mdf` dosyaları yerelde tutulur. Demo CSV’si repo üzerinden paylaşılabilir.

## Öneriler nasıl sıralanır?

1. ComBuy ürün adları ve kategorileri karşılaştırma için normalize edilir. `Pirinç 1 kg` ve `Pirinç 2 kg` aynı ürün grubu olarak ele alınır. [product_aliases.csv](product_aliases.csv) bu grubu, Instacart’ta adı ve koridoru doğrulanmış ürünlerle eşler.
2. Her sepette bir ürün grubu en çok bir kez sayılır. Bir çiftin öneri adayı olabilmesi için varsayılan olarak en az **beş ortak sipariş** gerekir. Bu sınır `--min-pair-orders` ile değiştirilebilir.
3. `A → B` skoru, A’nın bulunduğu sepetler içinde B’nin de bulunma oranıdır. A içeren 100 sepetin 20’sinde B varsa skor `0.20` olur. `B → A` skoru, B’nin toplam sepet sayısına göre ayrıca hesaplanır. En yüksek skorlu üç aday seçilir ve eşit skorda küçük ürün kimliği öne gelir.
4. Eşleşme veya yeterli ortak sepet yoksa aynı ComBuy kategorisindeki farklı ürün gruplarından en fazla üçü seçilir. CSV’de boş `Score`, kategori önerisini ifade eder. Aday yoksa ekran **Bu ürün için öneri yok** mesajını gösterir.

Yeni bir ürüne eşleşme eklemek için `product_aliases.csv` dosyasının bir kopyasını alın. `CategoryName,ProductName,InstacartAisle,InstacartProductName` başlığını koruyun. ComBuy tarafında kategori ve paket eki çıkarılmış ürün adını, Instacart tarafında veri setindeki koridor ve ürün adını yazın. Üretim komutuna `--aliases "$veri\aliases.csv"` ekleyerek bu kopyayı kullanabilirsiniz.

## CSV dosyaları

| Dosya | Kullanımı |
| --- | --- |
| `catalog.csv` | ComBuy kataloğundan dışa aktarılır. Sütunları `ProductID`, `ProductName` ve `CategoryName` alanlarıdır. |
| `product_aliases.csv` | ComBuy ürün gruplarının Instacart ürünleriyle eşleşmesini tanımlar. |
| `suggestions.csv` | Python çıktısıdır. Kaynak ve önerilen ürünün kimliğini, adını, kategorisini ve `Score` değerini taşır. |

Öneri CSV’sini UTF-8 biçiminde tutun. `Score` için ondalık ayırıcı noktadır. Aktarıcı, iki ürünün adını ve kategorisini katalogda arar. Tekil eşleşmeler farklı LocalDB kimlikleriyle de yüklenebilir. Katalogda aynı ad ve kategoride birden fazla kayıt varsa CSV’yi aktarım yapacağınız veritabanının kataloğundan üretin. Bulunamayan ürünler, kendisine önerilen ürünler, tekrar eden çiftler ve ürün başına üçten fazla satır aktarımı durdurur. Hatalı bir CSV önceki önerileri silmez.

## Test ve sorun giderme

```powershell
& $py -m unittest discover -s Recommendations -v
```

Python testleri, adın doğru Instacart koridorunda eşleşmesini, parçalar arasında kalan siparişlerin tek sayılmasını, üç öneri sınırını ve kategoriye dayalı önerileri denetler. WinForms’u elle kontrol etmek için demo CSV’sini iki kez yükleyin. Ardından farklı ürünler seçip önerilerin güncellendiğini doğrulayın. Demo dosyası yüklendikten sonra `ComBuyDB` içinde aşağıdaki ilk sorgunun sonucu `8`, ikinci sorgunun sonucu boş olmalıdır.

```sql
SELECT COUNT(*) AS OneriSayisi FROM dbo.ProductSuggestions;

SELECT ProductID, COUNT(*) AS OneriSayisi
FROM dbo.ProductSuggestions
GROUP BY ProductID
HAVING COUNT(*) > 3;
```

| Durum | Kontrol |
| --- | --- |
| `ComBuyDB işlemi başarısız` | SQL Server Express LocalDB’nin kurulu olduğunu ve `(localdb)\MSSQLLocalDB` üzerinde `ComBuyDB` bulunduğunu doğrulayın. Kurulumu tamamladıktan sonra ekranda **Yenile**’ye basın. |
| `CSV işlemi başarısız` | Öneri CSV’sini seçtiğinizi doğrulayın. Ekranın verdiği satır numarasını ve ürün eşleşmesini kontrol edin. Gerekirse güncel katalogla dosyayı yeniden üretin. |
| Öneri listesi boş | Bir öneri CSV’si yüklendiğini ve seçilen ürünün üretim sırasında kullanılan katalogda yer aldığını kontrol edin. Eşleşen sepette veya aynı kategoride aday olmayabilir. |

## WinForms entegrasyonu

`ComBuy.Recommendations.ProductRecommendationsControl` bir `UserControl`’dür ve `Form1` içinde gösterilir. `Form1.cs` içindeki `MainForm` partial bölümü, ana pencere yüklenirken bu formu mevcut `RegisterPage` API’siyle **Ürün Önerileri** menüsüne bağlar. Böylece kayıt işlemi öneri modülünün kendi dosyasında tutulur.

Parametresiz kurucu katalog ekranıyla aynı `Catalog.DatabaseConfig.GetConnectionString()` ayarını kullanır. Önce `COMBUY_CONNECTION_STRING` ortam değişkeni, ardından `App.config` içindeki `ComBuyDB` bağlantısı, son olarak varsayılan LocalDB bağlantısı kullanılır. İstenirse `new ProductRecommendationsControl(connectionString)` ile açık bir bağlantı dizesi verilebilir.
