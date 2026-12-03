# Installation und Updates

## Aktueller Stand

BlobNotes kann aus dem Repository als unsignierte Windows-x64-App
veroeffentlicht werden:

```powershell
.\scripts\Publish.ps1
```

Ergebnis: `artifacts\publish\win-x64\BlobNotes.exe` mit den zugehoerigen Dateien.
Den **gesamten Ausgabeordner** gemeinsam verteilen, nicht nur die EXE.
Die Veroeffentlichung ist self-contained und braucht keine separate
.NET-Installation auf dem Zielrechner.

Es gibt aktuell noch keinen Setup-Assistenten, keine automatische Installation
und keine Updatepruefung.

Notizen liegen ausserhalb der Programmdateien. Ein eigener Notizordner
laesst sich beim Start als Argument uebergeben. Ohne Argument sucht die App
nach den Demo-Daten im Checkout, sonst verwendet sie weiterhin `Dokumente\Notes`.
Die Demo-Daten werden nicht mit veroeffentlicht.

## Vorbereitete Aufteilung fuer die naechsten Schritte

- `scripts`: Build, Tests und Publish; spaeter Paketierungs- und
  Installationsskripte.
- `docs`: Installationsanleitung und spaeter die Downloadseite.
- `samples`: separate Demo-Daten, nur bei ausdruecklicher Entscheidung
  Teil eines Downloads. `samples\local` ist fuer private Daten ignoriert.
- `artifacts`: generierte Installer, Updatepakete und Updateindex.
- `.github\workflows`: CI fuer Build, Pruefungen und Windows-x64-Publish;
  Release- und Installationsintegration folgt spaeter.

Die CI erzeugt ein herunterladbares, unsigniertes App-Artefakt. Installer und
automatische Veroeffentlichungen werden erst mit der eigentlichen
Release-Integration ergaenzt; funktionslose Installationsskripte sind nicht
erforderlich.

## Geplanter Veroeffentlichungsweg

1. Velopack im fruehen App-Einstieg integrieren und eine dauerhafte Paket-ID
   sowie Versionierungsregeln festlegen.
2. Setup und Updatepakete auf Basis des self-contained Publish erzeugen.
3. Release-Tags durch GitHub Actions bauen und testen lassen.
4. Pakete in GitHub Releases und eine Downloadseite auf GitHub Pages bereitstellen.
5. Updatepruefung beim Start und als manuellen Befehl ergaenzen.
6. Aktualisierung zwischen zwei installierten Versionen testen; bei
   Speicherfehlern oder Konflikten keinen Update-Neustart ausloesen.

## Keine Codesignierung

Installer und Anwendung bleiben vorerst unsigniert. Windows kann warnen;
Smart App Control oder Unternehmensrichtlinien koennen die Ausfuehrung
vollstaendig blockieren. Weder Velopack noch ein Installationsskript beseitigen
diese Einschraenkung. Die Skripte aendern keine Sicherheitsrichtlinien.
