-- Bandırma için demo marketler. Fiziksel şube veya fiyat bilgisi içermez.
USE [ComBuyDB];
SET XACT_ABORT ON;

INSERT INTO dbo.Markets (MarketName, City)
SELECT s.MarketName, N'Bandırma'
FROM (VALUES (N'Migros'), (N'A101'), (N'BİM'), (N'ŞOK'), (N'CarrefourSA')) AS s(MarketName)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Markets AS m WITH (UPDLOCK, HOLDLOCK)
    WHERE m.MarketName = s.MarketName AND m.City = N'Bandırma'
);

SELECT @@ROWCOUNT AS EklenenMarketSayisi;
