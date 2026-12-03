# Installation und Updates

## Installation

Eine versionierte Installation wird ueber GitHub Releases bereitgestellt.
Das Release enthaelt den Velopack-Installer fuer Windows x64. Nach dem
Herunterladen den Installer starten und den Anweisungen folgen. BlobNotes
benoetigt keine separat installierte .NET-Laufzeit.

Die Anwendung kann auch weiterhin fuer Entwicklung und Tests direkt aus dem
Repository gestartet werden. Ein solcher Start ist nicht mit der installierten
Version verbunden und erhaelt keine automatischen Updates.

## Updates und Nutzerdaten

Installierte stabile Versionen pruefen beim Start auf stabile Updates aus den
oeffentlichen GitHub Releases. Vorabversionen wie `0.1.0-alpha` erhalten
Vorabversionen; stabile Installationen bekommen diese nicht angeboten. Wenn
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
2. Nach dem Merge `git pull` auf `main` ausfuehren und
   `.\scripts\Release.ps1` starten. Das Skript schlaegt die naechste
   Alpha-Version vor, zeigt sie an und pusht den Tag erst nach Bestaetigung.
3. GitHub Actions startet automatisch, baut und testet erneut und erstellt
   einen Draft mit Installer und Updatepaketen.
4. Nach erfolgreichem Workflow den Draft pruefen und veroeffentlichen. Erst
   dann ist die Version fuer Nutzer und den Updatecheck verfuegbar.

Standardmaessig wird die Alpha-Nummer erhoeht, zum Beispiel von
`v0.1.0-alpha.1` auf `v0.1.0-alpha.2`. Fuer die erste stabile Version
`.\scripts\Release.ps1 -Bump Stable` verwenden. Weitere Optionen sind
`Patch`, `Minor` und `Major`. Die Versionsnummer muss nicht selbst eingetippt
werden. Ein manueller Workflow-Start bleibt nur zur Wiederherstellung eines
bereits angelegten Releases.

Fuer einen lokalen Paketierungstest zuerst `dotnet tool restore` und danach
`.\scripts\PackageRelease.ps1 -Version 1.2.3` ausfuehren. Die Pakete liegen
unter `artifacts\velopack\1.2.3`. Dieser Befehl veroeffentlicht nichts.

## Keine Codesignierung

Installer und Anwendung bleiben vorerst unsigniert. Windows kann warnen;
Smart App Control oder Unternehmensrichtlinien koennen die Ausfuehrung
vollstaendig blockieren. Vor einer breiten Verteilung sollte Codesignierung
eingeplant werden. Velopack beseitigt diese Einschraenkung nicht und aendert
keine Windows-Sicherheitsrichtlinien.
