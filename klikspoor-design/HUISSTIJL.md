# Huisstijl Klikspoor

Een stappenplan is een spoorlijn: elke klik is een halte en samen vormen ze de route. Die lijn komt terug in het logo, de opnamebalk, de editor en de exports.

## Bestanden

| Bestand | Gebruik |
|---|---|
| `schermen/*.png` | Zo moet het eruitzien. Bekijk ze voordat je een scherm bouwt. |
| `html/*.html` | Dezelfde schermen met exacte maten, kleuren en icoonpaden. Alleen als referentie, niet als code voor de app. |
| `Klikspoor.xaml` | Kleuren, lettertype, knoppen, veld en beeldmerk voor WPF. |
| `Fonts/` | Atkinson Hyperlegible Next, vier gewichten, met licentie. |
| `logo/` | Beeldmerk voor licht en donker, app-icoon als SVG en ICO. |

Wijkt een PNG af van deze tekst, dan geldt deze tekst.

## Kleur

| Naam | Waarde | Gebruik |
|---|---|---|
| Nacht | `#2A1338` | Tekst, titelbalk, opnamebalk, afgelegde lijn |
| Nacht vlak | `#473054` | Knoppen op Nacht |
| Klik | `#D3145A` | Klikmarkering, actieve stap, hoofdknop |
| Klik op donker | `#FF5A92` | Lijnen en ringen op Nacht |
| Klik tint | `#FBE6EE` | Achtergrond van de actieve stap |
| Zoom | `#00757A` | Zoomkader, actief zoomgereedschap, toetsenbordfocus |
| Zoom tint | `#DDF0F0` | Tips |
| Fout | `#9A3412` | Foutmeldingen en verwijderen |
| Fout tint | `#FCE9DF` | Achtergrond van foutmeldingen |
| Nevel | `#F6F3F8` | Werkvlak |
| Nevel diep | `#EAE3EF` | Achtergrond achter miniaturen |
| Lijn | `#DFD7E5` | Randen en lijn naar volgende stappen |
| Halte leeg | `#A497AE` | Rand van volgende haltes |
| Veldrand | `#8F8199` | Rand van invoervelden |
| Schemer | `#65586F` | Bijschriften |

- Klik betekent altijd: hier gebeurt het. Gebruik de kleur niet als versiering.
- Gebruik per scherm hooguit één gevulde hoofdknop.
- Zet `#D3145A` niet als tekst of dunne lijn op Nacht. Gebruik daar `#FF5A92`.
- Geef betekenis nooit alleen met kleur aan. Een fout heeft ook een icoon of tekst.

## Letter

Atkinson Hyperlegible Next, met Segoe UI als terugval. De licentie (SIL Open Font License) staat meeleveren met de app toe. Lever `OFL.txt` mee.

| Stijl | Grootte | Gewicht |
|---|---|---|
| Held op startscherm | 44 | Bold |
| Kop | 24 | Bold |
| Schermtitel en paneeltitel | 20 | Bold |
| Kaarttitel | 18 | Bold |
| Tekst en velden | 15 | Regular |
| Knoppen en labels | 15 | SemiBold |
| Bijschrift | 14 | Regular |

Kleiner dan 14 komt in de app niet voor. Zet geen label of streepje boven of voor een kop. Gebruik geen teksten in hoofdletters.

## Vorm

- Raster van 4 px. Knoppen, velden en klikvlakken zijn minimaal 44 px hoog.
- Radius 8 voor knoppen en velden, 12 voor panelen, kaarten en de opnamebalk. Screenshots hebben rechte hoeken.
- Geen schaduwen en geen verlopen. Diepte komt van vlakken en randen van 1 px.
- Iconen zijn lijnen van 2 px met ronde uiteinden op een raster van 18 of 20 px. De paden staan in de HTML-bestanden.

## De lijn

