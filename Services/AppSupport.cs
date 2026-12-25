using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ComBuy
{
    internal static class AppSupport
    {
        private static readonly object Gate = new object();

        internal static void Log(Exception error)
        {
            try
            {
                lock (Gate)
                {
                    var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "ComBuy", "Logs");
                    Directory.CreateDirectory(folder);
                    var path = Path.Combine(folder, DateTime.Today.ToString("yyyy-MM-dd") + ".log");
                    // Do not log connection strings, entered text, URLs or coordinates.
                    using (var writer = File.AppendText(path))
                    {
                        for (var e = error; e != null; e = e.InnerException)
                        {
                            var code = e is System.Data.SqlClient.SqlException sql ? sql.Number : e.HResult;
                            writer.WriteLine("{0:O} {1} ({2})", DateTime.Now, e.GetType().FullName, code);
                            writer.WriteLine(e.StackTrace);
                        }
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                e is System.Security.SecurityException || e is ArgumentException) { System.Diagnostics.Debug.WriteLine(e.GetType()); }
        }

        internal static string Error(Exception error)
        {
            Log(error);
            if (error is System.Data.SqlClient.SqlException sql)
            {
                if (sql.Number == 547) return "Bu kayıt başka bir yerde kullanılıyor. Önce ilişkili kayıtları kontrol edin.";
                if (sql.Number == 2627 || sql.Number == 2601) return "Bu kayıt zaten var.";
                return "Veritabanı işlemi tamamlanamadı. LocalDB bağlantısını kontrol edip yeniden deneyin.";
            }
            if (error is IOException || error is UnauthorizedAccessException)
                return "Dosyaya erişilemedi. Dosyanın konumunu ve erişim iznini kontrol edin.";
            return "İşlem tamamlanamadı. Sayfayı yenileyip tekrar deneyin.";
        }

        internal static void TabOrder(Control parent)
        {
            if (parent is DataGridView || parent is ComboBox || parent is NumericUpDown ||
                parent is Microsoft.Web.WebView2.WinForms.WebView2) return;
            int index = 0;
            foreach (var child in parent.Controls.Cast<Control>().OrderBy(c => c.Top / 12).ThenBy(c => c.Left))
            {
                child.TabIndex = index++;
                if (child.HasChildren) TabOrder(child);
            }
        }
    }
}
