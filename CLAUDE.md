# Bilbao Room — project context

A personal, interactive 3D recreation of my student room at **micampus Bilbao** (Avenida Gabriel Aresti 40, Bilbao), where I lived for ~3 months on exchange. Purpose: a keepsake I can walk back into, so I don't forget it. Possibly a portfolio piece later.

## Concept
- One room, first-person (WASD + mouse-look).
- 5–8 "memory objects": look at one + press **E** → shows a photo / plays a sound or song / shows a note.
- Stylized-but-recognizable, textured with crops from my real photos. Not photoreal.
- Final output: **WebGL build** hosted privately (e.g. itch.io draft/private page), plus a desktop build as backup.
- Rule: build a **vertical slice first** — room shell + first-person + ONE fully working memory — before adding everything else.

## Setup (current state)
- Unity **2022.3 LTS**, URP template. Project at `C:\Users\kimbe\source\repos\BilbaoRoom`.
- Git + GitHub (private repo). Unity `.gitignore`. Git LFS for images/audio/models:
  `git lfs track "*.png" "*.jpg" "*.psd" "*.tga" "*.wav" "*.mp3" "*.ogg" "*.fbx" "*.blend" "*.mp4"`
- Use **Windows Git** (PowerShell / Git Bash / GitHub Desktop), not WSL — the project lives on the Windows drive. git-lfs was missing in WSL.
- GitHub auth via GitHub Desktop sign-in or `gh auth login` (never paste tokens into chats/commits).
- Asset Serialization: Force Text.
- Packages: install **ProBuilder** (Unity Registry). Remove **Unity Version Control** (not needed; using Git). Import **Starter Assets: First Person** from the Asset Store (will install Input System). Don't update other packages mid-project.
- No Blender for now. Props come from free sources (Poly Haven, Kenney, Quaternius, Sketchfab downloadable, Asset Store). Photos/notes on flat Quads.
- Keep full-size original media in cloud storage outside the repo; only resized, used assets go in `Assets/`.
- Folders: `Assets/Models, Textures, Audio, Photos, Scripts, Scenes`.

## Room layout (from my sketch, 1 Unity unit = 1 m)
Room ≈ **2.7 m wide × 5.5 m long**, ceiling ≈ 2.5 m. Window on one short wall, entry door on the opposite short wall.
Suggested axes: origin at entry corner on the kitchen side; X across the room (0→2.7), Z toward the window (0→5.5).

Left wall (kitchen side, from entry toward window): kitchen → wardrobe → desk.
Right wall: bathroom (by entry) → bed (toward window).

| Item | Size (W × D × H, m) | Notes |
|---|---|---|
| Bed | mattress 1.13 × 2.03; frame 1.18 × 2.08 × 0.5 | Drawers underneath. Frame flush with the bathroom wall corner (was 90×200 + 0.95 frame). |
| Desk | 1.4 long × 0.5 deep × **0.75** high | Sketch said 0.9 high — use 0.75. Drawer unit at one end. |
| Shelves above desk | 1.4 long × 0.3 deep | Two shelves, ~0.8 m above desk; cork board between. |
| Wardrobe | 1.0 × 0.6 × 2.2 | Two doors. |
| Kitchenette | 1.8 long × 0.6 deep × 0.9 high | Black granite top, sink, induction hob, upper cabinets from ~1.5 m, built-in Svan microwave, Beko pull-out hood, warm under-cabinet light. |
| Bathroom | ~1.2 wide × 2.0 long | Sketch said 1.6 wide, but kitchen 0.6 + 0.9 corridor + 1.6 = 3.1 > 2.7. Use ~1.2. Shower with folding glass door (tray ~0.8 × 1.0), wall sink, mirror, toilet, towel shelf. |
| Bathroom door | opening ~0.75–0.9 × 2.03–2.1; leaf ~0.85 × 2.1 × 0.04 | Oak-look sliding door on top rail, round flush pull. |
| Entry door | 0.85–0.9 × 2.05–2.1 × 0.045 | Oak-look, ~7 cm trim. Coat hook beside it, thermostat on wall nearby. Pivot on hinge edge. |
| Window | spans most of the wall × ~1.3 tall, sill ~0.9 | Roller blind. View: trees + orange apartment tower. |

