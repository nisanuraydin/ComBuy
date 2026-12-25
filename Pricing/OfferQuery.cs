using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using ComBuy.Catalog;

namespace ComBuy.Pricing
{
    internal sealed class MarketOffer
    {
        public string Market;
        public decimal Price;
        public DateTime Date;
        public bool Discount;
        public string Source;
    }

    internal static class OfferQuery
    {
        // Aynı anda girilen fiyatlarda en son eklenen kayıt önceliklidir.
        public static Dictionary<int, List<MarketOffer>> Latest()
        {
            const string sql = @"
WITH Ranked AS (
 SELECT ProductID,MarketID,Price,PriceDate,IsDiscounted,Source,
 ROW_NUMBER() OVER (PARTITION BY ProductID,MarketID ORDER BY PriceDate DESC,PriceID DESC) AS rn
 FROM dbo.MarketPrices WHERE PriceDate <= SYSDATETIME()
)
SELECT r.ProductID,m.MarketName,r.Price,r.PriceDate,r.IsDiscounted,r.Source
FROM Ranked r JOIN dbo.Markets m ON m.MarketID=r.MarketID
WHERE r.rn=1 AND " + ComBuy.Catalog.CatalogRepository.ActiveMarket + @" ORDER BY r.ProductID,r.Price,m.MarketName,m.MarketID;";
            var result = new Dictionary<int, List<MarketOffer>>();
            using (var db = new SqlConnection(DatabaseConfig.GetConnectionString()))
            using (var cmd = new SqlCommand(sql, db))
            {
                db.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int id = reader.GetInt32(0);
                        if (!result.TryGetValue(id, out var list))
                            result[id] = list = new List<MarketOffer>();
                        list.Add(new MarketOffer {
                            Market = reader.GetString(1), Price = reader.GetDecimal(2),
                            Date = reader.GetDateTime(3), Discount = reader.GetBoolean(4),
                            Source = reader.GetString(5)
                        });
                    }
                }
            }
            return result;
        }
    }
}
