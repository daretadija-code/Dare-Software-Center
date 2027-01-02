# Dare Software Center 4.4

[![Latest Release](https://img.shields.io/github/v/release/daretadija-code/Dare-Software-Center?label=Najnovija%20verzija)](https://github.com/daretadija-code/Dare-Software-Center/releases/latest)
[![Total Downloads](https://img.shields.io/github/downloads/daretadija-code/Dare-Software-Center/total?label=Ukupno%20preuzimanja)](https://github.com/daretadija-code/Dare-Software-Center/releases)
[![License: GPL-3.0-only](https://img.shields.io/badge/Licenca-GNU%20GPL--3.0--only-blue.svg)](LICENSE)

**Dare Software Center** je besplatan, višejezičan (**27 jezika**) i potpuno pristupačan (**NVDA i JAWS**) Windows centar za pronalaženje, instaliranje, ažuriranje i deinstaliranje programa iz zvaničnih izvora.

- **Verzija:** 4.4
- **Autor:** Darko Tadić
- **Licenca:** GNU GPL-3.0-only (videti fajl `LICENSE`)
- **Platforma:** Windows 10 / Windows 11 (64-bit, self-contained — ne zahteva zasebnu instalaciju .NET Runtime-a)
- **Podrazumevani jezik:** **English (`en`)** — trajno pravilo za Setup instalaciju, završni ekran i prvo pokretanje aplikacije (uz svih **27 jezika** dostupnih u podešavanjima)
- **GitHub:** https://github.com/daretadija-code/Dare-Software-Center

---

## Šta je novo u verziji 4.4

- **ENGLISH IS THE DEFAULT LANGUAGE OF DARE SOFTWARE CENTER (trajno pravilo)**:
  - **Instalacija i završni ekran**: `Dare Software Center 4.4 Setup.exe` se uvek pokreće i završava na **engleskom jeziku** (uključujući `USER_GUIDE.txt` i Start meni prečice), bez obzira na državu ili jezik Windows sistema.
  - **Prvo pokretanje**: prilikom prvog pokretanja (bez postojećeg `settings.json`), aplikacija automatski postavlja **English (`en`)** kao aktivni jezik.
  - **Promena jezika i očuvanje postojećih podešavanja**: svih **27 jezika** ostaje potpuno dostupno u **Settings → General → Language** sa engleskim na prvom mestu. Postojeća sačuvana korisnička podešavanja drugog jezika se strogo čuvaju i ne prepisuju.

## Šta je novo u verziji 4.3

- **Četiri nove opšte kartice u podešavanjima** uključene u kompletan **sistem od 30 kartica** po uzoru na **Dare World Radio**:
  - **Ažuriranja (8 od 30)**: prikaz trenutne verzije, pouzdano automatsko ažuriranje preko GitHub Releases (ne nudi ažuriranje ako je najnovija verzija već instalirana), SHA-256 i rollback podešavanja.
  - **Šta je novo i izmenjeno (13 od 30)**: pregled novosti za ceo Dare Software Center sa pristupačnim dugmetom **Kopiraj** (kompletan tekst sa nazivom programa, verzijom i sekcijama, plus kopiranje po sekcijama i cele istorije).
  - **Statistika preuzimanja (14 od 30)**: stvarni GitHub Release podaci o preuzimanju paketa (`Setup EXE` i `Portable ZIP`), uz jasnu napomenu da broj preuzimanja paketa nije broj različitih ljudi.
  - **Statistika ažuriranja (15 od 30)**: odvojena kartica sa stvarnom evidencijom sistema ažuriranja samog programa (uspešno potvrđena ažuriranja, preuzeti paketi, neuspešna/vraćena ažuriranja, provere — bez izmišljenih podataka).
- **Sistem od 30 kartica u podešavanjima**: uključivanje/isključivanje kartica (kartica 29), pamćenje poslednje izabrane kartice i dinamički tačan obračun izabranih kartica za tastaturu, **NVDA** i **JAWS**.
- **Ispravka ponovljenih ažuriranja (Microsoft Visual C++ Redistributable, WinRAR i drugi programi)**: odvojena detekcija `x64`/`x86` arhitektura, podrška za `Microsoft Visual C++ v14 Redistributable`, izbor najviše stvarno instalirane verzije iz Registry + WinGet izvora, filtriranje netačnih `< verzija` procena i pouzdano osvežavanje nakon serijskog ažuriranja.
- **Pristupačnost programa (NVDA i JAWS) i Audacity 4.0 / 3.7.9**: proverljive informacije o pristupačnosti sa jasno označenim korisničkim prijavama (prijava Gradimira za Audacity 4.0); u katalogu su dostupni i **Audacity 4.0** (najnovija verzija) i **Audacity 3.7.9** (prethodna verzija preporučena za NVDA/JAWS) uz upozorenje i potvrdu pre instalacije ili prelaska na 4.0.
- **Zvanični Microsoft Office paketi**: dodati legalni paketi **Microsoft Office 2021** (Standard, Home & Student, Professional Plus), **Microsoft Office 2024** i **Microsoft 365** putem zvaničnog Microsoft Office Deployment Tool (ODT), bez crackova i aktivatora.

## Šta je novo u verziji 4.2

- **Kompletan sistem automatskog ažuriranja po principu i logici aplikacije Dare World Radio**:
  - Višeslojna provera dostupnosti novih verzija preko **GitHub Releases** (direktan `update-manifest.json` bez API ograničenja, GitHub Releases API i `/releases/latest` redirect fallback) sa preciznom dijagnostikom grešaka (internet, GitHub nedostupan, rate-limit, TLS, timeout).
  - Nastavljivo preuzimanje (HTTP `Range`, do 3 pokušaja) uz obaveznu **SHA-256** verifikaciju i proveru integriteta EXE/ZIP paketa.
  - Potpuno automatska tiha instalacija bez čarobnjaka (`/VERYSILENT /AUTOUPDATE=1`) za instaliranu verziju i atomična zamena fajlova za Portable verziju uz čuvanje podešavanja, `UserData` i `portable.flag`, sigurnosnu kopiju i automatski **rollback** u slučaju greške.
  - Međuprocesna zaštita tokom instalacije (`Mutex` + PID lock), verifikacija nove verzije nakon ponovnog pokretanja i bezbedno čišćenje starih paketa iz fascikle `Updates` tek nakon potvrde uspeha.
  - Pristupačni modalni dijalozi za **NVDA** i **JAWS** (`UpdatePromptWindow` sa UIA Dialog semantikom i fokusom na „Da“, unapređeni `AppUpdateDialog` sa modalnim UIA live regionima i dvokoračnim tokom preuzimanja/primene, i `UpdateResultWindow` za potvrdu nakon ažuriranja), prevedeni na svih **27 jezika**.

## Šta je novo u verziji 3.2

- **Potpuna podrška i kompletna lokalizacija na 27 jezika** (identičan skup jezika kao u Windows aplikaciji **Dare World Radio**):
  - `English`, `Srpski (latinica)`, `Српски (ћирилица)`, `Deutsch`, `Français`, `Español`, `Italiano`, `Русский`, `Hrvatski`, `Bosanski`, `Slovenščina`, `Македонски`, `Svenska`, `Nederlands`, `Čeština`, `Magyar`, `Українська`, `中文`, `العربية` (sa punom **RTL / zdesna nalevo** podrškom), `日本語`, `Português`, `Polski`, `Türkçe`, `Български`, `Română`, `Ελληνικά`, `Shqip`.
  - Preveden apsolutno ceo interfejs: glavni meni, svih 7 stranica, svi sekundarni dijalozi (*Detalji programa*, *Ažuriranje programa*, *Statistika preuzimanja*, *Microsoft WinGet*), statusne i poruke potvrde, nazivi i opisi kategorija, izveštaji, kao i sva pristupačna imena i opisi za čitače ekrana (`AutomationProperties.Name` i `HelpText`).
  - Pamćenje izabranog jezika između pokretanja aplikacije, trenutno prebacivanje bez ponovnog pokretanja i novo dugme **Prepoznaj jezik Windows-a** u podešavanjima.
  - Automatsko prilagođavanje smera prikaza (**RTL** za arapski), pisma/fonta (`Microsoft YaHei UI` za kineski, `Yu Gothic UI` za japanski) i `XmlLanguage` atributa za pravilno čitanje u NVDA i JAWS čitačima ekrana.
- **Bolja organizacija kategorija i filtriranje kataloga**:
  - Na stranici **Kategorije** dodato je sortiranje kategorija (*Podrazumevani redosled*, *Najviše programa prvo*, *Abecedno*), sortiranje programa unutar kategorije, filter *Samo instalirani*, dugme *Očisti* i prelazak tasterom `Enter` sa kategorije direktno na njene programe.
  - Na stranici **Katalog** dodat je filter po statusu instalacije (*Svi programi*, *Samo instalirani*, *Sa ažuriranjem*).
  - Na stranici **Instalirani** dodat je jasan brojač filtriranih rezultata i dugme *Očisti*.
- **Unapređena pristupačnost i ispravke**:
  - Skaliranje teksta (`100% / 115% / 130%`) sada se primenjuje i na sve sekundarne dijaloge.
  - Nove prečice: `Ctrl+C` za brzo kopiranje ID-a paketa iz bilo koje liste i `Ctrl+S` za čuvanje podešavanja.
  - Očuvane su sve postojeće funkcionalnosti iz verzije 2.2 (17.708 programa u katalogu, proširena baza od 210+ programa za ažuriranje, dugme *Osveži listu*, rezervni režim bez WinGet-a, automatsko ažuriranje i GitHub statistika).

---

## Glavne mogućnosti

1. **Katalog sa 17.708 stvarnih programa**
   - Ugrađena lokalna SQLite baza (`Data\catalog.db`) izgrađena direktno iz zvaničnog Microsoft WinGet indeksa (`source2.msix`), sa brzim pretraživanjem po nazivu, ID-u paketa, izdavaču, oznakama i statusu instalacije.
2. **11 kategorija sa naprednom organizacijom**
   - *Internet i pregledači*, *Multimedija i audio/video*, *Komunikacija i društvene mreže*, *Kancelarija i produktivnost*, *Razvoj i programiranje*, *Sistemski alati i održavanje*, *Bezbednost i privatnost*, *Grafika i dizajn*, *Pristupačnost i obrazovanje*, *Igre i zabava*, *Ostali programi*.
3. **Rad i kada WinGet nije unapred instaliran**
   - Katalog, pretraga, kategorije, lista instaliranih programa i provera ažuriranja rade i bez WinGet-a.
   - Rezervni mehanizam preuzima zvanične WinGet manifeste (`microsoft/winget-pkgs`), proverava HTTPS i SHA-256 i pokreće zvaničan instaler, uz ugrađen dijalog za instalaciju Microsoft WinGet-a.
4. **Instalirani programi bez dupliranja i prošireno prepoznavanje ažuriranja**
   - Objedinjuje podatke iz WinGet-a i sve 4 grane Windows Uninstall Registry-ja (HKLM/HKCU 32-bit i 64-bit) bez duplikata, uz proveru ažuriranja i za lokalizovane Registry instalacije.
5. **Automatsko ažuriranje programa i ručno preuzimanje**
   - Automatska provera novih verzija **Dare Software Center-a** na GitHub Releases pri pokretanju i ručno jednim klikom, uz **SHA-256** verifikaciju i automatsko ažuriranje i za Setup EXE i za Portable ZIP.
6. **Statistika preuzimanja (GitHub)**
   - Ugrađen pregled ukupnog broja preuzimanja svih verzija (`Setup EXE` i `Portable ZIP` posebno i zbirno, bez pomoćnih fajlova) sa istorijom po verzijama i kopiranjem izveštaja.
7. **Potpuna pristupačnost za slepe osobe (NVDA i JAWS)**
   - Sve kontrole i stavke listi imaju jasna lokalizovana opisna imena (`AutomationProperties.Name` i `HelpText`), UIA `Notification` i `LiveRegion` objave, potpuno upravljanje tastaturom, promenu veličine fonta i podršku za Windows High Contrast režim.
8. **27 jezika interfejsa**
   - Svih 27 jezika sa punim prevodom i trenutnim prebacivanjem u podešavanjima (`Localization\Strings.<kod>.json`).

---

## Preuzimanje (GitHub Releases)

Posetite [stranicu najnovijeg izdanja](https://github.com/daretadija-code/Dare-Software-Center/releases/latest) i izaberite željenu verziju:

1. **`Dare Software Center 4.4 Setup.exe`** — klasični Windows instalacioni program (Inno Setup, podrazumevano na engleskom), self-contained x64.
2. **`Dare Software Center 4.4 Portable.zip`** — prenosiva verzija bez instalacije (`portable.flag`, podaci u `UserData\`), self-contained x64.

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
| `Ctrl+C` | Kopiranje ID-a izabranog paketa |
| `Ctrl+S` | Čuvanje podešavanja (na stranici Podešavanja) |
| `Enter` | Otvaranje detalja, prelazak na programe kategorije ili potvrda ažuriranja |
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
