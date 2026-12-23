# Klikspoor

Probeer het in je browser: https://stanfv.github.io/klikspoor/

Klikspoor is een Windows-programma dat tijdens het klikken screenshots maakt en die omzet in een bewerkbaar stappenplan. Alles blijft op je eigen computer: geen account, geen cloud en geen netwerkverkeer.

Deze versie is in aanbouw. Fase 0 is klaar: de projectopzet en de huisstijl.

## Bouwen

Je hebt Windows 11 en de .NET 10 SDK nodig.

```
dotnet build Klikspoor.sln
dotnet test Klikspoor.sln
dotnet run --project src/Klikspoor.App
```

## Mappen

- `src/`: het programma.
- `klikspoor-design/`: de huisstijl met voorbeeldschermen.
- `docs/`: de webpagina voor GitHub Pages, zonder externe bestanden. Open `docs/index.html` om hem te bekijken.

## Licentie

De code valt onder de [MIT-licentie](LICENSE).

Atkinson Hyperlegible Next valt onder de SIL Open Font License. Zie `src/Klikspoor.App/Fonts/OFL.txt`.
