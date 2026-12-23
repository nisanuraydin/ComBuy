# ComBuy ürün önerileri

Ürün veya kategori ara, ardından listeden bir ürün seç. Ekran en fazla üç tamamlayıcı ürün gösterir. Örneğin **Spagetti** seçildiğinde tereyağı, zeytinyağı ve kaşar çıkar. Ekip kataloğunda salça bulunmuyor.

## Çalıştırma

Visual Studio’da ComBuy’u ekibin ürünleri yüklü LocalDB ile çalıştır. Ürün Önerileri ekranı açıldığında güncel ürünler ve hazır öneriler otomatik okunur. **Yenile** seçimi koruyarak veriyi tekrar okur. Kullanıcının Python çalıştırması veya dosya seçmesi gerekmez.

- Visual Studio derlemeleri proje içindeki Recommendations klasörünü kullanır. Uygulamayı ayrı bir klasöre taşıyorsan exe yanındaki Recommendations klasörüne demo_suggestions.csv ve pairing.png dosyalarını da kopyala.
- Ekran önce hazır önerileri gösterir. Eksik yerleri ProductSuggestions verileri ve son olarak aynı kategorideki farklı ürünlerle tamamlar. Ekran veritabanına yazmaz.
- SuggestionStore.ReplaceSuggestions geliştiriciler içindir. Dosyayı doğrular ve öneri tablosunun tamamını tek işlemde değiştirir. Ekranda kullanılmaz.

## Veriler ve sıralama

[demo_catalog.csv](demo_catalog.csv) ekibin 202 ürünlük kataloğudur. [product_groups.csv](product_groups.csv) benzer ürünleri 39 grupta toplar. [product_aliases.csv](product_aliases.csv) bir gruptan örnek ürün üzerinden Instacart reyonu ile ürün adını eşleştirir. Eski katalogdaki eşlemeler, ilgili ürün yoksa atlanır.

Python ve Pandas geçmiş siparişlerde aynı grubu sepet başına bir kez sayar. COMPLEMENTS her grup için birlikte kullanılabilecek ürünleri belirler. Bu adaylar içinden en az beş ortak siparişi bulunanlar, ortak sepet sayısının kaynak grubun sepet sayısına oranıyla sıralanır. Her grubu katalogdaki ilk kimlik temsil eder.

- **Aynı sepetlerde** ifadesi ürün gruplarının Instacart’ta birlikte alındığını gösterir. Belirli Türk markalarının satış verisi değildir.
- **Birlikte iyi gider** ifadesi, yeterli sepet verisi bulunmadığında kullanılan tamamlayıcı ürün kuralını belirtir. Bu satırlarda Score boş kalır.
- 37 grup Instacart ile eşleşti. Ayran ve ıhlamur çayı için kural kullanıldı. [demo_suggestions.csv](demo_suggestions.csv) içinde 459 sepet verisine dayalı ve 147 kural tabanlı öneri var.

CSV’de kaynak ve hedef kimlikleri, adlar ve kategoriler ekip kataloğundan gelir. Yerel kimlikler farklıysa okuyucu ad ve kategoriye göre eşleştirir. Labne gibi aynı etiketli kayıtlar eşit sayıdaysa her iki tarafta kimlik sırasıyla eşlenir. Bu yöntem aynı etiketli markaları ayırt edemez.

## Analizi tekrarlama

[Instacart arşivini](https://www.kaggle.com/datasets/psparks/instacart-market-basket-analysis) indir. Proje kökünde aşağıdaki komutları çalıştır. Arşiv yerine products.csv, aisles.csv ve order_products__prior.csv dosyalarının bulunduğu klasör de kullanılabilir.

~~~powershell
python -m pip install -r Recommendations/requirements.txt
python Recommendations/generate.py --instacart "$HOME/Downloads/instacart.zip" --catalog Recommendations/demo_catalog.csv --output Recommendations/demo_suggestions.csv
python -m unittest discover -s Recommendations -v
~~~

Katalog değiştiğinde ürün gruplarını, eşleştirmeleri ve testteki beklenen katalog boyutunu gözden geçir. Üretilen dosyanın her iki tarafındaki bilgilerin katalogla eşleştiğini, aynı gruba öneri verilmediğini ve bu katalog için her ürüne üç farklı öneri çıktığını testler kontrol eder.
