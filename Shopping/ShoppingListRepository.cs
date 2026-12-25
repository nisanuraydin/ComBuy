using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using ComBuy.Catalog;

namespace ComBuy.Shopping
{
    /// <summary>
    /// ShoppingLists ve ShoppingListItems tabloları için ADO.NET erişimi.
    /// Tüm sorgular parametrelidir. İş kuralı ihlalleri InvalidOperationException veya
    /// ArgumentException ile bildirilir; arayüz bunları kullanıcıya gösterir.
    /// </summary>
    public sealed class ShoppingListRepository
    {
        public const int MaxNameLength = 100;
        public const int MaxQuantity = 999;
        public const decimal MaxBudget = 99999999.99m;

        // SQL Server FOREIGN KEY ihlali.
        private const int ForeignKeyViolation = 547;

        // SQL Server "Invalid column name" hatası (veritabanı betiği çalıştırılmamış).
        private const int InvalidColumnName = 207;

        private readonly string _connectionString;

        public ShoppingListRepository()
            : this(DatabaseConfig.GetConnectionString())
        {
        }

        public ShoppingListRepository(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Veritabanı bağlantı dizesi boş olamaz.", nameof(connectionString));

            _connectionString = connectionString;
        }

        #region Lists

        public List<ShoppingListModel> GetLists()
        {
            const string sql = @"
SELECT l.ListID,
       l.ListName,
       l.CreatedAt,
       l.Budget,
       l.IsCompleted,
       COUNT(i.ListItemID) AS ItemCount,
       ISNULL(SUM(CASE WHEN i.IsPurchased = 1 THEN 1 ELSE 0 END), 0) AS PurchasedCount
FROM dbo.ShoppingLists AS l
LEFT JOIN dbo.ShoppingListItems AS i ON i.ListID = l.ListID
GROUP BY l.ListID, l.ListName, l.CreatedAt, l.Budget, l.IsCompleted
ORDER BY l.CreatedAt DESC, l.ListID DESC;";

            var lists = new List<ShoppingListModel>();
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    connection.Open();
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lists.Add(new ShoppingListModel
                            {
                                ListID = reader.GetInt32(0),
                                ListName = reader.GetString(1),
                                CreatedAt = reader.GetDateTime(2),
                                Budget = reader.IsDBNull(3) ? (decimal?)null : reader.GetDecimal(3),
                                IsCompleted = reader.GetBoolean(4),
                                ItemCount = reader.GetInt32(5),
                                PurchasedCount = reader.GetInt32(6)
                            });
                        }
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == InvalidColumnName)
            {
                throw new InvalidOperationException(
                    "Veritabanı güncel değil: ShoppingLists tablosunda IsCompleted kolonu yok. " +
                    "Database/ComBuy_ShoppingList_Completed.sql dosyasını ComBuyDB üzerinde çalıştırın.");
            }

            return lists;
        }

        public int CreateList(string listName, decimal? budget)
        {
            var name = ValidateName(listName);
            ValidateBudget(budget);

            // Aynı ad zaten varsa hiçbir satır eklenmez ve skaler sonuç null döner.
            const string sql = @"
INSERT INTO dbo.ShoppingLists (ListName, Budget)
OUTPUT INSERTED.ListID
SELECT @ListName, @Budget
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.ShoppingLists WITH (UPDLOCK, HOLDLOCK) WHERE ListName = @ListName);";

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                AddListParameters(command, name, budget);
                connection.Open();
                var id = command.ExecuteScalar();
                if (id == null || id == DBNull.Value)
                    throw new InvalidOperationException("Bu adda bir alışveriş listesi zaten var.");
                return (int)id;
            }
        }

        public void UpdateList(int listId, string listName, decimal? budget)
        {
            var name = ValidateName(listName);
            ValidateBudget(budget);

            const string sql = @"
SET XACT_ABORT ON;
DECLARE @Status int;
BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.ShoppingLists WITH (UPDLOCK, HOLDLOCK) WHERE ListID = @ListID)
    SET @Status = 1;
ELSE IF EXISTS (SELECT 1 FROM dbo.ShoppingLists WITH (UPDLOCK, HOLDLOCK)
                WHERE ListName = @ListName AND ListID <> @ListID)
    SET @Status = 2;
ELSE
BEGIN
    UPDATE dbo.ShoppingLists SET ListName = @ListName, Budget = @Budget WHERE ListID = @ListID;
    SET @Status = 0;