**Decided layout** (origin at entry corner on kitchen side; X across 0→2.7, Z toward window 0→5.5):
- **Shortened to match the photos:** the game room is **5.03 m** long, not 5.5. The kitchen-side numbers in the builder are still the sketch ones; after building, `BlockoutBuilder.Shorten.cs` shortens the wall block beside the kitchenette (Z 0–1.0 → 0–0.8), moving kitchenette, wardrobe and desk 0.2 toward the entry, and cuts the desk-to-window gap from 0.3 to 0.03 (bin now under the desk), so the window wall sits at Z 5.03 (`RoomLength`, menu Bilbao → Shorten Room). The bathroom/bed-side numbers are the real ones: bed Z 2.6–4.68 (2.08 m, headboard lined up with the kitchenette/wardrobe edge), 0.35 gap to the window.
- **Widened for comfort:** the game room is **2.9 m** wide, not 2.7. All numbers here (and in the builder code) are the real 2.7 m ones; after building, `BlockoutBuilder.Widen.cs` moves the whole bathroom/bed side +0.2 in X and stretches the full-width pieces, so the corridor is 1.1 m (`ExtraWidth`, menu Bilbao → Widen Room). The front door moves +0.1 so it stays centred in the corridor (opening X 0.7–1.6).
- Kitchen = **1.8 m**. Bathroom = **1.2 wide × 2.6 long** (doorway starts Z 0.575; the bed headboard against its back wall lines up with the kitchenette/wardrobe edge; the suitcase just fits between bed foot and window). Corridor from entry = 0.9 m.
- Kitchen-side wall from entry: entry nook 1.0 (coat hook, thermostat) → kitchen 1.8 → wardrobe 1.0 → desk 1.4 (right against wardrobe) → 0.3 gap (bin) = 5.5.
- Bed head against the bathroom's outer wall; only ~0.35 m between bed foot and window wall — the suitcase fits snugly there.
- The desk is intentionally left out of my perspective sketch; positions below are the source of truth.

| Object | Position (X,Y,Z) | Size (X,Y,Z) |
|---|---|---|
| Floor | 1.35, -0.05, 2.75 | 2.7, 0.1, 5.5 |
| Kitchen base | 0.3, 0.45, 1.9 | 0.6, 0.9, 1.8 |
| Upper cabinets | 0.175, 1.85, 1.9 | 0.35, 0.7, 1.8 |
| Wardrobe | 0.3, 1.1, 3.3 | 0.6, 2.2, 1.0 |
| Desk (block-out) | 0.25, 0.375, 4.5 | 0.5, 0.75, 1.4 |
| Shelf 1 / Shelf 2 | 0.15, 1.55 / 1.9, 4.5 | 0.3, 0.03, 1.4 |
| Bathroom outer box | 2.1, 1.125, 1.3 | 1.2, 2.25, 2.6 |
| Bed | 2.09, 0.275, 3.64 | 1.18, 0.55, 2.08 |

