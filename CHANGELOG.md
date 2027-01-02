# Istorija izmena (Changelog) — Dare Software Center

## [4.4] — 2027-01-02

### Kritična izmena — Engleski jezik kao trajni podrazumevani jezik
- **Trajno pravilo (`ENGLISH IS THE DEFAULT LANGUAGE OF DARE SOFTWARE CENTER`)**:
  - **Instalacioni program (`Dare Software Center 4.4 Setup.exe`)**: uvek se pokreće i završava na **engleskom jeziku** (`english` prvi u `[Languages]`, `ShowLanguageDialog=no`, `LanguageDetectionMethod=none`, `UsePreviousLanguage=no`), uključujući završni ekran sa engleskim uputstvom (`USER_GUIDE.txt`) i engleskim Start meni prečicama — bez obzira na državu ili jezik Windows-a.
  - **Prvo pokretanje aplikacije**: kada ne postoji prethodno sačuvano podešavanje jezika (`settings.json`), Dare Software Center automatski pokreće interfejs na **engleskom jeziku (`en`)**.
  - **Čuvanje postojećeg izbora i svih 27 jezika**: nijedan jezik nije uklonjen; svih 27 jezika ostaju dostupni u **Settings → General → Language** sa engleskim na prvom mestu, a korisnici koji već imaju sačuvan drugi jezik zadržavaju svoj izbor bez automatskog prepisivanja.
  - **Očuvane sve funkcionalnosti** iz verzije 4.3 (katalog od 17.708 programa, 30 kartica podešavanja, automatsko ažuriranje sa SHA-256 i rollback-om, statistika preuzimanja i ažuriranja, NVDA/JAWS pristupačnost).

## [4.3] — 2027-01-01

### Novo i unapređeno u verziji 4.3
- **Četiri nove opšte kartice u podešavanjima** (uključene u sistem od 30 kartica po uzoru na Dare World Radio):
  1. **Ažuriranja (8 od 30)**: prikaz trenutne verzije Dare Software Center, pouzdana provera i automatsko ažuriranje preko GitHub Releases (ne prikazuje ažuriranje ako je već instalirana najnovija verzija), SHA-256 verifikacija, rezervna kopija pre ažuriranja i ručno preuzimanje.
  2. **Šta je novo i izmenjeno (13 od 30)**: pregled novosti, ispravki i izmena za kompletan Dare Software Center, sa dugmetom **Kopiraj** (kopira kompletan uredan tekst uključujući naziv programa, verziju i sekcije), kopiranjem po sekcijama i kopiranjem cele istorije verzija — potpuno dostupno tastaturom i čitačima ekrana NVDA i JAWS.
  3. **Statistika preuzimanja (14 od 30)**: stvarni GitHub Release podaci o preuzimanju instalacionih paketa (`Setup EXE` i `Portable ZIP`), istorija po verzijama, osvežavanje i kopiranje izveštaja, uz jasno istaknutu napomenu da broj GitHub preuzimanja predstavlja broj preuzimanja paketa, a ne broj različitih ljudi.
  4. **Statistika ažuriranja (15 od 30)**: potpuno odvojena kartica sa stvarnom lokalnom evidencijom sistema ažuriranja samog programa Dare Software Center (uspešno potvrđena ažuriranja, preuzeti paketi za ažuriranje, neuspešna/vraćena ažuriranja, izvršene provere i istorija događaja), bez izmišljenih podataka i uz jasno razlikovanje preuzimanja paketa od uspešnog ažuriranja.
- **Sistem od 30 kartica u podešavanjima po uzoru na Dare World Radio**:
  - Jednoredna horizontalno skrolujuća traka sa svih 30 opštih kartica, striktna navigacija strelicama levo/desno, `Home`/`End` i `Ctrl+Tab`/`Ctrl+Shift+Tab`, pamćenje poslednje izabrane kartice i kartica **Upravljanje karticama (29 od 30)** za uključivanje/isključivanje kartica uz dinamički tačan obračun broja izabranih kartica (`AutomationProperties.PositionInSet` i `SizeOfSet`).
