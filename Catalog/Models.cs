using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ComBuy.Catalog
{
    public sealed class CategoryModel
    {
        public int CategoryID { get; set; }
        public string CategoryName { get; set; }

        public override string ToString()
        {
            return CategoryName ?? string.Empty;
        }
    }

    public sealed class MarketModel
    {
        public int MarketID { get; set; }
        public string MarketName { get; set; }
        public string City { get; set; }

        public override string ToString()
        {
            return string.IsNullOrWhiteSpace(City)
                ? (MarketName ?? string.Empty)
                : string.Format("{0} ({1})", MarketName, City);
        }
    }

    public sealed class ProductModel
    {
        public int ProductID { get; set; }
        public string Barcode { get; set; }
        public string ProductName { get; set; }
        public string Brand { get; set; }
        public int CategoryID { get; set; }
        public string CategoryName { get; set; }
        public string Unit { get; set; }
        public decimal PackageSize { get; set; }
    }

    public sealed class CatalogMarketOffer
    {
        public int MarketID { get; set; }
        public string MarketName { get; set; }
        public string City { get; set; }
        public decimal Price { get; set; }
        public DateTime PriceDate { get; set; }
        public bool IsDiscounted { get; set; }
        public string Source { get; set; }
    }

    public sealed class MarketCatalogSummary
    {
        public MarketModel Market { get; set; }
        public int ProductCount { get; set; }
        public int DiscountedCount { get; set; }
        public int CheapestWinCount { get; set; }
        public DateTime? LastPriceDate { get; set; }
    }

    public sealed class CategoryCatalogSummary
    {
        public CategoryModel Category { get; set; }
        public int ProductCount { get; set; }
        public int DiscountedCount { get; set; }
        public decimal? MinPrice { get; set; }
        public string SampleBarcode { get; set; }
        public string BrandsPreview { get; set; }
    }

    public enum CatalogSortOrder
    {
        Recommended = 0,
        PriceAsc = 1,
        PriceDesc = 2,
        UnitPriceAsc = 3,
        DiscountFirst = 4,
        NameAsc = 5
    }

    public sealed class CatalogProductView
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public ProductModel Product { get; set; }
        public List<CatalogMarketOffer> Offers { get; set; } = new List<CatalogMarketOffer>();
        public string RawApiQuantity { get; set; }
        public bool IsApiOnly => Product != null && Product.ProductID <= 0;

        public CatalogMarketOffer CheapestOffer =>
            Offers != null && Offers.Count > 0 ? Offers[0] : null;

        public CatalogMarketOffer GetActiveOffer(int? marketId)
        {
            if (Offers == null || Offers.Count == 0)
                return null;
            if (marketId.HasValue && marketId.Value > 0)
                return Offers.FirstOrDefault(o => o.MarketID == marketId.Value);
            return Offers[0];
        }

        public decimal? GetDisplayPrice(int? marketId)
        {
            return GetActiveOffer(marketId)?.Price;
        }

        public decimal? GetDisplayUnitPrice(int? marketId)
        {
            var offer = GetActiveOffer(marketId);
            if (offer == null || Product == null || Product.PackageSize <= 0m)
                return null;
            return offer.Price / Product.PackageSize;
        }

        public bool HasDiscount(int? marketId)
        {
            if (Offers == null || Offers.Count == 0)
                return false;
            if (marketId.HasValue && marketId.Value > 0)
                return Offers.Any(o => o.MarketID == marketId.Value && o.IsDiscounted);
            return Offers.Any(o => o.IsDiscounted);
        }

        public string FormattedAmount
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(RawApiQuantity) && (Product == null || Product.PackageSize <= 0m))
                    return RawApiQuantity;
                if (Product == null || Product.PackageSize <= 0m)
                    return "Miktar yok";
                if (Product.PackageSize < 1m && (Product.Unit == "kg" || Product.Unit == "L"))
                {
                    return (Product.PackageSize * 1000m).ToString("0.###", Tr)
                        + (Product.Unit == "kg" ? " g" : " ml");
                }
                return Product.PackageSize.ToString("0.###", Tr) + " " + Product.Unit;
            }
        }
    }
}
