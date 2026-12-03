# Skripte

PowerShell-Skripte fuer Windows und das .NET 10 SDK. Sie verwenden die
Repository-Pfade unabhaengig vom aktuellen Arbeitsverzeichnis.

| Skript | Zweck |
|---|---|
| `Build.ps1` | Solution bauen; standardmaessig Release |
| `Test.ps1` | Selbsttests und rein lesenden Markdown-Roundtrip ausfuehren |
| `Publish.ps1` | Self-contained Windows-x64-App erzeugen, ohne Tests oder Demo-Daten |
| `PackageRelease.ps1` | Versionierte Velopack-Pakete fuer einen Release erzeugen |

```powershell
.\scripts\Build.ps1 -Configuration Debug
.\scripts\Test.ps1
.\scripts\Publish.ps1
dotnet tool restore
.\scripts\PackageRelease.ps1 -Version 1.2.3
```

Die Skripte brechen bei Fehlern ab. Es werden keine globalen Tools installiert
und keine Windows-Sicherheitsrichtlinien veraendert.

Das lokale `vpk`-Tool ist in `dotnet-tools.json` festgelegt. Das Paket-Skript
erzeugt Installations- und Updatepakete unter `artifacts\velopack\<Version>`.
GitHub-Releases werden ausschliesslich durch Tags erstellt; Details stehen
unter [Installation](../docs/installation.md).
