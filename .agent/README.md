# Antigravity — Ściągawka pracy nad projektem Low-Poly FPS

Krótki przewodnik, jak utrzymywać porządek w wątkach i korzystać z reguł, skilli, agentów oraz automatyzacji skonfigurowanych dla `D:\UnityProjects\FPS` (Unity 6 URP + Blender MCP).

---

## 1. Higiena wątków — dziel pracę na moduły

Trzymaj **osobne wątki** dla różnych obszarów gry. Krótszy, skupiony kontekst daje dokładniejsze wyniki i mniejsze ryzyko przypadkowego nadpisania działających systemów.

| Moduł / Wątek | Czym się zajmuje | Zalecany agent / skill |
| :--- | :--- | :--- |
| **Modele 3D i Arena** | Nowe bronie, wrogowie, pułapki, rekwizyty low-poly, oświetlenie i kompozycja `SampleScene` | Agent `3d-level-artist` + skill `low-poly-asset-pipeline` |
| **Rozgrywka i Balans** | Skrypty C# (`WaveManager`, `ZombieEnemy`, `WeaponController`, `PlayerProgression`, pułapki), balans fal i testy Play Mode | Agent `unity-gameplay-debugger` |
| **UI i HUD** | `HudAndMenuUI`, `HotbarWeaponSlotUI`, `CraftingRecipeRowUI`, `MainMenu`, zakładka Infinity po 20. poziomie | Agent `unity-gameplay-debugger` |
| **Audio i VFX** | Dźwięki (`Assets/Sounds/`), efekty trafień, cząsteczki z limitem czasu życia / poolingiem | Agent główny lub `3d-level-artist` (VFX/materiały) |
| **Debug i Audyt** | Błędy z `Console`, różowe materiały URP, brakujące referencje, porządki w `Assets/` | Agent `unity-gameplay-debugger` lub automatyzacja **FPS Unity Health Check** |

**Dobre praktyki:**
- Gdy wątek staje się długi po kilku zadaniach, użyj `/compact` albo otwórz nowy wątek dla kolejnego modułu.
- Przed większą przebudową (np. podmiana kilku prefabów albo refaktor `WaveManager`) zrób punkt kontrolny w Git (`git commit`).

---

## 2. Kiedy uruchamiać konkretne elementy konfiguracji

### Stała reguła: `fps-unity-blender-rules` (`.agent/rules/fps-unity-blender-rules.md`)
- Działa **automatycznie w każdym wątku** (`trigger: always_on`).
- Pilnuje czyszczenia sceny Blendera, osi `+Z`, pivotu `Y = 0` / chwytu broni, eksportu `.fbx` do `Assets/Models/`, wyłącznie shaderów URP, podpinania colliderów i `Renderer`-ów (`ZombieEnemy`), ochrony istniejących mechanik oraz sprawdzania `Console` + zapisu `SampleScene`.

### Skill: `low-poly-asset-pipeline` (`.agent/skills/low-poly-asset-pipeline/SKILL.md`)
- Wywołuj (lub wspomnij w prompcie), gdy **tworzysz nowy model 3D albo podmieniasz istniejący mesh** (broń, zombie, pułapka, prop areny).
- Prowadzi krok po kroku od wyczyszczenia Blendera aż po materiały URP, collidery, `Renderer`-y, `Console` i zapis prefaba/sceny.

### Custom Agent: `3d-level-artist` (`.agent/agents/3d-level-artist.md`)
- Deleguj mu zadania czysto graficzne i scenograficzne: modelowanie w Blender MCP, eksport `.fbx`, materiały URP, oświetlenie, kompozycję areny.
- Nie modyfikuje skryptów C# ani logiki rozgrywki.

### Custom Agent: `unity-gameplay-debugger` (`.agent/agents/unity-gameplay-debugger.md`)
- Deleguj mu błędy kompilacji/runtime, refaktoryzację C#, poprawki UI, balans fal, walidację sceny oraz testy (`read_console`, `run_tests`).
- Pilnuje zachowania działających mechanik (skrzynka na 5. fali, zakładka Infinity po 20. poziomie, zbieranie triggerem, pułapki).

### Automatyzacja: **FPS Unity Health Check**
- Zaplanowana na dni robocze o **18:00 (Europe/Warsaw)**.
- Sprawdza `Unity Console`, wykrywa różowe/niekompatybilne materiały URP i raportuje potencjalnie nieużywane pliki w `Assets/` (bez ich usuwania).
- Włączysz ją w panelu **Automations** (`FPS Unity Health Check`).

---

## 3. Punkty kontrolne Git (bezpieczna praca)

Plik `.gitignore` w katalogu głównym automatycznie pomija `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/` i pliki IDE.

Jeśli jeszcze nie masz zainstalowanego Git na Windows:
```powershell
winget install --id Git.Git -e --source winget
```
Następnie w `D:\UnityProjects\FPS`:
```powershell
git init
git add .
git commit -m "chore: initial FPS Unity 6 project checkpoint"
```
Po inicjalizacji serwer MCP `git` będzie mógł bezpośrednio tworzyć commity i sprawdzać diffy przed większymi zmianami.
