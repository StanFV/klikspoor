# Klikspoor

Probeer het in je browser: https://stanfv.github.io/klikspoor/

Klikspoor is een Windows-programma dat tijdens het klikken screenshots maakt en die omzet in een bewerkbaar stappenplan. Alles blijft op je eigen computer: geen account, geen cloud en geen netwerkverkeer.

## Installeren

Download het nieuwste bestand bij [Releases](https://github.com/StanFV/klikspoor/releases/latest). Je hebt Windows 11 (x64) nodig, maar geen .NET of adminrechten.

- **Klikspoor.msi:** zet Klikspoor en de handleiding in het startmenu.
- **Klikspoor.exe:** start zonder installatie.

Klikspoor is nog niet digitaal ondertekend. Windows kan daarom waarschuwen dat het de maker niet kent. De eerste stappen staan in de [handleiding](docs/Handleiding%20Klikspoor.pdf).

## Bouwen

Je hebt Windows 11 en de .NET 10 SDK nodig.

```
dotnet build Klikspoor.sln
dotnet test Klikspoor.sln
dotnet run --project src/Klikspoor.App
```

Een uitgave maken, met het resultaat in `publish/`:

```
dotnet publish src/Klikspoor.App -p:PublishProfile=Klikspoor
dotnet build installer/Klikspoor.Installer.wixproj -c Release
```

## Opnemen

Klik op Opname starten. Na drie tellen legt Klikspoor elke klik vast. De opnamebalk en de ring om je klik komen nooit op een screenshot. Versleep de balk of dubbelklik erop voor een kleinere vorm. Klikspoor onthoudt de plek.

| Actie | Sneltoets |
|---|---|
| Opname starten of stoppen | Ctrl + Alt + R |
| Pauzeren of verdergaan | Ctrl + Alt + H |
| Losse screenshot maken | Ctrl + Alt + F |

Je kunt de sneltoetsen aanpassen. Kies vooraf of je het hele scherm of alleen het venster in beeld wilt.

## Bewerken

Na het stoppen opent de editor. Alles wordt automatisch opgeslagen.

- **Stappen:** versleep ze op de lijn of gebruik Alt met pijl omhoog of omlaag. Met Stappen opnemen ga je verder en met Stap toevoegen maak je één losse screenshot.
- **Klikmarkering:** een kader om de knop als Klikspoor die herkent en anders een ring op de klikplek. Je kunt ook een nummer kiezen of de markering uitzetten.
- **Gereedschap:** zoom, pijl, kader, tekst, nummer en blur. Klik op een onderdeel om het te verplaatsen of aan te passen.
- **Ongedaan maken:** Ctrl + Z. Opnieuw uitvoeren: Ctrl + Y.

Bewerken verandert het originele PNG-bestand niet. Alleen "Blur definitief toepassen" overschrijft het.

## Exporteren

- **PDF:** om te delen of te printen. Een stap blijft waar mogelijk op één pagina.
- **Word:** met bewerkbare tekst. De stapnummers passen zich aan als je een stap weghaalt. Zonder Atkinson Hyperlegible Next op de computer gebruikt Word Segoe UI.
- **HTML:** één bestand met de afbeeldingen en het lettertype erin.
- **PNG:** een map met alleen de afbeeldingen.
- **Klembord:** de hele handleiding of alleen de gekozen stap.

Met Nieuw sjabloon maak je een eigen stijl met je logo, kleuren en lettertype. Een voorblad zet je aan of uit. Een eigen lettertype gaat bij Word en HTML alleen op naam mee.

Een blur zit in de pixels van de export en is daar niet weg te halen. Vensternamen gaan niet mee.

## Opslag en privacy

Opnames staan in `%LOCALAPPDATA%\Klikspoor.Open\Guides`, met per opname een map met `guide.json` en de originele PNG-bestanden. De beelden tonen alles wat op het aangeklikte scherm stond. Klikspoor legt geen toetsaanslagen vast en maakt geen netwerkverbinding.

## Beperkingen

- Van programma's die als administrator draaien, ontvangt Klikspoor geen klikken.
- Klikspoor gebruikt een muishook. In een programma zonder digitale handtekening kan beveiligingssoftware daarvoor waarschuwen.

## Mappen

- `src/`: het programma.
- `installer/`: het installatiebestand met WiX 5.0.2.
- `klikspoor-design/`: de huisstijl met voorbeeldschermen.
- `docs/`: de webpagina voor GitHub Pages, zonder externe bestanden. Open `docs/index.html` om hem te bekijken.

## Licentie

De code valt onder de [MIT-licentie](LICENSE). Het programma gebruikt CommunityToolkit.Mvvm, DocumentFormat.OpenXml en PDFsharp 6.2.4 (alle drie MIT) en de tests gebruiken xUnit (Apache 2.0).

Atkinson Hyperlegible Next valt onder de SIL Open Font License. Zie `src/Klikspoor.App/Fonts/OFL.txt`. Alle licentieteksten staan in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