- **Ispravka greške sa ponavljanjem istih ažuriranja (Microsoft Visual C++ Redistributable, WinRAR i drugi programi)**:
  - Odvojena detekcija `x64`, `x86` i `ARM64` arhitektura u `RegistryInstalledAppsService` i `InstalledAppsAggregator` (eliminisan sudar Visual C++ x64 i x86 unosa, dodata podrška za novi naziv `Microsoft Visual C++ v14 Redistributable`).
  - Uvek se čuva najviša stvarno instalirana verzija prilikom spajanja WinGet i Windows Registry unosa; `UpdateDetectionService` unakrsno proverava `winget upgrade` izlaze sa stvarnim verzijama iz Registry-ja i odbacuje nevalidne `< verzija` procene i već ažurirane programe.
  - Garantovano završno osvežavanje liste nakon serijskog ažuriranja (*Ažuriraj sve*) bez gubljenja zahteva za osvežavanje.
- **Informacije o pristupačnosti programa (NVDA i JAWS)**:
  - Dodata proverljiva evidencija pristupačnosti (`ProgramAccessibilityService`) bez izmišljenih ocena: jasno se razlikuju verifikovani zvanični izvori, korisničke prijave (prijava Gradimira za Audacity 4.0) i programi za koje podaci još nisu verifikovani.
  - Status pristupačnosti prikazuje se tekstualno u listama kataloga i detaljno u dijalogu *Detalji programa* (bez oslanjanja samo na boju).
- **Audacity 4.0 i Audacity 3.7.9**:
  - Obe verzije su dostupne u katalogu: **Audacity 4.0** kao najnovija verzija i **Audacity 3.7.9** kao prethodna verzija preporučena za NVDA/JAWS na osnovu korisničke prijave Gradimira (preuzima se iz zvaničnog WinGet/GitHub izdanja uz SHA-256 proveru).
  - Korisnik može direktno izabrati instalaciju Audacity 4.0 ili 3.7.9; pre instalacije ili ažuriranja sa 3.7.9 na 4.0 prikazuje se jasno upozorenje o prijavljenim problemima pristupačnosti i traži se eksplicitna potvrda.
- **Zvanični Microsoft Office paketi**:
  - Proširen katalog legalnim paketima: **Microsoft Office 2021** (Standard, Home & Student, Professional Plus), **Microsoft Office 2024**, **Microsoft 365** i **Microsoft Office Deployment Tool (ODT)** preko zvaničnog Microsoft CDN izvora (`officecdn.microsoft.com`) uz proveru digitalnog potpisa, bez crackova i aktivatora.

## [4.2] — 2026-12-31

