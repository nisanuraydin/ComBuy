-- ComBuy | Sentetik TL fiyatları. Gerçek mağaza fiyatı veya stok bilgisi değildir.
-- Önce ComBuy_Products.sql ve ComBuy_Markets.sql çalıştırılmalıdır.
-- Haftalık geçmiş sabittir. Son 7 günlük demo, betik çalıştırıldığında tamamlanır.
USE [ComBuyDB];
SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @EndDate datetime2 = '2026-12-18T00:00:00';
DECLARE @Base TABLE (Barcode nvarchar(20) PRIMARY KEY, BaseTL decimal(10,2), Seq int);
-- Baz tutarlar ürün adı ve paket boyutuna göre elle belirlenmiş demo değerleridir.
INSERT INTO @Base VALUES
(N'1500144301463', 10, 0), -- Beden pınarı su (0.5 L)
(N'2000000028977', 95, 1), -- Doğadan Ihlamur Çayı (20 adet)
(N'5000112664492', 55, 2), -- coca-cola 1 L (1 L)
(N'5000112664683', 35, 3), -- Fuse tea mango (0.33 L)
(N'5000112664799', 25, 4), -- Fanta Portakal (0.2 L)
(N'5000112664898', 55, 5), -- Coca-Cola Light Gazlı İçecek 1 L (1 L)
(N'5000112664959', 85, 6), -- Coca-Cola Zero Sugar Şekersiz Kola (2.5 L)
(N'5000112666403', 65, 7), -- Schweppes Bitter Limon Aromalı Gazlı İçecek 1 L (1 L)
(N'5000112670035', 35, 8), -- Fuse tea kavun çilek (0.33 L)
(N'5061013944434', 75, 9), -- Mango Loco Energy Drink (0.5 L)
(N'5061013944465', 75, 10), -- Monster ultra (0.5 L)
(N'5061013944526', 75, 11), -- monster enerji (0.5 L)
(N'5061013960984', 80, 12), -- Predator Enerji İçeceği 1 L (1 L)
(N'54023567', 38, 13), -- Coca-Cola Orijinal Tat (0.45 L)
(N'5449000012203', 65, 14), -- Sprite (1.5 L)
(N'5449000043672', 70, 15), -- Karışık Meyveli Enerji İçeceği (0.5 L)
(N'5449000183644', 38, 16), -- Fanta alma (0.5 L)
(N'69054709', 65, 17), -- Karam Bitter Çikolata (0.07 kg)
(N'8002270306808', 35, 18), -- Naturali (0.33 L)
(N'8657520001066', 45, 19), -- DOĞAL MİNERALLİ SU (5 L)
(N'8680097900067', 10, 20), -- Firatsu (0.5 L)
(N'8680152813127', 12, 21), -- Elmacık mineralli su (0.5 L)
(N'8680181000321', 18, 22), -- Torku süt 180 kakaolu (0.18 L)
(N'8681227060538', 32, 23), -- Beyoğlu sade gazoz (0.25 L)
(N'8681823386391', 20, 24), -- Su 1,5 L (1.5 L)
(N'8682214708129', 75, 25), -- Ayran (1.5 L)
(N'8682214713819', 820, 26), -- Riviera Zeytinyağı (2 L)
(N'8684333021004', 165, 27), -- Zeytinyağı (0.25 L)
(N'8690100600709', 310, 28), -- Kakaolu fındık kreması (0.9 kg)
(N'8690102405067', 435, 29), -- Riviera Zeytinyağı (1 L)
(N'8690108008606', 490, 30), -- Binboğa Kooperatif Çiçek Balı 850 G (0.85 kg)
(N'8690120060187', 16, 31), -- no:1 Hazelnut (0.02 kg)
(N'8690120150529', 55, 32), -- Extra Milk Chocolate (0.06 kg)
(N'8690158125766', 185, 33), -- Taze Kaşar Peyniri Yarım Yağlı (0.35 kg)
(N'8690504009603', 22, 34), -- Ülker Taç Crackers 76 g (0.076 kg)
(N'8690504011521', 32, 35), -- Altınbaşak tahıl cipsi (0.05 kg)
(N'8690504011699', 22, 36), -- Altınbaşak Light (0.04 kg)
(N'8690504011828', 78, 37), -- Altınbaşak Çörekotlu ve Kinoalı Bisküvi (0.2 kg)
(N'8690504012481', 55, 38), -- Altınbaşak Tahıl Cipsi Taco Aromalı & Kinoalı Çerez (0.12 kg)
(N'8690504065296', 35, 39), -- Laviva selection (0.045 kg)
(N'8690504065395', 28, 40), -- Ülker Laviva Filled Chocolate with Biscuits 35 g (0.035 kg)
(N'8690504084587', 110, 41), -- Saklıköy Çikolatalı Kremalı Tam Tahıllı Bisküvi (0.4 kg)
(N'8690504085720', 24, 42), -- ülker Bitter Cikolatali Gofret (0.036 kg)
(N'8690504116257', 25, 43), -- Altınbaşak Çörekotlu Kinoalı Labneli Kraker (0.06 kg)
(N'8690504119586', 33, 44), -- laviva (0.045 kg)
(N'8690504121367', 145, 45), -- Ülker Çokokrem Chocolate Hazelnut Spread in Glass Jar 350 g (0.35 kg)
(N'8690504122029', 225, 46), -- Fındık Rüyası Kakaolu Fındık Kreması (0.625 kg)
(N'8690504136330', 70, 47), -- Ülker Albeni Mini (0.089 kg)
(N'8690504136514', 32, 48), -- Çikolatalı Gofret Maxi (0.047 kg)
(N'8690504142713', 85, 49), -- Ülker pistachio white chocolate (0.065 kg)
(N'8690504142959', 55, 50), -- Ülker Bol Sütlü Kare Çikolata (0.06 kg)
(N'8690504142966', 65, 51), -- Fındıklı Sütlü Kare Çikolata (0.065 kg)
(N'8690504142973', 60, 52), -- Ülker %60 Bitter Çikolata 60 G (0.06 kg)
(N'8690504143727', 135, 53), -- Ülker Dubai-Style Chocolate with Pistachio and Kadayif 93 g (0.093 kg)
(N'8690504153740', 155, 54), -- Godiva dark chocolate (0.086 kg)
(N'8690504156819', 30, 55), -- Ülker Bol Sütlü Çikolata (0.03 kg)
(N'8690504180791', 180, 56), -- Kuvertür %54 Bitter Çikolata (0.2 kg)
(N'8690504271680', 140, 57), -- Special K classic (0.42 kg)
(N'8690504274131', 260, 58), -- Kellogg's Cocopops Çikolatalı Mısır Gevreği 1000 G (1 kg)
(N'8690504415602', 55, 59), -- İçim Light Skimmed Milk 1 L (1 L)
(N'8690504429210', 85, 60), -- İçim Kefir (1 L)
(N'8690504431831', 105, 61), -- İçim Cream Cheese 300 g (0.3 kg)
(N'8690508201485', 90, 62), -- Green peas (0.68 kg)
(N'8690508403414', 95, 63), -- Kichererbsen, eingelegt (0.8 kg)
(N'8690526014388', 19, 64), -- Pizza Kraker (0.063 kg)
(N'8690526023021', 160, 65), -- Lifalif Yer Fıstıklı Üzümlü Fındıklı Bademli Granola (0.4 kg)
(N'8690526028040', 55, 66), -- Eti Karam Bitter (0.06 kg)
(N'8690526028729', 26, 67), -- Eti Wanted Bumba Coconut and Cereal Chocolate Bar 32 g (0.032 kg)
(N'8690526035512', 45, 68), -- Bidolu Kakao Kremalı Yer Fıstığı Parçacıklı Gofret (0.081 kg)
(N'8690526039503', 70, 69), -- Eti Lifalif Fine-Ground Oat Flakes 350 g (0.35 kg)
(N'8690526044873', 16, 70), -- Crax Patlayan Lezzet Acı Baharatlı Çubuk Kraker (0.05 kg)
(N'8690526061825', 24, 71), -- Eti Petito Gofret Kakaolu 26 G (0.026 kg)
(N'8690526063140', 90, 72), -- Cin (0.325 kg)
(N'8690526064741', 27, 73), -- Eti Form Çok Tahıllı Buğday Patlağı 41 G (0.041 kg)
(N'8690526073446', 12, 74), -- Puf Kırmızı Meyve Dolgulu Marshmallow Bisküvi (0.02 kg)
(N'8690526073460', 68, 75), -- Eti Burçak Kurabi Kakaolu 198 G (0.198 kg)
(N'8690526073477', 75, 76), -- Eti Kurabi Fındıklı Kurabiye 198 G (0.198 kg)
(N'8690526093543', 28, 77), -- Eti Form Bitter Çikolata Kaplı Lifli Bisküvi (0.05 kg)
(N'8690526292694', 26, 78), -- Burçak Tahıl Cipsi Fesleğenli (0.04 kg)
(N'8690526512198', 42, 79), -- Benim O Kombo Fındıklı (0.084 kg)
(N'8690526602943', 22, 80), -- Eti Burçak Bitkisel içerikli Çok Tahıllı Bisküvi (0.05 kg)
(N'8690526615684', 14, 81), -- eti puf gold (0.02 kg)
(N'8690526643298', 39, 82), -- Eti Benimo Lokmalık Çikolatalı Bisküvi 80 G (0.08 kg)
(N'8690526793184', 42, 83), -- Nero (0.11 kg)
(N'8690526940649', 35, 84), -- Eti Canga Caramel Cookie Bar 45 g (0.045 kg)
(N'8690533024035', 16, 85), -- Eti Fish Crackers 40 g (0.04 kg)
(N'8690533714141', 25, 86), -- Crax (0.08 kg)
(N'8690550914883', 235, 87), -- Sarelle Sugarfree Spread - 350 GR (0.35 kg)
(N'8690550915965', 45, 88), -- Tadelle King Size Hazelnut-Filled Milk Chocolate 52 g (0.052 kg)
(N'8690558033418', 45, 89), -- Dimes milkshake 310 çilekli (0.31 L)
(N'8690559025979', 50, 90), -- Köz Biberli Humus (0.13 kg)
(N'8690565002988', 210, 91), -- Taze Kaşar (0.4 kg)
(N'8690565022733', 115, 92), -- Beyaz Krem Peynir (0.35 kg)
(N'8690565022856', 185, 93), -- Labne (0.54 kg)
(N'8690565025673', 105, 94), -- Cheddarlı Krem Peynir (0.27 kg)
(N'8690565041734', 140, 95), -- Labne (0.4 kg)
(N'8690575045319', 43, 96), -- Barbunya pilaki (0.19 kg)
(N'8690575085315', 85, 97), -- pois chiche (0.8 kg)
(N'8690575109219', 110, 98), -- Çilek Reçeli (0.38 kg)
(N'8690577004345', 65, 99), -- Tortilla Lavaş (0.36 kg)
(N'8690579027939', 32, 100), -- Tel şehriye (0.5 kg)
(N'8690579054935', 32, 101), -- İnce Uzun Makarna (0.5 kg)
(N'8690579063937', 34, 102), -- Filiz Yüksük Makarna 500 G (0.5 kg)
(N'8690579140584', 65, 103), -- Gnocchetti N°85 (0.5 kg)
(N'8690579140607', 65, 104), -- Barilla makarna (0.5 kg)
(N'8690579140621', 62, 105), -- Pipette (0.5 kg)
(N'8690579140652', 65, 106), -- Farfalle #65 (0.5 kg)
(N'8690579161213', 44, 107), -- Filiz Bukle Yumurtalı (0.35 kg)
(N'8690579926461', 65, 108), -- Barilla Pipe Rigate Pasta 500 g (0.5 kg)
(N'8690579975018', 80, 109), -- Barilla Whole Wheat Fusilli Pasta 400 g (0.4 kg)
(N'8690579975032', 55, 110), -- Tam buğday kalem makarna (0.4 kg)
(N'8690612402013', 85, 111), -- Frozen Green Peas (0.45 kg)
(N'8690614012111', 395, 112), -- Yarım Yağlı Tost Peyniri (1 kg)
(N'8690624104639', 60, 113), -- Yoğurt ve Mevsim Yeşillikli Patates Cipsi (0.107 kg)
(N'8690624105711', 68, 114), -- Yoğurt ve Mevsim Yeşillikli (0.125 kg)
(N'8690624204001', 72, 115), -- Doritos Turca (0.13 kg)
(N'8690629229405', 150, 116), -- Dr Oetker Do Whipped Cream (0.3 kg)
(N'8690632048680', 275, 117), -- Nesquik Kakaolu Buğday ve Mısır Gevreği (1 kg)
(N'8690632532899', 80, 118), -- damak karamel krokan (0.06 kg)
(N'8690632712468', 80, 119), -- nestle damak karamel krokan (0.06 kg)
(N'8690632764474', 38, 120), -- KİTKAT CHUNKY BİTTER 38 GRAM (0.038 kg)
(N'8690632994062', 80, 121), -- Nestle Damak inci (0.06 kg)
(N'8690632994079', 80, 122), -- Damak gece (0.06 kg)
(N'8690635081615', 125, 123), -- Ekstra Geleneksel Çilek Reçeli (0.38 kg)
(N'8690684002081', 62, 124), -- Penne rigate (0.5 kg)
(N'8690698511661', 55, 125), -- Tost Ekmeği (0.35 kg)
(N'8690698512217', 52, 126), -- Uno Tam Buğday & Çiya Tohumlu Grissini 150 G (0.15 kg)
(N'8690766009205', 23, 127), -- Çizi Peynirli Kraker (0.07 kg)
(N'8690766157777', 65, 128), -- Tablet Çikolata Bitter (0.07 kg)
(N'8690766377427', 48, 129), -- Crackers (0.15 kg)
(N'8690767002038', 275, 130), -- Light Beyaz Peynir (0.7 kg)
(N'8690767160127', 87, 131), -- Sütaş Plain Yogurt 1000 g (1 kg)
(N'8690767160189', 48, 132), -- Ayran (1 L)
(N'8690767670053', 54, 133), -- Sütaş süt 1 litre yarım yağlı (1 L)
(N'8690767675225', 108, 134), -- Sütaş Süzme Peynir 250 G (0.25 kg)
(N'8690767716614', 18, 135), -- Çilekli süt (0.18 L)
(N'8690787151082', 75, 136), -- Tadım White Roasted Chickpeas 180 g (0.18 kg)
(N'8690787301050', 77, 137), -- Tadım Double-Roasted Yellow Chickpeas 180 g (0.18 kg)
(N'8690804322891', 70, 138), -- Manti Türkische Teigwaren (0.2 kg)
(N'8690828000201', 28, 139), -- OBA ARPA ŞEHRİYE (0.5 kg)
(N'8690849820147', 130, 140), -- Reis Kırmızı Mercimek (1 kg)
(N'8690876020022', 245, 141), -- Sırma Corn Oil 2 L (2 L)
(N'8690876100205', 510, 142), -- Yudum Egemden Extra Virgin Olive Oil Soft Taste 1 L (1 L)
(N'8690931002529', 720, 143), -- Yörükoğlu Tereyağı 1 Kg (1 kg)
(N'8690946170008', 32, 144), -- Mutlu Manti Pasta 500 g (0.5 kg)
(N'8690946250014', 29, 145), -- Spagetti (0.5 kg)
(N'8690946406329', 42, 146), -- Makaroma Linguine Makarna 500 G (0.5 kg)
(N'8690998112537', 565, 147), -- Balparmak Çam Balı 850 G (0.85 kg)
(N'8691066504032', 70, 148), -- Wafer Master Slim Fındık Kremalı Gofret (0.128 kg)
(N'8691313570087', 975, 149), -- Natürel süzme zeytinyağı (2 L)
(N'8691316520294', 345, 150), -- Homojenize Yarım Yağlı Yoğurt (5 kg)
(N'8691316521154', 95, 151), -- Eker Kaymak 100 G (0.1 kg)
(N'8691316521666', 115, 152), -- Eker Kaymaklı Tava Yoğurt 1 Kg (1 kg)
(N'8691316524025', 48, 153), -- Çırpılmış Yoğurt (0.5 kg)
(N'8691397198542', 22, 154), -- Altın Çörek Zeytinli Kekikli (0.05 kg)
(N'8691440307440', 70, 155), -- Duru- červená fazuľa 400g (0.4 kg)
(N'8691573092923', 89, 156), -- Burcu organik Haşlanmış Fasulye (0.6 kg)
(N'8691641080036', 215, 157), -- Şekerli Fındık Ezmesi (0.3 kg)
(N'8691707098678', 115, 158), -- Nutymax Sütlü (0.23 kg)
(N'8691958005968', 98, 159), -- Güney lor peyniri (0.5 kg)
(N'8692095344330', 42, 160), -- Sek Quark Çilek 140 G (0.14 kg)
(N'8692134668045', 155, 161), -- Şifa baba antep fıstıklı süt reçeli (0.27 kg)
(N'8693374011073', 120, 162), -- Yayla Red Lentils 1 kg (1 kg)
(N'8693374011080', 140, 163), -- Yayla Green Lentils 1 kg (1 kg)
(N'8693374253589', 50, 164), -- Haşlanmış Nohut (0.4 kg)
(N'8693374255293', 24, 165), -- Sade Makarna (0.25 kg)
(N'8693454000812', 135, 166), -- Yeşil İç Mercimek (1 kg)
(N'8695077000613', 95, 167), -- Yurdum Bezelye Konservesi (0.83 kg)
(N'8695077002327', 85, 168), -- Roasted&salted peanuts (0.2 kg)
(N'8695077002938', 310, 169), -- Çilek Reçeli (2 kg)
(N'8695077010827', 56, 170), -- Tam Buğday Unlu Ekmek (0.35 kg)
(N'8695077020413', 160, 171), -- Peripella Kakaolu Fındıklı Krema (0.4 kg)
(N'8695077025067', 285, 172), -- Süzme Çiçek Balı (0.46 kg)
(N'8695077044198', 119, 173), -- Ayçiçek yağı (1 L)
(N'8695077056641', 30, 174), -- Makarna Burgu (0.5 kg)
(N'8695077129444', 74, 175), -- Bütün Fındıklı Sütlü Çikolata (0.065 kg)
(N'8695077150967', 95, 176), -- Kakaolu Gofret (0.35 kg)
(N'8695077156518', 83, 177), -- Kavrulmuş Tuzsuz Yer Fıstığı (0.2 kg)
(N'8695077166579', 75, 178), -- Tırtıklı Sade Patates Cipsi (0.15 kg)
(N'8695707800460', 225, 179), -- Anavarza Akıllı Kapak Çiçek Balı 325 G (0.325 kg)
(N'8696292000174', 75, 180), -- 12 Tahıllı Tam Buğdaylı Ekmek (0.48 kg)
(N'8697343550020', 93, 181), -- Feast Green Beans 450 g (0.45 kg)
(N'8697430885424', 32, 182), -- Arbella Bow-Tie Pasta 500 g (0.5 kg)
(N'8698701037535', 66, 183), -- Choco spoons (0.054 kg)
(N'8698823995423', 42, 184), -- Bazlama (0.3 kg)
(N'8698823997533', 68, 185), -- Dürüm Lavaş (0.5 kg)
(N'8698995511766', 126, 186), -- Linser Lentils (0.9 kg)
(N'8699118008293', 55, 187), -- Kepekli Galeta (0.2 kg)
(N'8699118014072', 85, 188), -- tam buğdaylı unlu köy ekmeği (0.6 kg)
(N'8699118018049', 215, 189), -- Findux (0.4 kg)
(N'8699118027706', 95, 190), -- Nimet Süt Kaymaklı Kurabiye 400 g (0.4 kg)
(N'8699118047346', 88, 191), -- Tırtıklı Maxi Barbekü Sos Aromalı Patates Cipsi (0.2 kg)
(N'8699118057581', 23, 192), -- 4 Kat Sütlü Çikolatalı Gofret (0.035 kg)
(N'8699118066187', 40, 193), -- Premium Bitter Çikolatalı Gofret (0.036 kg)
(N'8699118073673', 52, 194), -- Samba Yer Fıstıklı Mısır Çerezi (0.13 kg)
(N'8699118077398', 32, 195), -- Bitter Çikolatalı Dolgulu ve Bisküvili Sütlü Çikolata (0.035 kg)
(N'8699118078449', 53, 196), -- Samba Kaşkaval Peyniri Aromalı Patates Cipsi (0.135 kg)
(N'8699118080312', 57, 197), -- Ketçap Aromalı Tırtıklı Patates Cipsi (0.15 kg)
(N'8699270023790', 64, 198), -- Tambol Fındık Kreması Dolgulu Sütlü Çikolata (0.1 kg)
(N'8699300272013', 239, 199), -- Komili Sunflower Oil 2 l (2 L)
(N'8699300272259', 560, 200), -- Komili Sunflower Oil 5 l (5 L)
(N'8699847072121', 98, 201); -- Peynir Aromalı Glutensiz Nachos Cips (0.225 kg)

