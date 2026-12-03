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
2. Nach dem Merge auf GitHub **Draft a new release** auswaehlen, die Version
   einmal als neuen Tag eintragen (zum Beispiel `v1.2.3` oder `v0.1.0-alpha`)
   und `main` als Ziel waehlen.
3. Das Erstellen des Tags startet den Release-Workflow automatisch. Er baut
   und testet erneut und haengt Installer und Updatepakete an den Draft.
4. Nach erfolgreichem Workflow den Draft pruefen und veroeffentlichen. Erst
   dann ist die Version fuer Nutzer und den Updatecheck verfuegbar.

Die Version wird nicht nochmals im Workflow eingetragen. Der manuelle
Workflow-Start ist nur zur Wiederherstellung eines bereits angelegten Releases
gedacht; der normale Weg startet automatisch durch den neuen Tag.

Fuer einen lokalen Paketierungstest zuerst `dotnet tool restore` und danach
`.\scripts\PackageRelease.ps1 -Version 1.2.3` ausfuehren. Die Pakete liegen
unter `artifacts\velopack\1.2.3`. Dieser Befehl veroeffentlicht nichts.

## Keine Codesignierung

Installer und Anwendung bleiben vorerst unsigniert. Windows kann warnen;
Smart App Control oder Unternehmensrichtlinien koennen die Ausfuehrung
vollstaendig blockieren. Vor einer breiten Verteilung sollte Codesignierung
eingeplant werden. Velopack beseitigt diese Einschraenkung nicht und aendert
keine Windows-Sicherheitsrichtlinien.
