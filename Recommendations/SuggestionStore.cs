using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

namespace ComBuy.Recommendations
{
    internal sealed class SuggestionView
    {
        public SuggestionView(int productId, string productName, string category, bool isCoPurchase)
        {
            ProductId = productId;
            ProductName = productName;
            Category = category;
            Method = isCoPurchase ? "Birlikte satın alınan" : "Aynı kategori";
        }

        public int ProductId { get; }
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
SELECT p.ProductID, p.ProductName, c.CategoryName
FROM dbo.Products AS p
JOIN dbo.Categories AS c ON c.CategoryID = p.CategoryID
ORDER BY p.ProductName, c.CategoryName, p.ProductID;";

        private const string SuggestionsQuery = @"
SELECT s.ProductID, p.ProductName, c.CategoryName, MAX(s.Score) AS Score
FROM dbo.ProductSuggestions AS s
JOIN dbo.Products AS p ON p.ProductID = s.SuggestedProductID
JOIN dbo.Categories AS c ON c.CategoryID = p.CategoryID
WHERE s.ProductID <> s.SuggestedProductID
GROUP BY s.ProductID, p.ProductID, p.ProductName, c.CategoryName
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
                        suggestions.Add(new SuggestionView(reader.GetInt32(0), reader.GetString(1),
                            reader.GetString(2), !reader.IsDBNull(3)));
                    }
                    var stored = suggestions.ToLookup(suggestion => suggestion.ProductId);
                    foreach (CatalogProduct product in catalog)
                    {
                        int missing = 3 - stored[product.Id].Count();
                        var existingNames = new HashSet<string>(stored[product.Id].Select(s => s.ProductName));
                        var candidates = catalog.Where(candidate => candidate.Category == product.Category &&
                            candidate.Id != product.Id && candidate.Name != product.Name &&
                            !existingNames.Contains(candidate.Name))
                            .GroupBy(candidate => candidate.Name).Select(group => group.First()).Take(System.Math.Max(0, missing));
                        foreach (CatalogProduct candidate in candidates)
                        {
                            suggestions.Add(new SuggestionView(product.Id, candidate.Name, candidate.Category, false));
                        }
                    }
                    return new SuggestionCatalog(catalog, suggestions);
                }
            }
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
                catalog.Add(new CatalogProduct(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
            }
            return catalog;
        }
    }
}