Openings: entry door on Z=0 wall, X 0.6–1.5, 2.1 tall. Bathroom door on the bathroom's X=1.5 face, 0.85 wide × 2.1 tall, Z 0.575–1.425, facing the sink/mirror. Sliding leaf (0.9) parks open on the corridor side toward the bed (Z 1.4–2.3). Inside the bathroom a 15 cm solid wall sits behind the toilet (Z 0–0.15, `BathInnerStart`); the toilet, pipe box and shelves stand against it.
Lowered ceiling (bulkhead), bottom at **2.25 m**, over the entry + kitchen (X 0–1.5, Z 0–2.8) and the bathroom (X 1.5–2.7, Z 0–2.6); upper cabinets, wardrobe and shelf box top out at 2.25. AC grille on the bulkhead face above the bed-head wall.
The corner between the front door and the kitchen is a solid wall block: X 0–0.6, Z 0–1.0, full height (no nook; oak panel on its kitchen side; coat hook + jacket and the mop on its corridor face). Tiled pipe box in the bathroom corner between toilet and sink: X 2.35–2.7, Z 0–0.65; toilet + its two shelves sit beside it (X ~2.0). These, plus the recessed sink, dish rack and kettle, are in `BlockoutBuilder.WallsAndProps.cs` (menu Bilbao → Add Walls + Kitchen Props).
Bed runs Z 2.6–4.68 (head against the bathroom wall); frame + headboard span X 1.5–2.68 (flush with the bathroom wall corner), mattress fills it. Cardboard box sits on top of the wardrobe. Bathroom inside: toilet on the entry wall, sink + mirror opposite the door (sink + mirror centred Z 1.05, beside the pipe box), square 1.0 × 1.0 shower in the far corner (Z 1.5–2.5), against the back wall, with two framed sliding glass panels across its front (the doorway-side one slides; E). Bed wall: oak panel 1.6 m from the bed head (not the whole bed), open shelf above it the same length hugging the bed-head corner; a 15 cm wall piece sticks out of the bed wall in the window corner, beside the suitcases; no window sill (`BlockoutBuilder.BedWall.cs`). Bathroom length is the `BathLength` constant in the builder; menu Bilbao → Fit Bathroom + Bed applies changes to it (and `BedLength`, door sizes) to the existing scene. Block-out geometry is generated by `Assets/Scripts/Editor/BlockoutBuilder.cs` (menu Bilbao → Build Block-out); colours live in `Assets/Materials/Room/` and are not overwritten on rebuild. Window on Z=5.5 wall, X 0.3–2.4, Y 0.9–2.2.

## Look & feel
- Materials from photo crops: light oak (furniture, doors), black speckled granite (counter), cork board, cream bathroom tiles, wood-look floor, white walls.
- Props: black kettle, paper towel holder, red pot, steel pot, white dish rack on blue cloth, desk lamp, laptop, red water bottle, black suitcase, pink blanket on the desk chair, flip-flops, jacket on the coat hook. AC vent above the entry area.
- Lighting: daylight through the window + warm under-cabinet strip light; bake lighting.
- Quiet ambient Bilbao street/rain loop. Window view = photo on a plane outside the glass.

## Memory ideas
- Cork board: my photos pinned, clickable to view full size.
- Window: the view + street/rain sound.
- Kitchen: the red pot (a dish I cooked / dinners with friends).
- Bed: a note or voice note to myself.
- Suitcase: first-day vs last-day photo.
- Bathroom mirror: a photo of me from those months.
- Start screen "Bilbao, 3 months"; ending/goodbye at the entry door.

## Next steps
1. Finish setup: ProBuilder in, Version Control package out, Starter Assets imported, commit.
2. Block out the room in ProBuilder at real scale; walk it in first person.
3. Write the two interaction scripts:
   - `Interactable` (holds photo Sprite / AudioClip / text; Interact() shows/plays it)
   - `PlayerInteractor` (camera raycast, highlight/prompt when looking at an Interactable, E to trigger)
   - Plus a simple UI panel (fade in/out) and an AudioSource.
4. Wire ONE memory end to end (vertical slice).
5. Textures, props, lighting, ambience; then the remaining memories; then WebGL build + hosting + backups.

I'm new to Unity scripting and don't use Blender — explain steps plainly and keep scripts small and well-commented.

## Mobile
- The web build runs on phones too (portfolio visitors). Touch controls: `Assets/Scripts/MobileControls.cs` (auto-starts, wakes on first touch; left thumb = floating joystick, right thumb = look). It feeds `StarterAssetsInputs`, so the controller is unchanged.
- Memory objects must work both ways: **E** on keyboard, and a **tap** on phones via `MobileControls.Tapped` (screen position; raycast from it). Use `MobileControls.IsTouchActive` to show "Tap" instead of "Press E".
- Web template `Assets/WebGLTemplates/Portfolio/index.html` loads on phones, blocks page scroll/zoom, shows touch hints.
- Keep it light for phones: textures ≤1024 px (window view ≤2048), baked lighting, compressed audio.
- Never add Claude as a co-author or contributor in commits, README or credits.
