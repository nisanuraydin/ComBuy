# ComBuy ürün kataloğu

## SQL Server LocalDB kurulumu

Visual Studio SQL Server Object Explorer üzerinden `(localdb)\MSSQLLocalDB` sunucusuna bağlanın. Dosyaları ayrı ayrı çalıştırın.

1. Yalnızca ComBuyDB yoksa [şema](../Database/ComBuyDB_Schema.sql) dosyasını çalıştırın.
2. Dört örnek ürün, iki market ve yedi örnek fiyat için [demo verilerini](../Database/ComBuy_SampleData.sql) yükleyin. Önceden yüklüyse geçin.
3. [Ürün kataloğunu](../Database/ComBuy_Products.sql) çalıştırın. Bu adım mevcut barkodları atlar ve eksik kategorileri ekler. Temiz kurulumda toplam 206 ürün ve 10 kategori oluşur. Script fiyat eklemez.
4. [Marketleri](../Database/ComBuy_Markets.sql) çalıştırın. Bandırma için beş demo market eklenir. Mevcut ad ve şehir eşleşmeleri korunur. Örnek verilerle toplam yedi market olur.
5. [Demo fiyatlarını](../Database/ComBuy_Prices.sql) çalıştırın. Tutarlar ve indirimler örnektir. Open Food Facts yalnızca ürün bilgilerini sağlar. 18 Eylül – 18 Aralık 2026 arasında 202 ürün için 705 ürün ve market eşleşmesinde 14 haftalık toplam 9.870 fiyat oluşturulur. Aynı ürün, market ve zamandaki kayıtlar korunur. Son haftada 40 üründe birer indirim vardır.
6. ComBuyDB'yi şemanın eski bir sürümüyle kurduysanız [Alışveriş listesi güncellemesini](../Database/ComBuy_ShoppingList_Completed.sql) çalıştırın. `ShoppingLists` tablosuna `IsCompleted` kolonunu ekler, kolon varsa bir şey yapmaz. Şemayı yeni kurduysanız gerekmez. Bu dosya çalıştırılmazsa Alışveriş Listem ekranı "Veritabanı güncel değil" uyarısı verir.
7. ComBuy.slnx çözümünü derleyin. Ürün ve Marketler ekranında “Altınbaşak” araması yapın.

Git pull SQL betiklerini çalıştırmaz. Ürün kataloğu mevcut ComBuyDB üzerinde de tekrar çalıştırılabilir. Aynı barkodla kayıtlı bir üründe yerel SQL kaydınız korunur.

## Çevrimdışı kullanım

Derleme sırasında Data/products.json ve Assets/Products altındaki fotoğraflar uygulamanın yanına kopyalanır. 203 barkoddan 50099528 için miktar ve görsel yoktur. Bu ürün API listesinde kalır ve SQL aktarımı dışında tutulur. JSON ve SQL toplamları bu yüzden farklıdır.

Sonradan aktarılan kişisel ürünler %LOCALAPPDATA%\ComBuy altında kalır. Aynı barkodda yerel JSON ve fotoğraf önceliklidir. Yeni kişisel kayıtlar Git ile paylaşılmaz.

## Kaynak ve lisans

[Open Food Facts](https://world.openfoodfacts.org/data) katkıda bulunanları, 18 Aralık 2026. Bu katalogda ürün alanları seçildi, markalar düzenlendi, kategoriler eşlendi ve SQL miktarları standart birimlere dönüştürüldü. Katalog veritabanı [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/), tekil içerikler [DbCL](https://opendatacommons.org/licenses/dbcl/1-0/) ve ürün fotoğrafları [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) kapsamında paylaşılır. Fotoğraf dosya adı ürünün barkodudur. Ürün sayfası için https://world.openfoodfacts.org/product/ adresinin sonuna barkodu ekleyin.
