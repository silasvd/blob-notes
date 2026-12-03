# BlobNotes

Markdown-Notizen, Aufgaben und Vorgaenge an einem Ort. Native Windows-App mit
WPF und .NET 10; Notizen bleiben normale Markdown-Dateien.

## Entwicklung starten

Voraussetzungen: Windows und das .NET 10 SDK.

Alle folgenden Befehle werden im Repository-Hauptverzeichnis ausgefuehrt:

```powershell
.\scripts\Build.ps1
dotnet run --project .\src\BlobNotes.Desktop
```

Im Checkout oeffnet die App standardmaessig die Demo-Daten. Einen eigenen
Notizordner oder eine einzelne Datei kannst du explizit uebergeben:

```powershell
dotnet run --project .\src\BlobNotes.Desktop -- "C:\Notizen"
dotnet run --project .\src\BlobNotes.Desktop -- "C:\Notizen\notiz.md"
```

## Repository

| Bereich | Inhalt |
|---|---|
| [src/BlobNotes.Desktop](src/BlobNotes.Desktop) | WPF-Anwendung, Assembly und Programmdatei `BlobNotes` |
| [tests/BlobNotes.Checks](tests/BlobNotes.Checks) | Ausfuehrbare WPF-Selbsttests und Markdown-Roundtrip-Pruefung |
| [docs](docs) | Bedienung, Entwicklung und Installation |
| [scripts](scripts) | Build-, Test- und Publish-Skripte; kuenftig auch Installation |
| [samples](samples) | Fiktive Demo-Notizen; lokale Daten bleiben unter `samples\local` ignoriert |
| [artifacts](docs/development.md#build-ausgaben) | Lokale Build-, Test- und Publish-Ergebnisse, nicht in Git |

Die Solution heisst [BlobNotes.slnx](BlobNotes.slnx), der VS-Code-Workspace
[BlobNotes.code-workspace](BlobNotes.code-workspace).
Quellcode, Tests und Demo-Daten werden getrennt gehalten; nur das
Anwendungsprojekt wird veroeffentlicht.

## Pruefen und veroeffentlichen

```powershell
.\scripts\Test.ps1
.\scripts\Publish.ps1
```

Publish erstellt eine unsignierte, self-contained Windows-x64-App unter
`artifacts\publish\win-x64`. **Noch kein Installer und keine Auto-Updates.**
Fuer den Start wird kein separat installiertes .NET benoetigt.

- [Bedienung und Markdown-Format](docs/user-guide.md)
- [Entwicklung, Tests und Projektstruktur](docs/development.md)
- [Installation und geplante Updates](docs/installation.md)
- [Umgang mit Demo-Daten](samples/README.md)
