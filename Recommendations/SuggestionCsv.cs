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
        public CatalogProduct(int id, string name, string category, string barcode = null)
        {
            Id = id;
            Barcode = barcode;
            Name = name;
            Category = category;
        }

        public int Id { get; }
        public string Barcode { get; }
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

        public static List<SuggestionRow> Read(string path, IEnumerable<CatalogProduct> catalog,
            bool skipUnavailable = false)
        {
            var productsByLabel = catalog.ToLookup(product => Tuple.Create(product.Name, product.Category));
            var labels = new Dictionary<int, Tuple<string, string>>();
            var parsed = new List<SuggestionRow>();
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

                    RegisterLabel(labels, sourceId, fields[3], fields[4], line);
                    RegisterLabel(labels, targetId, fields[5], fields[6], line);
                    double? score = ReadScore(fields[2], line);
                    if (sourceId == targetId || fields[3] == fields[5] || !seen.Add(Tuple.Create(sourceId, targetId)))
                    {
                        throw InvalidRow(line, "Bir ürün kendisine önerilemez ve ürün çifti tekrarlanamaz.");
                    }

                    counts.TryGetValue(sourceId, out int count);
                    if (count == 3)
                    {
                        throw InvalidRow(line, "Her ürün için en fazla üç öneri olabilir.");
                    }
                    counts[sourceId] = count + 1;
                    parsed.Add(new SuggestionRow(sourceId, targetId, score));
                }
            }
            var ids = new Dictionary<int, int>();
            foreach (var group in labels.GroupBy(pair => pair.Value))
            {
                var local = productsByLabel[group.Key].Select(p => p.Id).OrderBy(id => id).ToArray();
                var file = group.Select(pair => pair.Key).OrderBy(id => id).ToArray();
                // Equal labels (e.g. Labne) get distinct slots even after LocalDB reseeding.
                for (int i = 0; i < file.Length; i++)
                {
                    if (local.Length == file.Length)
                        ids[file[i]] = local[i];
                    else if (local.Contains(file[i]))
                        ids[file[i]] = file[i];
                    else if (!skipUnavailable)
                        throw new InvalidDataException($"Katalog eşleşmesi belirsiz veya eksik: {group.Key.Item1}");
                }
            }
            foreach (var row in parsed)
            {
                if (ids.TryGetValue(row.ProductId, out int source) &&
                    ids.TryGetValue(row.SuggestedProductId, out int target))
                    suggestions.Add(new SuggestionRow(source, target, row.Score));
            }
            return suggestions;
        }

        private static void RegisterLabel(Dictionary<int, Tuple<string, string>> labels,
            int fileId, string name, string category, long line)
        {
            var label = Tuple.Create(name, category);
            if (labels.TryGetValue(fileId, out var previous) && !previous.Equals(label))
                throw InvalidRow(line, "Aynı ürün kimliği farklı ad veya kategori içeriyor.");
            labels[fileId] = label;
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
