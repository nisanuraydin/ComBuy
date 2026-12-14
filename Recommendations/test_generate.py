import csv
import io
import tempfile
import unittest
from pathlib import Path

from generate import Product, count_purchases, find_matches, product_family, write_suggestions


class SuggestionTests(unittest.TestCase):
    def test_matches_normalized_names_only_in_the_configured_aisle(self):
        products = io.StringIO("product_id,product_name,aisle_id\n8,Whole Milk,1\n9,Whole Milk,2\n")
        aisles = io.StringIO("aisle_id,aisle\n1,milk\n2,eggs\n")
        product = Product(3, "SÜT 1 L", "Süt Ürünleri")
        families = {product_family(product.name, product.category): product}
        aliases = Path(__file__).with_name("product_aliases.csv")

        self.assertEqual(find_matches(products, aisles, aliases, families), {8: 3})

    def test_counts_baskets_and_aliases_only_once_across_chunks(self):
        orders = io.StringIO("order_id,product_id\n1,11\n2,21\n1,12\n1,21\n2,999\n3,11\n")
        totals, pairs = count_purchases(orders, {11: 1, 12: 1, 21: 2}, chunk_size=2)

        self.assertEqual(dict(totals), {1: 2, 2: 2})
        self.assertEqual(dict(pairs), {(1, 2): 1})

    def test_limits_suggestions_and_uses_the_category_for_unmatched_products(self):
        catalog = [
            Product(1, "Pirinç 1 kg", "Bakliyat"), Product(2, "Pirinç 2 kg", "Bakliyat"),
            Product(3, "Süt", "Süt Ürünleri"), Product(4, "Yoğurt", "Süt Ürünleri"),
            Product(5, "Yumurta", "Kahvaltılık"), Product(6, "Peynir", "Süt Ürünleri"),
            Product(7, "Bulgur", "Bakliyat"), Product(8, "Elma", "Meyve"),
            Product(9, "Nohut", "BAKLIYAT"),
        ]
        families = {}
        for product in catalog:
            families.setdefault(product_family(product.name, product.category), product)
        totals = {1: 25, 3: 10, 4: 10, 5: 10, 6: 10, 7: 10}
        pairs = {(1, 3): 8, (1, 4): 8, (1, 5): 7, (1, 6): 6, (1, 7): 1}

        with tempfile.TemporaryDirectory() as folder:
            output = Path(folder) / "suggestions.csv"
            write_suggestions(output, catalog, families, totals, pairs, min_pair_orders=5)
            with output.open(encoding="utf-8", newline="") as handle:
                rows = list(csv.DictReader(handle))

        self.assertEqual([r["SuggestedProductID"] for r in rows if r["ProductID"] == "1"], ["3", "4", "5"])
        self.assertEqual([r["SuggestedProductID"] for r in rows if r["ProductID"] == "2"], ["3", "4", "5"])
        self.assertEqual([(r["SuggestedProductID"], r["Score"]) for r in rows if r["ProductID"] == "7"], [("1", "")])
        self.assertFalse(any(r["ProductID"] in {"8", "9"} for r in rows))


if __name__ == "__main__":
    unittest.main()
