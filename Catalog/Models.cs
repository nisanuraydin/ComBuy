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
}