- Gebruik de lijn alleen voor echte stappen in volgorde.
- In de editor: lijn 6 px, halte 32 px met rand van 4 px. Afgelegd is Nacht, de actieve halte is gevuld met Klik en volgende haltes hebben de rand Halte leeg.
- In exports: lijn 6 px, halte 34 px met rand van 5 px, altijd Nacht. De lijn loopt door naar de volgende pagina en stopt bij de laatste halte.
- Schuine delen lopen onder 45 graden met ronde bochten.
- Een aftakking loopt vloeiend uit de hoofdlijn en ligt eronder. Een los eind mag nooit over een andere lijn heen steken.

## Markeringen

- **Kader** is de standaard als UI Automation het element en zijn positie kent. Lijn 5 px, 8 px ruimte rondom, radius 8. De tekst van de knop blijft zo leesbaar.
- **Ring** is de terugval op de klikplek. Doorsnede 56 px, lijn 6 px.
- **Nummer** is een gevulde cirkel van 40 px met wit cijfer.
- Kader, ring, nummer en pijl krijgen rondom een witte rand van 3 px, zodat ze op elke achtergrond opvallen.
- **Zoomkader** heeft lijn 3 px en vier grepen van 12 px. Het is alleen in de editor te zien.
- Maten gelden bij 100% schaling. Schaal ze mee met de DPI van de opname en met de zoom in de export.

## Schermen

### Startscherm (`3-startscherm.png`)
- Donkere kop van 308 px, inclusief titelbalk van 36 px. Daaronder een raster van kaarten van minimaal 280 px breed.
- De miniatuur is de screenshot van de eerste stap met een klikmarkering.
- Zonder handleidingen: toon in plaats van de kaarten een lijn met één lege halte, de tekst "Je eerste handleiding komt hier te staan" en geen extra knop.
- In een venster lager dan 700 px wordt de kop 200 px hoog.

### Editor (`4-editor.png`)
- Stappen links 296 px, eigenschappen rechts 320 px, beeld vult de rest. Bovenbalk 68 px.
- Smaller dan 1200 px: eigenschappen worden een paneel dat je opent met een knop. Smaller dan 1000 px: gereedschappen tonen alleen iconen met tooltip.
- Kleinste venster: 900 x 640.
- De stappenlijst scrolt. De knop Stap toevoegen staat onder de laatste stap.

### Opnamebalk (`5-opnamebalk.png`)
- 576 x 72 px, standaard midden onder op het scherm met 28 px afstand. Versleepbaar en onthoudt zijn plek.
- Toont de laatste drie haltes. Compact is 176 x 56 px.
- De balk en de klikring staan nooit op een screenshot. De klikring laat muisklikken door.

### Exportpagina (`6-exportpagina-a4.png`)
- A4 met marges van ongeveer 16 mm. Tekst minimaal 11 pt en stapkoppen 16 pt.
- Afbeeldingen vullen de tekstbreedte en hebben een rand van 1 px in `#C9BED1`.
- Onderaan staan "Gemaakt met Klikspoor" en het paginanummer. De vermelding is uit te zetten.

## Beweging

- Klik: ring van 24 naar 56 px in 180 ms, daarna vervagen in 220 ms.
- Nieuwe halte: schuift in 180 ms aan op de lijn.
- Wisselen van stap of paneel: 120 ms vervagen.
- Staan animaties uit in Windows (`SystemParameters.ClientAreaAnimation`), dan verschijnt alles direct.

## Logo

- De aftakking in het beeldmerk staat haaks op de schuine lijn met een kleine open ruimte ertussen. De kleuren raken elkaar niet.
- Beeldmerk links, woordmerk "klikspoor" in kleine letters, Bold, met een letterafstand van ongeveer -2,7%.
- Vrije ruimte rondom: de dikte van twee lijnen van het beeldmerk.
- Beeldmerk minimaal 16 px. Gebruik het complete logo vanaf 120 px breed.
- In lopende tekst schrijf je Klikspoor met een hoofdletter.

## Toon

Jij en jouw. Kort en concreet. Een knop zegt wat er gebeurt: "Opname starten", niet "Start". Een foutmelding zegt wat er mis is en wat je kunt doen. Geen emoji en geen uitroeptekens.
