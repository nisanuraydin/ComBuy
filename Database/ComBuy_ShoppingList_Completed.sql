-- ComBuyDB: ShoppingLists tablosuna IsCompleted kolonu (Alışveriş Listem - "Tamamlandı" özelliği)
-- ComBuyDB_Schema.sql ile daha önce kurulmuş veritabanlarını günceller.
-- Yeni kurulumda gerekmez: şema dosyası kolonu zaten içerir.
-- Tekrar çalıştırılabilir; kolon varsa hiçbir şey yapmaz.

USE ComBuyDB;
GO

IF COL_LENGTH(N'dbo.ShoppingLists', N'IsCompleted') IS NULL
BEGIN
    ALTER TABLE dbo.ShoppingLists
        ADD IsCompleted BIT NOT NULL
            CONSTRAINT DF_ShoppingLists_IsCompleted DEFAULT 0;
END
GO
