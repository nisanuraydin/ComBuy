-- ComBuyDB schema
-- BMI3144 Preliminary Report, Section 4
-- SQL Server Express LocalDB
-- Prices are stored in Turkish lira (TL/TRY).

USE master;
GO

IF DB_ID(N'ComBuyDB') IS NOT NULL
BEGIN
    THROW 50001, 'ComBuyDB already exists. The database was not changed.', 1;
END;
GO

CREATE DATABASE ComBuyDB;
GO

USE ComBuyDB;
GO

CREATE TABLE Categories (
    CategoryID   INT IDENTITY(1,1) PRIMARY KEY,
    CategoryName NVARCHAR(100) NOT NULL
);
GO

CREATE TABLE Products (
    ProductID   INT IDENTITY(1,1) PRIMARY KEY,
    Barcode     NVARCHAR(20) NULL,
    ProductName NVARCHAR(200) NOT NULL,
    Brand       NVARCHAR(100) NULL,
    CategoryID  INT NOT NULL,
    Unit        NVARCHAR(10) NOT NULL,
    PackageSize DECIMAL(10,3) NOT NULL,

    CONSTRAINT FK_Products_Categories
        FOREIGN KEY (CategoryID) REFERENCES Categories(CategoryID),

    CONSTRAINT CK_Products_Unit
        CHECK (Unit IN (N'kg', N'L', N'adet')),

    CONSTRAINT CK_Products_PackageSize
        CHECK (PackageSize > 0)
);
GO

-- A barcode is optional. If provided, it must be unique.
CREATE UNIQUE INDEX UX_Products_Barcode
    ON Products(Barcode)
    WHERE Barcode IS NOT NULL AND Barcode <> N'';
GO

CREATE TABLE Markets (
    MarketID   INT IDENTITY(1,1) PRIMARY KEY,
    MarketName NVARCHAR(100) NOT NULL,
    City       NVARCHAR(100) NULL
);
GO

CREATE TABLE MarketPrices (
    PriceID      INT IDENTITY(1,1) PRIMARY KEY,
    ProductID    INT NOT NULL,
    MarketID     INT NOT NULL,
    Price        DECIMAL(10,2) NOT NULL,
    PriceDate    DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    IsDiscounted BIT NOT NULL DEFAULT 0,
    Source       NVARCHAR(10) NOT NULL DEFAULT N'Manual',

    CONSTRAINT FK_MarketPrices_Products
        FOREIGN KEY (ProductID) REFERENCES Products(ProductID),

    CONSTRAINT FK_MarketPrices_Markets
        FOREIGN KEY (MarketID) REFERENCES Markets(MarketID),

    CONSTRAINT CK_MarketPrices_Price
        CHECK (Price > 0),

    CONSTRAINT CK_MarketPrices_Source
        CHECK (Source IN (N'Manual', N'Demo'))
);
GO

CREATE TABLE ShoppingLists (
    ListID    INT IDENTITY(1,1) PRIMARY KEY,
    ListName  NVARCHAR(100) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Budget    DECIMAL(10,2) NULL,
    IsCompleted BIT NOT NULL
        CONSTRAINT DF_ShoppingLists_IsCompleted DEFAULT 0,

    CONSTRAINT CK_ShoppingLists_Budget
        CHECK (Budget IS NULL OR Budget >= 0)
);
GO

CREATE TABLE ShoppingListItems (
    ListItemID  INT IDENTITY(1,1) PRIMARY KEY,
    ListID      INT NOT NULL,
    ProductID   INT NOT NULL,
    Quantity    INT NOT NULL DEFAULT 1,
    IsPurchased BIT NOT NULL DEFAULT 0,

    CONSTRAINT FK_ListItems_Lists
        FOREIGN KEY (ListID) REFERENCES ShoppingLists(ListID)
        ON DELETE CASCADE,

    CONSTRAINT FK_ListItems_Products
        FOREIGN KEY (ProductID) REFERENCES Products(ProductID),

    CONSTRAINT CK_ListItems_Quantity
        CHECK (Quantity > 0)
);
GO

CREATE TABLE ProductSuggestions (
    SuggestionID       INT IDENTITY(1,1) PRIMARY KEY,
    ProductID          INT NOT NULL,
    SuggestedProductID INT NOT NULL,
    Score              FLOAT NULL,

    CONSTRAINT FK_Suggestions_Product
        FOREIGN KEY (ProductID) REFERENCES Products(ProductID),

    CONSTRAINT FK_Suggestions_Suggested
        FOREIGN KEY (SuggestedProductID) REFERENCES Products(ProductID)
);
GO