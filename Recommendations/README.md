# ComBuy ürün önerileri

Bu modül, seçilen ürün için ComBuy kataloğundan en fazla üç öneri gösterir. Öneriler Python/Pandas ile hazırlanır ve ComBuyDB içindeki `ProductSuggestions` tablosundan okunur.

## Demo

1. `(localdb)\MSSQLLocalDB` bağlantısında, ilk kurulumda `Database/ComBuyDB_Schema.sql` ve ardından `Database/ComBuy_SampleData.sql` dosyasını çalıştırın.
2. ComBuy’u açın. **Önerileri CSV’den yenile** düğmesinden bu klasördeki `demo_suggestions.csv` dosyasını seçin.
3. Ürün seçiciden **Pirinç 1 kg** ürününü seçin. Süt ve yumurta önerilerini görebilirsiniz. Diğer ürünleri seçtiğinizde liste güncellenir.

Demo CSV’si [Instacart Market Basket Analysis](https://www.kaggle.com/datasets/psparks/instacart-market-basket-analysis) arşivindeki geçmiş sepetlerden `demo_catalog.csv` kullanılarak üretildi. Mevcut dört demo ürününde üç ürün grubu eşleşiyor ve sekiz yönlü sepet önerisi çıkıyor. Veri seti ve `.mdf` dosyaları yerel kalır.

## Kendi kataloğunuzdan öneri üretme

1. ComBuy’da **Kataloğu CSV’ye aktar** ile `catalog.csv` dosyasını alın.
2. [Instacart arşivini](https://www.kaggle.com/datasets/psparks/instacart-market-basket-analysis) indirin. Arşiv dosyası veya `products.csv`, `aisles.csv` ve `order_products__prior.csv` dosyalarını içeren klasör kullanılabilir.
3. Repo kökünden çalıştırın:

   ```powershell
   python -m pip install -r Recommendations/requirements.txt
   python Recommendations/generate.py --instacart C:/veri/instacart.zip --catalog catalog.csv --output suggestions.csv
   ```

4. **Önerileri CSV’den yenile** ile `suggestions.csv` dosyasını yükleyin. Dosya doğrulandıktan sonra eski öneriler tek bir işlemde tümüyle değiştirilir. Aynı dosyayı tekrar yüklemek satırları çoğaltmaz.

`product_aliases.csv` satırları, ComBuy ürün adı ve kategorisini Instacart ürün adı ve koridoruyla eşleştirir. Yeni eşleşmeleri kendi dosyanıza ekleyip `--aliases` ile kullanabilirsiniz. Paket boyu çıkarılarak gruplandırılan ürünler aynı sepette bir kez sayılır. En az beş ortak sepette bulunan `A → B` önerisinin skoru, A içeren sepetlerde B’nin görülme oranıdır. Güvenilir sepet önerisi bulunmazsa aynı kategorideki farklı ürünlerden en fazla üçü seçilir. CSV’de boş `Score` kategori önerisini belirtir. Önerilecek ürün bulunamazsa ComBuy boş liste gösterir.

CSV’de her iki ürünün adı ve kategorisi de yer alır. Bunlar tek bir kayıtla eşleşiyorsa farklı LocalDB kimlikleriyle de aktarım yapılabilir. Aynı ad ve kategoriyle birden fazla kayıt varsa dosyayı hedef katalogdan üretin. Bölgesel sayı biçiminden bağımsız aktarım için skorlar noktayla yazılır.

## Entegrasyon

`ComBuy.Recommendations.ProductRecommendationsControl` bir WinForms `UserControl`’üdür. Şimdilik `Form1` içine eklenir. Ana navigasyon hazır olduğunda aynı bileşen ürün önerilerinin gösterileceği alana eklenebilir. Varsayılan bağlantı `ComBuyDB` için LocalDB kullanır. Uygulamanın ortak bağlantısı hazır olduğunda bileşenin kurucusuna verilebilir.

Python kontrolleri için `python -m unittest discover -s Recommendations` komutunu çalıştırın.
