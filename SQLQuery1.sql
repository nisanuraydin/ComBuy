USE ComBuyDB;
GO

-- Kategoriler
IF NOT EXISTS (SELECT 1 FROM Categories WHERE CategoryName = N'Bakliyat')
    INSERT INTO Categories (CategoryName) VALUES (N'Bakliyat');

IF NOT EXISTS (SELECT 1 FROM Categories WHERE CategoryName = N'Süt Ürünleri')
    INSERT INTO Categories (CategoryName) VALUES (N'Süt Ürünleri');

IF NOT EXISTS (SELECT 1 FROM Categories WHERE CategoryName = N'Kahvaltılık')
    INSERT INTO Categories (CategoryName) VALUES (N'Kahvaltılık');

-- Demo marketler
IF NOT EXISTS (SELECT 1 FROM Markets WHERE MarketName = N'Örnek Market A')
    INSERT INTO Markets (MarketName, City) VALUES (N'Örnek Market A', N'Bandırma');

IF NOT EXISTS (SELECT 1 FROM Markets WHERE MarketName = N'Örnek Market B')
    INSERT INTO Markets (MarketName, City) VALUES (N'Örnek Market B', N'Bandırma');

-- Ürünler
IF NOT EXISTS (SELECT 1 FROM Products WHERE ProductName = N'Pirinç 1 kg')
    INSERT INTO Products (Barcode, ProductName, Brand, CategoryID, Unit, PackageSize)
    SELECT NULL, N'Pirinç 1 kg', N'Demo Marka', CategoryID, N'kg', 1
    FROM Categories WHERE CategoryName = N'Bakliyat';

IF NOT EXISTS (SELECT 1 FROM Products WHERE ProductName = N'Pirinç 2 kg')
    INSERT INTO Products (Barcode, ProductName, Brand, CategoryID, Unit, PackageSize)
    SELECT NULL, N'Pirinç 2 kg', N'Demo Marka', CategoryID, N'kg', 2
    FROM Categories WHERE CategoryName = N'Bakliyat';

IF NOT EXISTS (SELECT 1 FROM Products WHERE ProductName = N'Süt 1 L')
    INSERT INTO Products (Barcode, ProductName, Brand, CategoryID, Unit, PackageSize)
    SELECT NULL, N'Süt 1 L', N'Demo Marka', CategoryID, N'L', 1
    FROM Categories WHERE CategoryName = N'Süt Ürünleri';

IF NOT EXISTS (SELECT 1 FROM Products WHERE ProductName = N'Yumurta 10 adet')
    INSERT INTO Products (Barcode, ProductName, Brand, CategoryID, Unit, PackageSize)
    SELECT NULL, N'Yumurta 10 adet', N'Demo Marka', CategoryID, N'adet', 10
    FROM Categories WHERE CategoryName = N'Kahvaltılık';

-- Demo fiyat geçmişi.
-- Pirincin bazı marketlerde birden fazla tarihli fiyatı var;
-- süt için Market B'de fiyat kaydı yok.
DECLARE @DemoPrices TABLE (
    ProductName NVARCHAR(200),
    MarketName NVARCHAR(100),
    Price DECIMAL(10,2),
    PriceDate DATETIME2,
    IsDiscounted BIT
);

INSERT INTO @DemoPrices VALUES
(N'Pirinç 1 kg',     N'Örnek Market A', 42.50, '2026-11-10T12:00:00', 0),
(N'Pirinç 1 kg',     N'Örnek Market A', 44.90, '2026-11-17T12:00:00', 0),
(N'Pirinç 1 kg',     N'Örnek Market B', 46.00, '2026-11-17T12:00:00', 1),
(N'Pirinç 2 kg',     N'Örnek Market A', 82.00, '2026-11-17T12:00:00', 0),
(N'Süt 1 L',         N'Örnek Market A', 39.90, '2026-11-17T12:00:00', 1),
(N'Yumurta 10 adet', N'Örnek Market A', 69.90, '2026-11-17T12:00:00', 0),
(N'Yumurta 10 adet', N'Örnek Market B', 74.00, '2026-11-17T12:00:00', 0);

INSERT INTO MarketPrices
    (ProductID, MarketID, Price, PriceDate, IsDiscounted, Source)
SELECT
    p.ProductID,
    m.MarketID,
    d.Price,
    d.PriceDate,
    d.IsDiscounted,
    N'Demo'
FROM @DemoPrices d
JOIN Products p ON p.ProductName = d.ProductName
JOIN Markets m ON m.MarketName = d.MarketName
WHERE NOT EXISTS (
    SELECT 1
    FROM MarketPrices mp
    WHERE mp.ProductID = p.ProductID
      AND mp.MarketID = m.MarketID
      AND mp.PriceDate = d.PriceDate
);
GO

SELECT ProductName, Unit, PackageSize FROM Products;

SELECT p.ProductName, m.MarketName, mp.Price, mp.PriceDate, mp.Source
FROM MarketPrices mp
JOIN Products p ON p.ProductID = mp.ProductID
JOIN Markets m ON m.MarketID = mp.MarketID;