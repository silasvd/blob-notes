# Skripte

PowerShell-Skripte fuer Windows und das .NET 10 SDK. Sie verwenden die
Repository-Pfade unabhaengig vom aktuellen Arbeitsverzeichnis.

| Skript | Zweck |
|---|---|
| `Build.ps1` | Solution bauen; standardmaessig Release |
| `Test.ps1` | Selbsttests und rein lesenden Markdown-Roundtrip ausfuehren |
| `Publish.ps1` | Self-contained Windows-x64-App erzeugen, ohne Tests oder Demo-Daten |

```powershell
.\scripts\Build.ps1 -Configuration Debug
.\scripts\Test.ps1
.\scripts\Publish.ps1
```

Alle drei Skripte brechen bei Fehlern ab. Es werden keine globalen Tools
installiert und keine Windows-Sicherheitsrichtlinien veraendert.

Hier werden spaeter auch die Velopack-Paketierung und gegebenenfalls
Installationsskripte untergebracht. Derzeit gibt es bewusst keinen
Platzhalter-Installer; Details stehen unter [Installation](../docs/installation.md).
