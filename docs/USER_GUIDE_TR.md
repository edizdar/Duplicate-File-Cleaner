# 📖 Duplicate File Cleaner (Yinelenen Dosya Temizleyici) — Detaylı Kullanım Rehberi

Bu rehber, **Duplicate File Cleaner (Yinelenen Dosya Temizleyici)** uygulamasını en güvenli ve verimli şekilde kullanmanız için adım adım hazırlanmıştır.

---

## 1. Hızlı Başlangıç

1. Uygulamayı açtığınızda **Ana Sayfa (Dashboard)** karşılar.
2. Sol menüden **🚀 Hızlı Tarama Başlat** veya **🔍 Tarama Ayarları** bölümüne geçin.
3. Taranacak sürücüleri (örn. `C:\`, `D:\`) veya özel klasörleri (İndirilenler, Resimler, Videolar vb.) seçin.
4. İsteğe bağlı olarak **Hariç Tutulan Klasörler** bölümüne dokunulmasını istemediğiniz klasörleri ekleyin.
5. **Taramayı Başlat** butonuna tıklayın. Tarama bittiğinde sonuçlar otomatik olarak **Tarama Sonuçları** ekranında açılır.

> 💡 **İpucu:** Çakışan klasörleri (örneğin hem `D:\Foto` hem de `D:\Foto\2026` klasörünü) yanlışlıkla birlikte ekleseniz bile tarayıcı yolları otomatik olarak tekilleştirir; hiçbir dosya kendisinin kopyası olarak listelenmez.

---

## 2. Tarama Modları ve Ayarlar

| Tarama Modu | Açıklama | Ne Zaman Kullanılmalı? |
| :--- | :--- | :--- |
| **Quick (Hızlı)** | Boyut + kısmi hash + tam `xxHash3` | Günlük genel kopya temizliği için en hızlı yöntem. |
| **ImageOnly (Görsel)** | Algısal hash (pHash/dHash) + SSIM | Yeniden boyutlandırılmış veya farklı sıkıştırılmış benzer fotoğrafları bulmak için. |
| **AudioOnly (Ses)** | Ses etiketi (MP3/FLAC) ve içerik kıyaslaması | Müzik arşivindeki çift şarkıları ayıklamak için. |
| **VideoOnly (Video)** | Video dosyalarının hızlı içerik/hash kıyaslaması | Yüksek boyutlu kopya videoları temizlemek için. |
| **DocumentOnly (Belge)** | PDF ve Office (Word/Excel/PowerPoint) metin karşılaştırması | Farklı isimlerle kaydedilmiş aynı belgeleri bulmak için. |

### Filtreleme Seçenekleri
- **Uzantı Filtresi:** `*.*` tüm dosyaları tarar. Sadece belirli türler için `*.jpg;*.png;*.mp4` veya `.pdf, .docx` şeklinde yazabilirsiniz.
- **Min / Max Boyut:** Çok küçük önbellek dosyalarını atlamak veya sadece büyük kopyaları bulmak için bayt cinsinden sınır belirleyebilirsiniz.
- **Arşivleri Dahil Et:** `.zip`, `.rar`, `.7z` arşivlerinin içindeki kopyaları da tarar.

---

## 3. Sonuçları İnceleme ve Görünüm Modları

Tarama tamamlandığında sonuçları 3 farklı görünümde inceleyebilirsiniz:

1. **🖼️ Medya Izgarası (Grid):** Fotoğraf ve videolar için en ideal görünüm. Küçük resimler dosya kilidi oluşturmadan (non-locking) yüklenir. Herhangi bir görsele tıklayarak **Tam Ekran Yüksek Çözünürlüklü Önizleme** açabilirsiniz.
2. **📑 Detaylı Liste (List):** Dosya adı, klasör yolu, boyut ve değiştirilme tarihi bazlı klasik tablo görünümü.
3. **🔍 Yan Yana Kıyaslama (Side-by-Side):** Seçili gruptaki orijinal ve kopya dosyayı yan yana büyütülmüş olarak karşılaştırır.

Üst filtre çubuğundan kategoriye göre (**Tümü, Videolar, Görseller, Sesler, Belgeler**) daraltma yapabilir ve arama kutusundan dosya adı veya klasör yoluna göre anlık arama yapabilirsiniz.

---

## 4. Akıllı Toplu Seçim Asistanı

Binlerce kopyayı tek tek işaretlemek yerine toplu seçim butonlarını kullanabilirsiniz:

- **📐 En Yüksek Kaliteyi Koru:** Her grupta en yüksek çözünürlüklü görseli/videoyu veya en yüksek bitrate'li ses dosyasını korur, düşük kaliteli kopyaları işaretler.
- **⚡ Her Grupta 1 Orijinal Koru:** Her gruptan ilk dosyayı korur, diğerlerini işaretler.
- **🕒 En Yeniyi Koru / ⏳ En Eskiyi Koru:** Değiştirilme tarihine göre en güncel veya ilk oluşturulan orijinal dosyayı korur.
- **🏷️ En Kısa İsmi Koru:** `foto (1).jpg`, `foto - Kopya.jpg` gibi kopya eklerini işaretleyip temiz isimli orijinali korur.
- **📁 Klasöre Göre Seç:** Belirli bir klasördeki kopyaları işaretler (bir grubun tüm dosyaları o klasördeyse 1 kopyayı mutlaka korur).
- **🧠 Akıllı Seçim:** Öncelik kurallarına göre otomatik karar verir.

---

## 5. Güvenli Temizleme, Geri Alma ve Ek Araçlar

Alt işlem çubuğundaki her buton güvenlik odaklı tasarlanmıştır:

- **🗑️ Seçilenleri Sil (Çöp Kutusu):** Dosyaları kalıcı olarak yok etmek yerine Windows Çöp Kutusuna gönderir.
  - **🛡️ Güvenlik Uyarısı:** Eğer herhangi bir gruptaki **tüm dosyalar** silinmek üzere işaretlendiyse, uygulama sizi uyarır ve onayınız olmadan işlemi başlatmaz.
- **↩️ Geri Al (Undo):** Yanlışlıkla sildiğiniz, taşıdığınız veya hard link yaptığınız son işlemi tek tıkla geri alır.
- **📦 Klasöre Taşı:** Silmek yerine seçili kopyaları ayrı bir yedek/karantina klasörüne taşır.
- **🔗 Hard Link Yap:** Kopya dosyayı silmeden, NTFS sabit bağlantısı (Hard Link) ile orijinal dosyaya bağlayarak disk alanını geri kazanır.
- **🧹 Boş Klasörleri Temizle:** Silme veya taşıma işlemi sonrası içi tamamen boşalan alt klasörleri güvenli bir şekilde temizler.
- **📊 Rapor Al:** Mevcut tarama sonuçlarını koyu temalı **HTML**, **CSV** veya **JSON** formatında diske kaydeder.

---

## 6. Sık Sorulan Sorular (SSS)

**S: Silme sırasında bir dosya başka bir programda açıksa ne olur?**
C: Uygulama 3 kez otomatik yeniden deneme yapar. Yine de kilitliyse o dosyada durur, ancak o ana kadar başarıyla silinen diğer dosyaları arayüzden temizler ve durumu alt çubukta bildirir.

**S: Fotoğraf önizlemeleri dosyaları kilitler mi?**
C: Hayır. Görseller `BitmapCacheOption.OnLoad` ile belleğe alınıp dosya tanıtıcısı anında kapatılır; bu sayede önizlenen dosyalar sorunsuzca silinebilir veya taşınabilir.
