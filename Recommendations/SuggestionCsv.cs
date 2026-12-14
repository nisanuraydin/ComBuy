using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace ComBuy.Recommendations
{
    internal sealed class CatalogProduct
    {
        public CatalogProduct(int id, string name, string category)
        {
            Id = id;
            Name = name;
            Category = category;
        }

        public int Id { get; }
        public string Name { get; }
        public string Category { get; }
        public string DisplayName => $"{Name} ({Category})";
    }

    internal sealed class SuggestionRow
    {
        public SuggestionRow(int productId, int suggestedProductId, double? score)
        {
            ProductId = productId;
            SuggestedProductId = suggestedProductId;
            Score = score;
        }

        public int ProductId { get; }
        public int SuggestedProductId { get; }
        public double? Score { get; }
    }

    internal static class SuggestionCsv
    {
        private static readonly string[] Header =
        {
            "ProductID", "SuggestedProductID", "Score", "ProductName", "CategoryName",
            "SuggestedProductName", "SuggestedCategoryName"
        };

        public static void WriteCatalog(string path, IEnumerable<CatalogProduct> products)
        {
            using (var writer = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                writer.WriteLine("ProductID,ProductName,CategoryName");
                foreach (CatalogProduct product in products)
                {
                    writer.WriteLine($"{product.Id.ToString(CultureInfo.InvariantCulture)},{Quote(product.Name)},{Quote(product.Category)}");
                }
            }
        }

        public static List<SuggestionRow> Read(string path, IEnumerable<CatalogProduct> catalog)
        {
            var productsByLabel = catalog.ToLookup(product => Tuple.Create(product.Name, product.Category));
            var suggestions = new List<SuggestionRow>();
            var seen = new HashSet<Tuple<int, int>>();
            var counts = new Dictionary<int, int>();

            using (var parser = new TextFieldParser(path, new UTF8Encoding(false, true)))
            {
                parser.SetDelimiters(",");
                parser.HasFieldsEnclosedInQuotes = true;
                parser.TrimWhiteSpace = false;
                if (parser.EndOfData || !parser.ReadFields().SequenceEqual(Header))
                {
                    throw new InvalidDataException("CSV başlığı öneri dosyası biçimiyle uyuşmuyor.");
                }

                while (!parser.EndOfData)
                {
                    long line = parser.LineNumber;
                    string[] fields = parser.ReadFields();
                    if (fields.Length != Header.Length ||
                        !TryReadId(fields[0], out int sourceId) || !TryReadId(fields[1], out int targetId))
                    {
                        throw InvalidRow(line, "Sütunlar veya ürün kimlikleri geçersiz.");
                    }

                    int productId = ResolveProduct(productsByLabel, sourceId, fields[3], fields[4], line);
                    int suggestedId = ResolveProduct(productsByLabel, targetId, fields[5], fields[6], line);
                    double? score = ReadScore(fields[2], line);
                    if (!score.HasValue && fields[4] != fields[6])
                    {
                        throw InvalidRow(line, "Kategori önerileri aynı kategoride olmalı.");
                    }
                    if (productId == suggestedId || !seen.Add(Tuple.Create(productId, suggestedId)))
                    {
                        throw InvalidRow(line, "Bir ürün kendisine önerilemez ve ürün çifti tekrarlanamaz.");
                    }

                    counts.TryGetValue(productId, out int count);
                    if (count == 3)
                    {
                        throw InvalidRow(line, "Her ürün için en fazla üç öneri olabilir.");
                    }
                    counts[productId] = count + 1;
                    suggestions.Add(new SuggestionRow(productId, suggestedId, score));
                }
            }
            return suggestions;
        }

        private static int ResolveProduct(ILookup<Tuple<string, string>, CatalogProduct> productsByLabel,
            int fileId, string name, string category, long line)
        {
            // A unique label can be resolved on another LocalDB even if it has different identity values.
            CatalogProduct[] matches = productsByLabel[Tuple.Create(name, category)].ToArray();
            if (matches.Length == 1)
            {
                return matches[0].Id;
            }
            if (matches.Any(product => product.Id == fileId))
            {
                return fileId;
            }
            throw InvalidRow(line, $"“{name}” ({category}) katalogda bulunamadı veya birden fazla ürünle eşleşti.");
        }

        private static bool TryReadId(string field, out int id)
        {
            return int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
        }

        private static double? ReadScore(string field, long line)
        {
            if (field.Length == 0)
            {
                return null;
            }
            if (!double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out double score) ||
                !(score > 0 && score <= 1))
            {
                throw InvalidRow(line, "Skor 0'dan büyük ve 1'den küçük veya 1'e eşit olmalı.");
            }
            return score;
        }

        private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";

        private static InvalidDataException InvalidRow(long line, string message)
        {
            return new InvalidDataException($"CSV satır {line}: {message}");
        }
    }
}
