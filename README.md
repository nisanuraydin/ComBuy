<p align="center">
  <img src="Assets/combuy_logo.jpeg" alt="ComBuy" width="160">
</p>

# ComBuy – Compare and Buy

ComBuy, Windows için geliştirilmiş bir market fiyatı karşılaştırma ve alışveriş planlama uygulamasıdır. Aynı alışveriş listesini tek marketten almanın maliyetiyle her ürünü en düşük fiyatı sunan marketten almanın maliyetini karşılaştırır.

**[Windows için ekip sürümünü indir](Ekip/ComBuy-Ekip.zip?raw=true)** · [Kurulum notları](Sunum/EKIP.txt) · [Veritabanı kurulumu](Data/README.md)

> **Demo verileri**  
> Katalogda 5 market zinciri, 10 kategori ve 203 ürün bulunur. Fiyatlar örnek veridir. Uygulama marketlerden anlık fiyat veya şube stok bilgisi almaz.

## Hızlı başlangıç

Ekip sürümünü çalıştırmak için Visual Studio gerekmez. Windows bilgisayarınızda .NET Framework 4.8, SQL Server Express LocalDB (`MSSQLLocalDB`) ve Microsoft Edge WebView2 Runtime kurulu olmalıdır.

1. [ComBuy-Ekip.zip](Ekip/ComBuy-Ekip.zip?raw=true) dosyasını indirin. Sağ tıklayıp **Tümünü Ayıkla** seçeneğini kullanın.
2. Çıkan `ComBuy` klasöründe **ComBuy-Baslat.exe** dosyasını açın. Sonraki açılışlarda da aynı dosyayı kullanın.
3. İlk açılışta örnek verilerin hazırlanmasını bekleyin. **Market Kataloğu** ekranında 203 ürünün yüklendiğini kontrol edin.
4. **Alışveriş Listem** ekranında bir liste oluşturun. Katalogdan ürün ekleyip adetleri değiştirin ve iki sepet tutarını karşılaştırın.

Başlatıcı her kullanıcı için ayrı bir `ComBuyEkip_20261225` veritabanı oluşturur. Mevcut `ComBuyDB` veritabanını korur. Listeler sonraki açılışlarda saklanır ve cihazlar arasında eşitlenmez.

## Uygulamada neler yapılabilir?

| Ekran | Özellikler |
| --- | --- |
| Market Kataloğu | Ürün adı veya barkodla arama, marka ve kategori filtreleri, indirimli ürünler ve fiyata göre sıralama |
| Fiyat Karşılaştırma | Marketler arasında paket ve birim fiyatlarını karşılaştırma, son 7 günün fiyat grafiği |
| Alışveriş Listem | Liste oluşturma, düzenleme ve silme, bütçe takibi, alınan ürünleri işaretleme ve eksik fiyatları görme |
| Ürün Önerileri | Birlikte satın alınan ürünlerden öneriler ve doğrudan listeye ekleme |
| Yakındaki Marketler | Bandırma’da mahalle veya konum üzerinden şube arama, harita ve kuş uçuşu mesafeler |

### Sepet tutarları nasıl hesaplanır?

- **Tek market** hesabında ComBuy, listedeki tüm ürünler için fiyatı bulunan marketler arasından en düşük toplamı seçer. Bir fiyat eksikse ilgili marketin ara toplamı bu karşılaştırmaya girmez.
- **Karma sepet** hesabında her ürün için en düşük kayıtlı fiyatı seçer, ürün adediyle çarpar ve satır tutarlarını toplar. Ulaşım giderleri bu hesaba dahil değildir.

## Kaynak koddan çalıştırma

1. Depoyu klonlayın veya Visual Studio’da `integration` dalını açın.

   ```bash
   git clone --branch integration https://github.com/nisanuraydin/ComBuy.git
   cd ComBuy
   ```

2. Visual Studio’da [ComBuy.slnx](ComBuy.slnx) çözümünü açın ve NuGet paketlerini geri yükleyin.
3. SQL Server Object Explorer üzerinden `(localdb)\MSSQLLocalDB` sunucusuna bağlanın. [SQL kurulum rehberindeki](Data/README.md) sırayı izleyerek şemayı ve başlangıç verilerini hazırlayın.
4. Çözümü derleyin ve **F5** ile çalıştırın. Kaynak koddan açılan uygulama varsayılan olarak `ComBuyDB` kullanır.

**Mevcut kurulumu güncellerken** `git pull` SQL betiklerini çalıştırmaz. Mevcut fiyatları ve fiyat geçmişini korumak için demo fiyat betiğini yeniden çalıştırmayın. Eski veritabanlarında alışveriş listesi için gereken güncelleme [kurulum rehberinde](Data/README.md) açıklanmıştır.

## Teknik yapı

Uygulama C#, Windows Forms ve .NET Framework 4.8 ile geliştirildi. Veri erişimi için ADO.NET ve SQL Server Express LocalDB, katalog ve harita görünümleri için WebView2 kullanılır.

| Dizin | İçerik |
| --- | --- |
| [Catalog](Catalog/) ve [Pricing](Pricing/) | Ürün kataloğu, market teklifleri ve fiyat geçmişi |
| [Shopping](Shopping/) | Alışveriş listeleri, bütçe ve sepet hesapları |
| [Recommendations](Recommendations/) | Python ve Pandas ile hazırlanan ürün eşleşmeleri ve öneri kuralları |
| [MarketMap](MarketMap/) ve [Services](Services/) | Harita bileşenleri ve dış servis bağlantıları |
| [Database](Database/) ve [Data](Data/) | SQL şeması, başlangıç verileri ve çevrimdışı katalog |

## Veri kaynakları ve çevrimdışı kullanım

Ürün kataloğu ve görseller uygulamayla birlikte gelir. Barkod üzerinden içerik ve besin değerleri için Open Food Facts kullanılır. [Katalog kaynakları ve lisans bilgileri](Data/README.md#kaynak-ve-lisans) veri rehberinde yer alır.

Canlı harita internet bağlantısı gerektirir. Konum aramaları için Photon, harita gösterimi için Leaflet ve [OpenStreetMap katkıda bulunanlarının verileri](https://www.openstreetmap.org/copyright) kullanılır. Bağlantı kesildiğinde uygulama varsa önceden kaydedilmiş şubeleri gösterebilir.