### Novo i unapređeno u verziji 4.2
- **Kompletan sistem automatskog ažuriranja po uzoru na Dare World Radio**:
  - **Višeslojna provera dostupnosti novih verzija preko GitHub Releases**:
    1. Primarna provera preko direktnog `update-manifest.json` (bez trošenja GitHub API kvote), sa podrškom za standardnu Dare World Radio šemu (`schema_version`, `setup_file`, `portable_file`, `*_sha256`, `*_size_bytes`) i punom kompatibilnošću unazad sa verzijom 3.2.
    2. Rezervna provera preko GitHub Releases API (`/releases/latest` i `/releases?per_page=15`) sa automatskim preskakanjem draft/prerelease izdanja i obogaćivanjem beleški o izdanju.
    3. Rate-limit-free fallback preko preusmeravanja `/releases/latest` i `SHA256SUMS.txt`.
    4. Precizna klasifikacija mrežnih grešaka (razlikovanje nedostatka interneta od nedostupnosti GitHub-a, ograničenja broja zahteva 403/429, TLS/SSL greške, isteka vremena i neispravnog manifesta).
  - **Bezbedno, nastavljivo preuzimanje i stroga verifikacija**:
    - Preuzimanje u posvećenu fasciklu `Updates` sa do 3 pokušaja i HTTP `Range` nastavkom.
    - Obavezna provera zvanične HTTPS GitHub adrese, stroga **SHA-256** verifikacija i provera integriteta paketa (PE zaglavlje za `Setup.exe`, integritet arhive za `Portable.zip`).
  - **Tiha instalacija bez čarobnjaka, čuvanje podataka i automatski rollback**:
    - Pre-update sigurnosna kopija korisničkih podešavanja (`settings.json`) i baze kataloga, kao i privremena kopija programa za automatsko vraćanje (`rollback`) u slučaju greške ili neuspešnog pokretanja nove verzije.
    - Međuprocesno zaključavanje (`Mutex` + PID lock fajl) koje sprečava pokretanje programa dok je ažuriranje u toku.
    - Potpuno tiha instalacija (`/VERYSILENT /AUTOUPDATE=1`) za instaliranu verziju i atomična zamena fajlova za Portable verziju uz čuvanje `UserData` i `portable.flag`.
    - Verifikacija verzije nakon ponovnog pokretanja (`--updated-from` / `--updated-to` + `update_completed.json` / `update_failed.json`) i automatsko čišćenje starih instalacionih paketa isključivo nakon potvrde uspešnog ažuriranja.
  - **Potpuna pristupačnost za NVDA i JAWS čitače ekrana**:
    - Novi modalni dijalozi usklađeni 1:1 sa Dare World Radio: `UpdatePromptWindow` (pravi UIA Dialog sa automatskim fokusom na dugme „Da“), unapređeni `AppUpdateDialog` (modalni UIA live regioni, govorna obaveštenja na 0/25/50/75/100%, dvokoračni tok Preuzimanje → „U redu“ za primenu, čitljiv opis izmena strelicama) i `UpdateResultWindow` (potvrda uspešnog ažuriranja ili obaveštenje o vraćanju verzije).
    - Lokalizacija svih 57 novih poruka i statusa ažuriranja na svih **27 jezika**.
- **Očuvane sve postojeće funkcionalnosti** iz verzije 3.2 (katalog od 17.708 programa, 27 jezika, RTL podrška, kategorije, proširena baza ažuriranja, WinGet i rezervni režim, statistika preuzimanja).

## [3.2] — 2026-12-30

### Novo i unapređeno u verziji 3.2
- **Potpuna podrška za svih 27 jezika** (usklađeno 1:1 sa Windows aplikacijom **Dare World Radio**):
  - Dodati kompletni prevodi (`Strings.<kod>.json`, po 369 lokalizovanih ključeva po jeziku) za: `en` (English), `sr-Latn` (Srpski - latinica), `sr-Cyrl` (Српски - ћирилица), `de` (Deutsch), `fr` (Français), `es` (Español), `it` (Italiano), `ru` (Русский), `hr` (Hrvatski), `bs` (Bosanski), `sl` (Slovenščina), `mk` (Македонски), `sv` (Svenska), `nl` (Nederlands), `cs` (Čeština), `hu` (Magyar), `uk` (Українська), `zh-CN` (中文), `ar` (العربية), `ja` (日本語), `pt` (Português), `pl` (Polski), `tr` (Türkçe), `bg` (Български), `ro` (Română), `el` (Ελληνικά) i `sq` (Shqip).
  - Uklonjeni svi neprevedeni/tvrdo kodirani srpski i engleski tekstovi iz XAML prikaza, svih dijaloga (*Detalji programa*, *Automatsko ažuriranje*, *Statistika preuzimanja*, *WinGet podešavanje*), modela, servisa, poruka grešaka, izveštaja i `AutomationProperties.Name` / `HelpText` opisa za NVDA i JAWS.
  - Dodata puna **RTL (zdesna nalevo)** podrška za arapski jezik, prilagođeni fontovi za kineski (`Microsoft YaHei UI`) i japanski (`Yu Gothic UI`), kao i `XmlLanguage` za pravilno izgovaranje u čitačima ekrana.
  - Dodato dugme **Prepoznaj jezik Windows-a** u podešavanjima, pamćenje izbora jezika između pokretanja i trenutno osvežavanje svih lista i kontrola pri promeni jezika bez ponovnog pokretanja aplikacije.
