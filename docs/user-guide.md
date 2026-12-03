---
layout: page
title: Bedienung und Markdown
---

BlobNotes verwendet **WPF `RichTextBox` + `FlowDocument` + Markdig** (keine Web-Komponenten und keine gekauften Komponenten). Unveränderte Markdown-Dateien werden **byte-genau** erhalten.

## Start

Aus dem Repository-Hauptverzeichnis mit dem .NET 10 SDK:

```powershell
dotnet run --project .\src\BlobNotes.Desktop -c Release
dotnet run --project .\src\BlobNotes.Desktop -c Release -- "C:\pfad\Notizen"
dotnet run --project .\src\BlobNotes.Desktop -c Release -- "C:\pfad\notiz.md"
dotnet run --project .\src\BlobNotes.Desktop -c Release -- --demo 3
```

Ohne Pfad öffnet die App im Checkout
[die Demo-Notizen](https://github.com/silasvd/blob-notes/tree/main/samples/Notes);
außerhalb des Checkouts bleibt der bisherige Standardordner `Dokumente\Notes`
erhalten. `--demo 3` zeigt alle Ansichten nacheinander (alle drei Sekunden).

Das Erscheinungsbild folgt Windows (hell/dunkel, Akzentfarbe, Mica). Das Farbschema des Dokuments wird beim Start gewählt; ein Wechsel wirkt erst nach einem Neustart.

## Aufbau der Oberfläche

- **Seitenleiste „Vorgänge“:** alle `*.md` im Ordner (rekursiv, ohne `.git`, `assets`, `.notes`), gruppiert nach *Fällig*, *In Arbeit*, *Offen*, *Wartet*, *Notizen* (ohne Status) und *Erledigt*. Unter dem Titel stehen Wiedervorlage, Tickets und Aufgabenfortschritt.
- **Kopfzeile über dem Dokument:** Chips für Status, Wiedervorlage und Tickets. Ein Klick öffnet die passende Palette, ein Klick auf ein Ticket öffnet es im Browser.
- **Paletten** (wie VS Code/Linear): unscharfe Suche, `↑`/`↓`, `Enter`, `Esc`.

## Vorgänge: Front Matter und Tickets

Alle Metadaten stehen als normales YAML-Front-Matter in der Datei; geändert wird immer nur die betroffene Zeile:

```markdown
---
status: waiting          # open | active | waiting | done (fehlt = Notiz)
follow_up: 2026-11-02    # Wiedervorlage; ab diesem Tag unter „Fällig“
devops: 18432, 18433     # Azure-DevOps-Workitems
zendesk: 7318            # Zendesk-Tickets
created: 2026-10-27
---
# Login nach Tokenwechsel
```

Die Ticket-Links kommen aus `.notes.json` im Notizordner:

```json
{
  "devopsUrl": "https://dev.azure.com/contoso/Produkt/_workitems/edit/{id}",
  "zendeskUrl": "https://contoso.zendesk.com/agent/tickets/{id}"
}
```

Erkannte Eingaben in der Ticket-Palette und der Suche: `18432`, `#18432`, `AB#18432`, `z 7318`, `zd 7318` sowie vollständige DevOps- und Zendesk-URLs. Steht beim Öffnen der Ticket-Palette eine Ticket-URL in der Zwischenablage, wird sie automatisch übernommen.

Ein self-contained Release-Build lässt sich so erzeugen:

```powershell
.\scripts\Publish.ps1
```

**Windows-Sicherheit:** Die App ist unsigniert. Windows kann beim Start warnen
oder die Ausführung abhängig von Smart App Control bzw. Unternehmensrichtlinien
blockieren. Hinweise dazu stehen unter [Installation](installation.html).

## Tastenkürzel

| Kürzel | Funktion |
|---|---|
| `Strg+P` | Vorgang suchen/springen (auch per Ticketnummer oder Ticket-URL), sonst neu anlegen |
| `Strg+K` | Alle Befehle |
| `Strg+N` | Neuer Vorgang (Titel eingeben → Datei `yyyy-MM-dd-titel.md`) |
| `Strg+Umschalt+S` | Status setzen |
| `Strg+D` | Wiedervorlage: `heute`, `morgen`, `fr`, `montag`, `+3`, `2w`, `15.11.`, `2026-11-15` |
| `Strg+T` | Ticket verknüpfen, öffnen oder entfernen |
| `Strg+Umschalt+E` | Seitenleiste ein/aus |
| `Strg+Enter` | Aufgabe an/aus bzw. abhaken |
| `Strg+.` | Abschnitt unter der Überschrift ein-/ausklappen |
| `Strg+1` … `Strg+6`, `Strg+0` | Überschrift setzen / normaler Text |
| `Strg+B`, `Strg+I` | Fett, kursiv |
| `# ` … `###### ` + Leertaste | Überschrift |
| `- `, `* `, `1. ` | Liste |
| `[] ` oder `- [ ] ` | Aufgabe |
| ` ``` ` + Enter | Codeblock |
| `Enter` in einer leeren Aufgabe bzw. einem leeren Listenpunkt | Liste beenden |
| `Strg+V` | Screenshot als `assets/*.png` speichern und einfügen |
| `Strg+Klick` | Link öffnen |
| `Strg+Z` / `Strg+Y` | Rückgängig / Wiederholen (auch für Falten und Bilder) |
| `F12` | Markdown-Quelle daneben anzeigen |
| `Strg+S` / `Strg+O` | Speichern / Datei öffnen |

Gespeichert wird automatisch 700 ms nach der letzten Änderung und beim Verlassen des Fensters, atomar über `.tmp` und anschließendes Umbenennen. Wird die Datei extern geändert, erscheint eine Konfliktleiste. Beim Zurückwechseln ins Fenster wird der Ordner neu eingelesen.

## Automatische Prüfungen

```powershell
.\scripts\Test.ps1
# Zusätzlicher Roundtrip-Check für einen eigenen Ordner (nur lesend):
.\scripts\Test.ps1 -NotesFolder "C:\Pfad\zu\Notizen"
```

Die Prüfungen laufen im separaten Projekt
[BlobNotes.Checks](https://github.com/silasvd/blob-notes/tree/main/tests/BlobNotes.Checks),
nicht in der ausgelieferten App.
Berichte und genaue Aufrufe sind unter [Entwicklung](development.html) dokumentiert.

Der Roundtrip-Check ist der wichtigste Test mit echten Daten: Er zeigt sofort, welche Markdown-Konstrukte aus dem eigenen Bestand noch nicht verlustfrei erhalten bleiben.

## Manueller Test (Checkliste)

- [ ] Aufgabe mit `Strg+Enter` abhaken und mit `Strg+Z` zurücknehmen; mit F12 prüfen, dass sich nur eine Zeile ändert
- [ ] `Strg+.` auf „Aufgaben“, dann tippen, rückgängig machen, wiederholen
- [ ] Screenshot (`Win+Shift+S`) mit `Strg+V` einfügen; `assets\` prüfen
- [ ] Tabelle, Codeblock und HTML bleiben nach Bearbeitungen an anderer Stelle unverändert
- [ ] Datei parallel in einem anderen Editor ändern und zurückwechseln → Konfliktleiste

## Architektur in Kürze

- **Chunk-Erhalt:** Jeder Block kennt seinen Original-Quelltext (Attached Properties). Unveränderte Blöcke werden verbatim geschrieben, nur bearbeitete Blöcke werden neu erzeugt. Front Matter, Zeilenenden und BOM bleiben erhalten.
- **Nicht editierbare Konstrukte** (HTML, Referenzdefinitionen, unbekannte Syntax) bleiben als Raw-Blöcke unverändert erhalten.
- **WPF-Fallstricke und Lösungen:**
  1. Undo/Redo ersetzt eingebettete UIElements durch leere `Grid`s. Daten liegen deshalb auf dem Container, `Embedded.Repair` baut die Darstellung nach Undo/Redo wieder auf.
  2. `SetValue` auf Elementen im Dokument landet nicht im Undo. `Restyle` ersetzt den Absatz deshalb strukturell, und Eigenschaften werden immer vor dem Einfügen gesetzt.
  3. Formatierungen ohne Markdown-Entsprechung (unterstreichen, ausrichten, einrücken) sind gesperrt.

## Messwerte (Release, dieser Rechner)

| Messung | Wert |
|---|---|
| Start bis Fenster mit Seitenleiste (JIT, Warmstart) | ca. 650 ms |
| Ordner mit 12 Notizen indizieren | ca. 15–20 ms |
| Typische Notiz laden inkl. Layout | ca. 30–60 ms |
| 48 KB / 2.000 Blöcke laden inkl. Layout | ca. 1,4 s |
| Export 48 KB | ca. 17 ms |

## Bekannte Einschränkungen

- Sehr große Dateien: Das Layout der RichTextBox ist der Engpass. Abhilfe wäre, nur den sichtbaren Bereich aufzubauen oder lange Dateien zu falten.
- Kopieren und Einfügen innerhalb der App nur als Klartext; Rich-Paste aus anderen Programmen wird zu Klartext.
- Tabellen: Zellen sind editierbar, Zeilen und Spalten können noch nicht hinzugefügt werden.
- Neue harte Umbrüche (`Shift+Enter`) werden als weiche Umbrüche exportiert.
- Referenzlinks `[text][ref]` werden beim Bearbeiten des Absatzes zu Inline-Links; Definitionen in Zitaten oder Listen werden nicht gesondert behandelt.
- Text-Drag-and-Drop ist nicht speziell behandelt.
- Änderungen über die Kopfzeile (Status, Wiedervorlage, Tickets) werden sofort gespeichert und sind nicht Teil von `Strg+Z`.
- Noch keine Volltextsuche: `Strg+P` durchsucht Titel, Dateinamen und Ticketnummern.
