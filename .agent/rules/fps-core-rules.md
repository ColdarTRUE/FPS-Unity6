---
trigger: always_on
description: Twarde zasady projektu Low-Poly FPS (Unity 6 URP + Blender MCP).
---

# FPS-Unity6 — Twarde zasady projektu

## 1. Modele 3D, Low-Poly, VFX i URP
- **Styl Low-Poly i zakaz prymitywów:** nigdy nie lep modeli, broni, rekwizytów ani ognia ze zwykłych prymitywów Unity (`Cube`/`Sphere`/`Capsule`/`Cylinder`). Modele twórz w Blenderze (`read_factory_settings(use_empty=True)`, `Flat Shading`, przód `+Z`, pivot `Y=0` lub chwyt broni, `Apply Transform`, eksport `.fbx` -> `Assets/Models/`). Szczegóły krok po kroku: skill `low-poly-asset-pipeline`.
- **Ogień i VFX:** wyłącznie `ParticleSystem` + migoczący `Point Light` (nigdy statyczna bryła). Obiekty tymczasowe (ślady trafień, cząsteczki) muszą mieć limit liczby lub krótki czas życia.
- **URP:** wyłącznie shadery URP (`Universal Render Pipeline/Lit` lub `Simple Lit`, `Smoothness 0.15–0.35`) — zero różowych/brakujących materiałów (`Standard`).

## 2. Broń, sockety, dodatki, FPP/TPS i cienie
- **Sockety broni:** każda broń ma `RightHandGrip`, broń długa także `LeftHandGrip`, broń palna `MuzzlePoint`.
- **Dodatki 3D:** wszystkie dodatki (pałka, pistolet, karabin — w FPP, TPS i u Rusznikarza) muszą ściśle przylegać do broni (zero lewitacji i szczelin).
- **Spójność widoków:** przy zmianach broni, rąk lub sylwetki sprawdzaj jednocześnie FPP, TPS i cień na podłodze (brak podwójnych cieni, stabilny pivot przy zamachach/przeładowaniu).

## 3. Rozgrywka, progresja, zapis i czystość
- Po podmianie modelu dopasuj collidery i podepnij wszystkie `Renderer`-y (`ZombieEnemy`).
- Nie psuj działających mechanik (skrzynka 5. fala, zakładka Infinity po 20. lvl, zbieranie triggerem, pułapki) ani spójności zapisu/odczytu (punkty, drzewko `GRACZ`/`PUŁAPKI`/`PAŁKA`/`BROŃ PALNA`/`INFINITY`, Rusznikarz, reset) między `MainMenu`, `SampleScene` i restartem Play Mode.
- Nie zostawiaj na scenach obiektów testowych (`Cube`) ani brakujących referencji (`Missing`). Zawsze zapisuj zmodyfikowane sceny (`MainMenu`, `SampleScene`) i prefaby.

## 4. Play Mode, Console i Git
- Twórz `git commit` przed i po większych zmianach.
- Testuj kluczowe zmiany w Play Mode, zawsze wyłączaj Play Mode po teście i sprawdzaj `Console` (`read_console` = 0 błędów).
