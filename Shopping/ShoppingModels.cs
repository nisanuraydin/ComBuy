using System;

namespace ComBuy.Shopping
{
    public sealed class ShoppingListModel
    {
        public int ListID { get; set; }
        public string ListName { get; set; }
        public DateTime CreatedAt { get; set; }
        public decimal? Budget { get; set; }
        public bool IsCompleted { get; set; }
        public int ItemCount { get; set; }
        public int PurchasedCount { get; set; }

        public string ProgressText
        {
            get { return PurchasedCount + " / " + ItemCount; }
        }

        /// <summary>Liste seçim kutusunda gösterilen ad; tamamlanan listelerin başına onay işareti konur.</summary>
        public string DisplayName
        {
            get { return (IsCompleted ? "\u2713 " : string.Empty) + ListName; }
        }

        public string DisplayText
        {
            get { return ListName + "   (" + ProgressText + ")"; }
        }

        public override string ToString()
        {
            return ListName ?? string.Empty;
        }
    }

    public sealed class ShoppingListItemModel
    {
        public int ListItemID { get; set; }
        public int ListID { get; set; }
        public int ProductID { get; set; }
        public string Barcode { get; set; }
        public string ProductName { get; set; }
        public string Brand { get; set; }
        public string Unit { get; set; }
        public decimal PackageSize { get; set; }
        public int Quantity { get; set; }
        public bool IsPurchased { get; set; }
    }
}
