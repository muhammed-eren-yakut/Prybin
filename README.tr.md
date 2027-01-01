# Prybin — Çevrimdışı Dosya İçi Medya Çıkarıcı

[English](README.md)

> **%100 Çevrimdışı • Sıfır Ağ İsteği • Orijinal Kalite**  
> *Offline File Media Extractor for Windows (10 / 11 x64)*

Prybin; `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.epub`, `.odt`, `.odp` ve `.ods` belgelerinin içindeki gömülü görselleri, sesleri, videoları ve ek dosyaları **internet bağlantısı olmadan**, orijinal çözünürlüğünde ve tek tıkla klasöre çıkaran hafif bir Windows masaüstü aracıdır.

---

## Desteklenen Formatlar

| Kategori | Formatlar | Çıkarılan İçerikler |
| :--- | :--- | :--- |
| **PDF** | `.pdf` | Ham JPEG (`DCTDecode`), şeffaf `SMask` birleştirmeli PNG, `CMYK → RGB`, `FlateDecode`, `Form XObject` içi görseller, gömülü ek dosyalar |
| **Microsoft Office** | `.docx`, `.pptx`, `.xlsx` | PNG, JPEG, GIF, BMP, TIFF, WebP, SVG, EMF/WMF, MP3, WAV, M4A, OGG, MP4, WebM |
| **Açık Formatlar** | `.epub`, `.odt`, `.odp`, `.ods` | Arşiv içi tüm medya ve vektör dosyaları |

---

## Öne Çıkan Özellikler

- **Gizlilik Öncelikli:** Çalışma zamanında hiçbir ağ çağrısı (`HttpClient` proje düzeyinde kaldırılmıştır), telemetri veya analitik içermez.
- **Akıllı Filtreler:**
  - **Arka planları atla:** PDF, PPTX ve ODP slaytlarındaki düşük detaylı arka planları ayırır; gerçek tam sayfa fotoğrafları korur.
  - **Küçük simgeleri atla:** Özelleştirilebilir boyut/piksel eşiği (`2 KB/32 px`, `5 KB/50 px`, `15 KB/100 px`, `50 KB/150 px`).
  - **SHA-256 Tekilleştirme:** Birden fazla sayfada tekrar eden logo/görsellerin tek kopyasını çıkarır.
- **Güvenli Arşiv İşleme:** Zip Slip yol kaçışı, Zip Bomb (sıkıştırma oranı & açılım boyutu sınırı), Windows rezerve dosya adı koruması ve hedef klasörde mevcut dosyaların üzerine yazmama koruması.
- **Masaüstü Entegrasyonu:** Her zaman üstte tut (`Topmost`), Sistem Tepsisi (arka planda çalışma), Windows başlangıcında sessiz başlatma (`--minimized`), Tek Örnek modu, desteklenen uzantılar için `HKCU` Windows sağ tık menüsü, Türkçe & İngilizce dil ve Sistem / Koyu / Açık tema desteği.
- **Yüksek Çözünürlüklü Önizleme:** Kartlara tek tıkla seçim, çift tık veya büyüteçle Lightbox büyük önizleme, `.emf`/`.wmf` → PNG dönüştürme seçeneği.

---

## Kurulum & Kullanım (Portable)

1. [GitHub Releases](https://github.com/muhammed-eren-yakut/Prybin/releases) sayfasından `Prybin.exe` dosyasını indirin (tek dosya, kurulum gerektirmez).
2. İsteğe bağlı olarak indirdiğiniz dosyanın bütünlüğünü `SHA256SUMS.txt` ile doğrulayın:
   ```powershell
   Get-FileHash .\Prybin.exe -Algorithm SHA256
   ```
3. Dosyaları Prybin penceresine sürükleyip bırakın ve **Medyaları Çıkar** butonuna tıklayın (varsayılan hedef: kaynak dosyanın yanında `<dosya>_prybin` klasörü).

> **Windows SmartScreen Uyarısı:** Prybin imzasız açık kaynaklı bir çalıştırılabilir dosya olduğu için ilk açılışta Windows SmartScreen *"Windows kişisel bilgisayarınızı korudu"* uyarısı gösterebilir. **Ek bilgi → Yine de çalıştır** seçeneğini kullanabilir veya aşağıdaki adımlarla kaynaktan kendiniz derleyebilirsiniz.

---

## Kaynaktan Derleme & Test

Gereksinim: **.NET 10 SDK** (`net10.0-windows`, Windows x64)

```powershell
# Birim ve format testlerini çalıştır
dotnet test tests/Prybin.Core.Tests/Prybin.Core.Tests.csproj -v minimal

# Tek portable .exe olarak yayınla
dotnet publish src/Prybin.App/Prybin.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
  -o publish/win-x64
```

---

## Lisans

Bu proje [MIT Lisansı](LICENSE) altında lisanslanmıştır. Üçüncü taraf bileşen bildirimleri için [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), güvenlik politikası için [SECURITY.md](SECURITY.md) dosyasına bakabilirsiniz.