- **Bolja organizacija kategorija i filtriranje**:
  - Stranica **Kategorije**: sortiranje kategorija (*Podrazumevani redosled*, *Najviše programa prvo*, *Abecedno*), sortiranje programa unutar kategorije, opcija *Samo instalirani*, dugme *Očisti* i skok tasterom `Enter` direktno na listu programa izabrane kategorije.
  - Stranica **Katalog**: dodat filter po statusu instalacije (*Svi programi*, *Samo instalirani*, *Sa ažuriranjem*).
  - Stranica **Instalirani**: dodat prikaz broja filtriranih u odnosu na ukupan broj instaliranih programa i dugme *Očisti*.
- **Unapređenja pristupačnosti (NVDA i JAWS) i ispravke**:
  - Izabrana veličina fonta (100% / 115% / 130%) sada se automatski primenjuje i na sve sekundarne dijaloge.
  - Dodata prečica `Ctrl+C` za brzo kopiranje ID-a paketa iz svih listi i `Ctrl+S` za čuvanje podešavanja.
  - Popravljeno osvežavanje lokalizovanih kolona i `ComboBox` prikaza pri promeni jezika uživo, kao i lokalizovan sažetak programa (`DisplaySummary`) kako srpski opisi iz baze ne bi ostajali vidljivi kada je izabran drugi jezik.
  - Prošireni automatizovani testovi za proveru svih 27 jezika, podudarnosti ključeva i formata, RTL podrške, detekcije jezika sistema i čuvanja podešavanja.

## [2.2] — 2026-12-29

### Novo i unapređeno u verziji 2.2
- **Značajno proširena baza programa za proveru i ažuriranje**:
  - Uvedena proširena ugrađena baza od **210+ poznatih Windows programa** (uključujući **Mozilla Thunderbird**, Thunderbird ESR, Firefox, Chrome, Edge, Brave, VLC, foobar2000, Audacity, OBS Studio, 7-Zip, WinRAR, PeaZip, LibreOffice, SumatraPDF, Adobe Reader, GIMP, Inkscape, Blender, Paint.NET, Notepad++, VS Code, Git, GitHub CLI, Python, Node.js, .NET SDK, NVDA, JAWS, eSpeak NG, Total Commander, Everything, WizTree, CrystalDiskInfo, HWiNFO, KeePassXC, Bitwarden, Telegram, Discord, Zoom, WhatsApp, Viber, Steam i mnoge druge) i **305 istaknutih programa** u ugrađenom katalogu.
  - Novi `UpdateDetectionService` kombinuje uživo `winget upgrade`, proširenu bazu prepoznavanja i kompletan zvanični katalog od **17.708 programa**, pa pouzdano pronalazi ažuriranja i za lokalizovane ili starije Windows Registry instalacije (kao što je `Mozilla Thunderbird 78.14.0 (x86 sr)`).
  - Novi bezbedni `VersionComparer` za precizno poređenje verzija bez lažnih pozitivnih rezultata.
- **Novo dugme „Osveži listu“ u odeljku za ažuriranja**:
  - Ručno ponovno skeniranje instaliranih programa i provera dostupnih ažuriranja bez ponovnog pokretanja aplikacije (dugme **Osveži listu**, kao i prečice `F5` / `Ctrl+R`).
  - Dinamički prikaz rezultata poslednjeg osvežavanja (broj pronađenih ažuriranja, broj skeniranih programa i tačno vreme osvežavanja) uz zaštitu od duplog pokretanja.
