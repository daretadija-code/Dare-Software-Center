# Istorija izmena (Changelog) — Dare Software Center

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
- Veliki ugrađeni katalog sa **17.708 stvarnih Windows programa** iz zvaničnog Microsoft WinGet indeksa (`source2.msix`) u brzoj SQLite + FTS5 bazi.
- 11 kategorija sa stvarnim programima + 71 istaknut popularan i pristupačan program.
- Rad sa WinGet-om i kompletan rezervni režim bez WinGet-a (Windows Uninstall Registry + direktno preuzimanje zvaničnih instalera sa SHA-256 proverom).
- Deduplikacija instaliranih programa (WinGet + sve 4 grane Windows Uninstall Registry-ja).
- Potpuna pristupačnost za slepe osobe i **NVDA** čitač ekrana (tastatura, `AutomationProperties.Name`, `LiveRegion`, skaliranje fonta, High Contrast).
- Srpski i engleski interfejs, self-contained x64 `Setup.exe` i `Portable.zip`.
