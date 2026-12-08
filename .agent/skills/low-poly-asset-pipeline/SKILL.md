---
name: low-poly-asset-pipeline
description: >-
  Krok po kroku przeprowadza pełny proces tworzenia i integracji modelu 3D low-poly
  z Blendera (Blender MCP) do Unity 6 URP (Unity MCP): czyszczenie sceny, modelowanie,
  Apply Transform, eksport .fbx do Assets/Models/, konfiguracja materiałów URP,
  podpięcie pod prefab z dopasowaniem colliderów i Renderer-ów oraz weryfikacja Console i zapis.
  Używaj przy tworzeniu lub podmianie każdego modelu 3D (broń, przeciwnik, pułapka, prop areny).
---

# Low-Poly Asset Pipeline (Blender MCP -> Unity 6 URP)

Stosuj tę procedurę przy każdym nowym modelu 3D lub podmianie istniejącego mesha w projekcie `D:\UnityProjects\FPS`.

## Krok 1: Czyszczenie sceny Blendera
Wywołaj `blender/execute_blender_code` i wyczyść scenę przed budową modelu:

```python
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
```

Upewnij się, że w scenie nie zostały żadne domyślne obiekty (`Cube`, `Camera`, `Light`).

## Krok 2: Budowa modelu low-poly
- Twórz spójną geometrię **low-poly** (płaskie cieniowanie / wyrazista sylwetka, niski budżet trójkątów).
- **Orientacja**: przód obiektu skierowany w oś `+Z` (w Blenderze sprawdź oś przed eksportem do Unity tak, aby po imporcie w Unity przód był na `+Z`).
- **Pivot (Origin)**:
  - Postacie, pułapki, rekwizyty areny: na podstawie (`Y = 0` w Unity / `Z = 0` w Blenderze).
  - Bronie: przy chwycie broni (grip), aby łatwo dopasować do ręki / punktu montażu w `WeaponController`.
- Nadaj czytelne nazwy obiektom i slotom materiałowym (np. `Mat_Metal_Dark`, `Mat_Wood_LowPoly`).
- Opcjonalnie sprawdź wygląd modelu narzędziem `blender/look`.

## Krok 3: Apply Transform i eksport `.fbx` do `Assets/Models/`
Przed eksportem zaznacz wszystkie obiekty modelu, zastosuj transformacje (`Location`, `Rotation`, `Scale`) i wyeksportuj `.fbx` do `D:\UnityProjects\FPS\Assets\Models\<NazwaModelu>.fbx`:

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

## Krok 4: Import i konfiguracja materiałów URP w Unity 6
1. Odśwież bazę assetów w Unity: `unityMCP/refresh_unity`.
2. Sprawdź zaimportowany plik w `Assets/Models/` (`unityMCP/manage_asset`).
3. Wyodrębnij lub przypisz materiały z `Assets/Materials/` używające shadera **`Universal Render Pipeline/Lit`** (lub `Universal Render Pipeline/Simple Lit`).
4. Zweryfikuj, że na modelu nie ma ani jednego różowego materiału (niekompatybilnego `Standard` lub brakującego shadera) przy użyciu `unityMCP/manage_material`.

## Krok 5: Podpięcie pod prefab, collidery i `Renderer`-y
1. Zlokalizuj docelowy prefab w `Assets/Prefabs/` (lub utwórz nowy) za pomocą `unityMCP/manage_prefabs` / `unityMCP/manage_asset`.
2. Podmień wizualny model (zachowując istniejące skrypty, tagi, warstwy i hierarchię rozgrywki — nie nadpisuj mechanik takich jak skrzynka na 5. fali, zakładka Infinity po 20. poziomie, zbieranie triggerem czy brak odrzutu pułapek).
3. **Collidery**: dopasuj `BoxCollider` / `CapsuleCollider` / `MeshCollider` do nowych wymiarów modelu (`unityMCP/manage_components`).
4. **Efekty statusowe (`ZombieEnemy`)**: jeśli prefab dotyczy przeciwnika, upewnij się, że wszystkie komponenty `MeshRenderer` / `SkinnedMeshRenderer` nowego modelu są podpięte pod system efektów statusowych w `ZombieEnemy`.

## Krok 6: Weryfikacja `Console`, Play Mode i zapis
1. Sprawdź `unityMCP/read_console` — upewnij się, że brak nowych błędów (`Error`) i krytycznych ostrzeżeń (`Warning`).
2. Jeśli zmiana dotyczy obiektu aktywnego w rozgrywce, uruchom krótki test w trybie Play (`unityMCP/manage_editor`) i zweryfikuj zachowanie oraz `Console`.
3. Zapisz zmodyfikowane prefaby (`unityMCP/manage_prefabs`) oraz scenę `SampleScene` (`unityMCP/manage_scene`).
