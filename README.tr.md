# Prybin — Çevrimdışı Dosya İçi Medya Çıkarıcı

[![CI & Release](https://github.com/muhammed-eren-yakut/Prybin/actions/workflows/ci.yml/badge.svg)](https://github.com/muhammed-eren-yakut/Prybin/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6.svg)](#kurulum--kullanım-portable)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4.svg)](#kaynaktan-derleme--test)
[![Offline](https://img.shields.io/badge/Ağ-100%25%20Çevrimdışı-2E7D32.svg)](SECURITY.md)

[English](README.md)

> **%100 Çevrimdışı • Sıfır Ağ İsteği • Orijinal Kalite**  
> *Offline File Media Extractor for Windows (10 / 11 x64)*

Prybin; `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.epub`, `.odt`, `.odp` ve `.ods` belgelerinin içindeki gömülü görselleri, sesleri, videoları ve ek dosyaları **internet bağlantısı olmadan**, orijinal çözünürlüğünde ve tek tıkla klasöre çıkaran hafif bir Windows masaüstü aracıdır.

---

## Ekran Görüntüleri

| Ana Pencere (Koyu) | Ana Pencere (Açık) | Ayarlar |
| :---: | :---: | :---: |
| ![Ana Pencere Koyu](docs/screenshots/main-dark-tr.png) | ![Ana Pencere Açık](docs/screenshots/main-light-tr.png) | ![Ayarlar](docs/screenshots/settings-dark-tr.png) |

---

## Desteklenen Formatlar

| Kategori | Formatlar | Çıkarılan İçerikler |
| :--- | :--- | :--- |
| **PDF** | `.pdf` | Ham JPEG (`DCTDecode`), şeffaf `SMask` birleştirmeli PNG, `CMYK → RGB`, `FlateDecode`, `Form XObject` içi görseller, gömülü ek dosyalar |
| **Microsoft Office** | `.docx`, `.pptx`, `.xlsx` | PNG, JPEG, GIF, BMP, TIFF, WebP, SVG, EMF/WMF, MP3, WAV, M4A, OGG, FLAC, MP4, WebM, MOV, AVI |
| **Açık Formatlar** | `.epub`, `.odt`, `.odp`, `.ods` | Arşiv içi tüm medya ve vektör dosyaları |

---

## Öne Çıkan Özellikler

- **Gizlilik Öncelikli:** Çalışma zamanında hiçbir ağ çağrısı (`System.Net.Http` `Directory.Build.props` içinde kaldırılmıştır), güncelleme kontrolü, telemetri veya analitik içermez.
- **Akıllı Filtreler:**
  - **Arka planları atla:** PDF, PPTX ve ODP slaytlarındaki düşük detaylı arka planları ayırır; gerçek tam sayfa fotoğrafları korur.
  - **Küçük simgeleri atla:** Özelleştirilebilir boyut/piksel eşiği (`2 KB / 32 px`, `5 KB / 50 px`, `15 KB / 100 px`, `50 KB / 150 px`).
  - **SHA-256 Tekilleştirme:** Birden fazla sayfada tekrar eden logo/görsellerin tek kopyasını çıkarır.
- **Güvenli Arşiv İşleme:** Zip Slip yol kaçışı, Zip Bomb (girdi sayısı, açılım boyutu ve sıkıştırma oranı sınırı), Windows rezerve dosya adı koruması ve hedef klasördeki mevcut dosyaların üzerine yazmama koruması (`01_...` otomatik numaralandırma).
- **Masaüstü Entegrasyonu:** Her zaman üstte tut (`Topmost`), Sistem Tepsisi (arka planda çalışma), Windows başlangıcında sessiz başlatma (`--minimized`), çoklu sağ tık destekli Tek Örnek IPC, desteklenen uzantılar için `HKCU` Windows sağ tık menüsü, Türkçe & İngilizce arayüz ve Sistem / Koyu / Açık tema desteği.
- **Yüksek Çözünürlüklü Önizleme:** Kartlara tek tıkla seçim, çift tık veya büyüteçle Lightbox büyük önizleme, `.emf`/`.wmf` → PNG dönüştürme seçeneği.

---

## Klavye Kısayolları & Komut Satırı Bayrakları

| Kısayol / Bayrak | İşlev |
| :--- | :--- |
| `Ctrl + O` | Dosya seçiciyi aç |
| `Ctrl + A` | Görünür tüm öğeleri seç |
| `Ctrl + Enter` | Seçili öğeleri çıkar |
| `Esc` | Lightbox önizlemeyi veya Ayarlar penceresini kapat |
| `--minimized` | Sistem tepsisinde simge durumuna küçültülmüş başlat |
| `--extract-now <dosyalar>` | Pencere açmadan medyaları sessizce çıkar |

---

## Kurulum & Kullanım

[GitHub Releases](https://github.com/muhammed-eren-yakut/Prybin/releases) sayfasından **Kurulumlu (Setup)** veya **Taşınabilir (Portable)** sürümü seçebilirsiniz:

- **Kurulum Dosyası (Önerilen):** `Prybin-Setup-vX.Y.Z-win-x64.exe` — yönetici izni istemeden kurulur, Başlat Menüsü ve Windows *Yüklü Uygulamalar* listesinde görünür, kaldırıldığında sağ tık ve başlangıç kayıtlarını temizler.
- **Taşınabilir (Portable):** `Prybin-Portable-vX.Y.Z-win-x64.zip` (veya tek dosya `Prybin.exe`) — kurulum gerektirmez.

1. İsteğe bağlı olarak indirdiğiniz dosyanın bütünlüğünü `SHA256SUMS.txt` ile doğrulayın:
   ```powershell
   Get-FileHash .\Prybin-Setup-v1.0.0-win-x64.exe -Algorithm SHA256
   ```
2. Dosyaları veya klasörleri Prybin penceresine sürükleyip bırakın ve **Medyaları Çıkar** butonuna tıklayın (varsayılan hedef: kaynak dosyanın yanında `<dosya>_prybin` klasörü).

> **Windows SmartScreen Uyarısı:** Prybin imzasız açık kaynaklı bir çalıştırılabilir dosya olduğu için ilk açılışta Windows SmartScreen *"Windows kişisel bilgisayarınızı korudu"* uyarısı gösterebilir. **Ek bilgi → Yine de çalıştır** seçeneğini kullanabilir veya aşağıdaki adımlarla kaynaktan kendiniz derleyebilirsiniz.

---

## Proje Mimarisi

```text
src/
├── Prybin.Core/          # Çıkarma, filtreleme, güvenlik korumaları ve küçük resim üretimi
└── Prybin.App/           # WPF masaüstü arayüzü, ViewModel'ler, yerelleştirme ve Windows entegrasyonu
tests/
└── Prybin.Core.Tests/    # xUnit birim ve format doğrulama testleri
```

---

## Kaynaktan Derleme & Test

Gereksinim: **.NET 10 SDK** (`net10.0-windows`, Windows x64)

```powershell
# Birim ve format testlerini çalıştır
dotnet test tests/Prybin.Core.Tests/Prybin.Core.Tests.csproj -c Release -v minimal

# Tek portable .exe olarak yayınla
dotnet publish src/Prybin.App/Prybin.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
  -o publish/win-x64
```

---

## Katkı, Güvenlik & Lisans

- Katkılarınızı memnuniyetle karşılarız! Pull Request açmadan önce [CONTRIBUTING.md](CONTRIBUTING.md) dosyasını inceleyebilirsiniz.
- Güvenlik politikası ve bildirimler için [SECURITY.md](SECURITY.md), sürüm geçmişi için [CHANGELOG.md](CHANGELOG.md) dosyalarına bakın.
- Bu proje [MIT Lisansı](LICENSE) altında lisanslanmıştır. Üçüncü taraf bileşen bildirimleri için [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) dosyasına bakabilirsiniz.
