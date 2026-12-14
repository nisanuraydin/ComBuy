# ComBuy ana arayüz ve form entegrasyonu

Ana pencere `ComBuy/MainForm.cs` içindedir. Sol menü, sayfa başlığı ve içerik alanı burada yönetilir. Ana yerleşim `TableLayoutPanel` ile kurulur; menü ve ana sayfa kartları `FlowLayoutPanel` kullanır. Paneller `Dock`, kart metinleri ve içerik alanı `Anchor` ile pencere boyutuna uyum sağlar.

## Takım formlarını menüye bağlama

Sol menüde kullanılabilir başlıklar:

- `Ürün ve Marketler`
- `Fiyat Karşılaştırma`
- `Alışveriş Listem`
- `Ürün Önerileri`

Bir modülün form sınıfı hazır olduğunda `Program.cs` içinde ana formu oluşturup `Application.Run` öncesinde kaydedin:

```csharp
var mainForm = new MainForm();
mainForm.RegisterPage("Ürün ve Marketler", () => new UrunMarketForm());
Application.Run(mainForm);
```

`UrunMarketForm` örnek isimdir; gerçek form sınıfı adıyla değiştirin. Diğer ekranlar için aynı satırı uygun menü başlığı ve form sınıfıyla ekleyin. Fabrika (`() => new ...`) her menü açıldığında yeni form üretir. Alt formlar ana pencereye otomatik olarak kenarlıksız ve `DockStyle.Fill` ile yerleştirilir; modül formunun `Application.Run` çağrısı olmamalıdır.

`RegisterPage` henüz kaydedilmemiş menü başlığı verilirse hata verir. Bir ekran bağlanana kadar menü, entegrasyon beklediğini belirten bir yer tutucu gösterir. `ShowChildForm(Form)` metodu da bir formu doğrudan içerik alanına eklemek için kullanılabilir; menü yönlendirmesi için `RegisterPage` tercih edilir.

## Ana arayüzde tamamlananlar

- Genel Bakış ekranı ve sayfa başlığı/açıklaması
- Sol menü, seçili menü vurgusu ve sayfa geçişleri
- Modül formları için ortak içerik alanı ve kayıt API'si
- Pencere yeniden boyutlandırıldığında kartların satırlara akması ve panellerin genişlemesi
- Minimum pencere boyutu ve DPI ölçekleme ayarı
