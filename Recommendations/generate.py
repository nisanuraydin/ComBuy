"""Generate ComBuy suggestions from Instacart's historical shopping baskets."""

import argparse
import csv
import re
import sys
import unicodedata
from collections import Counter, defaultdict
from contextlib import ExitStack
from dataclasses import dataclass
from itertools import combinations, groupby, islice
from operator import itemgetter
from pathlib import Path, PurePosixPath
from tempfile import NamedTemporaryFile
from zipfile import BadZipFile, ZipFile

import pandas as pd


CATALOG_COLUMNS = ["ProductID", "ProductName", "CategoryName"]
ALIAS_COLUMNS = ["CategoryName", "ProductName", "InstacartAisle", "InstacartProductName"]
INSTACART_FILES = ("products.csv", "aisles.csv", "order_products__prior.csv")
SUGGESTION_COLUMNS = [
    "ProductID", "SuggestedProductID", "Score", "ProductName", "CategoryName",
    "SuggestedProductName", "SuggestedCategoryName",
]
PACKAGE_SUFFIX = re.compile(r"\s+\d+(?:[.,]\d+)?\s*(?:kg|gr?|mg|l|lt|ml|adet|pcs)\.?$")


def normalize(text):
    text = unicodedata.normalize("NFKD", text.casefold().replace("ı", "i"))
    return " ".join("".join(c for c in text if not unicodedata.combining(c)).split())


def product_family(name, category):
    return (normalize(category), PACKAGE_SUFFIX.sub("", normalize(name)))


@dataclass(frozen=True)
class Product:
    id: int
    name: str
    category: str


def read_rows(path, columns):
    with path.open(encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle, strict=True)
        if reader.fieldnames != columns:
            raise ValueError(f"{path.name}: beklenen sütunlar: {', '.join(columns)}")
        for row in reader:
            if None in row or any(not row[column] or not row[column].strip() for column in columns):
                raise ValueError(f"{path.name}: eksik veya geçersiz alan (satır {reader.line_num}).")
            yield row


def read_catalog(path):
    products = []
    identifiers = set()
    for row in read_rows(path, CATALOG_COLUMNS):
        product_id = int(row["ProductID"])
        if not 0 < product_id <= 2147483647 or product_id in identifiers:
            raise ValueError(f"{path.name}: geçersiz veya tekrarlanan ProductID: {product_id}.")
        identifiers.add(product_id)
        products.append(Product(product_id, row["ProductName"], row["CategoryName"]))
    if not products:
        raise ValueError("ComBuy kataloğunda ürün bulunamadı.")
    return sorted(products, key=lambda product: product.id)


def find_matches(products_file, aisles_file, aliases_path, families):
    aisles = pd.read_csv(aisles_file, usecols=["aisle_id", "aisle"], keep_default_na=False)
    products = pd.read_csv(
        products_file, usecols=["product_id", "product_name", "aisle_id"], keep_default_na=False
    ).merge(aisles, on="aisle_id", validate="many_to_one")

    aliases = {}
    for alias in read_rows(aliases_path, ALIAS_COLUMNS):
        family = product_family(alias["ProductName"], alias["CategoryName"])
        if family not in families:
            continue
        key = (normalize(alias["InstacartAisle"]), normalize(alias["InstacartProductName"]))
        if key in aliases and aliases[key] != family:
            raise ValueError(f"Bir Instacart adı birden fazla ComBuy ürününe eşleştirildi: {key}.")
        aliases[key] = family

    matches = {}
    for product in products.itertuples(index=False):
        key = (normalize(product.aisle), normalize(product.product_name))
        if key in aliases:
            matches[product.product_id] = families[aliases[key]].id
    return matches


def count_purchases(order_file, matches, chunk_size=250_000):
    product_orders = Counter()
    pair_orders = Counter()
    if not matches:
        return product_orders, pair_orders

    retained = []
    with pd.read_csv(order_file, usecols=["order_id", "product_id"], chunksize=chunk_size) as chunks:
        for chunk in chunks:
            rows = chunk.loc[chunk["product_id"].isin(matches)].copy()
            if not rows.empty:
                rows["product_id"] = rows["product_id"].map(matches)
                retained.append(rows)
    if not retained:
        return product_orders, pair_orders

    # Deduplicate variants across the whole file, including baskets split across chunks.
    purchases = pd.concat(retained, ignore_index=True).drop_duplicates()
    product_orders.update(purchases["product_id"].value_counts().to_dict())
    paired = purchases[purchases["order_id"].duplicated(keep=False)].sort_values("order_id")
    for _, rows in groupby(paired[["order_id", "product_id"]].itertuples(index=False, name=None), itemgetter(0)):
        pair_orders.update(combinations(sorted(product_id for _, product_id in rows), 2))
    return product_orders, pair_orders