DECLARE @Stores TABLE (Slot int PRIMARY KEY, MarketName nvarchar(100));
INSERT INTO @Stores VALUES (0,N'Migros'),(1,N'A101'),(2,N'BİM'),(3,N'ŞOK'),(4,N'CarrefourSA');

BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM @Base b WHERE NOT EXISTS
    (SELECT 1 FROM dbo.Products p WHERE p.Barcode=b.Barcode))
    THROW 50001, N'Önce ürün kataloğunu yükleyin.', 1;
IF EXISTS (SELECT 1 FROM @Stores s WHERE
    (SELECT COUNT(*) FROM dbo.Markets m WHERE m.MarketName=s.MarketName AND m.City=N'Bandırma') <> 1)
    THROW 50002, N'Bandırma için her demo marketten tam bir kayıt olmalıdır.', 1;

-- Market sırası barkoda göre değişir. Her ürün 2–5 markette, 14 hafta izlenir.
;WITH Offers AS (
    SELECT p.ProductID,m.MarketID,b.BaseTL,b.Seq,s.Slot,
           ROW_NUMBER() OVER(PARTITION BY b.Barcode ORDER BY
               HASHBYTES('SHA2_256', CONCAT(b.Barcode,N'/',s.MarketName)),s.Slot) AS Position
    FROM @Base b JOIN dbo.Products p ON p.Barcode=b.Barcode
    CROSS JOIN @Stores s JOIN dbo.Markets m ON m.MarketName=s.MarketName AND m.City=N'Bandırma'
), History AS (
    SELECT o.*,w.WeekNo,DATEADD(week,w.WeekNo-13,@EndDate) AS PriceDate,
        CASE WHEN (o.Seq+3*w.WeekNo+3)%5=0 AND o.Position=1 THEN 1 ELSE 0 END AS Promo,
        (o.Position-1)*3 + ((o.Seq*7+o.Slot*2)%3) - 5 AS StorePct
    FROM Offers o CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13)) w(WeekNo)
    WHERE o.Position <= 2+o.Seq%4
)
INSERT INTO dbo.MarketPrices(ProductID,MarketID,Price,PriceDate,IsDiscounted,Source)
SELECT h.ProductID,h.MarketID,
    ROUND(h.BaseTL * (100+h.StorePct) / 100.0
        * (100-(13-h.WeekNo)*0.45+((h.Seq+h.WeekNo*2)%5-2)*0.5) / 100.0
        * CASE WHEN h.Promo=1 THEN 0.85 ELSE 1 END, 1),
    h.PriceDate,h.Promo,N'Demo'
