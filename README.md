# Steam Account Switcher

[![Build](https://github.com/NobodySan97/SteamAccountSwitcher/actions/workflows/build.yml/badge.svg)](https://github.com/NobodySan97/SteamAccountSwitcher/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/NobodySan97/SteamAccountSwitcher)](https://github.com/NobodySan97/SteamAccountSwitcher/releases)
[![Downloads](https://img.shields.io/github/downloads/NobodySan97/SteamAccountSwitcher/total)](https://github.com/NobodySan97/SteamAccountSwitcher/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A lightweight, portable Windows utility that automatically detects your installed Steam games and saved Steam accounts, lets you assign an account per game, and creates smart Desktop shortcuts that switch accounts automatically before launching.

**Zero dependencies • Zero background processes • English & Italiano**

> [Italiano ↓](#italiano)

---

## English

### Features
- **Automatic detection**: reads Steam libraries (`libraryfolders.vdf`, `appmanifest_*.acf`), saved accounts (`loginusers.vdf`), active account (`ActiveProcess\ActiveUser`), and official game artwork/icons.
- **Per-game account assignment**: choose which Steam account should be signed in for each game (auto-saved to `config.json`).
- **Smart Desktop shortcuts (`.lnk`)**: created with the official game icon, pointing to `SteamAccountSwitcher.exe --launch <AppID>`.
  - Already on the right account → launches immediately with no Steam restart.
  - Different account needed → cleanly closes Steam (`-shutdown`), backs up `loginusers.vdf` to `backup_vdf\`, updates VDF + registry atomically, restarts Steam on the chosen account, and launches the game.
- **Start Steam in tray (`-silent`)**: enabled by default when switching accounts (automatically omitted if the account doesn't have saved credentials).
- **Replace `.url` safely**: optionally moves Steam's original `.url` Desktop shortcut into `backup_url\` instead of deleting it, and refreshes Explorer so no ghost icon stays behind.
- **Elevated Steam fallback**: if Steam was started as Administrator, prompts for a one-shot elevated `--kill-steam` helper to close only Steam, then restarts Steam normally.
- **Safety checks**: validates VDF integrity before writing, warns before closing an actively running Steam game (`RunningAppID`), guards concurrent launches with a mutex, and enforces a single GUI instance.
- **Bilingual UI (EN / IT)**: auto-detects Windows language on first run, with a live `IT` / `EN` toggle button in the top-right header.

### Requirements
- Windows 10 / 11 (.NET Framework 4.x, built into Windows)
- Steam with accounts signed in with **Remember password** enabled

### Quick Start
1. Download `SteamAccountSwitcher.exe` from [Releases](https://github.com/NobodySan97/SteamAccountSwitcher/releases) (or build from source below).
2. Place it in a dedicated folder (e.g. `C:\Tools\SteamAccountSwitcher\`). The app creates `config.json`, `icons\`, `backup_vdf\`, `backup_url\`, and `app.log` beside itself.
3. Run `SteamAccountSwitcher.exe`, assign an account to each game, and click **+ Create shortcut** (or **Create all**).
4. Launch your games directly from the new Desktop shortcuts.

> **Note**: Since the executable is not code-signed, Windows SmartScreen may show a warning on first launch (*More info → Run anyway*). You can also audit the source in `src/` and build it yourself.

### Command Line
- `SteamAccountSwitcher.exe --launch <AppID>` — switches account if needed and launches the game
- `SteamAccountSwitcher.exe --switch <AccountName>` — switches Steam to the specified account
- `SteamAccountSwitcher.exe --kill-steam` — helper used only for on-demand elevated Steam shutdown

### Build from Source
No Visual Studio or SDK required — uses the built-in .NET Framework `csc.exe`:
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

### Privacy & Performance
- **Zero in-game impact**: when launching from a Desktop shortcut, the app exits immediately after starting Steam/the game. No background service, overlay, DLL injection, or memory hooks.
- **Local only**: no network requests or telemetry. Credentials/passwords are never read or stored — switching relies solely on Steam's own `loginusers.vdf` and `HKCU\Software\Valve\Steam` settings.

---

## Italiano

### Funzionalità
- **Rilevamento automatico**: legge tutte le librerie Steam (`libraryfolders.vdf`, `appmanifest_*.acf`), gli account salvati (`loginusers.vdf`), l'account attivo e le copertine/icone ufficiali dei giochi.
- **Account per gioco**: scegli quale account Steam usare per ogni gioco (salvataggio automatico in `config.json`).
- **Collegamenti Desktop intelligenti (`.lnk`)**: usano l'icona ufficiale del gioco e puntano a `SteamAccountSwitcher.exe --launch <AppID>`.
  - Se sei già sull'account giusto → avvia subito il gioco senza riavviare Steam.
  - Se serve un altro account → chiude Steam in modo pulito (`-shutdown`), salva il backup di `loginusers.vdf` in `backup_vdf\`, aggiorna file e registro in modo atomico, riapre Steam sull'account scelto e avvia il gioco.
- **Avvio Steam nel tray (`-silent`)**: attivo di default durante il cambio account (disattivato automaticamente se l'account non ha *Ricorda password* attivo).
- **Spostamento sicuro `.url`**: opzionalmente sposta i vecchi `.url` di Steam in `backup_url\` senza eliminarli definitivamente e aggiorna Esplora Risorse per evitare icone fantasma.
- **Steam avviato come Amministratore**: se necessario, chiede conferma UAC per eseguire un piccolo helper `--kill-steam` che chiude solo Steam e poi lo riavvia normalmente.
- **Protezioni**: validazione rigorosa di `loginusers.vdf` prima della scrittura, avviso se c'è un gioco Steam aperto (`RunningAppID`), `Mutex` contro doppi lanci simultanei e istanza singola della GUI.
- **Lingua IT / EN**: rilevamento automatico della lingua di sistema al primo avvio e pulsante `IT` / `EN` in alto a destra per cambiare lingua all'istante.

### Requisiti
- Windows 10 / 11 (.NET Framework 4.x già incluso in Windows)
- Steam con gli account salvati tramite **Ricorda password**

### Avvio rapido
1. Scarica `SteamAccountSwitcher.exe` da [Releases](https://github.com/NobodySan97/SteamAccountSwitcher/releases) (oppure compila dai sorgenti).
2. Mettilo in una cartella dedicata (es. `C:\Tools\SteamAccountSwitcher\`). L'app crea lì accanto `config.json`, `icons\`, `backup_vdf\`, `backup_url\` e `app.log`.
3. Apri `SteamAccountSwitcher.exe`, assegna un account a ogni gioco e clicca **+ Crea collegamento** (o **Crea tutti**).
4. Avvia i giochi direttamente dai nuovi collegamenti sul Desktop.

> **Nota**: essendo un eseguibile non firmato digitalmente, Windows SmartScreen può mostrare un avviso al primo avvio (*Ulteriori informazioni → Esegui comunque*). Puoi sempre controllare i sorgenti in `src/` e compilarlo in locale.

### Compilazione dai sorgenti
Non serve Visual Studio né SDK esterni — usa il compilatore `csc.exe` integrato in Windows:
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

### Privacy e prestazioni
- **Impatto zero in gioco**: lanciato da uno shortcut, si chiude subito dopo aver avviato Steam/il gioco. Nessun servizio in background, overlay, DLL injection o hook.
- **100% locale**: nessuna connessione di rete o telemetria. Non legge né salva password.

## License
[MIT](LICENSE)
