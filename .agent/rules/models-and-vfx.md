---
description: Standardy tworzenia modeli 3D, broni oraz efektów VFX (ogień, dym, eksplozje) w projekcie FPS-Unity6
---

# Zasady modeli 3D i efektów wizualnych (Low-Poly / Stylized)

1. **Zakaz lepienia skomplikowanych obiektów z prymitywów Unity:**
   - Nigdy nie buduj ognia, płomieni, organicznych kształtów ani zaawansowanych broni ze zwykłych prymitywów Unity (Cube, Sphere, Capsule, Cylinder).
   - Wszystkie nowe modele 3D (bronie, elementy otoczenia, rekwizyty) tworzymy w **Blenderze** (przez Blender MCP / skrypty Pythona dla Blendera) w spójnym stylu **Low-Poly** (wyraźne, kanciaste płaszczyzny, brak nadmiernego wygładzania `Smooth`, logiczny punkt `Origin/Pivot` w miejscu chwytu lub podstawy).

2. **Efekty ognia, dymu i energii (VFX):**
   - Ogień, iskry, dym i efekty magiczne realizujemy wyłącznie przez **Unity Particle System** (wiele małych, dynamicznych cząsteczek ze zmiennym rozmiarem i gradientem kolorów `Color over Lifetime`) połączony z migoczącym światłem `Point Light`, a nie jako statyczną bryłę 3D.

3. **Standardy broni i chwytu:**
   - Każda broń musi mieć zdefiniowane puste obiekty pomocnicze (sockety): `RightHandGrip` (chwyt główny) oraz dla broni długich (karabiny, strzelby) `LeftHandGrip` (chwyt przedni na łożu), aby postać zawsze trzymała ją poprawnie w dłoniach.