FROM History h
WHERE NOT EXISTS (SELECT 1 FROM dbo.MarketPrices mp WITH (UPDLOCK,HOLDLOCK)
    WHERE mp.ProductID=h.ProductID AND mp.MarketID=h.MarketID AND mp.PriceDate=h.PriceDate);
SELECT @@ROWCOUNT AS EklenenFiyatSayisi;
-- Son yedi gün için yalnızca eksik demo günlerini ekle. Manuel fiyat girilen çiftleri atla.
DECLARE @Today date = CONVERT(date,GETDATE());
;WITH Pairs AS (
    SELECT DISTINCT mp.ProductID,mp.MarketID
    FROM dbo.MarketPrices mp
    JOIN dbo.Products p ON p.ProductID=mp.ProductID
    JOIN @Base b ON b.Barcode=p.Barcode
    JOIN dbo.Markets m ON m.MarketID=mp.MarketID AND m.City=N'Bandırma'
    JOIN @Stores s ON s.MarketName=m.MarketName
    WHERE mp.Source=N'Demo' AND NOT EXISTS (
        SELECT 1 FROM dbo.MarketPrices z WHERE z.ProductID=mp.ProductID AND z.MarketID=mp.MarketID
        AND (z.Source IS NULL OR z.Source<>N'Demo'))
)
INSERT INTO dbo.MarketPrices(ProductID,MarketID,Price,PriceDate,IsDiscounted,Source)
SELECT p.ProductID,p.MarketID,
    ROUND(a.Price*(1.0+((DATEDIFF(day,'20200101',d.dt)/2+p.MarketID+p.ProductID)%5-2)*0.005),2),
    d.dt,a.IsDiscounted,N'Demo'
