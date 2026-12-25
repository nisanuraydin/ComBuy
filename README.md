# ComBuy

## Ekip sürümü • Windows

[ComBuy-Ekip.zip dosyasını indir](Ekip/ComBuy-Ekip.zip?raw=true)

1. ZIP dosyasına sağ tıklayıp **Tümünü Ayıkla** seçeneğini kullanın.
2. Çıkan ComBuy klasöründe **ComBuy-Baslat.exe** dosyasını açın. Sonraki açılışlarda da aynı dosyayı kullanın.
3. Market Kataloğu’nda 203 ürün, 10 kategori ve 5 marketin yüklendiğini kontrol edin.

Visual Studio gerekmez. .NET Framework 4.8, SQL Server Express LocalDB (MSSQLLocalDB) ve Edge WebView2 Runtime gerekir. [Kurulum notları](Sunum/EKIP.txt)

Her bilgisayarda ayrı bir ComBuyEkip_20261225 veritabanı oluşturulur. Mevcut ComBuyDB korunur. Listeler cihazlar arasında paylaşılmaz. Demo fiyatları sentetiktir, son haftanın fiyatları ilk kurulum tarihine göre oluşturulur. Canlı harita internet gerektirir.

## Kaynak kod

ComBuy.slnx çözümünü Visual Studio’da açın ve NuGet paketlerini geri yükleyin. Kaynak koddan başlatılan uygulama varsayılan olarak ComBuyDB kullanır. [Çevrimdışı ürün kataloğu ve SQL kurulum adımları](Data/README.md)
