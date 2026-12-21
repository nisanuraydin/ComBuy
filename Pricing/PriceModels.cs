using System;

namespace ComBuy.Pricing
{
    public sealed class MarketPriceModel
    {
        public int PriceID { get; set; }
        public int ProductID { get; set; }
        public int MarketID { get; set; }
        public decimal Price { get; set; }
        public DateTime PriceDate { get; set; }
        public bool IsDiscounted { get; set; }
        public string Source { get; set; } = "Manual";
    }
}