FROM Pairs p CROSS JOIN (VALUES(0),(1),(2),(3),(4),(5),(6)) v(n)
CROSS APPLY (SELECT DATEADD(day,-v.n,@Today) dt) d
CROSS APPLY (SELECT TOP(1) Price,IsDiscounted FROM dbo.MarketPrices m
    WHERE m.ProductID=p.ProductID AND m.MarketID=p.MarketID AND m.Source=N'Demo'
      AND m.PriceDate<=d.dt AND m.PriceDate<=@EndDate
    ORDER BY m.PriceDate DESC,m.PriceID DESC) a
WHERE NOT EXISTS (SELECT 1 FROM dbo.MarketPrices z WITH (UPDLOCK,HOLDLOCK)
    WHERE z.ProductID=p.ProductID AND z.MarketID=p.MarketID AND z.PriceDate>=d.dt AND z.PriceDate<DATEADD(day,1,d.dt));
SELECT @@ROWCOUNT AS EklenenGunlukDemoSayisi;
-- Başlangıç ürünleri ve miktarı eksik olan cips için sentetik paket ve fiyat bilgileri.
DECLARE @Extra TABLE (N int PRIMARY KEY, Name nvarchar(200), Brand nvarchar(100),
    Category nvarchar(100), Unit nvarchar(10), Size decimal(10,3), BaseTL decimal(10,2), Code nvarchar(20));
