<p align="center">
  <img src="assets/Ana_Ekran_Logosu.png" alt="PZ-Host Sledgehammer" width="160">
</p>

<h1 align="center">PZ-Host Sledgehammer</h1>

<p align="center">
  A friendly control panel for Project Zomboid dedicated servers on Windows.<br>
  Project Zomboid dedicated sunucuları için Windows'ta kolay bir yönetim paneli.<br>
  <b>Made by BunnyFiz</b>
</p>

---

## English

### Features
- One-click start / stop with live console and uptime
- Dark, compact interface with English and Turkish language support
- Steam Workshop: search, preview and add mods in one click (mod IDs and required mods are detected automatically)
- Mod list with search, removal of a mod together with its mod IDs
- Mod update page: compares installed mods with Steam and updates them through SteamCMD, optional auto-update on server start
- Basic settings (name, password, players, PvP, ...), full `servertest.ini` editor and `SandboxVars.lua` editor
- Connection modes: **CGNAT** (Radmin VPN with a step-by-step guide) or **direct** (port forwarding guide, public IP detection, firewall rules)
- Per-character backup, restore and import from another world (`.pzchar` files)
- Grant / revoke access levels (admin, moderator, ...) while the server is stopped
- World, character and account reset with automatic backups; your settings and mod list stay untouched
- Full backups and restore, RAM selection (1-16 GB) with a recommendation, cleanup tools
- Invite text generator for your friends
- Scheduled backups (15 min - 4 h, keep last N, free-space check) while the server runs from this app; online player list (uses the `players` console command)
- Error log: `%AppData%\PZ-Host Sledgehammer\app.log` (Maintenance > App log)

### Requirements
- Windows 10 1809 or newer (character and access features use the built-in `winsqlite3.dll`)
- .NET Framework 4.x (already part of Windows 10)
- A Project Zomboid dedicated server installed with SteamCMD (App ID 380870)

### Build
1. Download or clone this repository.
2. Double-click `build.bat`.
3. Run `dist\PZ-Host Sledgehammer.exe`.

No Visual Studio or extra downloads are needed; the script uses the C# compiler that ships with Windows.

### First start
1. Open **Maintenance** and press **Auto-detect**, or set the server folder and the server name manually.
2. Open **Server Settings > Connection** and choose your connection type.
3. Press **Start Server** on the Home page.

### Notes
- Changes to settings, mods, characters and resets require the server to be stopped.
- Steam Workshop search reads the public Workshop pages; if Steam changes its layout, paste the mod link instead.
- Settings are stored in `%AppData%\PZ-Host Sledgehammer`. Backups are stored in `Documents\PZ-Host Sledgehammer\Backups`.

### Project structure
```
assets/   logos and icon
src/      source code
build.bat compiles the project into dist/
.github/  CI build
```

### How it works
- `Core.cs` settings (`settings.ini`, Radmin password encrypted with Windows DPAPI), paths, helpers
- `Data.cs` INI/SQLite (`winsqlite3.dll`) access, Steam Workshop client, mod ID detection
- `MainForm*.cs` pages, server process (`StartServer64.bat` copy without `pause`), console streaming, backups, SteamCMD
- `WorkshopPanel.cs` / `PlayersPanel.cs` mod and character/access management
- Server runs as a child process; all changes require it to be stopped; automatic backups before destructive actions

### Security
- Server name and beta branch are validated (`A-Z a-z 0-9 _ . -`) before reaching command lines
- Backup restore blocks path traversal (zip-slip); URLs opened are http(s) only; preview images are https only, max 8 MB
- No API keys or secrets in the code. Full backups can contain account data (password hashes): do not share them

### Roadmap
- [x] Scheduled automatic backups, error log, online players
- [ ] Automatic restart after a crash
- [ ] Mod load-order helper
- [ ] Unit tests for INI/Lua parsers, release builds via GitHub Actions

---

## Türkçe

