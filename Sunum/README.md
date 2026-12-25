# ComBuy sunum dosyaları

BASLA.html dosyası kurulumu, 29 Aralık provasını ve teknik soruları içerir.

## Paketi yeniden oluşturma

NuGet paketleri geri yüklenmiş çözümde Visual Studio Developer PowerShell ile proje kökünden çalıştırın. Her derleme ayrı bir çıktı klasörü kullanır.

~~~powershell
$ErrorActionPreference = 'Stop'
msbuild ComBuy.csproj /t:Build /p:Configuration=Release
if ($LASTEXITCODE -ne 0) { throw 'Release derlenemedi' }
$base = Join-Path $PWD ('bin\Sunum-' + (Get-Date -Format yyyyMMdd-HHmmss))
$dir = Join-Path $base 'ComBuy'
New-Item -ItemType Directory -Path "$dir\Uygulama","$dir\Database","$dir\Data" -Force | Out-Null
Copy-Item bin\Release\* "$dir\Uygulama" -Recurse -Exclude *.pdb
Copy-Item Database\*.sql "$dir\Database"
Copy-Item Data\README.md "$dir\Data"
Copy-Item Sunum\BASLA.html $dir
$res = Get-ChildItem "$dir\Database\*.sql" | ForEach-Object { "/resource:$($_.FullName),$($_.BaseName)" }
& "$env:VSINSTALLDIR\MSBuild\Current\Bin\Roslyn\csc.exe" /target:winexe /codepage:65001 "/out:$dir\Uygulama\SunumKontrol.exe" "/reference:$dir\Uygulama\ComBuy.exe" @res Sunum\SunumKontrol.cs
if ($LASTEXITCODE -ne 0) { throw 'Test uygulaması derlenemedi' }
Compress-Archive -Path $dir -DestinationPath "$base.zip"
~~~

Test programı gömülü SQL betiklerini yeni bir ComBuyTest veritabanına uygular. Gerçek uygulama derlemesinin veri erişim sınıflarını kullanır. Fiyat geçmişinde silme özelliği yoktur. Yeni fiyat, düzeltme ve geçmiş okuma sınanır. Testin sonunda yalnızca kendi oluşturduğu geçici veritabanını kaldırır. Arayüz ve ekip provası ayrıca yapılır.