- **Unapređen i bezbedniji sistem za ažuriranje**:
  - Svaki prepoznati program u listi ažuriranja jasno prikazuje: **Naziv programa**, **Trenutna verzija**, **Dostupna verzija**, **Status**, **Izvor** i **ID paketa**.
  - **Obavezna potvrda korisnika** pre svakog pojedinačnog ili grupnog ažuriranja (dugme, `Ctrl+U`, `Enter`, kontekstni meni).
  - Automatsko bezbedno ažuriranje i za programe koji nisu praćeni direktno kroz `winget upgrade` (zvanični WinGet `--exact` ili direktno preuzimanje zvaničnog manifesta uz strogi **HTTPS** i **SHA-256** verifikaciju).
- **Potpuna pristupačnost za NVDA i JAWS**:
  - Unapređen `ScreenReaderAnnouncer` koji istovremeno šalje UIA `LiveRegionChanged` i Windows UIA `NotificationEvent` u glavnom prozoru i svim dijalozima za vrhunsku kompatibilnost sa **NVDA** i **JAWS** čitačima ekrana.
  - Tastaturno fokusabilne statističke kartice, `AutomationProperties.AcceleratorKey`, `AutomationProperties.ItemStatus` za aktivnu stranicu navigacije, automatsko fokusiranje i selektovanje listi i osvežena dokumentacija prečica.

## [2.1] — 2026-12-28

### Novo u verziji 2.1
- **Automatsko ažuriranje programa (GitHub Releases)**:
  - Automatska provera novih verzija pri pokretanju (podešivo u *Podešavanjima*) i ručna provera jednim klikom (*Ažuriranje programa*).
  - Bezbednosna verifikacija zvanične GitHub adrese i **SHA-256** provera integriteta preuzetog paketa.
  - Potpuno automatsko ažuriranje i za **Setup EXE** (tiha instalacija uz čuvanje jezika i lokacije) i za **Portable ZIP** (zamena fajlova uz očuvanje `UserData` i `portable.flag`).
  - Ugrađeno dugme **Ručno preuzimanje (GitHub)** za korisnike koji žele da sami preuzmu paket u pregledaču.
- **Praćenje broja preuzimanja programa (Statistika preuzimanja)**:
  - Novi pristupačan prozor *Statistika preuzimanja* koji povlači zvanične podatke sa GitHub Releases API-ja.
  - Broji isključivo stvarna preuzimanja instalacionih paketa (`Setup EXE` i `Portable ZIP`), bez pomoćnih datoteka (`update-manifest.json`, `SHA256SUMS.txt`).
  - Prikazuje ukupna preuzimanja, raspodelu po tipu paketa, preuzimanja najnovije verzije, kompletnu istoriju po verzijama, lokalni keš (6 sati) i kopiranje izveštaja u privremenu memoriju.
- **Automatsko prepoznavanje jezika sistema za instalirane programe**:
  - Pri instalaciji i ažuriranju programa automatski se detektuje jezik Windows sistema (npr. `sr-Latn-RS` / `sr-RS` / `sr`) i prosleđuje WinGet-u (`--locale`) i direktnom fallback instaleru, uz automatski prelazak na podrazumevani/višejezični instaler ako paket nema zasebnu jezičku verziju.

## [1.0.0] — 2026-12-28

### Početna osnova
- Veliki ugrađeni katalog sa **17.708 stvarnih Windows programa** iz zvaničnog Microsoft WinGet indeksa (`source2.msix`) u brzoj SQLite bazi.
- 11 kategorija sa stvarnim programima + 71 istaknut popularan i pristupačan program.
- Rad sa WinGet-om i kompletan rezervni režim bez WinGet-a (Windows Uninstall Registry + direktno preuzimanje zvaničnih instalera sa SHA-256 proverom).
- Deduplikacija instaliranih programa (WinGet + sve 4 grane Windows Uninstall Registry-ja).
- Potpuna pristupačnost za slepe osobe i **NVDA** čitač ekrana (tastatura, `AutomationProperties.Name`, `LiveRegion`, skaliranje fonta, High Contrast).
- Srpski i engleski interfejs, self-contained x64 `Setup.exe` i `Portable.zip`.
