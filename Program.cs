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
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (sender, args) =>
                MessageBox.Show(AppSupport.Error(args.Exception), "ComBuy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
            {
                if (args.ExceptionObject is Exception error) AppSupport.Log(error);
            };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var mainForm = new MainForm();
            mainForm.RegisterPage("Market Kataloğu", mainForm.GetCatalog);
            mainForm.Shown += (s, e) => mainForm.BeginInvoke(new Action(mainForm.WarmCatalog));
            mainForm.RegisterPage("Yakındaki Marketler", mainForm.GetNearbyMarkets);
            mainForm.RegisterPage("Fiyat Karşılaştırma", () => new Pricing.PriceComparisonForm());
            mainForm.RegisterPage("Alışveriş Listem", () => new Shopping.ShoppingListForm());
            Application.Run(mainForm);
        }
    }
}
