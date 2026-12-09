---
name: lowpoly-3d-modeling
description: Tworzenie, przebudowa i poprawa modeli 3D, broni, rekwizytów otoczenia oraz efektów ognia/VFX w stylu Low-Poly dla projektu FPS-Unity6 (Unity 6 URP). Używaj przy każdym zadaniu dotyczącym tworzenia nowych assetów 3D, poprawy wyglądu obiektów na scenie (ogniska, drzewa, kamienie, broń) lub naprawiania chwytu broni.
---

# Low-Poly 3D Modeling & VFX Workflow (FPS-Unity6)

Ten skill wymusza spójną, wysoką jakość geometrii Low-Poly oraz efektów wizualnych w Unity 6 (URP), eliminując problem sklejania obiektów z pojedynczych prymitywów Unity.

## Krok 1: Analiza stylu referencyjnego (przed tworzeniem czegokolwiek)
1. Sprawdź istniejące modele w `Assets/Models/` (szczególnie `Item_Medkit.fbx`, `Arena_Props.fbx`) oraz prefaby w `Assets/Prefabs/`.
2. Dopasuj do nich:
   - **Skalę świata:** 1 jednostka Unity = 1 metr (unikaj nienaturalnego rozciągania obiektów w `Transform.localScale`).
   - **Materiały URP (`Universal Render Pipeline/Lit`):** wyraziste, lekko stonowane kolory, `Smoothness` w zakresie `0.15–0.35` (bez efektu mokrego plastiku), `Metallic` tylko dla elementów metalowych.
   - **Cieniowanie:** płaskie/kanciaste krawędzie (`Flat Shading` / ostre normale dla stylu Low-Poly).

## Krok 2: Zasady budowy geometrii 3D
1. **Zakaz surowych prymitywów jako finalnych obiektów:**
   - Nie buduj broni, ognisk, drzew ani postaci ze zwykłych obiektów `Cube`, `Sphere`, `Capsule` czy `Cylinder` w hierarchii Unity.
2. **Preferowana metoda tworzenia geometrii:**
   - Jeśli dostępny jest **Blender / Blender MCP**, wymodeluj wieloczęściową siatkę z fazowanymi krawędziami (`Bevel`), wyodrębnionymi detalami i wyeksportuj ją jako `.fbx` do `Assets/Models/` (z `Scale Factor = 1`).
   - Jeśli pracujesz wyłącznie w edytorze Unity (C#), napisz skrypt narzędziowy (`Editor`), który generuje dedykowany zasób `Mesh` (zapisany w `Assets/Models/Generated/`), łączący wiele dopracowanych pod-siatek (np. oddzielne polana drewna z przekrojem słojów, nieregularne kamienie wielościenne, oddzielna lufa, komora zamkowa, magazynek i kolba).
3. **Punkt zaczepienia (Pivot / Origin):**
   - **Elementy otoczenia (ognisko, drzewa, skrzynie):** pivot dokładnie na środku dolnej podstawy (`Y = 0`), aby obiekt stał równo na podłożu bez zapadania się.
   - **Bronie i przedmioty trzymane:** pivot w miejscu głównego chwytu prawej dłoni.

## Krok 3: Standardy broni i chwytu (1-ręczne i 2-ręczne)
Każdy prefab broni musi posiadać puste obiekty pomocnicze (sockety) do poprawnego pozycjonowania dłoni gracza:
- `RightHandGrip` (wymagany dla każdej broni) — punkt chwytu prawej dłoni na rękojeści/spuście.
- `LeftHandGrip` (wymagany dla karabinów, strzelb i broni długiej) — punkt podparcia lewej dłoni na przednim łożu/pod lufą.
- `MuzzlePoint` (dla broni palnej) — wylot lufy do efektów strzału.

## Krok 4: Standardy efektów ognia, iskier i VFX
1. **Zakaz statycznych brył ognia:** nigdy nie używaj rozciągniętej kapsuły, stożka ani sfery jako płomienia.
2. **Wielowarstwowy `ParticleSystem`:**
   - **Warstwa 1 (Rdzeń płomienia):** małe, gęste cząsteczki unoszące się krótko (`Start Lifetime: 0.35–0.7s`), `Size over Lifetime` malejący do zera, gradient kolorów HDR od jasnożółtego do pomarańczowego.
   - **Warstwa 2 (Języki ognia / iskry):** drobne unoszące się iskry z lekkim ruchem bocznym (`Noise` module), wylatujące wyżej niż główny płomień.
   - **Warstwa 3 (Lekki dym):** półprzezroczyste, powolne cząsteczki nad ogniem (niskie `Alpha`, aby nie zasłaniały sceny).
3. **Oświetlenie ogniska:** dodaj ciepły `Point Light` (`#FF8C24`) z prostym skryptem płynnego migotania intensywności (`Mathf.PerlinNoise`), działającym bezpiecznie zarówno w trybie `Edit` (podgląd), jak i `Play`.

## Krok 5: Weryfikacja końcowa
1. Sprawdź obiekt w oknie `Scene` oraz `Game` (z perspektywy gracza i kamery lobby).
2. Upewnij się, że w `Console` nie ma żadnych błędów ani ostrzeżeń dotyczących brakujących materiałów lub siatek.
3. Zapisz prefab oraz scenę.