# Ürün, Kategori ve Market Yönetimi Modülü (Berat Efe Karabaş)

Bu klasör, ComBuy uygulamasının ürün, kategori ve market CRUD (ekleme, listeleme, güncelleme, silme) işlemleri ile ürün arama ekranını içerir.

## Dosyalar ve Sınıflar

- `Catalog/DatabaseConfig.cs` (`DatabaseConfig`): `App.config` içindeki `ComBuyDB` bağlantı dizesini (veya `COMBUY_CONNECTION_STRING` ortam değişkenini) okur; tanımlı değilse `(localdb)\MSSQLLocalDB` varsayılanına düşer.
- `Catalog/Models.cs`: `CategoryModel`, `MarketModel`, `ProductModel` veri modelleri.
- `Catalog/CatalogRepository.cs` (`CatalogRepository`): ADO.NET (`System.Data.SqlClient`) ve parametreli SQL sorguları ile veritabanı CRUD ve arama işlemleri:
  - **Kategoriler:** `GetCategories`, `AddCategory`, `UpdateCategory`, `DeleteCategory`
  - **Marketler:** `GetMarkets`, `AddMarket`, `UpdateMarket`, `DeleteMarket`
  - **Ürünler ve Arama:** `SearchProducts`, `AddProduct`, `UpdateProduct`, `DeleteProduct`
- `Catalog/UrunMarketForm.cs` & `Catalog/UrunMarketForm.Designer.cs` (`UrunMarketForm`):
  - `MainForm` içine `mainForm.RegisterPage("Ürün ve Marketler", () => new UrunMarketForm())` ile bağlanır.
  - `TabControl` altında **Ürünler ve Arama**, **Kategoriler** ve **Marketler** sekmelerini sunar.
  - `TableLayoutPanel`, `FlowLayoutPanel`, `DataGridView`, `BindingSource`, `ComboBox`, `NumericUpDown`, `ErrorProvider` ve `AutoScaleMode.Dpi` kullanır.
  - Ürün adı, barkod veya marka ile arama ve kategoriye göre filtreleme destekler.
  - Benzersiz barkod (`UX_Products_Barcode`), birim kısıtı (`kg`, `L`, `adet`), pozitif paket boyutu ve yabancı anahtar (FK) silme korumalarını kullanıcı dostu mesajlarla yönetir.
