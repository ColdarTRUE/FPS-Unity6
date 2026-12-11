---
name: low-poly-asset-pipeline
description: >-
  Pipeline modeli 3D Low-Poly (Blender MCP -> Unity 6 URP), broni z socketami chwytu,
  prefabów/colliderów oraz wielowarstwowych efektów ognia/VFX. Użyj przy tworzeniu lub podmianie modeli i VFX.
---

# Low-Poly 3D Modeling, Asset Pipeline & VFX (FPS-Unity6)

Stosuj tę procedurę przy każdym nowym modelu 3D, podmianie mesha, poprawie chwytu broni lub efekcie ognia/VFX w `D:\UnityProjects\FPS`.

## Krok 1: Analiza stylu referencyjnego i czyszczenie Blendera
1. Dopasuj skalę (`1 jednostka = 1 m`, bez rozciągania `localScale`) i proporcje do istniejących modeli w `Assets/Models/` (np. `Item_Medkit.fbx`, `Arena_Props.fbx`).
2. Przed budową modelu w Blender MCP (`blender/execute_blender_code`) wyczyść scenę:
```python
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
```

## Krok 2: Budowa geometrii Low-Poly (zakaz surowych prymitywów Unity)
- Nigdy nie buduj broni, ognisk, drzew ani postaci z surowych prymitywów Unity (`Cube`, `Sphere`, `Capsule`, `Cylinder`).
- Modeluj wieloczęściową siatkę w Blenderze (`Flat Shading`, ostre normale, `Bevel`, czytelne sloty materiałowe). Jeśli pracujesz wyłącznie w C#/Editor bez Blendera, generuj dedykowany zasób `Mesh` w `Assets/Models/Generated/`.
- **Orientacja:** przód w oś `+Z`.
- **Pivot (Origin):**
  - Postacie, pułapki, rekwizyty otoczenia (ogniska, drzewa, skrzynie): dokładnie na podstawie (`Y = 0` w Unity / `Z = 0` w Blenderze).
  - Bronie i przedmioty trzymane: przy głównym chwycie prawej dłoni.
- Zweryfikuj model narzędziem `blender/look`.

## Krok 3: Apply Transform i eksport `.fbx` do `Assets/Models/`
```python
import bpy
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
bpy.ops.export_scene.fbx(
    filepath=r"D:\UnityProjects\FPS\Assets\Models\<NazwaModelu>.fbx",
    use_selection=True,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z',
    axis_up='Y',
    mesh_smooth_type='FACE',
    bake_space_transform=True
)
```

## Krok 4: Materiały URP w Unity 6
1. Wywołaj `unityMCP/refresh_unity` i sprawdź zaimportowany plik w `Assets/Models/`.
2. Przypisz materiały z `Assets/Materials/` oparte wyłącznie na `Universal Render Pipeline/Lit` lub `Simple Lit` (`Smoothness: 0.15–0.35`, `Metallic` tylko dla metalu) — zero różowych materiałów (`Standard`).

## Krok 5: Prefab, sockety broni, collidery i `Renderer`-y
1. Podmień mesh w prefabie z `Assets/Prefabs/` bez nadpisywania logiki (skrzynka 5. fala, Infinity po 20. lvl, trigger pickupów, pułapki).
2. **Sockety broni:** upewnij się, że prefab broni ma puste obiekty pomocnicze:
   - `RightHandGrip` (wymagany dla każdej broni — chwyt prawą dłonią),
   - `LeftHandGrip` (wymagany dla broni długiej — przednie łoże/pod lufą),
   - `MuzzlePoint` (dla broni palnej — wylot lufy).
3. **Dodatki 3D:** wszystkie dodatki (FPP, TPS, podgląd u Rusznikarza) muszą ściśle przylegać do broni (zero lewitacji i szczelin).
4. **Collidery i statusy:** dopasuj collidery (`manage_components`), a dla wrogów podepnij wszystkie `MeshRenderer`/`SkinnedMeshRenderer` pod `ZombieEnemy`.

## Krok 6: Efekty ognia, iskier i VFX
- Nigdy nie używaj statycznych brył (stożków/kapsuł/sfer) jako ognia.
- Stosuj wielowarstwowy `ParticleSystem`:
  1. **Rdzeń płomienia:** gęste cząsteczki (`Start Lifetime: 0.35–0.7s`), `Size over Lifetime` -> 0, gradient HDR jasnożółty -> pomarańczowy.
  2. **Iskry:** drobne cząsteczki z modułem `Noise` unoszące się wyżej.
  3. **Lekki dym:** powolne, półprzezroczyste cząsteczki (niskie `Alpha`).
- Dodaj ciepły `Point Light` (`#FF8C24`) z płynnym migotaniem (`Mathf.PerlinNoise`) działającym w `Edit` i `Play`.

## Krok 7: Weryfikacja i zapis
1. Sprawdź obiekt w `Scene`, `Game`, FPP, TPS oraz cień na podłodze (brak podwójnych cieni).
2. Sprawdź `unityMCP/read_console` (0 błędów), przetestuj krótko w Play Mode (i wyłącz Play Mode).
3. Zapisz prefaby oraz scenę (`SampleScene` / `MainMenu`).
