using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ComBuy.Catalog;

namespace ComBuy
{
    internal static class Program
    {
        /// <summary>
        /// Uygulamanın ana girdi noktası.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var mainForm = new MainForm();
            mainForm.RegisterPage("Ürün ve Marketler", () => new UrunMarketForm());
            mainForm.RegisterPage("Yakındaki Marketler", () => new NearbyMarketsForm());
            mainForm.RegisterPage("Fiyat Karşılaştırma", () => new Pricing.PriceComparisonForm());
            mainForm.RegisterPage("Alışveriş Listem", () => new Shopping.ShoppingListForm());
            Application.Run(mainForm);
        }
    }
}
