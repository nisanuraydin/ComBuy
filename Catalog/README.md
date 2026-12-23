# Ürün ve Market Kataloğu Modülü (Berat Efe Karabaş)

Bu klasör, ComBuy uygulamasının **Kategori-öncelikli Trendyol Go tarzı Katalog & Arama** deneyimini, büyütülmüş erişilebilir navigasyon/market/kategori butonlarını, **`+ Listeye Ekle`** akışını ve eklenen ürünleri anında görüntüleyip yönetmeyi sağlayan **`Eklenen Listem`** sayfasını içerir.

## Öne Çıkan Özellikler

- **Büyük ve Kolay Erişilebilir Navigasyon & Market / Kategori Butonları:**
  - Üst barda büyük **`📂 Kategoriler`**, **`🏪 Marketler`** ve **`📋 Eklenen Listem (N)`** geçiş butonları yer alır.
  - Market seçim çipleri, kategori geçiş butonları ve kartların altındaki aksiyon butonları yüksek okunabilirlik ve tek tıkla kolay erişim için büyütülmüştür.
- **Kategori Öncelikli Vitrin (`CatalogCategoryCard`):**
  - Ekran açıldığında doğrudan rastgele ürün listesi yerine **Kategoriler Vitrini** açılır.
  - Her kategori kartında o kategoriden gerçek ürün görseli, öne çıkan markalar, ürün sayısı, indirimli ürün sayısı, başlangıç fiyatı ve büyük **`Kategoriyi İncele →`** butonu yer alır.
  - Üstten bir market seçildiğinde (ör. `BİM`, `Migros`) kategori kartlarındaki ürün ve indirim sayıları anında o markete göre güncellenir.
- **`+ Listeye Ekle` ve `Liste Seç` Aksiyonlu Ürün Kartları (`CatalogProductCard`):**
  - Ürün kartlarında **`+ Listeye Ekle`** butonu yer alır; ürün aktif listeye eklendiğinde kart üzerinde canlı **`[ − ]  Adet  [ + ]`** kontrolüne ve **`✓ Listede: N`** rozetine dönüşür.
  - **`Liste Seç`** butonu ile istenen herhangi bir açık alışveriş listesine özel adetle ürün eklenebilir veya yeni liste açılabilir.
- **Eklenen Liste İçin Özel Sayfa (`📋 Eklenen Listem` / `AddedListItemCard`):**
  - Katalogdan eklenen tüm ürünler aynı ekran içindeki **`📋 Eklenen Listem`** sayfasında görselleri, markaları, en uygun market fiyatları ve satır toplamlarıyla listelenir.
  - Ürün adetleri `− / +` ile güncellenebilir, **`✓` Alındı** olarak işaretlenebilir veya **`Çıkar`** ile listeden silinebilir.
  - Sağ özet panelinde **En Uygun Karma Toplam**, **Bütçe Uygunluk / Aşım Uyarısı** ve **Tek Marketten Alınırsa Market Bazında Tutar Karşılaştırması** canlı olarak hesaplanır.
