---
trigger: always_on
description: Reguły jakości i bezpieczeństwa pracy dla projektu Low-Poly FPS (Unity 6, URP) — FPP/TPS/cienie/dodatki 3D, progresja i zapis, czystość scen, Play Mode, Git i kontekst.
---

# Reguły jakości i bezpieczeństwa pracy (Low-Poly FPS — Unity 6 URP)

## 1. Spójność FPP, TPS, cieni i dodatków 3D
- Przy każdej zmianie dotyczącej broni, pałki, rąk lub sylwetki gracza sprawdzaj jednocześnie widok **FPP**, widok **TPS** oraz **cień na podłodze** — pilnuj braku podwójnych cieni oraz stabilnego pivotu podczas zamachów i przeładowania.
- **Wszystkie dodatki do wszystkich broni** (pałka, pistolet, karabin — w FPP, TPS oraz w podglądzie 3D u Rusznikarza) **muszą ściśle przylegać i łączyć się z bazową bronią**, tak aby żaden element (np. uchwyt/owijka na pałce, kolce, kolczuga, tłumik, kompensator, magazynek, celownik) nie lewitował w powietrzu, nie odstawał ani nie zostawiał pustych szczelin.

## 2. Spójność progresji, drzewka umiejętności, Rusznikarza i zapisu
- Każda zmiana w punktach umiejętności, gałęziach drzewka (`GRACZ`, `PUŁAPKI`, `PAŁKA`, `BROŃ PALNA`, `INFINITY`), dodatkach u Rusznikarza lub resecie postępu musi zachowywać spójny zapis i odczyt między `MainMenu` a `SampleScene` oraz po ponownym uruchomieniu trybu Play.

## 3. Czysta scena, prefaby i brak śmieci testowych
- Nie zostawiaj na scenach tymczasowych obiektów testowych (np. `Cube`).
- Nie pozostawiaj brakujących referencji (`Missing`) w skryptach ani w UI.
- Zawsze zapisuj zmodyfikowane sceny (`MainMenu`, `SampleScene`) oraz prefaby po zakończeniu prac.

## 4. Bezpieczne testy Play Mode, weryfikacja `Console` i punkty kontrolne Git
- Twórz punkt kontrolny w Gicie (`git commit`) przed i po większych zmianach.
- Testuj kluczowe mechaniki w trybie Play, zawsze wyłączaj tryb Play po zakończeniu testu i sprawdzaj `Console` (`read_console`) pod kątem nowych błędów.

## 5. Oszczędny kontekst i celowe użycie agentów
- Czytaj i modyfikuj przede wszystkim wskazane pliki `.cs` oraz konkretne obiekty przez `unityMCP`, omijając ciężkie katalogi (`Library/`, `Temp/`, `Logs/`, `.git/`).
- Nie uruchamiaj narzędzi `blender` MCP, gdy zadanie nie dotyczy modeli 3D.
- Deleguj zadania do subagentów tylko wtedy, gdy zadanie faktycznie wymaga ich specjalizacji.
