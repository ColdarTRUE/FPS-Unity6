---
trigger: always_on
description: Stałe zasady projektu Low-Poly FPS w Unity 6 (URP) + Blender MCP.
---

# Zasady projektu Low-Poly FPS (Unity 6 URP + Blender)

## 1. Blender MCP (modele low-poly)
- Przed rozpoczęciem każdego nowego modelu zawsze wyczyść scenę Blendera (`bpy.ops.wm.read_factory_settings(use_empty=True)`), aby uniknąć eksportu wielu obiektów naraz.
- Zachowaj spójny styl low-poly, skieruj przód obiektu w oś `+Z`, ustaw pivot na podstawie (`Y = 0`) lub przy chwycie broni.
- Zawsze zastosuj `Apply Transform` przed eksportem i eksportuj pliki `.fbx` do `Assets/Models/`.

## 2. Unity 6 & URP
- Wszystkie materiały muszą używać shaderów kompatybilnych z **URP** (Universal Render Pipeline, np. `Universal Render Pipeline/Lit` lub `Simple Lit`) — zero różowych/brakujących materiałów (`Standard`).
- Po podmianie modelu przeciwnika, broni lub pułapki zawsze dopasuj collidery oraz podepnij wszystkie komponenty `Renderer` pod system efektów statusowych (`ZombieEnemy`).
- Nie nadpisuj działających mechanik rozgrywki (skrzynka z bronią na 5. fali, zakładka Infinity po 20. poziomie, zbieranie triggerem, pułapki i brak ich odrzutu), chyba że polecenie wyraźnie tego wymaga.

## 3. Weryfikacja i czystość sceny
- Każde zadanie w Unity zakończ sprawdzeniem `Console` (`read_console`) pod kątem błędów i ostrzeżeń, krótkim testem w trybie Play (jeśli zmiana dotyczy rozgrywki) oraz zapisaniem sceny `SampleScene` i zmodyfikowanych prefabów.
- Obiekty tymczasowe (np. ślady trafień, cząsteczki, efekty) muszą mieć limit liczby lub krótki czas życia, aby nie zaśmiecać hierarchii i nie obniżać wydajności.

## 4. Token & Context Efficiency
- Zawsze czytaj i edytuj wyłącznie wskazane pliki `.cs` oraz konkretne obiekty przez `unityMCP` zamiast przeszukiwać cały projekt (`grep`/`find` ograniczaj wyłącznie do `Assets/Scripts/`; pliki `*.prefab` czytaj tylko na wyraźne żądanie, a sceny `*.unity` modyfikuj przez `unityMCP` bez czytania surowego YAML-a).
- Nie wypisuj długich podsumowań ani pełnych zawartości plików po wykonaniu zadania — podaj zwięzłą listę zmienionych plików (max 4–6 linijek), status `Console` (0 błędów) i hashe commitów Git.
- Nie uruchamiaj subagentów, jeśli zadanie dotyczy prostego skryptu lub poprawki UI — deleguj tylko wtedy, gdy zadanie wymaga wielu wyspecjalizowanych kroków naraz.
- Gdy zadanie nie dotyczy modeli 3D, nie wywołuj narzędzi `blender` MCP.
