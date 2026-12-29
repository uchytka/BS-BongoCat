# NoteCutKeypress

Mod pro **Beat Saber 1.40.8**. Při každém úspěšném seku noty pošle jeden tap do **Steam Bongo Cat**.

Nic nevykresluje, nemá menu a do skóre, sabrů ani fyziky not nesahá. Ve hře jen poslouchá, jestli sek byl dobrý. Zbytek běží mimo herní vlákno.

## Co se počítá

| Událost | Tap |
|---|---|
| Dobrý sek normální noty | ano |
| Dobrý sek hlavy chainu | ano, pokud je to v configu zapnuté |
| Miss | ne |
| Špatný sek (bad cut) | ne |
| Bomba | ne |
| Článek chainu (kulička) | ne |
| Replay (BeatLeader a podobně) | obvykle ne — replay často nepoužívá stejný `ScoreController` |

Tap se zařadí **hned při seku**, ne až po dohrání mapy. Bongo Cat ho uvidí o zlomek sekundy později, protože se posílá na pozadí a Bongo klávesy kontroluje zhruba každých 16 ms.

## Proč to nezatěžuje Beat Saber

Cut handler na herním vlákně udělá jen jednu věc: přičte čítač a vrátí se. Žádné čekání, žádný soubor, žádná klávesa, žádný síťový nebo pipe zápis.

Doručení má na starost vlastní vlákno `NoteCutKeypress.Worker`. Herní vlákno jen přičte čítač. Fronta drží až 8000 tapů, takže se seky nezahazují.

## Jak se tap dostane do Bongo Cat

Bongo Cat nečte klávesy hned. Každých asi 16 ms se podívá, jestli je klávesa **pořád dole** (`GetAsyncKeyState == -32768`). Krátký stisk proto často nevidí.

Mod proto na pozadí mačká nepoužívané klávesy **F13–F20**:

- každá se podrží 40 ms a pak pustí
- stejná klávesa se znovu použije až po dalších 16 ms
- osm kláves se střídá, takže hustá mapa nezahltí jednu klávesu a fronta se nezahodí

Nepíšou text a nespouští zkratky Windows. Do herního vlákna se nesahá.

## Požadavky

- Beat Saber **1.40.8**
- [BSIPA](https://github.com/bsmg/BeatSaber-IPA-Reloaded)
- [SiraUtil](https://github.com/Auros/SiraUtil) (kvůli navázání na lokálního hráče přes Zenject)

## Instalace

1. Zkopíruj `NoteCutKeypress.dll` do složky `Plugins` u své instalace, například:
   ```
   %AppData%\encore\library\Beat Saber 1.40.8\Plugins\
   ```
2. Spusť **nejdřív Bongo Cat**, potom Beat Saber.
3. Zahraj mapu v **Solo**. Replay na to nestačí.

`.pdb` do `Plugins` nedávej. Hra ho nepotřebuje.

Když je DLL zamčená, protože hra běží, nejdřív Beat Saber ukonči a soubor zkopíruj znovu.

## Config

Po prvním startu vznikne:

```
UserData/NoteCutKeypress.json
```

```json
{
  "Enabled": true,
  "IncludeBurstSliderHeads": true
}
```

| Pole | Význam |
|---|---|
| `Enabled` | `false` mod úplně ztichne. Hook zůstane, ale nic neposílá. |
| `IncludeBurstSliderHeads` | `true` počítá i hlavu chainu. Články chainu se nepočítají nikdy. |

Starší klíče `LeftHandKey` a `RightHandKey` už se nepoužívají. Obě ruce posílají stejný tap.

## Sestavení

V `NoteCutKeypress.csproj` nastav `BeatSaberDir` na instalaci **1.40.8** (jen kvůli referencím při kompilaci). Výstup se do hry sám nekopíruje.

```bat
dotnet build NoteCutKeypress.csproj -c Release
```

Hotové DLL je v `bin\Release\NoteCutKeypress.dll`.

## Ověření

V IPA logu (`Logs` u instalace) hledej:

```text
NoteCutKeypress feeder started
progress: bumped=100 delivered=100 pending=0 dropped=0
stopped: bumped=... delivered=... pending=... dropped=...
```

`bumped` je počet dobrých seků. `delivered` je počet odeslaných tapů. `dropped` má být 0. `stopped` se píše až při zavření hry.

Když kočka netlapká:

- Bongo Cat musí běžet **před** mapou, ideálně před Beat Saberem.
- Hraj živou mapu, ne replay.
- Když Beat Saber běží jako administrátor a Bongo Cat ne, klávesy neuvidí. Zapni v Bongo Cat **Admin mode**.
- Po výměně DLL je potřeba restart hry. BSIPA nenačte novou verzi za běhu.

## Struktura

```text
Plugin.cs                  vstup BSIPA, start/stop vlákna
PluginConfig.cs            UserData/NoteCutKeypress.json
NoteCutKeyListener.cs      dobrý sek → Bump()
BongoTapService.cs         fronta a tapání F13–F20 na pozadí
Installers/GameplayInstaller.cs
manifest.json
```
