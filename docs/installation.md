---
layout: page
title: Installation und Updates
---

## Installation

Eine versionierte Installation wird ueber GitHub Releases bereitgestellt.
Das Release enthaelt den Velopack-Installer fuer Windows x64. Nach dem
Herunterladen den Installer starten und den Anweisungen folgen. Die
[neueste stabile Version](https://github.com/silasvd/blob-notes/releases/latest)
steht auf GitHub bereit. BlobNotes benoetigt keine separat installierte
.NET-Laufzeit.

Die Anwendung kann auch weiterhin fuer Entwicklung und Tests direkt aus dem
Repository gestartet werden. Ein solcher Start ist nicht mit der installierten
Version verbunden und erhaelt keine automatischen Updates.

## Updates und Nutzerdaten

Installierte stabile Versionen pruefen beim Start auf stabile Updates aus den
oeffentlichen GitHub Releases. Auch bestehende Alpha-Installationen pruefen
stabile Releases und koennen so auf die neue Versionslinie aktualisieren. Wenn
ein Update verfuegbar ist, kann der Nutzer den Download und den anschliessenden
Neustart bestaetigen oder ablehnen. Bei einem Netzwerk- oder Downloadfehler
bleibt die aktuelle Version installiert.

Notizen liegen ausserhalb der Programmdateien. Ohne expliziten Pfad verwendet
die installierte App `Dokumente\Notes`; ein Update oder eine Deinstallation
loescht diesen Ordner nicht. Ein eigener Notizordner oder eine einzelne Datei
laesst sich beim Start als Argument uebergeben. Demo-Daten werden nicht in
Installationspakete aufgenommen.

## Ablauf fuer Releases

1. Aenderungen in einen Pull Request geben; GitHub Actions baut und prueft
   die App.
2. Jeder Push auf `main` startet den Release-Workflow. Er liest `MAJOR.MINOR`
   aus `BlobNotesVersionMajorMinor` in der Projektdatei und ergaenzt die
   eindeutige GitHub-Buildnummer als dritte Komponente, z. B. `0.1.42`.
3. Der Workflow baut und testet die App, prueft die eingebettete App-Version
   gegen die Paketversion und erstellt den passenden Git-Tag sowie einen Draft
   mit Installer und Updatepaketen.
4. Den Draft pruefen und veroeffentlichen. Erst
   dann ist die Version fuer Nutzer und den Updatecheck verfuegbar.

Die gepflegte Versionsbasis steht nur in der Projektdatei. Fuer eine neue
Haupt- oder Nebenversion dort `BlobNotesVersionMajorMinor` anpassen; die
dritte Komponente wird automatisch vergeben. Es muss weder eine Versionsnummer
eingegeben noch ein Git-Tag manuell erstellt werden.

Fuer einen lokalen Paketierungstest zuerst `dotnet tool restore` und danach
`.\scripts\PackageRelease.ps1 -Version 0.1.42` ausfuehren. Die Pakete liegen
unter `artifacts\velopack\0.1.42`. Dieser Befehl veroeffentlicht nichts.

## Keine Codesignierung

Installer und Anwendung bleiben vorerst unsigniert. Windows kann warnen;
Smart App Control oder Unternehmensrichtlinien koennen die Ausfuehrung
vollstaendig blockieren. Vor einer breiten Verteilung sollte Codesignierung
eingeplant werden. Velopack beseitigt diese Einschraenkung nicht und aendert
keine Windows-Sicherheitsrichtlinien.
