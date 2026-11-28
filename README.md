# İçecek Satış ve Gün Sonu Takip Sistemi (KasaSatisLog)

Kafe, oyun salonu ve gece vardiyalı işletmeler için geliştirilmiş masaüstü hızlı satış ve manuel gün sonu (Z raporu) kayıt uygulamasıdır. C# ve .NET 8 WPF ile yazılmıştır.

> **Hızlı İndirme (Kurulumsuz Hazır Paket):** Başka bir Windows 10/11 bilgisayarda `.NET` kurulumu yapmadan doğrudan çalıştırmak için [Releases sayfasından KasaSatisLog_HazirPaket.zip dosyasını indirin](https://github.com/ze-nox-studio/kasa-satis-log/releases/latest), klasöre çıkarıp `KasaSatisLog.exe` dosyasına çift tıklayın.

## Özellikler

Uygulama açıldığında menüdeki ürünler kartlar halinde listelenir ve tek tıkla satış kaydı düşülür. Çoklu siparişlerde üst bardaki `1x - 5x` çarpanları kullanılabilir; sağ üstteki anlık müşteri hesabı göstergesi günlük ciroyu etkilemeden o anki müşterinin ödeyeceği toplam tutarı hesaplar. Yanlış basılan satışlar kart üzerindeki `-1` butonuyla veya sağ paneldeki `Son İşlemi Geri Al` seçeneğiyle anında düzeltilebilir. Üst menüdeki `Ürün & Fiyatlar` penceresinden mevcut fiyatlar güncellenebilir ya da listeye yeni içecek eklenebilir.

Gece yarısı (`00:00`) olduğunda vardiya otomatik sıfırlanmaz. Elektrik kesintisi veya bilgisayarın kapanması durumunda aktif vardiyadaki tüm satış adetleri diskte korunur; vardiya yalnızca kullanıcı `GÜN SONU VER (GÜNÜ KAPAT)` butonuna basıp onayladığında kapatılır.

## Kayıt ve Rapor Dosyaları

Uygulama çalıştığı dizinde otomatik olarak `Loglar` klasörünü oluşturur:

- `Loglar/Canli_Hareket_Logu.txt`: Her satış, iptal ve vardiya açılış/kapanış işlemini tarih ve saatiyle anlık olarak kaydeder.
- `Loglar/GunSonu_Raporlari/GunSonu_XXX_YYYY-MM-DD_HH-mm-ss.txt`: Gün sonu alındığında her üründen kaç adet satıldığını, ürün bazlı tutarları, genel ciroyu ve o vardiyanın tüm hareket dökümünü içeren okunabilir metin raporu üretir.
- `Loglar/GunSonu_Ozeti_Excel.csv`: Tüm gün sonu kapanışlarını Türkçe karakter uyumlu (UTF-8 BOM, `;` ayraçlı) Excel tablosu olarak biriktirir.

## Derleme ve Kurulumsuz Tek Dosya (.exe) Üretme

Projeyi geliştirme ortamında çalıştırmak için:

```powershell
dotnet run
```

Başka bilgisayarlarda `.NET` kurulumu gerektirmeden doğrudan çalışacak tek dosyalık `.exe` üretmek için:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish_standalone
```
