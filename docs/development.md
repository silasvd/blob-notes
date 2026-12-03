---
layout: page
title: Entwicklung
---

## Aufbau

- `BlobNotes.slnx`: gemeinsame Solution fuer App und Pruefprogramm.
- `src\BlobNotes.Desktop`: WPF-App, Namespace `BlobNotes.Desktop`,
  Assembly und EXE `BlobNotes`.
- `Editor`, `Markdown`, `Notes`: bestehende fachliche Bereiche innerhalb
  der Anwendung. Keine zusaetzlichen Bibliotheksprojekte erforderlich.
- `tests\BlobNotes.Checks`: vorhandene Integrationstests mit echten
  WPF-Steuerelementen. Kein neues Testframework; eigener STA-Einstieg und
  WPF-Dispatcher. Das Projekt referenziert die App, nicht umgekehrt.
- `samples\Notes`: fiktive, versionierte Beispieldaten, keine Anwendungsressourcen.
- `samples\local`: optionaler, ignorierter Ordner fuer private Beispieldaten.
- `scripts`: gemeinsame Einstiege fuer lokale Entwicklung und CI.
- `docs`: Benutzerdokumentation, Entwicklerhinweise und Installation.

## Build und Start

Windows und .NET 10 SDK sind erforderlich.

```powershell
.\scripts\Build.ps1
dotnet run --project .\src\BlobNotes.Desktop
```

Die Skripte bestimmen den Repository-Pfad relativ zu ihrem eigenen Speicherort.
Sie funktionieren auch bei einem anderen aktuellen Arbeitsverzeichnis.

Die Umbenennung aendert keine Dateiformate: `.notes.json`, YAML-Felder,
Markdown und relative Bildpfade bleiben kompatibel. Auch `Dokumente\Notes`
bleibt als Standard fuer einen Start ausserhalb des Checkouts bestehen.
Demo-Daten werden im Checkout unter `samples\Notes` gefunden.

## Tests

```powershell
.\scripts\Test.ps1
.\scripts\Test.ps1 -Configuration Debug -NotesFolder "C:\Notizen"
```

Das Skript baut das Pruefprojekt, fuehrt alle Selbsttests und danach den
rein lesenden Roundtrip-Check aus. Standard ist `samples\Notes`.
Nicht erfolgreiche Builds oder Pruefungen liefern einen Fehler-Exitcode.
Berichte liegen unter `artifacts\test-results`.

Die bisherigen Diagnoseoptionen sind jetzt am Pruefprogramm verfuegbar,
nicht mehr an der Desktop-App:

```powershell
dotnet run --project .\tests\BlobNotes.Checks -- --selftest ".\artifacts\test-results\selftest.txt"
dotnet run --project .\tests\BlobNotes.Checks -- --roundtrip ".\samples\Notes" ".\artifacts\test-results\roundtrip.txt"
```

Selbsttests erzeugen fuer jeden Lauf einen eigenen temporaeren Ordner und
raeumen ihn anschliessend auf. Sie pruefen unter anderem Roundtrips, Undo/Redo,
Bilder, Falten und das Verbreitern/Verkleinern der Seitenleiste.
Der Roundtrip-Check darf auf echte Notizen zeigen: Er schreibt nur seinen Bericht.
WPF-Pruefungen benoetigen eine interaktive Windows-Sitzung; einzelne Tests
aktivieren ein Offscreen-Fenster und verwenden Editorbefehle.

## Build-Ausgaben

- `bin` und `obj` neben den Projekten: lokale Compiler-Ausgaben.
- `artifacts\test-results`: Pruefberichte.
- `artifacts\publish\win-x64`: self-contained Anwendung.
- Spaetere Installer und Updatepakete gehoeren ebenfalls nach `artifacts`,
  nicht in den Quellcodebestand.

Diese Ausgaben werden nicht versioniert.

## Releases

Die Release-Pipeline erzeugt bei Pushes auf `main` eine stabile Version aus
`BlobNotesVersionMajorMinor` und der GitHub-Buildnummer. Sie baut und testet
die App, paketiert den Installer und erstellt einen Draft-Release. Details
stehen unter [Installation](installation.html).

## GitHub Pages

Die Website wird aus diesem `docs`-Ordner mit Jekyll gebaut. Pull Requests
pruefen den Build; Pushes auf `main` deployen die Website unter
https://silasvd.github.io/blob-notes/. Der Workflow liegt unter
`.github/workflows/pages.yml`.
