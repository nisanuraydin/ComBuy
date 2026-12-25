using System;
using System.Windows.Forms;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Data.SqlClient;
using ComBuy.Catalog;
using ComBuy.Shopping;
using ComBuy.Pricing;
class Check : Form {
 readonly TextBox output=new TextBox {Dock=DockStyle.Fill, Multiline=true, ReadOnly=true,ScrollBars=ScrollBars.Vertical};
 readonly string name="ComBuyTest_"+Guid.NewGuid().ToString("N");
 const string master=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Pooling=False;";
 [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new Check());}
 Check(){
 Text="ComBuy • Sunum kontrolü";Width=700;Height=480;output.Font=new System.Drawing.Font("Segoe UI",11);Controls.Add(output);
 Shown+=async (s,e)=>{try{await System.Threading.Tasks.Task.Run(Run);Write("TÜM TESTLER BAŞARILI");}catch(Exception x){Write(x.ToString());}};
 }
 void Write(string value){if(!IsDisposed)Invoke(new Action(()=>output.AppendText(value+Environment.NewLine)));}
 void Assert(bool value,string title){if(!value)throw new Exception(title);Write("OK    "+title);}
 void Sql(string db,string query){
 using(var conn=new SqlConnection(db)){conn.Open();foreach(var batch in Regex.Split(query,@"(?im)^\s*GO\s*$")){
 if(string.IsNullOrWhiteSpace(batch))continue;
 using(var cmd=new SqlCommand(batch,conn)){cmd.CommandTimeout=90;cmd.ExecuteNonQuery();}}}}
 void Run(){
 Write("Test veritabanı   "+name);
 Sql(master,"CREATE DATABASE ["+name+"]");
 try{
 var db=master.Replace("=master;","="+name+";");
 Environment.SetEnvironmentVariable("COMBUY_CONNECTION_STRING",db,EnvironmentVariableTarget.Process);
 foreach(var script in new[]{"ComBuyDB_Schema","ComBuy_Products","ComBuy_Markets","ComBuy_Prices","ComBuy_ShoppingList_Completed"}){
 string query;
 using(var reader=new StreamReader(typeof(Check).Assembly.GetManifestResourceStream(script)))query=reader.ReadToEnd();
 if(script=="ComBuyDB_Schema")query=query.Substring(query.IndexOf("USE ComBuyDB;",StringComparison.Ordinal));
 query=query.Replace("ComBuyDB",name);
 Sql(db,query);
 Write("OK    "+script);
 }
 var c=new CatalogRepository(db);var l=new ShoppingListRepository(db);var r=new PriceRepository();
 Assert(DatabaseConfig.GetConnectionString()==db,"Bağlantı yalıtımı");
 Assert(c.SearchProducts().Count==203&&c.GetMarkets().Count==5&&c.GetCategories().Count==10,"203 ürün, 5 market, 10 kategori");
 var prices=r.GetAllPrices().Count;
 Assert(prices>=9870,"Başlangıç fiyatları   "+prices);
 int cat=c.AddCategory("Deneme");c.UpdateCategory(cat,"Test kategori");
 Assert(c.GetCategories().Any(x=>x.CategoryID==cat&&x.CategoryName=="Test kategori"),"Kategori ekle, oku ve güncelle");
 int m=c.AddMarket("Test","Bandırma");c.UpdateMarket(m,"Test 2","Bandırma");
 Assert(c.GetMarkets().Any(x=>x.MarketID==m&&x.MarketName=="Test 2"),"Market ekle, oku ve güncelle");
 var p=new ProductModel{CategoryID=cat,Unit="kg",PackageSize=1,ProductName="Deneme",Brand="Test",Barcode="12345678"};
 p.ProductID=c.AddProduct(p);p.ProductName="Ada'nın ürünü";c.UpdateProduct(p);
 Assert(c.SearchProducts(p.ProductName,cat).Single().ProductID==p.ProductID,"Ürün ekle, parametreli ara ve güncelle");
 int list=l.CreateList("Test",100);l.UpdateList(list,"Liste 2",200);
 Assert(l.GetLists().Single(x=>x.ListID==list).Budget==200,"Liste ekle, oku ve güncelle");
 int item=l.AddItem(list,p.ProductID,1);l.SetItemQuantity(item,3);l.SetItemPurchased(item,true);
 var row=l.GetItems(list).Single();Assert(row.Quantity==3&&row.IsPurchased,"Liste satırı ekle, adet ve alındı durumunu değiştir");
 l.SetListCompleted(list,true);Assert(l.GetLists().Single(x=>x.ListID==list).IsCompleted,"Listeyi tamamla");
 l.SetListCompleted(list,false);l.RemoveItem(item);Assert(l.GetItems(list).Count==0,"Listeyi aç ve satırı kaldır");
 l.DeleteList(list);Assert(!l.GetLists().Any(x=>x.ListID==list),"Liste sil");
 c.DeleteProduct(p.ProductID);c.DeleteMarket(m);c.DeleteCategory(cat);
 Assert(c.SearchProducts().Count==203&&c.GetMarkets().Count==5&&c.GetCategories().Count==10,"Ürün, market ve kategori sil");
 var price=new MarketPriceModel{ProductID=c.SearchProducts().First().ProductID,MarketID=c.GetMarkets().First().MarketID,Price=123,PriceDate=DateTime.Now};
 price.PriceID=r.AddPrice(price);price.Price=111;
 Assert(r.UpdatePrice(price)&&r.GetHistory(price.ProductID,price.MarketID).Any(x=>x.PriceID==price.PriceID&&x.Price==111)&&r.GetAllPrices().Count==prices+1,"Fiyat ekle, düzelt ve geçmişi oku");
 }finally{
 Sql(master,"DROP DATABASE ["+name+"]");Write("Geçici test veritabanı kaldırıldı.");
 }
 }
}
