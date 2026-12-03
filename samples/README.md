# Demo-Daten

`Notes` enthaelt fiktive, versionierte Beispieldaten. Die App oeffnet diesen
Ordner im Entwicklungs-Checkout standardmaessig und speichert Bearbeitungen
direkt dort.

Persoenliche Notizen, Screenshots und andere nicht oeffentliche Dateien gehoeren
nicht in `Notes`. Fuer lokale Daten ist `samples\local` durch `.gitignore`
ausgeschlossen. Dieser Ordner wird nicht mitgeklont und muss bei Bedarf
selbst angelegt werden:

```powershell
New-Item -ItemType Directory -Force .\samples\local
dotnet run --project .\src\BlobNotes.Desktop -- ".\samples\local"
```

Die Demo-Daten sind nicht Teil des Publish-Ausgabeordners. `.gitignore`
schuetzt nur Dateien, die noch nicht versioniert wurden; bereits
veroeffentlichte Inhalte muessen gesondert behandelt werden.
