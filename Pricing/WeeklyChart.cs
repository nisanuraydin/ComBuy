using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

using ComBuy.Catalog;

namespace ComBuy.Pricing
{
    internal static class WeeklyChart
    {
        private static readonly Color[] Colors = {
            Color.FromArgb(0,122,100), Color.FromArgb(36,94,196), Color.FromArgb(205,92,19),
            Color.FromArgb(132,68,175), Color.FromArgb(185,49,100), Color.FromArgb(62,86,111)
        };

        private sealed class MarketLine
        {
            public string LegendText;
            public Color Color;
            public readonly List<KeyValuePair<int,double>> Points = new List<KeyValuePair<int,double>>();
        }

        public static Control Build(int productId)
        {
            var start = DateTime.Today.AddDays(-6);
            // Her gün için o güne kadar bilinen son fiyat. İlk kayıttan önce nokta üretilmez.
            const string sql = @"
SELECT m.MarketID,m.MarketName,d.n,x.Price
FROM (SELECT DISTINCT MarketID FROM dbo.MarketPrices WHERE ProductID=@id) ids
JOIN dbo.Markets m ON m.MarketID=ids.MarketID
CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6)) d(n)
CROSS APPLY (
    SELECT TOP (1) Price,PriceDate FROM dbo.MarketPrices
    WHERE ProductID=@id AND MarketID=m.MarketID
      AND PriceDate<DATEADD(day,d.n+1,@start) AND PriceDate<=SYSDATETIME()
    ORDER BY PriceDate DESC,PriceID DESC
) x WHERE " + CatalogRepository.ActiveMarket + @" ORDER BY MAX(CASE WHEN d.n=6 THEN x.Price END) OVER (PARTITION BY m.MarketID),m.MarketName,m.MarketID,d.n;";
            var lines = new Dictionary<int,MarketLine>();
            var ordered = new List<MarketLine>();
            double low=double.MaxValue, high=0;
            try
            {
                using (var db=new SqlConnection(DatabaseConfig.GetConnectionString()))
                using (var cmd=new SqlCommand(sql,db))
                {
                    cmd.Parameters.Add("@id",SqlDbType.Int).Value=productId;
                    cmd.Parameters.Add("@start",SqlDbType.DateTime2).Value=start;
                    db.Open();
                    using(var reader=cmd.ExecuteReader())
                    while(reader.Read())
                    {
                        int id=reader.GetInt32(0), day=reader.GetInt32(2);
                        string name=reader.GetString(1);
                        if (!lines.TryGetValue(id,out var line))
                        {
                            line=new MarketLine { LegendText=name, Color=Colors[lines.Count%Colors.Length] };
                            ordered.Add(line);
                            lines.Add(id,line);
                        }
                        double price=(double)reader.GetDecimal(3);
                        low=Math.Min(low,price);
                        high=Math.Max(high,price);
                        line.Points.Add(new KeyValuePair<int,double>(day,price));
                    }
                }
            }
            catch(SqlException ex)
            {
                AppSupport.Log(ex);
                
                return new Label { Dock=DockStyle.Fill, Text="Fiyat geçmişi yüklenemedi.",TextAlign=ContentAlignment.MiddleCenter };
            }
            if(lines.Count==0)
            {
                
                return new Label { Dock=DockStyle.Fill, Text="Son 7 gün için fiyat bilgisi yok.", TextAlign=ContentAlignment.MiddleCenter };
            }
            return new MarketRows(ordered, start, low, high);
        }

        // Ortak ölçek ve hizalı tarihler, eşit fiyatlarda da her marketi görünür tutar.
        private sealed class MarketRows : Control
        {
            private readonly List<MarketLine> data;
            private readonly DateTime start;
            private readonly double low, range;
            private readonly CultureInfo tr = CultureInfo.GetCultureInfo("tr-TR");

            public MarketRows(List<MarketLine> chart, DateTime first, double min, double max)
            {
                data = chart;
                start = first;
                low = min;
                range = Math.Max(0.01, max - min);
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Color.White;
                MinimumSize = new Size(650, 68 + 86 * chart.Count);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var ink = Color.FromArgb(0,40,105);
                var muted = Color.FromArgb(75,94,119);
                const int left = 132;
                int col = (Width-left)/7;
                int row = (Height-64)/data.Count;
                using (var bold = new Font("Segoe UI", 9, FontStyle.Bold))
                using (var normal = new Font("Segoe UI", 9))
                using (var stripe = new SolidBrush(Color.FromArgb(244,248,253)))
                {
                    TextRenderer.DrawText(g, "Son 7 gün   ·   Paket fiyatı (TL)", bold, new Point(10,7), ink);
                    TextRenderer.DrawText(g, "Market", bold, new Point(10,37), muted);
                    for (int d=0; d<7; d++)
                        TextRenderer.DrawText(g, start.AddDays(d).ToString("d MMM",tr), bold,
                            new Rectangle(left+d*col,32,col,26), d==6?ink:muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    for (int i=0; i<data.Count; i++)
                    {
                        var line = data[i];
                        int top = 60+i*row;
                        if (i%2==0) g.FillRectangle(stripe,0,top,Width,row);
                        using (var pen = new Pen(line.Color, 2.5f))
                        using (var dot = new SolidBrush(line.Color))
                        {
                            g.FillRectangle(dot, 8, top+row/2-10, 4, 20);
                            TextRenderer.DrawText(g,line.LegendText,bold,new Rectangle(16,top,left-16,row),ink,
                                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                            Point? last = null;
                            foreach (KeyValuePair<int,double> p in line.Points)
                            {
                                double price = p.Value;
                                int x = left+(int)p.Key*col+col/2;
                                int y = top+row-13-(int)Math.Round((price-low)/range*(row-52));
                                if (last.HasValue) g.DrawLine(pen,last.Value,new Point(x,y));
                                g.FillEllipse(dot,x-4,y-4,8,8);
                                TextRenderer.DrawText(g,price.ToString("N2",tr),p.Key==6?bold:normal,
                                    new Rectangle(x-col/2,top+4,col,24),p.Key==6?ink:muted,
                                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                                last = new Point(x,y);
                            }
                        }
                    }
                }
            }
        }
    }
}
