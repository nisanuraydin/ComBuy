# ComBuy ürün kataloğu

## SQL Server LocalDB kurulumu

Visual Studio SQL Server Object Explorer üzerinden `(localdb)\MSSQLLocalDB` sunucusuna bağlanın. Dosyaları ayrı ayrı çalıştırın.

1. Yalnızca ComBuyDB yoksa [şema](../Database/ComBuyDB_Schema.sql) dosyasını çalıştırın.
2. [Ürün kataloğunu](../Database/ComBuy_Products.sql) çalıştırın. Mevcut barkodlar korunur. Yeni kurulumda 203 ürün ve 10 kategori oluşur.
3. [Marketleri](../Database/ComBuy_Markets.sql) çalıştırın. Bandırma için beş market eklenir.
4. [Demo fiyatlarını](../Database/ComBuy_Prices.sql) yalnızca başlangıç fiyatlarını yüklemek istiyorsanız çalıştırın. Mevcut fiyatları korumak için güncelleme sırasında bu adımı atlayın. Fiyatlar sentetiktir. Open Food Facts yalnızca ürün bilgilerini sağlar.
5. ComBuyDB'yi şemanın eski bir sürümüyle kurduysanız [Alışveriş listesi güncellemesini](../Database/ComBuy_ShoppingList_Completed.sql) çalıştırın. `ShoppingLists` tablosuna `IsCompleted` kolonunu ekler, kolon varsa bir şey yapmaz. Şemayı yeni kurduysanız gerekmez. Bu dosya çalıştırılmazsa Alışveriş Listem ekranı "Veritabanı güncel değil" uyarısı verir.
6. ComBuy.slnx çözümünü derleyin. Ürün ve Marketler ekranında “Altınbaşak” araması yapın.

Git pull SQL betiklerini çalıştırmaz. Ürün kataloğu mevcut ComBuyDB üzerinde de tekrar çalıştırılabilir. Aynı barkodla kayıtlı bir üründe yerel SQL kaydınız korunur.

## Eski kurulumlar

İlk dört barkodsuz örnek ürün ve Bandırma’daki Örnek Market A/B aktif katalog kapsamı dışında kalır. Önceki fiyatlar ve kaydedilmiş alışveriş listeleri veritabanında korunur. Eski SQLQuery1.sql ve ComBuy_SampleData.sql dosyaları veri eklemez.

Yerel ComBuyDB yedeğini almak için Ürün ve Marketler → Yönetim → Yedek al seçeneğini kullanın. Yedekler yerel uygulama verileri altındaki ComBuy/Backups klasörüne yazılır ve SQL Server ile doğrulanır.

## Çevrimdışı kullanım

Derleme sırasında Data/products.json ve Assets/Products altındaki fotoğraflar uygulamanın yanına kopyalanır. 203 barkoddan 50099528 için miktar ve görsel yoktur. SQL kataloğunda bu ürün için örnek 50 gramlık paket kullanılır.

Sonradan aktarılan kişisel ürünler %LOCALAPPDATA%\ComBuy altında kalır. Aynı barkodda yerel JSON ve fotoğraf önceliklidir. Yeni kişisel kayıtlar Git ile paylaşılmaz.

## Kaynak ve lisans

[Open Food Facts](https://world.openfoodfacts.org/data) katkıda bulunanları, 18 Aralık 2026. Bu katalogda ürün alanları seçildi, markalar düzenlendi, kategoriler eşlendi ve SQL miktarları standart birimlere dönüştürüldü. Katalog veritabanı [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/), tekil içerikler [DbCL](https://opendatacommons.org/licenses/dbcl/1-0/) ve ürün fotoğrafları [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) kapsamında paylaşılır. Fotoğraf dosya adı ürünün barkodudur. Ürün sayfası için https://world.openfoodfacts.org/product/ adresinin sonuna barkodu ekleyin.