INSERT INTO @Extra VALUES
(1,N'Pirinç 1 kg',N'Bereket Ovası',N'Bakliyat',N'kg',1,49.90,NULL),
(2,N'Pirinç 2 kg',N'Bereket Ovası',N'Bakliyat',N'kg',2,94.90,NULL),
(3,N'Süt 1 L',N'Gün Çiftliği',N'Süt Ürünleri',N'L',1,42.90,NULL),
(4,N'Yumurta 10 adet',N'Gün Çiftliği',N'Kahvaltılık',N'adet',10,79.90,NULL),
(5,N'Altınbaşak Tahıl Cipsi',N'Altınbaşak',N'Atıştırmalık',N'kg',0.050,29.90,N'50099528');

INSERT dbo.Products(Barcode,ProductName,Brand,CategoryID,Unit,PackageSize)
SELECT e.Code,e.Name,e.Brand,c.CategoryID,e.Unit,e.Size
FROM @Extra e CROSS APPLY (SELECT MIN(CategoryID) CategoryID FROM dbo.Categories WHERE CategoryName=e.Category) c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Products WITH(UPDLOCK,HOLDLOCK)
    WHERE Barcode=e.Code OR (e.Code IS NULL AND ProductName=e.Name));

UPDATE p SET Brand=e.Brand,CategoryID=c.CategoryID,Unit=e.Unit,PackageSize=e.Size
FROM dbo.Products p JOIN @Extra e ON e.Name=p.ProductName AND e.Code IS NULL
JOIN dbo.Categories c ON c.CategoryName=e.Category
WHERE p.Barcode IS NULL AND p.Brand=N'Demo Marka';

