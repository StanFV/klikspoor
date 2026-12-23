# Klikspoor

Volg `PLAN-Klikspoor.md` (alleen lokaal) fase voor fase. Stop na elke fase, geef een korte testlijst en wacht op akkoord.

## Commando's

```
dotnet build Klikspoor.sln
dotnet test Klikspoor.sln
dotnet run --project src/Klikspoor.App
```

## Afspraken

- Dit wordt een openbare repository. Neem niets over uit andere edities: geen logo's, lettertypen of namen van klanten.
- `klikspoor-design/HUISSTIJL.md` is leidend voor alles wat zichtbaar is. Vergelijk elk scherm met de PNG in `klikspoor-design/schermen/`.
- Kleurcodes staan alleen in `src/Klikspoor.App/Theme/Klikspoor.xaml`.
- Interface en documentatie in het Nederlands, code en namen in het Engels. De sleutels in het thema zijn Nederlands, net als in het ontwerp.
- Geen gedachtestreepjes in teksten en geen komma voor "en" in een opsomming.
- Geen netwerkverkeer, geen toetsaanslagen vastleggen en geen elementnamen, venstertitels of beelden in logs.
- Meld de licentie van een nieuw pakket voordat je het toevoegt. PDFsharp blijft op 6.2.4 (daarna AGPL) en WiX op 5.0.2 (daarna betaald).
- Commit per afgerond onderdeel, zonder Claude als auteur of co-auteur. Push alleen op verzoek.
- Een eigen exportsjabloon heeft een naam, logo, accentkleur, tekstkleur en lettertype (`ExportTemplate`). De zachtere kleuren volgen uit de tekstkleur in `ExportStyle.Apply`. Klikspoor zelf is geen opgeslagen sjabloon.
- Alleen Atkinson Hyperlegible Next reist mee in HTML. Een ander lettertype gaat daar op naam, want de licentie verbiedt meesturen vaak.
- De maten van het voorblad staan in `Cover` en gelden voor PDF en Word.
- Verander de `UpgradeCode` in `installer/Package.wxs` nooit. De installatiemap heet `Klikspoor.Open`, zodat andere edities ernaast kunnen staan.
- Werkt een uitgave de bediening bij, neem dan ook `docs/Handleiding Klikspoor.pdf` opnieuw op.
