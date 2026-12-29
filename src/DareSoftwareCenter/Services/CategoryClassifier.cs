namespace DareSoftwareCenter.Services;

public static class CategoryClassifier
{
    public static readonly IReadOnlyList<string> OrderedCategoryIds = new[]
    {
        "all",
        "internet",
        "multimedia",
        "communication",
        "office",
        "development",
        "system",
        "security",
        "graphics",
        "accessibility",
        "games",
        "other"
    };

    // Curated popular & accessible real WinGet packages (ID -> (CategoryId, FeaturedRank, SerbianSummary))
    private static readonly Dictionary<string, (string Category, int Rank, string Summary)> CuratedApps =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["NVAccess.NVDA"] = ("accessibility", 1000, "Besplatan i vrhunski čitač ekrana otvorenog koda za slepe i slabovide korisnike na Windows-u."),
            ["Mozilla.Firefox"] = ("internet", 990, "Brz, bezbedan i potpuno pristupačan veb pregledač otvorenog koda sa zaštitom privatnosti."),
            ["VideoLAN.VLC"] = ("multimedia", 980, "Univerzalni besplatni multimedijalni plejer koji reprodukuje gotovo sve audio i video formate."),
            ["7zip.7zip"] = ("system", 970, "Brz i besplatan arhiver otvorenog koda za ZIP, 7z, RAR, TAR i druge arhive."),
            ["TheDocumentFoundation.LibreOffice"] = ("office", 960, "Kompletan besplatan kancelarijski paket (Writer, Calc, Impress) otvorenog koda."),
            ["Mozilla.Thunderbird"] = ("communication", 950, "Besplatan i pristupačan klijent za e-poštu, kalendar i RSS vesti."),
            ["PeterPawlowski.foobar2000"] = ("multimedia", 940, "Izuzetno brz, prilagodljiv i za čitače ekrana pristupačan audio plejer."),
            ["Audacity.Audacity"] = ("multimedia", 930, "Besplatan program otvorenog koda za snimanje i obradu zvuka."),
            ["Notepad++.Notepad++"] = ("development", 920, "Brz, lagan i pristupačan tekst i kod editor za Windows."),
            ["Microsoft.VisualStudioCode"] = ("development", 910, "Moderan, proširiv i pristupačan editor izvornog koda kompanije Microsoft."),
            ["Google.Chrome"] = ("internet", 900, "Popularan i brz veb pregledač kompanije Google."),
            ["Brave.Brave"] = ("internet", 890, "Veb pregledač fokusiran na privatnost sa ugrađenim blokatorom oglasa."),
            ["Microsoft.PowerToys"] = ("system", 880, "Zvanični paket korisnih alata za napredne Windows korisnike."),
            ["voidtools.Everything"] = ("system", 870, "Trenutno pronalaženje fajlova i fascikli na računaru po nazivu."),
            ["KeePassXC.KeePassXC"] = ("security", 860, "Bezbedan lokalni menadžer lozinki otvorenog koda bez potrebe za oblakom."),
            ["Bitwarden.Bitwarden"] = ("security", 850, "Siguran menadžer lozinki otvorenog koda sa sinhronizacijom."),
            ["SumatraPDF.SumatraPDF"] = ("office", 840, "Izuzetno brz i lagan čitač PDF, EPUB, MOBI i DjVu dokumenata."),
            ["calibre.calibre"] = ("office", 830, "Kompletan program za upravljanje, čitanje i konverziju elektronskih knjiga."),
            ["Telegram.TelegramDesktop"] = ("communication", 820, "Brza aplikacija za razmenu poruka, pozive i deljenje fajlova."),
            ["Discord.Discord"] = ("communication", 810, "Aplikacija za glasovnu, video i tekstualnu komunikaciju i zajednice."),
            ["Zoom.Zoom"] = ("communication", 800, "Alat za video sastanke, konferencije i onlajn nastavu."),
            ["WhatsApp.WhatsApp"] = ("communication", 790, "Zvanična Windows aplikacija za WhatsApp poruke i pozive."),
            ["OBSProject.OBSStudio"] = ("multimedia", 780, "Profesionalan besplatan program za snimanje ekrana i striming."),
            ["GIMP.GIMP"] = ("graphics", 770, "Moćan besplatan program otvorenog koda za obradu fotografija i slika."),
            ["Inkscape.Inkscape"] = ("graphics", 760, "Besplatan profesionalni editor za vektorsku grafiku (SVG)."),
            ["BlenderFoundation.Blender"] = ("graphics", 750, "Besplatan profesionalni paket za 3D modeliranje i animaciju."),
            ["ShareX.ShareX"] = ("graphics", 740, "Napredan besplatan alat za snimanje ekrana i deljenje snimaka."),
            ["Git.Git"] = ("development", 730, "Standardni distribuirani sistem za kontrolu verzija izvornog koda."),
            ["Python.Python.3.13"] = ("development", 720, "Popularan programski jezik Python (zvanična distribucija)."),
            ["Python.Python.3.12"] = ("development", 715, "Programski jezik Python 3.12 (zvanična distribucija)."),
            ["OpenJS.NodeJS.LTS"] = ("development", 710, "Node.js izvršno okruženje za JavaScript (dugoročna LTS podrška)."),
            ["Microsoft.DotNet.SDK.10"] = ("development", 705, "Microsoft .NET 10 SDK za razvoj savremenih Windows i veb aplikacija."),
            ["Microsoft.DotNet.SDK.8"] = ("development", 700, "Microsoft .NET 8 LTS SDK razvojni paket."),
            ["Microsoft.WindowsTerminal"] = ("development", 695, "Moderan, brz i pristupačan terminal za PowerShell, CMD i WSL."),
            ["Rufus.Rufus"] = ("system", 690, "Brz i pouzdan alat za pravljenje butabilnih USB fleš diskova."),
            ["WinSCP.WinSCP"] = ("internet", 685, "Besplatan i pristupačan SFTP/FTP klijent za prenos datoteka."),
            ["TimKosse.FileZilla.Client"] = ("internet", 680, "Popularan besplatan FTP/FTPS/SFTP klijent."),
            ["qBittorrent.qBittorrent"] = ("internet", 675, "Besplatan i lagan BitTorrent klijent bez reklama."),
            ["Proton.ProtonVPN"] = ("security", 670, "VPN usluga usmerena na privatnost sa besplatnim planom."),
            ["AntibodySoftware.WizTree"] = ("system", 665, "Najbrži analizator zauzeća prostora na disku za Windows."),
            ["CrystalDewWorld.CrystalDiskInfo"] = ("system", 660, "Alat za proveru zdravlja i S.M.A.R.T. statusa SSD i HDD diskova."),
            ["CPUID.CPU-Z"] = ("system", 655, "Detaljne informacije o procesoru, matičnoj ploči i memoriji."),
            ["REALiX.HWiNFO"] = ("system", 650, "Sveobuhvatna dijagnostika hardvera i praćenje temperatura u realnom vremenu."),
            ["Valve.Steam"] = ("games", 645, "Najveća platforma za PC igre i gejming zajednicu."),
            ["EpicGames.EpicGamesLauncher"] = ("games", 640, "Zvanični pokretač za Epic Games prodavnicu i Unreal Engine."),
            ["GOG.Galaxy"] = ("games", 635, "Objedinjena biblioteka za PC igre bez DRM zaštite."),
            ["CodecGuide.K-LiteCodecPack.Full"] = ("multimedia", 630, "Kompletna kolekcija audio i video kodeka sa Media Player Classic plejerom."),
            ["Daum.PotPlayer"] = ("multimedia", 625, "Napredan i brz video i audio plejer za Windows."),
            ["AIMP.AIMP"] = ("multimedia", 620, "Kvalitetan besplatan audio plejer sa podrškom za internet radio."),
            ["HandBrake.HandBrake"] = ("multimedia", 615, "Besplatan video konverter otvorenog koda za sve popularne formate."),
            ["Gyan.FFmpeg"] = ("multimedia", 610, "Moćan alat za konverziju i obradu audio i video zapisa."),
            ["yt-dlp.yt-dlp"] = ("multimedia", 605, "Napredan alat otvorenog koda za preuzimanje audio i video sadržaja."),
            ["Obsidian.Obsidian"] = ("office", 600, "Moderna aplikacija za organizaciju beleški i baze znanja u Markdown formatu."),
            ["Joplin.Joplin"] = ("office", 595, "Besplatna aplikacija otvorenog koda za beleške i zadatke sa šifrovanjem."),
            ["Anki.Anki"] = ("accessibility", 590, "Pametan sistem kartica za učenje jezika i pripremu ispita."),
            ["Stellarium.Stellarium"] = ("accessibility", 585, "Besplatan planetarijum otvorenog koda za učenje astronomije."),
            ["GeoGebra.Classic"] = ("accessibility", 580, "Interaktivni alat za matematiku, geometriju i obrazovanje."),
            ["UB-Mannheim.TesseractOCR"] = ("accessibility", 575, "Vrhunski OCR alat otvorenog koda za prepoznavanje teksta sa slika."),
            ["eSpeak-NG.eSpeak-NG"] = ("accessibility", 570, "Kompaktan sintetizator govora otvorenog koda sa podrškom za srpski jezik."),
            ["FreedomScientific.JAWS"] = ("accessibility", 565, "Profesionalni čitač ekrana JAWS za Windows."),
            ["BramStein.Toby"] = ("accessibility", 500, "Alat za produktivnost i lakše snalaženje."),
            ["Malwarebytes.Malwarebytes"] = ("security", 560, "Alat za pronalaženje i uklanjanje malvera i neželjenih programa."),
            ["BleachBit.BleachBit"] = ("security", 555, "Besplatan alat otvorenog koda za čišćenje sistema i zaštitu privatnosti."),
            ["VeraCrypt.VeraCrypt"] = ("security", 550, "Pouzdano šifrovanje diskova i zaštićenih kontejnera otvorenog koda."),
            ["WinDirStat.WinDirStat"] = ("system", 545, "Vizuelni pregled zauzeća prostora na diskovima."),
            ["Oracle.VirtualBox"] = ("system", 540, "Besplatna platforma za pokretanje virtuelnih mašina."),
            ["Microsoft.Sysinternals.ProcessExplorer"] = ("system", 535, "Napredni upravljač procesima kompanije Microsoft Sysinternals."),
            ["IrfanSkiljan.IrfanView"] = ("graphics", 530, "Izuzetno brz preglednik i konverter slika sa podrškom za dodatke."),
            ["dotPDN.PaintDotNet"] = ("graphics", 525, "Jednostavan i moćan editor slika za Windows."),
            ["Krita.Krita"] = ("graphics", 520, "Profesionalan besplatan program za digitalno crtanje i ilustraciju."),
            ["Mozilla.Firefox.ESR"] = ("internet", 515, "Firefox izdanje sa dugoročnom podrškom za stabilan rad."),
            ["Vivaldi.Vivaldi"] = ("internet", 510, "Prilagodljiv veb pregledač sa naprednim opcijama za tastaturu."),
            ["Opera.Opera"] = ("internet", 505, "Veb pregledač sa ugrađenim alatima za produktivnost i privatnost."),
            ["yt-dlp.FFmpeg"] = ("multimedia", 500, "FFmpeg paket prilagođen za obradu multimedije."),
            ["PDFgear.PDFgear"] = ("office", 495, "Besplatan alat za pregled, uređivanje i konverziju PDF dokumenata."),
            ["OnlyOffice.DesktopEditors"] = ("office", 490, "Besplatan kancelarijski paket kompatibilan sa DOCX, XLSX i PPTX fajlovima."),
            ["Signal.Signal"] = ("communication", 485, "Bezbedna aplikacija za šifrovanu razmenu poruka i pozive."),
            ["Viber.Viber"] = ("communication", 480, "Aplikacija za besplatne poruke i pozive."),
            ["Spotify.Spotify"] = ("multimedia", 475, "Popularni servis za slušanje muzike i podkasta."),
            ["RevoUninstaller.RevoUninstaller"] = ("system", 470, "Alat za temeljno uklanjanje programa i preostalih tragova.")
        };

    public static (string CategoryId, int FeaturedRank, string Summary) Classify(
        string id,
        string name,
        string publisher,
        string tags,
        string commands,
        string moniker)
    {
        if (SoftwareUpdateDatabase.TryGetByWingetId(id) is { } known)
            return (known.CategoryId, known.FeaturedRank, known.Summary);

        if (CuratedApps.TryGetValue(id, out var curated))
            return curated;

        var blob = $"{id} {name} {publisher} {tags} {commands} {moniker}".ToLowerInvariant();
        var tagTokens = SplitTokens(tags);
        var idLower = id.ToLowerInvariant();

        // 1. Accessibility & Education (check early so screen readers, TTS, braille, math, learning aren't swallowed by system/office)
        if (HasAny(tagTokens, "accessibility", "screenreader", "screen-reader", "braille", "tts", "text-to-speech", "speech", "ocr", "education", "learning", "flashcards", "astronomy", "math", "mathematics", "science", "chemistry", "physics", "biology", "latex", "tex", "dictionary", "encyclopedia", "typing", "morse")
            || ContainsAny(blob, "screen reader", "screenreader", "nvda", "jaws", "braille", "espeak", "balabolka", "magnifier", "accessibility", "text-to-speech", "speech synthesis", "tesseract", "geogebra", "stellarium", "anki", "duolingo", "khan academy", "wolfram", "octave", "maxima", "sagemath", "moodle", "zotero", "mendeley", "jabref", "bibtex", "miktex", "texlive", "lyx", "scratch", "celestia", "kstars", "periodic table", "tutor", "dyslexia"))
        {
            return ("accessibility", 0, BuildAutoSummary("accessibility", publisher, tags));
        }

        // 2. Security & Privacy
        if (HasAny(tagTokens, "security", "password", "passwords", "password-manager", "antivirus", "malware", "encryption", "crypto", "gpg", "pgp", "firewall", "privacy", "vpn", "authenticator", "2fa", "totp", "yubikey", "keepass", "bitwarden", "audit", "pentest", "vulnerability", "shredder", "sandbox", "adblock")
            || ContainsAny(blob, "password", "keepass", "bitwarden", "1password", "lastpass", "dashlane", "nordvpn", "protonvpn", "mullvad", "wireguard", "openvpn", "tailscale", "zerotier", "veracrypt", "cryptomator", "gnupg", "gpg4win", "kleopatra", "antivirus", "malware", "kaspersky", "avast", "avg", "eset", "bitdefender", "firewall", "glasswire", "portmaster", "bleachbit", "yubico", "authy", "ente auth", "metasploit", "nmap", "wireshark", "burp", "owasp"))
        {
            return ("security", 0, BuildAutoSummary("security", publisher, tags));
        }

        // 3. Games & Entertainment
        if (HasAny(tagTokens, "game", "games", "gaming", "emulator", "minecraft", "steam", "chess", "rpg", "fps", "arcade", "puzzle", "roguelike", "mod", "modding", "controller", "gamepad", "retro", "nes", "snes", "playstation", "xbox", "nintendo", "switch", "vr")
            || ContainsAny(blob, "steam", "epic games", "gog galaxy", "ubisoft", "ea app", "battle.net", "riot", "minecraft", "prism launcher", "curseforge", "modrinth", "retroarch", "dolphin emulator", "pcsx2", "rpcs3", "ppsspp", "duckstation", "ryujinx", "cemu", "scummvm", "dosbox", "playnite", "heroic", "lutris", "osu!", "lichess", "chessbase", "openra", "openttd", "minetest", "luanti", "0 a.d.", "wesnoth", "supertux", "xonotic", "godot", "unity hub", "unreal engine", "reshade", "ds4windows", "vortex"))
        {
            return ("games", 0, BuildAutoSummary("games", publisher, tags));
        }

        // 4. Internet & Browsers
        if (HasAny(tagTokens, "browser", "web-browser", "webbrowser", "internet", "http", "https", "ftp", "sftp", "ssh", "torrent", "bittorrent", "download", "downloader", "download-manager", "rss", "feed", "proxy", "network", "networking", "dns", "curl", "wget", "p2p", "web", "bookmark")
            || ContainsAny(blob, "firefox", "chrome", "chromium", "edge", "brave", "vivaldi", "opera", "waterfox", "librewolf", "floorp", "tor browser", "zen browser", "arc browser", "palemoon", "seamonkey", "filezilla", "winscp", "cyberduck", "qbittorrent", "transmission", "deluge", "utorrent", "aria2", "jdownloader", "internet download manager", "freedownloadmanager", "motrix", "putty", "mobaxterm", "termius", "anydesk", "teamviewer", "rustdesk", "parsec", "vnc", "rdp", "nomachine", "cloudflare", "fiddler", "charles", "postman", "insomnia", "bruno"))
        {
            return ("internet", 0, BuildAutoSummary("internet", publisher, tags));
        }

        // 5. Communication & Social
        if (HasAny(tagTokens, "chat", "messaging", "messenger", "email", "e-mail", "mail", "voip", "social", "irc", "matrix", "xmpp", "slack", "discord", "telegram", "teams", "zoom", "conferencing", "video-call", "call", "forum", "mastodon", "bluesky", "twitter", "reddit")
            || ContainsAny(blob, "thunderbird", "outlook", "mailspring", "em client", "betterbird", "telegram", "whatsapp", "viber", "signal", "discord", "slack", "mattermost", "element", "rocketchat", "zulip", "zoom", "skype", "teams", "webex", "jitsi", "mumble", "teamspeak", "hexchat", "pidgin", "miranda", "trillian", "beeper", "ferdium", "rambox", "franz", "unigram", "kotatogram"))
        {
            return ("communication", 0, BuildAutoSummary("communication", publisher, tags));
        }

        // 6. Multimedia & Audio/Video
        if (HasAny(tagTokens, "audio", "video", "music", "media", "media-player", "player", "mp3", "mp4", "flac", "wav", "midi", "daw", "podcast", "radio", "streaming", "stream", "codec", "ffmpeg", "subtitle", "subtitles", "transcode", "converter", "youtube", "spotify", "dj", "synthesizer", "karaoke", "dvd", "bluray", "webcam", "microphone", "recording")
            || ContainsAny(blob, "vlc", "foobar", "aimp", "winamp", "musicbee", "audacity", "audacious", "clementine", "strawberry", "mpv", "potplayer", "mpc-hc", "mpc-be", "kodi", "plex", "jellyfin", "emby", "handbrake", "ffmpeg", "obs ", "obs-studio", "streamlabs", "shotcut", "kdenlive", "openshot", "davinci", "olive", "avidemux", "mkvtoolnix", "makemkv", "yt-dlp", "youtube-dl", "spotify", "tidal", "deezer", "soundcloud", "reaper", "lmms", "ardour", "fl studio", "ableton", "musescore", "guitar pro", "voicemeeter", "equalizer", "ear trumpet", "eartrumpet", "mp3tag", "picard", "tagscanner", "tapinradio", "radiosure", "screamer"))
        {
            return ("multimedia", 0, BuildAutoSummary("multimedia", publisher, tags));
        }

        // 7. Graphics & Design
        if (HasAny(tagTokens, "graphics", "image", "images", "photo", "photography", "drawing", "paint", "vector", "svg", "3d", "cad", "design", "ui", "ux", "screenshot", "screen-capture", "color", "font", "fonts", "icon", "icons", "raw", "exif", "diagram", "flowchart", "animation", "pixel-art", "voxel", "render")
            || ContainsAny(blob, "gimp", "inkscape", "krita", "blender", "paint.net", "irfanview", "xnview", "faststone", "imageglass", "nomacs", "darktable", "rawtherapee", "digikam", "photoshop", "lightroom", "illustrator", "figma", "canva", "penpot", "freecad", "librecad", "openscad", "kicad", "autodesk", "sketchup", "meshlab", "sharex", "greenshot", "flameshot", "snipaste", "lightshot", "picpick", "draw.io", "diagrams.net", "pencil", "aseprite", "libresprite", "magica", "fontforge", "upscayl", "waifu2x", "imagemagick", "excalidraw"))
        {
            return ("graphics", 0, BuildAutoSummary("graphics", publisher, tags));
        }

        // 8. Office & Productivity
        if (HasAny(tagTokens, "office", "pdf", "document", "documents", "word", "spreadsheet", "excel", "presentation", "notes", "note-taking", "markdown", "ebook", "e-book", "epub", "calendar", "todo", "to-do", "task", "tasks", "kanban", "finance", "accounting", "budget", "invoice", "pomodoro", "timer", "productivity", "writing", "writer", "reader", "clipboard", "translator", "translate", "ocr")
            || ContainsAny(blob, "libreoffice", "openoffice", "onlyoffice", "wps office", "freeoffice", "softmaker", "sumatrapdf", "foxit", "adobe acrobat", "okular", "pdf24", "pdfsam", "pdfgear", "stirling", "calibre", "kindle", "kobo", "thorium", "obsidian", "notion", "joplin", "logseq", "evernote", "onenote", "anytype", "appflowy", "siyuan", "trilium", "typora", "marktext", "zettlr", "standard notes", "todoist", "ticktick", "trello", "gnucash", "homebank", "moneymanager", "firefly", "ditto", "copyq", "deepl", "crow translate", "goldendict"))
        {
            return ("office", 0, BuildAutoSummary("office", publisher, tags));
        }

        // 9. Development & Programming
        if (HasAny(tagTokens, "development", "developer", "dev", "programming", "ide", "editor", "code", "compiler", "sdk", "cli", "git", "github", "gitlab", "docker", "kubernetes", "k8s", "devops", "database", "sql", "sqlite", "postgres", "mysql", "mongodb", "redis", "api", "json", "yaml", "xml", "python", "nodejs", "javascript", "typescript", "rust", "golang", "go", "java", "jdk", "dotnet", "csharp", "cpp", "c++", "php", "ruby", "perl", "lua", "shell", "terminal", "console", "debugger", "hex", "regex", "diff", "merge", "build", "package-manager", "cloud", "aws", "azure", "gcp", "terraform", "ansible", "llm", "ai", "mcp")
            || ContainsAny(blob, "visual studio", "vscode", "jetbrains", "intellij", "pycharm", "webstorm", "rider", "clion", "goland", "android studio", "eclipse", "netbeans", "sublime", "notepad++", "neovim", "vim", "emacs", "helix", "zed", "cursor", "windsurf", "atom", "brackets", "kate", "geany", "git ", "github", "gitkraken", "sourcetree", "fork", "tortoisegit", "lazygit", "docker", "podman", "kubectl", "helm", "minikube", "vagrant", "cmake", "ninja", "mingw", "msys", "llvm", "clang", "gcc", "python", "anaconda", "miniconda", "node.js", "nodejs", "deno", "bun", "nvm", "rustup", "cargo", "openjdk", "temurin", "corretto", "graalvm", "gradle", "maven", "dotnet", ".net ", "powershell", "wezterm", "alacritty", "kitty", "hyper", "tabby", "cmder", "conemu", "dbeaver", "heidisql", "pgadmin", "mongodb", "sqlitebrowser", "tableplus", "winmerge", "beyond compare", "kdiff", "hxd", "ghidra", "x64dbg", "ollama", "lm studio", "hugging", "claude", "codex", "gemini cli")
            || idLower.StartsWith("microsoft.dotnet.")
            || idLower.StartsWith("jetbrains.")
            || idLower.StartsWith("python.")
            || idLower.StartsWith("eclipseadoptium.")
            || idLower.StartsWith("oracle.jdk"))
        {
            return ("development", 0, BuildAutoSummary("development", publisher, tags));
        }

        // 10. System Utilities & Maintenance
        if (HasAny(tagTokens, "utility", "utilities", "system", "windows", "tool", "tools", "archive", "archiver", "compression", "zip", "backup", "sync", "disk", "partition", "usb", "iso", "boot", "driver", "drivers", "hardware", "monitor", "monitoring", "benchmark", "cpu", "gpu", "fan", "temperature", "battery", "cleaner", "uninstaller", "registry", "file-manager", "explorer", "search", "launcher", "automation", "hotkey", "macro", "virtualization", "vm", "wsl", "tray", "taskbar", "wallpaper", "theme", "customization", "tweak", "mouse", "keyboard", "display", "monitor-control", "brightness", "clock", "power", "shutdown", "process", "diagnostics", "recovery", "clone", "mount")
            || ContainsAny(blob, "7-zip", "7zip", "winrar", "peazip", "nanazip", "bandizip", "everything", "wiztree", "windirstat", "treesize", "spacesniffer", "rufus", "ventoy", "balenaetcher", "etcher", "crystaldisk", "cpu-z", "gpu-z", "hwinfo", "hwmonitor", "openhardwaremonitor", "librehardwaremonitor", "fancontrol", "msi afterburner", "aida64", "speccy", "powertoys", "autohotkey", "sysinternals", "process lasso", "revo uninstaller", "bcuninstaller", "bulk crap", "geek uninstaller", "hibitu", "ccleaner", "glary", "winaero", "startallback", "explorerpatcher", "translucenttb", "windhawk", "rainmeter", "lively wallpaper", "total commander", "double commander", "freecommander", "files ", "onecommander", "directory opus", "teracopy", "fastcopy", "freefilesync", "syncthing", "rclone", "restic", "kopia", "duplicati", "macrium", "veeam", "virtualbox", "vmware", "qemu", "sandboxie", "twinkle tray", "monitorian", "f.lux", "flux", "displayfusion", "ultramon", "mousewithoutborders", "barrier", "input leap", "synergy", "deskflow", "logitech", "razer", "corsair", "steelseries", "nvidia", "amd ", "intel ", "realtek", "samsung magician", "crucial", "kingston", "sandisk", "lenovo", "dell ", "hp ", "asus ", "msi "))
        {
            return ("system", 0, BuildAutoSummary("system", publisher, tags));
        }

        return ("other", 0, BuildAutoSummary("other", publisher, tags));
    }

    private static string BuildAutoSummary(string categoryId, string publisher, string tags)
    {
        var pubPart = string.IsNullOrWhiteSpace(publisher) ? "zvaničnog izdavača" : publisher;
        var catText = categoryId switch
        {
            "internet" => "Internet i mrežni program",
            "multimedia" => "Multimedijalni program",
            "communication" => "Program za komunikaciju",
            "office" => "Kancelarijski i produktivni program",
            "development" => "Razvojni i programerski alat",
            "system" => "Sistemski alat za Windows",
            "security" => "Alat za bezbednost i privatnost",
            "graphics" => "Program za grafiku i dizajn",
            "accessibility" => "Program za pristupačnost ili obrazovanje",
            "games" => "Program za igre i zabavu",
            _ => "Windows aplikacija"
        };

        if (!string.IsNullOrWhiteSpace(tags))
        {
            var topTags = string.Join(", ", tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(4));
            if (!string.IsNullOrWhiteSpace(topTags))
                return $"{catText} ({pubPart}). Oznake: {topTags}.";
        }

        return $"{catText} izdavača {pubPart} iz zvaničnog WinGet kataloga.";
    }

    private static HashSet<string> SplitTokens(string input)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(input)) return set;
        foreach (var part in input.Split(new[] { ',', ';', ' ', '|', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            set.Add(part);
        return set;
    }

    private static bool HasAny(HashSet<string> tokens, params string[] candidates)
    {
        foreach (var c in candidates)
            if (tokens.Contains(c))
                return true;
        return false;
    }

    private static bool ContainsAny(string text, params string[] needles)
    {
        foreach (var n in needles)
            if (text.Contains(n, StringComparison.Ordinal))
                return true;
        return false;
    }

    public static string DeriveCleanPublisher(string id, string normalizedPublisher)
    {
        if (!string.IsNullOrWhiteSpace(normalizedPublisher))
        {
            // Keep clean casing if already mixed, otherwise format neatly
            var dotIdx = id.IndexOf('.');
            if (dotIdx > 0)
            {
                var idPub = id.Substring(0, dotIdx);
                if (string.Equals(idPub.Replace("-", "").Replace("_", ""), normalizedPublisher.Replace(" ", "").Replace("-", "").Replace("_", ""), StringComparison.OrdinalIgnoreCase))
                    return SplitCamelCase(idPub);
            }

            return ToDisplayCase(normalizedPublisher);
        }

        var idx = id.IndexOf('.');
        return idx > 0 ? SplitCamelCase(id.Substring(0, idx)) : "Nepoznato";
    }

    private static string SplitCamelCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        if (value.All(char.IsUpper) || value.Length <= 4) return value;
        var chars = new List<char>(value.Length + 6);
        for (int i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(value[i - 1]))
                chars.Add(' ');
            chars.Add(c);
        }
        return new string(chars.ToArray()).Replace('-', ' ').Replace('_', ' ').Trim();
    }

    private static string ToDisplayCase(string value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            if (p.Length > 0 && char.IsLower(p[0]))
                parts[i] = char.ToUpperInvariant(p[0]) + p.Substring(1);
        }
        return string.Join(' ', parts);
    }
}