END
COMMIT TRANSACTION;
SELECT @Status;";

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                AddListParameters(command, name, budget);
                command.Parameters.Add("@ListID", SqlDbType.Int).Value = listId;
                connection.Open();
                switch ((int)command.ExecuteScalar())
                {
                    case 1:
                        throw new InvalidOperationException("Liste bulunamadı. Başka bir yerde silinmiş olabilir.");
                    case 2:
                        throw new InvalidOperationException("Bu adda başka bir alışveriş listesi zaten var.");
                }
            }
        }

        /// <summary>
        /// Listeyi tamamlandı olarak işaretler veya tekrar açar. Tamamlanan liste arayüzde salt okunurdur.
        /// Tamamlarken tüm kalemler "alındı" olur (liste bitti, her şey alındı sayılır); tekrar açarken
        /// tüm kalemlerin "alındı" işareti geri alınır. İki güncelleme tek işlemde yapılır.
        /// </summary>
        public void SetListCompleted(int listId, bool isCompleted)
        {
            const string sql = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE dbo.ShoppingLists SET IsCompleted = @IsCompleted WHERE ListID = @ListID;
IF @@ROWCOUNT > 0
    UPDATE dbo.ShoppingListItems SET IsPurchased = @IsCompleted WHERE ListID = @ListID;
COMMIT TRANSACTION;
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.ShoppingLists WHERE ListID = @ListID) THEN 1 ELSE 0 END;";

            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@IsCompleted", SqlDbType.Bit).Value = isCompleted;
                command.Parameters.Add("@ListID", SqlDbType.Int).Value = listId;
                connection.Open();
                if ((int)command.ExecuteScalar() == 0)
                    throw new InvalidOperationException("Liste bulunamadı. Başka bir yerde silinmiş olabilir.");
            }
        }

        /// <summary>Listeyi ve (ON DELETE CASCADE ile) kalemlerini siler.</summary>
        public void DeleteList(int listId)
        {
            const string sql = "DELETE FROM dbo.ShoppingLists WHERE ListID = @ListID;";
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ListID", SqlDbType.Int).Value = listId;
                connection.Open();
                if (command.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Liste bulunamadı. Başka bir yerde silinmiş olabilir.");
            }
        }

        #endregion

        #region Items

        public List<ShoppingListItemModel> GetItems(int listId)
        {
            const string sql = @"
SELECT i.ListItemID, i.ListID, i.ProductID, p.ProductName, p.Brand,
       p.Unit, p.PackageSize, i.Quantity, i.IsPurchased, p.Barcode
FROM dbo.ShoppingListItems AS i
INNER JOIN dbo.Products AS p ON p.ProductID = i.ProductID
WHERE i.ListID = @ListID
ORDER BY i.IsPurchased, p.ProductName, i.ListItemID;";

            var items = new List<ShoppingListItemModel>();
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ListID", SqlDbType.Int).Value = listId;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        items.Add(new ShoppingListItemModel
                        {
                            ListItemID = reader.GetInt32(0),
                            ListID = reader.GetInt32(1),
                            ProductID = reader.GetInt32(2),
                            ProductName = reader.GetString(3),
                            Brand = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                            Unit = reader.GetString(5),
                            PackageSize = reader.GetDecimal(6),
                            Quantity = reader.GetInt32(7),
                            IsPurchased = reader.GetBoolean(8),
                            Barcode = reader.IsDBNull(9) ? null : reader.GetString(9)
                        });
                    }
                }
            }

            return items;
        }

        /// <summary>
        /// Ürünü listeye ekler. Ürün listede zaten varsa yeni satır açmaz, adedi artırır ve
        /// kalemi tekrar "alınmadı" durumuna alır. Dönen değer kalemin ListItemID değeridir.
        /// </summary>
        public int AddItem(int listId, int productId, int quantity)
        {
            ValidateQuantity(quantity);

            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    {
                        const string findSql = @"
SELECT TOP (1) ListItemID, Quantity
FROM dbo.ShoppingListItems WITH (UPDLOCK, HOLDLOCK)
WHERE ListID = @ListID AND ProductID = @ProductID
ORDER BY ListItemID;";

                        int? existingId = null;
                        var existingQuantity = 0;
                        using (var find = new SqlCommand(findSql, connection, transaction))
                        {
                            find.Parameters.Add("@ListID", SqlDbType.Int).Value = listId;
                            find.Parameters.Add("@ProductID", SqlDbType.Int).Value = productId;
                            using (var reader = find.ExecuteReader())
                            {
                                if (reader.Read())
                                {
                                    existingId = reader.GetInt32(0);
                                    existingQuantity = reader.GetInt32(1);
                                }
                            }
                        }

                        int itemId;
                        if (existingId.HasValue)
                        {
                            var total = existingQuantity + quantity;
                            if (total > MaxQuantity)
                                throw new InvalidOperationException(
                                    "Bir üründen listede en fazla " + MaxQuantity + " adet olabilir.");

                            const string updateSql = @"
UPDATE dbo.ShoppingListItems SET Quantity = @Quantity, IsPurchased = 0
WHERE ListItemID = @ListItemID;";
                            using (var update = new SqlCommand(updateSql, connection, transaction))
                            {
                                update.Parameters.Add("@Quantity", SqlDbType.Int).Value = total;
                                update.Parameters.Add("@ListItemID", SqlDbType.Int).Value = existingId.Value;
                                update.ExecuteNonQuery();
                            }
                            itemId = existingId.Value;
                        }
                        else
                        {
                            const string insertSql = @"
INSERT INTO dbo.ShoppingListItems (ListID, ProductID, Quantity, IsPurchased)
OUTPUT INSERTED.ListItemID
VALUES (@ListID, @ProductID, @Quantity, 0);";
                            using (var insert = new SqlCommand(insertSql, connection, transaction))
                            {
                                insert.Parameters.Add("@ListID", SqlDbType.Int).Value = listId;
                                insert.Parameters.Add("@ProductID", SqlDbType.Int).Value = productId;
                                insert.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
                                itemId = (int)insert.ExecuteScalar();
                            }
                        }

                        transaction.Commit();
                        return itemId;
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == ForeignKeyViolation)
            {
                throw new InvalidOperationException("Liste veya ürün artık mevcut değil. Ekranı yenileyip tekrar deneyin.");
            }
        }

        public void SetItemQuantity(int listItemId, int quantity)
        {
            ValidateQuantity(quantity);
            ExecuteItemCommand(
                "UPDATE dbo.ShoppingListItems SET Quantity = @Quantity WHERE ListItemID = @ListItemID;",
                listItemId,
                command => command.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity);
        }

        public void SetItemPurchased(int listItemId, bool isPurchased)
        {
            ExecuteItemCommand(
                "UPDATE dbo.ShoppingListItems SET IsPurchased = @IsPurchased WHERE ListItemID = @ListItemID;",
                listItemId,
                command => command.Parameters.Add("@IsPurchased", SqlDbType.Bit).Value = isPurchased);
        }

        public void RemoveItem(int listItemId)
        {
            ExecuteItemCommand(
                "DELETE FROM dbo.ShoppingListItems WHERE ListItemID = @ListItemID;",
                listItemId,
                null);
        }

        #endregion

        #region Helpers

        private void ExecuteItemCommand(string sql, int listItemId, Action<SqlCommand> addParameters)
        {
            using (var connection = new SqlConnection(_connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@ListItemID", SqlDbType.Int).Value = listItemId;
                if (addParameters != null)
                    addParameters(command);

                connection.Open();
                if (command.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Liste kalemi bulunamadı. Başka bir yerde silinmiş olabilir.");
            }
        }

        private static void AddListParameters(SqlCommand command, string name, decimal? budget)
        {
            command.Parameters.Add("@ListName", SqlDbType.NVarChar, MaxNameLength).Value = name;
            var budgetParameter = command.Parameters.Add("@Budget", SqlDbType.Decimal);
            budgetParameter.Precision = 10;
            budgetParameter.Scale = 2;
            budgetParameter.Value = budget.HasValue ? (object)budget.Value : DBNull.Value;
        }

        private static string ValidateName(string listName)
        {
            var name = (listName ?? string.Empty).Trim();
            if (name.Length == 0)
                throw new ArgumentException("Liste adı boş olamaz.");
            if (name.Length > MaxNameLength)
                throw new ArgumentException("Liste adı en fazla " + MaxNameLength + " karakter olabilir.");
            return name;
        }

        private static void ValidateBudget(decimal? budget)
        {
            if (!budget.HasValue)
                return;
            if (budget.Value < 0m || budget.Value > MaxBudget || decimal.Round(budget.Value, 2) != budget.Value)
                throw new ArgumentException("Bütçe 0 ile " + MaxBudget.ToString("N2") + " arasında, en fazla iki ondalıklı olmalıdır.");
        }

        private static void ValidateQuantity(int quantity)
        {
            if (quantity < 1 || quantity > MaxQuantity)
                throw new ArgumentException("Adet 1 ile " + MaxQuantity + " arasında olmalıdır.");
        }

        #endregion
    }
}
