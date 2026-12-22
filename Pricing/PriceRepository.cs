using System;
using System.Data;
using System.Collections.Generic;
using System.Data.SqlClient;
using ComBuy.Catalog;

namespace ComBuy.Pricing
{
    public sealed class PriceRepository
    {
        // Her yeni fiyat ayrı bir kayıttır. Geçmiş fiyatlar korunur.
        public int AddPrice(MarketPriceModel price)
        {
            ValidatePrice(price);

            const string sql = @"
                INSERT INTO dbo.MarketPrices (ProductID, MarketID, Price, PriceDate, IsDiscounted, Source)
                OUTPUT INSERTED.PriceID
                VALUES (@ProductID, @MarketID, @Price, @PriceDate, @IsDiscounted, N'Manual');";

            using (var connection = new SqlConnection(DatabaseConfig.GetConnectionString()))
            using (var command = new SqlCommand(sql, connection))
            {
                AddPriceParameters(command, price);
                connection.Open();
                return (int)command.ExecuteScalar();
            }
        }

        // Yalnızca hatalı girilmiş bir kaydı düzeltir. Yeni fiyatlar için AddPrice kullanılır.
        public bool UpdatePrice(MarketPriceModel price)
        {
            ValidatePrice(price);
            if (price.PriceID <= 0)
                throw new ArgumentException("Düzeltilecek fiyat kaydını seçin.", nameof(price));

            const string sql = @"
                UPDATE dbo.MarketPrices
                SET ProductID = @ProductID, MarketID = @MarketID,
                    Price = @Price, PriceDate = @PriceDate, IsDiscounted = @IsDiscounted
                WHERE PriceID = @PriceID;";

            using (var connection = new SqlConnection(DatabaseConfig.GetConnectionString()))
            using (var command = new SqlCommand(sql, connection))
            {
                AddPriceParameters(command, price);
                command.Parameters.Add("@PriceID", SqlDbType.Int).Value = price.PriceID;
                connection.Open();
                return command.ExecuteNonQuery() == 1;
            }
        }

        private static void ValidatePrice(MarketPriceModel price)
        {
            if (price == null)
                throw new ArgumentNullException(nameof(price));
            if (price.ProductID <= 0 || price.MarketID <= 0)
                throw new ArgumentException("Ürün ve market seçmelisiniz.", nameof(price));
            if (price.Price <= 0m || price.Price > 99999999.99m ||
                decimal.Round(price.Price, 2) != price.Price)
                throw new ArgumentException("Fiyat 0,01 ile 99.999.999,99 TL arasında ve en fazla iki ondalık basamaklı olmalıdır.", nameof(price));
            if (price.PriceDate == DateTime.MinValue)
                throw new ArgumentException("Fiyat tarihini girin.", nameof(price));
        }

        private static void AddPriceParameters(SqlCommand command, MarketPriceModel price)
        {
            command.Parameters.Add("@ProductID", SqlDbType.Int).Value = price.ProductID;
            command.Parameters.Add("@MarketID", SqlDbType.Int).Value = price.MarketID;
            var amount = command.Parameters.Add("@Price", SqlDbType.Decimal);
            amount.Precision = 10;
            amount.Scale = 2;
            amount.Value = price.Price;
            command.Parameters.Add("@PriceDate", SqlDbType.DateTime2).Value = price.PriceDate;
            command.Parameters.Add("@IsDiscounted", SqlDbType.Bit).Value = price.IsDiscounted;
        }

        public List<MarketPriceModel> GetAllPrices()
        {
            return ReadPrices(null, null);
        }

        public List<MarketPriceModel> GetHistory(int productId, int marketId)
        {
            return ReadPrices(productId, marketId);
        }

        private List<MarketPriceModel> ReadPrices(int? productId, int? marketId)
        {
            const string sql = @"
                SELECT PriceID, ProductID, MarketID, Price, PriceDate, IsDiscounted, Source
                FROM dbo.MarketPrices
                WHERE (@product IS NULL OR ProductID=@product)
                  AND (@market IS NULL OR MarketID=@market)
                ORDER BY PriceDate DESC, PriceID DESC;";

            var prices = new List<MarketPriceModel>();

            using (var connection = new SqlConnection(DatabaseConfig.GetConnectionString()))
            using (var command = new SqlCommand(sql, connection))
            {
                connection.Open();
                command.Parameters.Add("@product", SqlDbType.Int).Value = (object)productId ?? DBNull.Value;
                command.Parameters.Add("@market", SqlDbType.Int).Value = (object)marketId ?? DBNull.Value;
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        prices.Add(new MarketPriceModel
                        {
                            PriceID = reader.GetInt32(0),
                            ProductID = reader.GetInt32(1),
                            MarketID = reader.GetInt32(2),
                            Price = reader.GetDecimal(3),
                            PriceDate = reader.GetDateTime(4),
                            IsDiscounted = reader.GetBoolean(5),
                            Source = reader.GetString(6)
                        });
                    }
                }
            }

            return prices;
        }
    }
}
