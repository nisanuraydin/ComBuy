using System;
using System.IO;
using System.Diagnostics;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;

internal sealed class TeamStart : Form
{
    const string DbName = "ComBuyEkip_20261225";
    const string Server = @"Data Source=(localdb)\MSSQLLocalDB;Integrated Security=True;Connect Timeout=30;Initial Catalog=";
    [STAThread] static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new TeamStart());
    }

    TeamStart()
    {
        Text = "ComBuy • Ekip sürümü";
        Width = 460; Height = 145;
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
            Text = "ComBuy hazırlanıyor… İlk açılışta örnek veriler yüklenir." });
        Controls.Add(new ProgressBar { Dock = DockStyle.Bottom, Style = ProgressBarStyle.Marquee });
        Shown += async (s,e) => {
            try {
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Uygulama");
                string exe = Path.Combine(folder,"ComBuy.exe");
                if (!File.Exists(exe)) throw new FileNotFoundException();
                await Task.Run(Prepare);
                if (IsDisposed || Disposing) return;
                var start = new ProcessStartInfo(exe) { WorkingDirectory=folder, UseShellExecute=false };
                start.EnvironmentVariables["COMBUY_CONNECTION_STRING"] = Server + DbName;
                Process.Start(start);
            } catch (Exception ex) {
                if (!IsDisposed) MessageBox.Show(this, ex is FileNotFoundException ?
                    "ZIP dosyasının tamamını bir klasöre çıkarın." :
                    "Başlatılamadı. SQL Server Express LocalDB kurulumunu kontrol edin. EKIP.txt dosyasına bakın.\n" + ex.Message, Text);
            } finally { if (!IsDisposed) Close(); }
        };
    }

    static void Prepare()
    {
        using (var cn = new SqlConnection(Server+"master"))
        {
            cn.Open();
            using (var cmd = new SqlCommand(
                "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource='ComBuyEkip_20261225', @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=20000; IF @r<0 THROW 51000,'Kurulum devam ediyor.',1; IF DB_ID(N'ComBuyEkip_20261225') IS NULL CREATE DATABASE [ComBuyEkip_20261225];",cn))
                cmd.ExecuteNonQuery();
            cn.ChangeDatabase(DbName);
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name='ComBuyTeamReady'",cn))
                if ((int)cmd.ExecuteScalar()>0) return;
            using (var tx=cn.BeginTransaction())
            {
                foreach (string script in new[]{"ComBuyDB_Schema","ComBuy_Products","ComBuy_Markets","ComBuy_Prices"})
                {
                    string sql;
                    using (var reader = new StreamReader(typeof(TeamStart).Assembly.GetManifestResourceStream(script)))
                        sql=reader.ReadToEnd();
                    if (script=="ComBuyDB_Schema") sql=sql.Substring(sql.IndexOf("USE ComBuyDB;",StringComparison.Ordinal));
                    sql=sql.Replace("ComBuyDB",DbName);
                    foreach (var batch in Regex.Split(sql,@"(?im)^\s*GO\s*$"))
                        if (!String.IsNullOrWhiteSpace(batch))
                            using (var cmd=new SqlCommand(batch,cn,tx)) {cmd.CommandTimeout=90;cmd.ExecuteNonQuery();}
                }
                using (var cmd = new SqlCommand("IF (SELECT COUNT(*) FROM Products)<>203 OR (SELECT COUNT(*) FROM Markets)<>5 OR NOT EXISTS(SELECT 1 FROM MarketPrices) THROW 51001,'Eksik katalog.',1; EXEC sys.sp_addextendedproperty @name=N'ComBuyTeamReady', @value=1;",cn,tx))
                    cmd.ExecuteNonQuery();
                tx.Commit();
            }
        }
    }
}
