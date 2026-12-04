# 🔍 Duplicate File Cleaner (Yinelenen Dosya Temizleyici)

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![WPF-UI Fluent](https://img.shields.io/badge/UI-WPF--UI%20Fluent%20Design-0078D4?logo=windows)](https://wpfui.lepo.co/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

**Duplicate File Cleaner (Yinelenen Dosya Temizleyici)**, Windows için geliştirilmiş; **Duplicate Cleaner 5**'e modern, açık kaynaklı, yüksek performanslı ve güvenli bir alternatif sunan gelişmiş kopya dosya bulma ve temizleme uygulamasıdır.

> **English Summary:** *Duplicate File Cleaner* is a modern, open-source, high-performance Windows desktop application built with .NET 10 & WPF Fluent Design. It finds and safely cleans exact and similar duplicate files (photos, videos, audio, documents, archives) with multi-stage hashing, smart batch selection, hard links, empty folder cleanup, undo support, and HTML/CSV/JSON reporting.

---

## ✨ Öne Çıkan Özellikler / Key Features

- **⚡ 4 Aşamalı Ultra Hızlı Tarama Motoru:** Boyut gruplama → Kısmi Hash (ilk/son 4 KB `xxHash3`) → Tam Hash (`xxHash3`, `BLAKE3`, `SHA-256`, `MD5`) → Paralel doğrulama.
- **🖼️ Benzer Medya & Belge Karşılaştırma:**
  - **Fotoğraflar:** Algısal Hash (pHash, dHash) + SSIM benzerlik skoru, çözünürlük karşılaştırması ve tam ekran önizleme.
  - **Videolar:** Windows Shell tabanlı kilit bırakmayan (non-locking) küçük resim önizlemeleri ve medya ızgarası.
  - **Ses Dosyaları:** Etiket (ID3/FLAC) ve bit hızı (bitrate) bazlı kalite kıyaslaması.
  - **Belgeler:** PDF ve Office (DOCX/XLSX/PPTX) metin çıkarımı ile içerik benzerliği.
  - **Arşivler:** ZIP/RAR/7z arşiv içi dosya tarama desteği.
- **🧠 Akıllı Toplu Seçim Asistanı:** Tek tıkla her grupta *en yüksek çözünürlüklü/kaliteli*, *en yeni*, *en eski*, *en kısa isimli* veya *belirli klasör dışındaki* dosyayı koruyup geri kalan kopyaları işaretleyin.
- **🛡️ Veri Kaybı Önleme Korumaları:**
  - Çakışan klasör yolları (`D:\Foto` ve `D:\Foto\2026`) otomatik tekilleştirilir; hiçbir dosya kendisinin kopyası olarak işaretlenmez.
  - Sembolik bağlantı (symlink/junction) döngüleri engellenir.
  - Bir gruptaki **tüm kopyalar** silinmek üzere işaretlendiyse işlem öncesi güvenlik uyarısı verilir.
- **↩️ Geri Alma (Undo) & Güvenli İşlemler:** Çöp Kutusuna Gönder, Klasöre Taşı, NTFS Hard Link Oluştur, Boş Klasörleri Temizle ve tek tıkla Geri Al.
- **📊 Profesyonel Raporlama:** Koyu temalı **HTML**, **CSV** ve **JSON** formatlarında tarama raporu dışa aktarımı.
- **⏱️ Otomasyon:** Gerçek zamanlı klasör izleyici (*File Watcher*) ve zamanlanmış otomatik taramalar (*Scheduler*).

---

## 🆚 Duplicate Cleaner 5 ile Karşılaştırma

| Özellik | Duplicate Cleaner 5 | Duplicate File Cleaner |
| :--- | :---: | :---: |
| Açık Kaynak & Ücretsiz | ❌ (Ücretli / Pro) | ✅ (MIT Lisansı) |
| Modern Fluent / Mica Koyu Arayüz | ⚠️ Klasik WinForms | ✅ WPF-UI Fluent Design |
| Çok Aşamalı `xxHash3` / `BLAKE3` Motoru | ⚠️ MD5 / SHA | ✅ `xxHash3`, `BLAKE3`, `SHA-256` |
| Benzer Fotoğraf (pHash / dHash / SSIM) | ✅ | ✅ |
| Medya Izgarası & Tam Ekran Önizleme | ✅ | ✅ |
| Tüm Grubu Silme Güvenlik Koruması | ✅ | ✅ |
| Tek Tıkla Geri Alma (Undo) | ⚠️ Sınırlı | ✅ Dahili `UndoService` |
| Boş Klasör Temizleme | ✅ | ✅ |
| NTFS Hard Link Desteği | ✅ | ✅ |
| HTML / CSV / JSON Raporlama | ✅ (CSV) | ✅ (HTML + CSV + JSON) |

---

## 📚 Detaylı Rehberler / Documentation

- 📖 **[Türkçe Kullanım Rehberi (USER_GUIDE_TR.md)](docs/USER_GUIDE_TR.md)** — Adım adım kurulum, tarama modları, toplu seçim kuralları, güvenli temizleme ve sık sorulan sorular.
- 🏗️ **[Mimari ve Geliştirici Rehberi (ARCHITECTURE.md)](docs/ARCHITECTURE.md)** — Proje katmanları, 4 aşamalı hash boru hattı, DI yapısı ve katkı rehberi.

---

## 🚀 Kurulum ve Çalıştırma (Quick Start)

### Gereksinimler
- **İşletim Sistemi:** Windows 10 (19041+) veya Windows 11 (x64)
- **SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Kaynak Koddan Derleme ve Çalıştırma

```powershell
# 1. Depoyu klonlayın
git clone https://github.com/edizdar/Duplicate-File-Cleaner.git
cd Duplicate-File-Cleaner

# 2. Bağımlılıkları yükleyin ve derleyin
dotnet build DuplicateSlayer.slnx

# 3. Birim testlerini çalıştırın
dotnet test DuplicateSlayer.slnx

# 4. Uygulamayı başlatın
dotnet run --project src/DuplicateSlayer.App/DuplicateSlayer.App.csproj
```

### Tek Dosya (Release) Derleme

```powershell
dotnet publish src/DuplicateSlayer.App/DuplicateSlayer.App.csproj -c Release -r win-x64 --self-contained false
```

---

## 🏗️ Proje Yapısı

```text
Duplicate-File-Cleaner/
├── src/
│   ├── DuplicateSlayer.App/         # WPF Fluent Design kullanıcı arayüzü & ViewModels
│   ├── DuplicateSlayer.Core/        # Domain modelleri, enum'lar ve arayüzler
│   ├── DuplicateSlayer.Scanning/    # Paralel dosya, arşiv ve bulut tarayıcıları
│   ├── DuplicateSlayer.Comparison/  # Hash, görsel (pHash/SSIM), ses, video ve belge motorları
│   ├── DuplicateSlayer.FileOps/     # Silme, taşıma, hard link, geri alma ve raporlama
│   ├── DuplicateSlayer.Monitor/     # Gerçek zamanlı klasör izleyici ve bildirimler
│   ├── DuplicateSlayer.Scheduler/   # Zamanlanmış tarama servisi
│   └── DuplicateSlayer.Storage/     # SQLite veritabanı ve hash önbelleği
├── tests/
│   └── DuplicateSlayer.Tests/       # xUnit birim testleri
├── docs/
│   ├── USER_GUIDE_TR.md             # Detaylı Türkçe kullanım kılavuzu
│   └── ARCHITECTURE.md              # Mimari ve geliştirici dokümantasyonu
└── DuplicateSlayer.slnx             # .NET Solution dosyası
```

---

## 👨‍💻 Geliştirici / Developer

- **Geliştirici:** Erol Dizdar
- **Web:** [https://www.eroldizdar.tr](https://www.eroldizdar.tr)
- **GitHub:** [https://github.com/edizdar/Duplicate-File-Cleaner](https://github.com/edizdar/Duplicate-File-Cleaner)

---

## 📄 Lisans

Bu proje [MIT Lisansı](LICENSE) ile lisanslanmıştır. Özgürce kullanabilir, geliştirebilir ve paylaşabilirsiniz.
