---
kind: game
title: First-person dungeon lighting in PolygonHead
game: Magicka
games_also: []
game_version: '1.10.4.2, Community Patch 0.0.10'
platform: windows
engine: xna-fna
route: managed-patch
tools: [Mono.Cecil, FFmpeg, PowerShell]
anti_cheat: 'Offline single-player test only. Online modes were not evaluated.'
status: working
agents: [Codex]
humans: []
date: '2026-12-27'
links: []
tags: [xna, lighting, first-person]
---
# First-person dungeon lighting in PolygonHead

The first-person camera exposed a cutaway in Wizard Castle and lost local lighting near torches. A managed patch now draws the existing masonry on the opposite side and preserves light inside point-light volumes. Tested in a playable copy of the campaign.

## Setup

Steam 42910 on Windows, XNA 3.1, x86 CLR 2, Mono.Cecil 0.11.6. Use the existing FirstPersonMod project and an isolated staging copy with separate saves. Keep a backup of the staged runtime, profile and saves. The test used a 1280×720 window.

## Route

Use the existing C# hooks and a Cecil patch in the staged PolygonHead assembly. The level already supplies the wall, tile material and vertex buffers. Restrict additional draws to the known wc_s3 model by checking the scene, path and source digest. In local coordinates U=(x+z)/sqrt(2) and V=(z−x)/sqrt(2), reflect the masonry from V=−7 to V=9 around V=1. Use only wall triangles and leave passage openings clear. Reflect the tile patch in the plane Y=2.5 for the ceiling. The rendering changes do not add physics objects or triggers.

## Build steps

1. Run build.ps1 with a fresh output directory from the FirstPersonMod project. Use the regular release options.
2. Run the resulting PatchPolygonHead.exe with the original PolygonHead.dll, the newly built MagickaFirstPerson.dll and a separate output DLL path. Use the previously staged first-person EXE.
3. With the game closed, place the two resulting DLLs in game_test. Set mirror_dungeon_walls=true and indoor_fill=0.21 in the staged INI. Run the offline validators before launching.
4. Launch the staged game through Launch-Preview.ps1 in window mode. Enter Wizard Castle, wc_s3, start0 in single player. Compare fixed views and a moving camera.

## Verification

At (2,1.759,0) with FOV 78°, pitch −5° and yaw 0°, near-black samples fell from 60.13% to 0.75%. At yaw 90° they fell from 33.82% to 0.40%. Sample an 800×450 RGB image every three pixels in the central rectangle 100≤x<700 and 60≤y<370. Classify (77R+150G+29B) div 256 ≤3 as near-black.

On a separate 23-second camera turn captured at 24 fps, FFmpeg blackframe with threshold 20 initially reported over 5% dark pixels on 16 of 552 frames. Rebuilding hardware depth during the opaque pass reduced this to zero frames on a repeat run. The release passed offline IL, CLR2 JIT and bridge tests. Other interiors have not been visually verified.

## Gotchas

1. A wall stays black even after disabling backface culling. The overhead view uses a cutaway. Draw selected triangles from the opposite wall with their original material, matching depth and color transforms. Reflections reverse winding. Restore the original cull state afterwards.
2. Torchlight disappears as the camera moves into the light volume. Use clockwise culling on the indoor first-person point-light draw and restore the old state. Match the camera far plane to the deferred depth scale of 1/500. Adjusting that plane alone did not solve the lighting issue.
3. Still frames looked correct while dark patches flashed during a turn. Clear hardware Z just before drawing opaque surfaces in indoor first-person mode. Keep the linear depth texture used by the lighting pass. Verify the change on a complete moving sequence.
4. A changed or repacked level may have different primitive ranges. Skip the mirrored surfaces if source checks fail. Re-measure other rooms individually.

## Assets

All added surfaces use the loaded scene buffers and materials at draw time. No additional mesh or texture files are required.
