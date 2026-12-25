using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace ComBuy.Catalog
{
    public sealed class CatalogRepository
    {
        // Match the exact seed identities, including the two brands used by the old price script.
        internal const string ActiveProduct = @"NOT (p.Barcode IS NULL AND (
            (ISNULL(p.Brand,N'') IN (N'Demo Marka',N'Bereket Ovası') AND p.Unit=N'kg' AND
                ((p.ProductName=N'Pirinç 1 kg' AND p.PackageSize=1) OR
                 (p.ProductName=N'Pirinç 2 kg' AND p.PackageSize=2))) OR
            (ISNULL(p.Brand,N'') IN (N'Demo Marka',N'Gün Çiftliği') AND
                ((p.ProductName=N'Süt 1 L' AND p.Unit=N'L' AND p.PackageSize=1) OR
                 (p.ProductName=N'Yumurta 10 adet' AND p.Unit=N'adet' AND p.PackageSize=10)))))";
        internal const string ActiveMarket = @"NOT (ISNULL(m.City,N'')=N'Bandırma'
            AND m.MarketName IN (N'Örnek Market A',N'Örnek Market B'))";

        private static readonly HashSet<string> AllowedUnits =
            new HashSet<string>(StringComparer.Ordinal) { "kg", "L", "adet" };

        private readonly string _connectionString;

        public CatalogRepository()
            : this(DatabaseConfig.GetConnectionString())
        {
        }

        public CatalogRepository(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Veritabanı bağlantı dizesi boş olamaz.", nameof(connectionString));

            _connectionString = connectionString;
        }

        public string ConnectionString => _connectionString;

        #region Categories CRUD

        public List<CategoryModel> GetCategories()
        {
            const string sql = @"
SELECT CategoryID, CategoryName
FROM dbo.Categories
ORDER BY CategoryName, CategoryID;";

            var categories = new List<CategoryModel>();
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        categories.Add(new CategoryModel
                        {
                            CategoryID = reader.GetInt32(0),
                            CategoryName = reader.GetString(1)
                        });
                    }
                }
            }

            return categories;
        }

        public int AddCategory(string categoryName)
        {
            var normalizedName = NormalizeRequired(categoryName, "Kategori adı boş olamaz.", 100);

            const string duplicateCheckSql = @"
SELECT COUNT(1)
FROM dbo.Categories
WHERE LOWER(LTRIM(RTRIM(CategoryName))) = LOWER(@CategoryName);";

            const string insertSql = @"
INSERT INTO dbo.Categories (CategoryName)
VALUES (@CategoryName);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();

                using (var checkCmd = new SqlCommand(duplicateCheckSql, connection))
                {
                    checkCmd.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 100).Value = normalizedName;
                    if ((int)checkCmd.ExecuteScalar() > 0)
                    {
                        throw new InvalidOperationException("Bu isimde bir kategori zaten mevcut.");
                    }
                }

                using (var insertCmd = new SqlCommand(insertSql, connection))
                {
                    insertCmd.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 100).Value = normalizedName;
                    return (int)insertCmd.ExecuteScalar();
                }
            }
        }

        public void UpdateCategory(int categoryId, string categoryName)
        {
            if (categoryId <= 0)
                throw new ArgumentOutOfRangeException(nameof(categoryId), "Geçerli bir kategori seçilmelidir.");

            var normalizedName = NormalizeRequired(categoryName, "Kategori adı boş olamaz.", 100);

            const string duplicateCheckSql = @"
SELECT COUNT(1)
FROM dbo.Categories
WHERE LOWER(LTRIM(RTRIM(CategoryName))) = LOWER(@CategoryName)
  AND CategoryID <> @CategoryID;";

            const string updateSql = @"
UPDATE dbo.Categories
SET CategoryName = @CategoryName
WHERE CategoryID = @CategoryID;";

            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();

                using (var checkCmd = new SqlCommand(duplicateCheckSql, connection))
                {
                    checkCmd.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 100).Value = normalizedName;
                    checkCmd.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
                    if ((int)checkCmd.ExecuteScalar() > 0)
                    {
                        throw new InvalidOperationException("Bu isimde başka bir kategori zaten mevcut.");
                    }
                }

                using (var updateCmd = new SqlCommand(updateSql, connection))
                {
                    updateCmd.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 100).Value = normalizedName;
                    updateCmd.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
                    var affected = updateCmd.ExecuteNonQuery();
                    if (affected == 0)
                    {
                        throw new InvalidOperationException("Güncellenecek kategori bulunamadı.");
                    }
                }
            }
        }

        public void DeleteCategory(int categoryId)
        {
            if (categoryId <= 0)
                throw new ArgumentOutOfRangeException(nameof(categoryId), "Geçerli bir kategori seçilmelidir.");

            const string deleteSql = @"
DELETE FROM dbo.Categories
WHERE CategoryID = @CategoryID;";

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(deleteSql, connection))
                {
                    command.Parameters.Add("@CategoryID", SqlDbType.Int).Value = categoryId;
                    connection.Open();
                    var affected = command.ExecuteNonQuery();
                    if (affected == 0)
                    {
                        throw new InvalidOperationException("Silinecek kategori bulunamadı.");
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException(
                    "Bu kategoriye bağlı ürünler bulunduğu için silinemez. Önce ilgili ürünleri başka bir kategoriye taşıyın veya silin.",
                    ex);
            }
        }

        #endregion

        #region Markets CRUD

        public List<MarketModel> GetMarkets()
        {
            const string sql = @"
SELECT MarketID, MarketName, City
FROM dbo.Markets m
WHERE " + ActiveMarket + @"
ORDER BY MarketName, MarketID;";

            var markets = new List<MarketModel>();
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        markets.Add(new MarketModel
                        {
                            MarketID = reader.GetInt32(0),
                            MarketName = reader.GetString(1),
                            City = reader.IsDBNull(2) ? string.Empty : reader.GetString(2)
                        });
                    }
                }
            }

            return markets;
        }

        public int AddMarket(string marketName, string city)
        {
            var normalizedName = NormalizeRequired(marketName, "Market adı boş olamaz.", 100);
            var normalizedCity = NormalizeOptional(city, 100);

            const string sql = @"
INSERT INTO dbo.Markets (MarketName, City)
VALUES (@MarketName, @City);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@MarketName", SqlDbType.NVarChar, 100).Value = normalizedName;
                command.Parameters.Add("@City", SqlDbType.NVarChar, 100).Value =
                    (object)normalizedCity ?? DBNull.Value;

                connection.Open();
                return (int)command.ExecuteScalar();
            }
        }

        public void UpdateMarket(int marketId, string marketName, string city)
        {
            if (marketId <= 0)
                throw new ArgumentOutOfRangeException(nameof(marketId), "Geçerli bir market seçilmelidir.");

            var normalizedName = NormalizeRequired(marketName, "Market adı boş olamaz.", 100);
            var normalizedCity = NormalizeOptional(city, 100);

            const string sql = @"
UPDATE dbo.Markets
SET MarketName = @MarketName,
    City = @City
WHERE MarketID = @MarketID;";

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@MarketName", SqlDbType.NVarChar, 100).Value = normalizedName;
                command.Parameters.Add("@City", SqlDbType.NVarChar, 100).Value =
                    (object)normalizedCity ?? DBNull.Value;
                command.Parameters.Add("@MarketID", SqlDbType.Int).Value = marketId;

                connection.Open();
                var affected = command.ExecuteNonQuery();
                if (affected == 0)
                {
                    throw new InvalidOperationException("Güncellenecek market bulunamadı.");
                }
            }
        }

        public void DeleteMarket(int marketId)
        {
            if (marketId <= 0)
                throw new ArgumentOutOfRangeException(nameof(marketId), "Geçerli bir market seçilmelidir.");

            const string sql = @"
DELETE FROM dbo.Markets
WHERE MarketID = @MarketID;";

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    command.Parameters.Add("@MarketID", SqlDbType.Int).Value = marketId;
                    connection.Open();
                    var affected = command.ExecuteNonQuery();
                    if (affected == 0)
                    {
                        throw new InvalidOperationException("Silinecek market bulunamadı.");
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException(
                    "Bu markete ait fiyat kayıtları bulunduğu için market silinemez.",
                    ex);
            }
        }

        #endregion

        #region Products CRUD & Search

        public List<ProductModel> SearchProducts(string searchTerm = null, int? categoryId = null)
        {
            const string sql = @"
SELECT
    p.ProductID,
    p.Barcode,
    p.ProductName,
    p.Brand,
    p.CategoryID,
    c.CategoryName,
    p.Unit,
    p.PackageSize
FROM dbo.Products AS p
INNER JOIN dbo.Categories AS c ON c.CategoryID = p.CategoryID
WHERE " + ActiveProduct + @" AND (@Search IS NULL
       OR p.ProductName LIKE @SearchPattern
       OR ISNULL(p.Barcode, N'') LIKE @SearchPattern
       OR ISNULL(p.Brand, N'') LIKE @SearchPattern)
  AND (@CategoryID IS NULL OR p.CategoryID = @CategoryID)
ORDER BY p.ProductName, p.ProductID;";

            var trimmedSearch = string.IsNullOrWhiteSpace(searchTerm) ? null : searchTerm.Trim();
            var pattern = trimmedSearch == null ? null : "%" + trimmedSearch + "%";

            var products = new List<ProductModel>();
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@Search", SqlDbType.NVarChar, 200).Value =
                    (object)trimmedSearch ?? DBNull.Value;
                command.Parameters.Add("@SearchPattern", SqlDbType.NVarChar, 204).Value =
                    (object)pattern ?? DBNull.Value;
                command.Parameters.Add("@CategoryID", SqlDbType.Int).Value =
                    categoryId.HasValue && categoryId.Value > 0 ? (object)categoryId.Value : DBNull.Value;

                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        products.Add(new ProductModel
                        {
                            ProductID = reader.GetInt32(0),
                            Barcode = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                            ProductName = reader.GetString(2),
                            Brand = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                            CategoryID = reader.GetInt32(4),
                            CategoryName = reader.GetString(5),
                            Unit = reader.GetString(6),
                            PackageSize = reader.GetDecimal(7)
                        });
                    }
                }
            }

            return products;
        }

        public int AddProduct(ProductModel product)
        {
            ValidateProduct(product);

            const string sql = @"
INSERT INTO dbo.Products (Barcode, ProductName, Brand, CategoryID, Unit, PackageSize)
VALUES (@Barcode, @ProductName, @Brand, @CategoryID, @Unit, @PackageSize);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    BindProductParameters(command, product);
                    connection.Open();
                    return (int)command.ExecuteScalar();
                }
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                throw new InvalidOperationException("Bu barkod başka bir ürüne zaten tanımlı.", ex);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Seçilen kategori bulunamadı veya geçersiz alan değeri girildi.", ex);
            }
        }

        public void UpdateProduct(ProductModel product)
        {
            if (product == null)
                throw new ArgumentNullException(nameof(product));
            if (product.ProductID <= 0)
                throw new ArgumentOutOfRangeException(nameof(product), "Geçerli bir ürün seçilmelidir.");

            ValidateProduct(product);

            const string sql = @"
UPDATE dbo.Products
SET Barcode = @Barcode,
    ProductName = @ProductName,
    Brand = @Brand,
    CategoryID = @CategoryID,
    Unit = @Unit,
    PackageSize = @PackageSize
WHERE ProductID = @ProductID;";

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    BindProductParameters(command, product);
                    command.Parameters.Add("@ProductID", SqlDbType.Int).Value = product.ProductID;
                    connection.Open();
                    var affected = command.ExecuteNonQuery();
                    if (affected == 0)
                    {
                        throw new InvalidOperationException("Güncellenecek ürün bulunamadı.");
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                throw new InvalidOperationException("Bu barkod başka bir ürüne zaten tanımlı.", ex);
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Seçilen kategori bulunamadı veya geçersiz alan değeri girildi.", ex);
            }
        }

        public void DeleteProduct(int productId)
        {
            if (productId <= 0)
                throw new ArgumentOutOfRangeException(nameof(productId), "Geçerli bir ürün seçilmelidir.");

            const string sql = @"
DELETE FROM dbo.Products
WHERE ProductID = @ProductID;";

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    command.Parameters.Add("@ProductID", SqlDbType.Int).Value = productId;
                    connection.Open();
                    var affected = command.ExecuteNonQuery();
                    if (affected == 0)
                    {
                        throw new InvalidOperationException("Silinecek ürün bulunamadı.");
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException(
                    "Bu ürün fiyat geçmişi, alışveriş listesi veya ürün önerilerinde kullanıldığı için silinemez.",
                    ex);
            }
        }

        #endregion

        #region Catalog Discovery & Market Offers

        public Dictionary<int, List<CatalogMarketOffer>> GetLatestProductOffers()
        {
            const string sql = @"
WITH RankedPrices AS (
    SELECT
        mp.ProductID,
        mp.MarketID,
        mp.Price,
        mp.PriceDate,
        mp.IsDiscounted,
        mp.Source,
        ROW_NUMBER() OVER (
            PARTITION BY mp.ProductID, mp.MarketID
            ORDER BY mp.PriceDate DESC, mp.PriceID DESC
        ) AS RowNum
    FROM dbo.MarketPrices AS mp
    WHERE mp.PriceDate <= SYSDATETIME()
)
SELECT
    r.ProductID,
    r.MarketID,
    m.MarketName,
    m.City,
    r.Price,
    r.PriceDate,
    r.IsDiscounted,
    r.Source
FROM RankedPrices AS r
INNER JOIN dbo.Markets AS m ON m.MarketID = r.MarketID
WHERE r.RowNum = 1 AND " + ActiveMarket + @"
ORDER BY r.ProductID, r.Price ASC, m.MarketName ASC, r.MarketID ASC;";

            var map = new Dictionary<int, List<CatalogMarketOffer>>();
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var productId = reader.GetInt32(0);
                        if (!map.TryGetValue(productId, out var offers))
                        {
                            offers = new List<CatalogMarketOffer>();
                            map[productId] = offers;
                        }

                        offers.Add(new CatalogMarketOffer
                        {
                            MarketID = reader.GetInt32(1),
                            MarketName = reader.GetString(2),
                            City = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                            Price = reader.GetDecimal(4),
                            PriceDate = reader.GetDateTime(5),
                            IsDiscounted = reader.GetBoolean(6),
                            Source = reader.GetString(7)
                        });
                    }
                }
            }

            return map;
        }

        public List<MarketCatalogSummary> BuildMarketSummaries(
            IEnumerable<MarketModel> markets,
            Dictionary<int, List<CatalogMarketOffer>> offersByProduct)
        {
            var summaries = new Dictionary<int, MarketCatalogSummary>();
            if (markets != null)
            {
                foreach (var market in markets)
                {
                    summaries[market.MarketID] = new MarketCatalogSummary
                    {
                        Market = market
                    };
                }
            }

            if (offersByProduct != null)
            {
                foreach (var kvp in offersByProduct)
                {
                    var offers = kvp.Value;
                    if (offers == null || offers.Count == 0)
                        continue;

                    var minPrice = offers[0].Price;
                    foreach (var offer in offers)
                    {
                        if (!summaries.TryGetValue(offer.MarketID, out var summary))
                            continue;

                        summary.ProductCount++;
                        if (offer.IsDiscounted)
                            summary.DiscountedCount++;
                        if (offer.Price == minPrice)
                            summary.CheapestWinCount++;
                        if (!summary.LastPriceDate.HasValue || offer.PriceDate > summary.LastPriceDate.Value)
                            summary.LastPriceDate = offer.PriceDate;
                    }
                }
            }

            var result = new List<MarketCatalogSummary>(summaries.Values);
            result.Sort((a, b) =>
            {
                var countCompare = b.ProductCount.CompareTo(a.ProductCount);
                if (countCompare != 0)
                    return countCompare;
                return string.Compare(a.Market?.MarketName, b.Market?.MarketName, StringComparison.CurrentCultureIgnoreCase);
            });
            return result;
        }

        #endregion

        private static void ValidateProduct(ProductModel product)
        {
            if (product == null)
                throw new ArgumentNullException(nameof(product));

            product.ProductName = NormalizeRequired(product.ProductName, "Ürün adı boş olamaz.", 200);
            product.Barcode = NormalizeOptional(product.Barcode, 20);
            product.Brand = NormalizeOptional(product.Brand, 100);

            if (product.CategoryID <= 0)
                throw new ArgumentException("Geçerli bir kategori seçilmelidir.", nameof(product));

            var unit = (product.Unit ?? string.Empty).Trim();
            if (!AllowedUnits.Contains(unit))
                throw new ArgumentException("Birim yalnızca 'kg', 'L' veya 'adet' olabilir.", nameof(product));
            product.Unit = unit;

            if (product.PackageSize <= 0)
                throw new ArgumentException("Paket boyutu 0'dan büyük olmalıdır.", nameof(product));
        }

        private static void BindProductParameters(SqlCommand command, ProductModel product)
        {
            command.Parameters.Add("@Barcode", SqlDbType.NVarChar, 20).Value =
                (object)product.Barcode ?? DBNull.Value;
            command.Parameters.Add("@ProductName", SqlDbType.NVarChar, 200).Value = product.ProductName;
            command.Parameters.Add("@Brand", SqlDbType.NVarChar, 100).Value =
                (object)product.Brand ?? DBNull.Value;
            command.Parameters.Add("@CategoryID", SqlDbType.Int).Value = product.CategoryID;
            command.Parameters.Add("@Unit", SqlDbType.NVarChar, 10).Value = product.Unit;

            var packageParam = command.Parameters.Add("@PackageSize", SqlDbType.Decimal);
            packageParam.Precision = 10;
            packageParam.Scale = 3;
            packageParam.Value = product.PackageSize;
        }

        private static string NormalizeRequired(string value, string emptyMessage, int maxLength)
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                throw new ArgumentException(emptyMessage);
            if (trimmed.Length > maxLength)
                throw new ArgumentException(string.Format("En fazla {0} karakter girilebilir.", maxLength));
            return trimmed;
        }

        private static string NormalizeOptional(string value, int maxLength)
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                return null;
            if (trimmed.Length > maxLength)
                throw new ArgumentException(string.Format("En fazla {0} karakter girilebilir.", maxLength));
            return trimmed;
        }
    }
}