def write_suggestions(path, catalog, families, product_orders, pair_orders, min_pair_orders):
    ranked = defaultdict(list)
    for (left, right), count in pair_orders.items():
        if count >= min_pair_orders:
            ranked[left].append((right, count / product_orders[left]))
            ranked[right].append((left, count / product_orders[right]))
    for candidates in ranked.values():
        candidates.sort(key=lambda candidate: (-candidate[1], candidate[0]))

    by_id = {product.id: product for product in catalog}
    by_category = defaultdict(dict)
    for product in catalog:
        family = product_family(product.name, product.category)
        by_category[product.category].setdefault(family, product.id)

    rows = []
    co_purchases = fallback = 0
    for product in catalog:
        family = product_family(product.name, product.category)
        candidates = ranked[families[family].id][:3]
        if not candidates:
            choices = (other_id for key, other_id in by_category[product.category].items() if key != family)
            candidates = [(other_id, None) for other_id in islice(choices, 3)]
        for other_id, score in candidates:
            suggested = by_id[other_id]
            if score is None:
                fallback += 1
            else:
                co_purchases += 1
            rows.append([
                product.id, suggested.id, "" if score is None else format(score, ".17g"),
                product.name, product.category, suggested.name, suggested.category,
            ])

    handle = NamedTemporaryFile(mode="w", dir=path.parent, encoding="utf-8", newline="", delete=False)
    temp_path = Path(handle.name)
    try:
        with handle:
            writer = csv.writer(handle)
            writer.writerow(SUGGESTION_COLUMNS)
            writer.writerows(rows)
        temp_path.replace(path)
    finally:
        temp_path.unlink(missing_ok=True)
    return co_purchases, fallback


def open_instacart(stack, source):
    if source.is_dir():
        return [stack.enter_context((source / name).open("rb")) for name in INSTACART_FILES]

    archive = stack.enter_context(ZipFile(source))
    streams = []
    for name in INSTACART_FILES:
        matches = [entry for entry in archive.namelist() if PurePosixPath(entry).name == name]
        if len(matches) != 1:
            raise ValueError(f"Instacart arşivinde tam bir adet {name} bulunmalı.")
        streams.append(stack.enter_context(archive.open(matches[0])))
    return streams


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--instacart", type=Path, required=True, help="Instacart ZIP arşivi veya CSV klasörü")
    parser.add_argument("--catalog", type=Path, required=True, help="ComBuy'dan dışa aktarılan katalog CSV'si")
    parser.add_argument("--output", type=Path, required=True, help="Üretilecek öneri CSV'si")
    parser.add_argument("--aliases", type=Path, default=Path(__file__).with_name("product_aliases.csv"))
    parser.add_argument("--min-pair-orders", type=int, default=5)
    args = parser.parse_args()
    if args.min_pair_orders < 1:
        parser.error("--min-pair-orders en az 1 olmalı.")
    inputs = {args.catalog.resolve(), args.aliases.resolve(), args.instacart.resolve()}
    if args.instacart.is_dir():
        inputs.update((args.instacart / name).resolve() for name in INSTACART_FILES)
    if args.output.resolve() in inputs:
        parser.error("Çıktı dosyası girdi dosyalarından farklı olmalı.")

    try:
        catalog = read_catalog(args.catalog)
        families = {}
        for product in catalog:
            families.setdefault(product_family(product.name, product.category), product)
        with ExitStack() as stack:
            products_file, aisles_file, order_file = open_instacart(stack, args.instacart)
            matches = find_matches(products_file, aisles_file, args.aliases, families)
            product_orders, pair_orders = count_purchases(order_file, matches)
        co_purchases, fallback = write_suggestions(
            args.output, catalog, families, product_orders, pair_orders, args.min_pair_orders
        )
    except (OSError, ValueError, csv.Error, BadZipFile) as error:
        print(f"Öneriler üretilemedi: {error}", file=sys.stderr)
        return 1

    print(f"{len(set(matches.values()))}/{len(families)} ürün grubu eşleşti. "
          f"{co_purchases} sepet önerisi ve {fallback} kategori önerisi yazıldı: {args.output}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