DECLARE @ExtraIDs TABLE(ProductID int PRIMARY KEY,N int);
INSERT @ExtraIDs SELECT p.ProductID,e.N FROM dbo.Products p JOIN @Extra e
ON p.Barcode=e.Code OR (e.Code IS NULL AND p.Barcode IS NULL AND p.ProductName=e.Name AND p.Brand=e.Brand);

-- Yalnızca başlangıç betiğindeki eski demo satırlarını zincirlere taşı, geçmiş fiyatları koru.
UPDATE mp SET MarketID=m.MarketID
FROM dbo.MarketPrices mp JOIN @ExtraIDs i ON i.ProductID=mp.ProductID AND i.N<=4
JOIN dbo.Markets old ON old.MarketID=mp.MarketID
JOIN dbo.Markets m ON m.City=N'Bandırma' AND m.MarketName=CASE old.MarketName
    WHEN N'Örnek Market A' THEN N'A101' WHEN N'Örnek Market B' THEN N'Migros' END
WHERE mp.Source=N'Demo' AND mp.PriceDate IN ('2026-11-10T12:00:00','2026-11-17T12:00:00')
AND NOT EXISTS(SELECT 1 FROM dbo.MarketPrices z WHERE z.ProductID=i.ProductID AND z.MarketID=m.MarketID AND z.PriceDate=mp.PriceDate);

