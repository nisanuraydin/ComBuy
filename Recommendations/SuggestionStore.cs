using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.IO;

namespace ComBuy.Recommendations
{
    internal sealed class SuggestionView
    {
        public SuggestionView(int productId, int suggestedProductId, string productName, string category, bool isCoPurchase, bool sameCategory = false)
        {
            ProductId = productId;
            SuggestedProductId = suggestedProductId;
            ProductName = productName;
            Category = category;
            Method = isCoPurchase ? "Aynı sepetlerde" : sameCategory ? "Aynı kategori" : "Birlikte iyi gider";
        }

        public int ProductId { get; }
        public int SuggestedProductId { get; }
        public string ProductName { get; }
        public string Category { get; }
        public string Method { get; }
    }

    internal sealed class SuggestionCatalog
    {
        public SuggestionCatalog(List<CatalogProduct> products, List<SuggestionView> suggestions)
        {
            Products = products;
            Suggestions = suggestions.ToLookup(suggestion => suggestion.ProductId);
        }

        public List<CatalogProduct> Products { get; }
        public ILookup<int, SuggestionView> Suggestions { get; }
    }

    internal sealed class SuggestionStore
    {
        private const string CatalogQuery = @"
SELECT p.ProductID, p.ProductName, c.CategoryName, p.Barcode
FROM dbo.Products AS p
JOIN dbo.Categories AS c ON c.CategoryID = p.CategoryID
WHERE " + Catalog.CatalogRepository.ActiveProduct + @"
ORDER BY p.ProductName, c.CategoryName, p.ProductID;";

        private const string SuggestionsQuery = @"
SELECT s.ProductID, p.ProductName, c.CategoryName, MAX(s.Score) AS Score,
       CAST(CASE WHEN src.CategoryID = p.CategoryID THEN 1 ELSE 0 END AS bit), p.ProductID
FROM dbo.ProductSuggestions AS s
JOIN dbo.Products AS src ON src.ProductID = s.ProductID
JOIN dbo.Products AS p ON p.ProductID = s.SuggestedProductID
JOIN dbo.Categories AS c ON c.CategoryID = p.CategoryID
WHERE s.ProductID <> s.SuggestedProductID AND " + Catalog.CatalogRepository.ActiveProduct + @"
GROUP BY s.ProductID, p.ProductID, p.ProductName, c.CategoryName, src.CategoryID, p.CategoryID
ORDER BY s.ProductID, Score DESC, p.ProductID;";

        private readonly string connectionString;

        public SuggestionStore(string connectionString)
        {
            this.connectionString = connectionString;
        }

        public SuggestionCatalog Load()
        {
            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(CatalogQuery + SuggestionsQuery, connection))
            {
                connection.Open();
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    List<CatalogProduct> catalog = ReadCatalog(reader);
                    reader.NextResult();
                    var suggestions = new List<SuggestionView>();
                    while (reader.Read())
                    {
                        suggestions.Add(new SuggestionView(reader.GetInt32(0), reader.GetInt32(5), reader.GetString(1),
                            reader.GetString(2), !reader.IsDBNull(3), reader.GetBoolean(4)));
                    }
                    return BuildCatalog(catalog, suggestions);
                }
            }
        }

        internal static string FindAsset(string fileName)
        {
            var directory = new DirectoryInfo(System.AppDomain.CurrentDomain.BaseDirectory);
            // Support both a packaged Recommendations folder and Visual Studio bin/Debug or bin/Release.
            for (int depth = 0; directory != null && depth <= 3; depth++, directory = directory.Parent)
            {
                if (depth > 0 && !File.Exists(Path.Combine(directory.FullName, "ComBuy.csproj")))
                    continue;
                string path = Path.Combine(directory.FullName, "Recommendations", fileName);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        private static SuggestionCatalog BuildCatalog(List<CatalogProduct> catalog, List<SuggestionView> stored)
        {
            var byId = catalog.ToDictionary(p => p.Id);
            var results = new List<SuggestionView>();
            string path = FindAsset("demo_suggestions.csv");
            if (path != null)
            {
                foreach (var row in SuggestionCsv.Read(path, catalog, skipUnavailable: true))
                {
                    var target = byId[row.SuggestedProductId];
                    results.Add(new SuggestionView(row.ProductId, target.Id, target.Name, target.Category, row.Score.HasValue));
                }

            }

            var prepared = results.ToLookup(s => s.ProductId);
            var previous = stored.ToLookup(s => s.ProductId);
            foreach (var product in catalog)
            {
                var names = new HashSet<string>(prepared[product.Id].Select(s => s.ProductName)) { product.Name };
                int missing = 3 - prepared[product.Id].Count();
                if (missing <= 0) continue;
                var alternatives = catalog.Where(p => p.Category == product.Category)
                    .Select(p => new SuggestionView(product.Id, p.Id, p.Name, p.Category, false, true));
                results.AddRange(previous[product.Id].Concat(alternatives)
                    .Where(s => names.Add(s.ProductName)).Take(missing));
            }
            return new SuggestionCatalog(catalog, results);
        }

        public void ExportCatalog(string path)
        {
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                SuggestionCsv.WriteCatalog(path, ReadCatalog(connection, null));
            }
        }

        public void ReplaceSuggestions(string path)
        {
            using (var connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    List<CatalogProduct> catalog = ReadCatalog(connection, transaction);
                    List<SuggestionRow> suggestions = SuggestionCsv.Read(path, catalog);

                    using (var command = new SqlCommand("DELETE FROM dbo.ProductSuggestions WITH (TABLOCKX);",
                        connection, transaction))
                    {
                        command.ExecuteNonQuery();
                        command.CommandText = @"
INSERT INTO dbo.ProductSuggestions (ProductID, SuggestedProductID, Score)
VALUES (@product, @suggested, @score);";
                        SqlParameter product = command.Parameters.Add("@product", SqlDbType.Int);
                        SqlParameter suggested = command.Parameters.Add("@suggested", SqlDbType.Int);
                        SqlParameter score = command.Parameters.Add("@score", SqlDbType.Float);
                        foreach (SuggestionRow suggestion in suggestions)
                        {
                            product.Value = suggestion.ProductId;
                            suggested.Value = suggestion.SuggestedProductId;
                            score.Value = (object)suggestion.Score ?? System.DBNull.Value;
                            command.ExecuteNonQuery();
                        }
                    }
                    transaction.Commit();
                }
            }
        }

        private static List<CatalogProduct> ReadCatalog(SqlConnection connection, SqlTransaction transaction)
        {
            using (var command = new SqlCommand(CatalogQuery, connection, transaction))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                return ReadCatalog(reader);
            }
        }

        private static List<CatalogProduct> ReadCatalog(SqlDataReader reader)
        {
            var catalog = new List<CatalogProduct>();
            while (reader.Read())
            {
                catalog.Add(new CatalogProduct(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3)));
            }
            return catalog;
        }
    }
}
