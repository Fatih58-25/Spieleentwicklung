# Spieleentwicklung

## Welches Skript macht was

Die Spiel-Skripte liegen in `Assets/Scripts`, alle Dateien enden auf `.cs`.

### Start und Story

| Thema | Skript |
|---|---|
| Startauswahl und alle Missionen | `Geschichte` |
| Dialoge | `Gespraech` |
| Name, Mann oder Frau | `SpielerWahl`, `FrauFigur` |
| Freund Kai, Sparring, Verbündeten-Kampf | `Freund`, `Sparring`, `Schlacht` |
| „[E]“-Zonen, Fortschritt | `InteraktionsZone`, `StoryZone`, `SpielStand` |

### Spieler

| Thema | Skript |
|---|---|
| Laufen, Springen, Angriff | `PlayerMovement`, `SwordHitbox` |
| Schleichen, Schild, Klettern | `PlayerFaehigkeiten` |
| Leben, Level | `SpielerLeben`, `Werte` |
| Kamera, Tasten, Animationen | `TPSCamera`, `Tasten`, `SpielerAnimationen` |
| Rüstung, Ring, Motorrad | `Ruestung`, `RingTraeger`, `Motorrad` |

### Roboter und Menschen

| Thema | Skript |
|---|---|
| Wie viele Roboter, Nachschub | `WaechterVerwaltung`, `RoboterNachschub` |
| Verhalten, Schießen | `Waechter`, `RoboterWaffe`, `RobotAI` |
| Treffer, Umfallen, Lebensbalken | `EnemyHitReceiver`, `EnemyHealthBar` |
| Drohnen, Patrouillen | `CityDronePatrol`, `MaschinenPatrouille` |
| Bewohner, Spaziergänger, Jubel | `BewohnerVerwaltung`, `Volk` |
| Viel, Mittel, Wenig | `Menge` |

### Welt und Oberfläche

| Thema | Skript |
|---|---|
| Szenen laden | `WeltLader` |
| Menschliche Stadt | `Menschenstadt`, `StadtPlan` |
| Zentrale und Computer | `Anlage` |
| Türen, Stadttore, eigenes Haus | `Tuer`, `StadtTor`, `HausUebergang` |
| Züge, Verkehr | `Bahnlinie`, `FabrikBahn`, `StadtBewegung` |
| ESC-Menü, Karte, Inventar | `SpielMenue`, `Karte`, `Inventar` |

### Bauwerkzeuge

Sie liegen in `Assets/Editor` und erscheinen in Unity im Menü **Spiel**, zum Beispiel `SlumBauen`, `LabyrinthBauen`, `MenschenstadtEinrichten`, `AnlageEinrichten` und `GeschichteEinrichten`.