### Özellikler
- Tek tıkla başlat / durdur, canlı konsol ve çalışma süresi
- Koyu, kompakt arayüz; Türkçe ve İngilizce dil desteği
- Steam Workshop: ara, önizle ve tek tıkla mod ekle (Mod ID'leri ve gerekli modlar otomatik bulunur)
- Aramalı mod listesi, modu Mod ID'leriyle birlikte silme
- Mod güncelleme sayfası: kurulu modları Steam ile karşılaştırır, SteamCMD ile günceller; sunucu açılırken otomatik güncelleme seçeneği
- Temel ayarlar (ad, şifre, oyuncu sayısı, PvP...), tam `servertest.ini` ve `SandboxVars.lua` düzenleyicisi
- Bağlantı türleri: **CGNAT** (adım adım anlatımlı Radmin VPN) ya da **doğrudan** (port yönlendirme anlatımı, genel IP bulma, güvenlik duvarı kuralları)
- Karakter bazında yedekleme, geri yükleme ve başka bir dünyadan aktarma (`.pzchar` dosyaları)
- Sunucu kapalıyken yetki verme / geri alma (admin, moderator, ...)
- Otomatik yedekli dünya, karakter ve hesap sıfırlama; ayarların ve mod listen değişmez
- Tam yedekler ve geri yükleme, RAM seçimi (1-16 GB) ve öneri, temizlik araçları
- Arkadaşların için davet metni oluşturucu
- Sunucu bu programdan çalışırken zamanlanmış yedek (15 dk - 4 sa, son N yedeği tut, boş alan kontrolü); çevrimiçi oyuncu listesi (`players` konsol komutunu kullanır)
- Hata günlüğü: `%AppData%\PZ-Host Sledgehammer\app.log` (Bakım > Uygulama günlüğü)

### Gereksinimler
- Windows 10 1809 veya üzeri (karakter ve yetki özellikleri Windows'un içindeki `winsqlite3.dll` dosyasını kullanır)
- .NET Framework 4.x (Windows 10 ile birlikte gelir)
- SteamCMD ile kurulmuş Project Zomboid dedicated sunucu (App ID 380870)

### Derleme
1. Bu depoyu indir ya da klonla.
2. `build.bat` dosyasına çift tıkla.
3. `dist\PZ-Host Sledgehammer.exe` dosyasını çalıştır.

Visual Studio ya da ek indirme gerekmez; betik Windows'un içindeki C# derleyicisini kullanır.

### İlk açılış
1. **Bakım** sayfasında **Otomatik algıla**'ya bas ya da sunucu klasörünü ve sunucu adını elle gir.
2. **Sunucu Ayarları > Bağlantı** bölümünde bağlantı türünü seç.
3. Ana Sayfa'da **Sunucuyu Başlat**'a bas.

### Notlar
- Ayar, mod, karakter ve sıfırlama işlemleri için sunucunun kapalı olması gerekir.
- Steam Workshop araması herkese açık Workshop sayfalarını okur; Steam sayfa yapısını değiştirirse mod linkini yapıştırarak ekle.
- Ayarlar `%AppData%\PZ-Host Sledgehammer` klasöründe, yedekler `Documents\PZ-Host Sledgehammer\Backups` klasöründe tutulur.

### Nasıl çalışır
- `Core.cs` ayarlar (`settings.ini`, Radmin şifresi Windows DPAPI ile şifreli), yollar, yardımcılar
- `Data.cs` INI/SQLite erişimi, Steam Workshop istemcisi, Mod ID tespiti
- `MainForm*.cs` sayfalar, sunucu süreci (`pause`siz `StartServer64.bat` kopyası), konsol, yedekleme, SteamCMD
- `WorkshopPanel.cs` / `PlayersPanel.cs` mod ve karakter/yetki yönetimi
- Sunucu alt süreç olarak çalışır; değişiklikler için kapalı olmalı; yıkıcı işlemlerden önce otomatik yedek alınır

### Güvenlik
- Sunucu adı ve beta dalı komut satırına girmeden doğrulanır (`A-Z a-z 0-9 _ . -`)
- Yedek geri yüklemede dizin atlama (zip-slip) engellenir; yalnızca http(s) açılır; önizleme görselleri yalnızca https ve en çok 8 MB
- Kodda API anahtarı/gizli bilgi yok. Tam yedekler hesap verisi (şifre özeti) içerebilir: paylaşma

### Yol haritası
- [x] Zamanlanmış otomatik yedek, hata günlüğü, çevrimiçi oyuncular
- [ ] Çökme sonrası otomatik yeniden başlatma
- [ ] Mod yükleme sırası yardımcısı
- [ ] INI/Lua ayrıştırıcıları için testler, GitHub Actions ile sürüm derlemeleri

---

## License
MIT. See [LICENSE](LICENSE).
