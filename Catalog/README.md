# Ürün ve Market Kataloğu Modülü (Berat Efe Karabaş)

Bu klasör, ComBuy uygulamasının **Trendyol Go tarzı Ürün ve Market Kataloğu & Arama** deneyimini, gelişmiş filtreleme/sıralama özelliklerini ve doğrudan **Alışveriş Listem** (`ShoppingListRepository`) entegrasyonunu içerir.

## Öne Çıkan Özellikler

- **Trendyol Go Tarzı Ürün Kartları (`CatalogProductCard`):**
  - Ürün fotoğrafı (`Assets/Products/<barkod>.jpg` + bellek içi küçük resim önbelleği), `% İndirim` rozeti, sepetteki adet rozeti, marka, paket boyutu (`g`, `kg`, `ml`, `L`, `adet`), en uygun market fiyatı ve birim fiyatı (`TL/kg`, `TL/L`, `TL/adet`) gösterimi.
  - **`+ Sepete Ekle` ve Canlı `[ − ]  Adet  [ + ]` Adet Seçici:** Üst çubuktan seçilen aktif alışveriş listesine tek tıkla ürün ekler, adedini artırır/azaltır veya listeden çıkarır. Açık liste yoksa otomatik olarak yeni liste oluşturma penceresini (`ListEditDialog`) açar.
  - **`Liste Seç` Düğmesi:** Açık olan tüm alışveriş listelerini (ve ürünün o listedeki mevcut adedini) göstererek istenen listeye özel adetle ekleme veya yeni liste oluşturma olanağı sunar.
  - **Ürün Detay ve Market Fiyat Özeti:** Karta tıklandığında ürünün satıldığı tüm marketlerin güncel fiyatlarını en ucuz market vurgusuyla listeler.
- **Market Kataloğu Görünümü (`CatalogMarketCard`):**
  - Bandırma'daki ve kayıtlı diğer şehirlerdeki marketleri ürün çeşidi, indirimli ürün sayısı ve en ucuz fiyat liderliği istatistikleriyle kart olarak sunar.
  - **Ürünleri Gör** veya **% İndirimler** düğmeleriyle tek tıkla o marketin ürünlerine geçiş sağlar.
- **Gelişmiş ve Hızlı Erişilebilir Filtreleme:**
  - Canlı (yazarken anlık) ürün adı, marka, kategori ve barkod araması.
  - Tek tıkla **Market çipleri** ve **Kategori çipleri** (ürün sayılarıyla birlikte).
  - **Marka**, **Birim (`kg/g`, `L/ml`, `adet`)**, **Min–Max Fiyat (TL)** aralığı, **`% İndirimliler`**, **`Fiyatı Olanlar`**, **`✓ Listemdekiler`** hızlı filtre rozetleri ve **6 farklı sıralama** seçeneği (Önerilen, En Ucuz, En Pahalı, Birim Fiyatı En Ekonomik, İndirimliler Önce, A → Z).
- **İkincil Yönetim Görünümü (`⚙ Yönetim`):**
  - Kullanıcı odaklı alışveriş akışını sade tutmak için ana ekran tamamen katalog/arama ve listeye ekleme üzerine kuruludur; katalog/barkod (Open Food Facts API) ve fiyat geçmişi (`Pricing/PriceManagement.cs`) yönetimi gerektiğinde sağ üstteki `⚙ Yönetim` düğmesiyle açılabilir.

## Dosyalar ve Sınıflar

- `Catalog/CatalogCardControls.cs`: `CatalogProductCard`, `CatalogMarketCard`, `CatalogPillButton`, `CatalogGraphics`.
- `Catalog/UrunMarketForm.cs` & `Catalog/UrunMarketForm.Designer.cs`: Ana katalog/arama ekranı, filtreleme motoru, alışveriş listesi entegrasyonu ve yönetim görünümü.
- `Catalog/CatalogRepository.cs`: ADO.NET (`System.Data.SqlClient`) ürün/kategori/market sorguları, `GetLatestProductOffers` ve `BuildMarketSummaries`.
- `Catalog/Models.cs`: `ProductModel`, `CategoryModel`, `MarketModel`, `CatalogProductView`, `CatalogMarketOffer`, `MarketCatalogSummary`, `CatalogSortOrder`.
- `Catalog/DatabaseConfig.cs`: `ComBuyDB` veritabanı bağlantı yapılandırması.