INSERT dbo.MarketPrices(ProductID,MarketID,Price,PriceDate,IsDiscounted,Source)
SELECT i.ProductID,m.MarketID,
    ROUND(e.BaseTL*(1+(d.pos-2)*0.027+((DATEDIFF(day,'20200101',d.dt)/2+s.Slot)%3-1)*0.009)
        *CASE WHEN d.pos=0 AND i.N IN(2,5) THEN 0.92 ELSE 1 END,1),
    d.dt,CASE WHEN d.pos=0 AND i.N IN(2,5) THEN 1 ELSE 0 END,N'Demo'
FROM @ExtraIDs i JOIN @Extra e ON e.N=i.N
CROSS JOIN @Stores s JOIN dbo.Markets m ON m.MarketName=s.MarketName AND m.City=N'Bandırma'
CROSS JOIN (VALUES(0),(1),(2),(3),(4),(5),(6)) v(n)
CROSS APPLY(SELECT DATEADD(day,-v.n,@Today) dt,(s.Slot+i.N)%5 pos) d
WHERE NOT EXISTS(SELECT 1 FROM dbo.MarketPrices z WITH(UPDLOCK,HOLDLOCK)
 WHERE z.ProductID=i.ProductID AND z.MarketID=m.MarketID AND
 (z.Source<>N'Demo' OR z.Source IS NULL OR (z.PriceDate>=d.dt AND z.PriceDate<DATEADD(day,1,d.dt))));
SELECT @@ROWCOUNT AS EklenenEkFiyatSayisi;
COMMIT TRANSACTION;
