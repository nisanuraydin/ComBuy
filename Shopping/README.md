# Alışveriş Listem Modülü (Nurcan Karakoç)

Bu klasör, ComBuy ana menüsündeki **Alışveriş Listem** ekranını içerir. Kullanıcı birden çok alışveriş listesi oluşturur, listelere ürün ekler, adet ve "alındı" durumunu yönetir. Sepet tutarı mevcut market fiyatlarıyla karşılaştırılır.

## Dosyalar ve Sınıflar

- `Shopping/ShoppingModels.cs`: `ShoppingListModel` (liste, bütçe, kalem ve alınan sayısı) ve `ShoppingListItemModel` (liste kalemi) veri modelleri.
- `Shopping/ShoppingListRepository.cs` (`ShoppingListRepository`): ADO.NET ve parametreli SQL ile `ShoppingLists` / `ShoppingListItems` tablolarına erişir. Bağlantı dizesini `Catalog/DatabaseConfig` üzerinden alır, şema değişikliği gerektirmez.
  - **Listeler:** `GetLists`, `CreateList`, `UpdateList`, `DeleteList` (kalemler `ON DELETE CASCADE` ile silinir)
  - **Kalemler:** `GetItems`, `AddItem`, `SetItemQuantity`, `SetItemPurchased`, `RemoveItem`, `ClearPurchasedItems`
- `Shopping/ShoppingListForm.cs` & `.Designer.cs` (`ShoppingListForm`): ana ekran. `Program.cs` içinde `mainForm.RegisterPage("Alışveriş Listem", () => new Shopping.ShoppingListForm())` ile bağlanır.
- `Shopping/ListEditDialog.cs`: liste adı ve isteğe bağlı bütçe için küçük modal pencere.

## İş kuralları

- Liste adı boş olamaz, en fazla 100 karakterdir ve büyük/küçük harf ayrımı olmadan benzersizdir.
- Bütçe isteğe bağlıdır; 0 ile 99.999.999,99 arasında ve en fazla iki ondalıklı olmalıdır.
- Aynı ürün bir listeye ikinci kez eklenirse yeni satır açılmaz; adet artırılır ve kalem tekrar "alınmadı" olur. Bir üründen en fazla 999 adet olabilir.
- Silinmiş liste, kalem veya ürün gibi yarış durumları anlaşılır Türkçe mesajlarla bildirilir.

## Fiyat karşılaştırma

Fiyatlar `Pricing/OfferQuery.Latest()` ile okunur (her ürün ve market için en güncel kayıt). Ekranın sağındaki özet şunları gösterir:

- **Her ürün en ucuz marketten:** listedeki her ürünün en düşük fiyatıyla hesaplanan tutar.
- **En uygun tek market:** listedeki tüm ürünleri sunan marketler arasında en ucuz olanı.
- **Bütçe durumu:** bütçenin kalan veya aşılan kısmı (tek market varsa onun tutarıyla, yoksa en ucuz karma sepetle).
- **Market bazında sepet:** her market için toplam ve fiyatı bulunmayan ürün sayısı (`Eksik`).

Fiyatlar okunamazsa liste ekranı yine çalışır; yalnızca tutarlar boş kalır.
