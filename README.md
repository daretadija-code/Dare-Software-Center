# Dare Software Center 2.2

[![Latest Release](https://img.shields.io/github/v/release/daretadija-code/Dare-Software-Center?label=Najnovija%20verzija)](https://github.com/daretadija-code/Dare-Software-Center/releases/latest)
[![Total Downloads](https://img.shields.io/github/downloads/daretadija-code/Dare-Software-Center/total?label=Ukupno%20preuzimanja)](https://github.com/daretadija-code/Dare-Software-Center/releases)
[![License: GPL-3.0-only](https://img.shields.io/badge/Licenca-GNU%20GPL--3.0--only-blue.svg)](LICENSE)

**Dare Software Center** je besplatan, pristupačan (**NVDA i JAWS**) Windows centar za pronalaženje, instaliranje, ažuriranje i deinstaliranje programa iz zvaničnih izvora.

- **Verzija:** 2.2
- **Autor:** Darko Tadić
- **Licenca:** GNU GPL-3.0-only (videti fajl `LICENSE`)
- **Platforma:** Windows 10 / Windows 11 (64-bit, self-contained — ne zahteva zasebnu instalaciju .NET Runtime-a)
- **GitHub:** https://github.com/daretadija-code/Dare-Software-Center

---

## Šta je novo u verziji 2.2

- **Značajno proširena baza programa za prepoznavanje i ažuriranje**:
  - Ugrađena proširena baza od **210+ poznatih Windows programa** (uključujući **Mozilla Thunderbird**, Mozilla Thunderbird ESR, Firefox, VLC, 7-Zip, WinRAR, LibreOffice, NVDA, JAWS, Audacity, foobar2000, Notepad++, VS Code, GIMP, Inkscape, Blender, OBS Studio, Telegram, Discord, WhatsApp, Viber, KeePassXC, SumatraPDF, Total Commander, Everything, CrystalDiskInfo, HWiNFO i mnoge druge) + **305 istaknutih programa** u katalogu.
  - Napredno unakrsno prepoznavanje instaliranih programa iz **Windows Registry-ja i WinGet-a** u odnosu na ceo zvanični katalog od **17.708 programa**, uključujući lokalizovane instalacije (npr. `Mozilla Thunderbird (x86 sr)`) koje sam `winget upgrade` često propušta.
- **Novo dugme „Osveži listu“ u odeljku za ažuriranja**:
  - Omogućava ručno ponovno skeniranje instaliranih programa i dostupnih ažuriranja u bilo kom trenutku, **bez ponovnog pokretanja aplikacije**, uz zaštitu od paralelnog pokretanja i jasne zvučne objave napretka i broja pronađenih ažuriranja.
- **Unapređen i bezbedniji sistem za ažuriranje**:
  - Za svaki prepoznati program jasno se prikazuju: **Naziv programa**, **Trenutna verzija**, **Dostupna verzija**, **Status**, **Izvor** i **ID paketa**.
  - **Obavezna potvrda korisnika** pre pokretanja svakog pojedinačnog ili grupnog ažuriranja (i preko dugmeta i preko `Ctrl+U` / `Enter`).
  - Ažuriranja se preuzimaju isključivo sa **zvaničnih i pouzdanih izvora** (zvanični Microsoft WinGet + strogi HTTPS + SHA-256 verifikacija u rezervnom režimu), uz automatsku podršku za ažuriranje starijih Registry instalacija.
- **Potpuna pristupačnost za NVDA i JAWS**:
  - Dvostruki UIA mehanizam obaveštavanja (`LiveRegionChanged` + Windows UIA `NotificationEvent`) za pouzdano čitanje najava i u **NVDA** i u **JAWS** čitaču ekrana.
  - Tastaturno fokusabilne statističke kartice, `AutomationProperties.AcceleratorKey`, `AutomationProperties.ItemStatus` za aktivnu stranicu navigacije, automatsko selektovanje prve stavke liste, puna navigacija tastaturom (uključujući `F5` i `Ctrl+R`) i High Contrast podrška.

---

## Glavne mogućnosti

1. **Katalog sa 17.708 stvarnih programa**
   - Ugrađena lokalna SQLite baza (`Data\catalog.db`) izgrađena direktno iz zvaničnog Microsoft WinGet indeksa (`source2.msix`), sa brzim pretraživanjem po nazivu, ID-u paketa, izdavaču, oznakama i komandama.
2. **11 kategorija sa stvarnim programima**
   - *Internet i pregledači*, *Multimedija i audio/video*, *Komunikacija i društvene mreže*, *Kancelarija i produktivnost*, *Razvoj i programiranje*, *Sistemski alati i održavanje*, *Bezbednost i privatnost*, *Grafika i dizajn*, *Pristupačnost i obrazovanje*, *Igre i zabava*, *Ostali programi*.
3. **Rad i kada WinGet nije unapred instaliran**
   - Katalog, pretraga, kategorije, lista instaliranih programa i provera ažuriranja rade i bez WinGet-a.
   - Rezervni mehanizam preuzima zvanične WinGet manifeste (`microsoft/winget-pkgs`), proverava HTTPS i SHA-256 i pokreće zvaničan instaler, uz ugrađen dijalog za instalaciju Microsoft WinGet-a.
4. **Instalirani programi bez dupliranja**
   - Objedinjuje podatke iz WinGet-a i sve 4 grane Windows Uninstall Registry-ja (HKLM/HKCU 32-bit i 64-bit) bez duplikata.
5. **Automatsko ažuriranje programa i ručno preuzimanje**
   - Automatska provera novih verzija **Dare Software Center-a** na GitHub Releases pri pokretanju i ručno jednim klikom, uz **SHA-256** verifikaciju i automatsko ažuriranje i za Setup EXE i za Portable ZIP.
   - Ugrađeno dugme **Ručno preuzimanje (GitHub)** za direktno otvaranje stranice izdanja u pregledaču.
6. **Statistika preuzimanja (GitHub)**
   - Ugrađen pregled ukupnog broja preuzimanja svih verzija (`Setup EXE` i `Portable ZIP` posebno i zbirno, bez pomoćnih fajlova) sa istorijom po verzijama i kopiranjem izveštaja.
7. **Potpuna pristupačnost za slepe osobe (NVDA i JAWS)**
   - Sve kontrole i stavke listi imaju jasna opisna imena (`AutomationProperties.Name`), UIA `Notification` i `LiveRegion` objave, potpuno upravljanje tastaturom, promenu veličine fonta i podršku za Windows High Contrast režim.
8. **Višejezična podrška**
   - Podrazumevani jezik je **srpski (latinica)**, uz uključen **engleski** jezik i jednostavan JSON format (`Localization\Strings.<kod>.json`) za dodavanje novih jezika.

---

## Preuzimanje (GitHub Releases)

Posetite [stranicu najnovijeg izdanja](https://github.com/daretadija-code/Dare-Software-Center/releases/latest) i izaberite željenu verziju:

1. **`Dare Software Center 2.2 Setup.exe`** — klasični Windows instalacioni program (Inno Setup), self-contained x64.
2. **`Dare Software Center 2.2 Portable.zip`** — prenosiva verzija bez instalacije (`portable.flag`, podaci u `UserData\`), self-contained x64.

---

## Prečice na tastaturi (NVDA, JAWS i tastatura)

| Prečica | Funkcija |
| :--- | :--- |
| `Alt+1` | Početna stranica |
| `Alt+2` | Katalog programa |
| `Alt+3` | Kategorije |
| `Alt+4` | Instalirani programi |
| `Alt+5` | Dostupna ažuriranja |
| `Alt+6` | Zadaci i dnevnik rada |
| `Alt+7` | Podešavanja |
| `Ctrl+F` | Fokus na polje za pretragu |
| `Ctrl+I` | Instalacija izabranog programa (uz potvrdu) |
| `Ctrl+U` | Ažuriranje izabranog programa (na stranici Ažuriranja, uz potvrdu) |
| `Enter` | Otvaranje detalja ili potvrda ažuriranja izabranog programa |
| `Delete` | Deinstalacija izabranog instaliranog programa (uz potvrdu) |
| `F5` / `Ctrl+R` | Osvežavanje liste / aktivne stranice bez ponovnog pokretanja |
| `F1` | Pomoć i pregled svih prečica |
| `Esc` | Brisanje teksta u polju za pretragu / zatvaranje dijaloga |

---

## Kompajliranje iz izvornog koda

Zahtevi: **.NET 10 SDK** (Windows x64) i **Inno Setup 6** (za izradu `Setup.exe`).

```powershell
# Pokretanje automatizovanih testova
dotnet test tests\DareSoftwareCenter.Tests\DareSoftwareCenter.Tests.csproj

# Kompletna izrada Release paketa (Setup.exe, Portable.zip, SHA256SUMS.txt, update-manifest.json)
.\Installer\BuildRelease.ps1
```

---

## Licenca

Ovaj program je slobodan softver objavljen pod licencom **GNU General Public License v3.0 only (`GNU GPL-3.0-only`)**.
Autorska prava (c) 2026 Darko Tadić.
