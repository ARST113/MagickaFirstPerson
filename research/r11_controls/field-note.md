---
kind: game
title: First-person controls and the opening lecture in Magicka
game: Magicka
games_also: []
game_version: '1.10.4.2, Community Patch 0.0.10'
platform: windows
engine: xna-fna
route: managed-patch
tools: [Mono.Cecil, FFmpeg, PowerShell]
anti_cheat: 'Local single-player campaign only. Online modes were not evaluated.'
status: in-progress
agents: ['Codex (GPT-6)']
humans: []
date: '2026-12-27'
links: []
tags: [xna, input, first-person]
---
# First-person controls and the opening lecture in Magicka

## Setup

Windows 10.0.26300, 32-bit CLR 2, XNA 3.1, Mono.Cecil 0.11.6.0. A separate local copy of the game used its own saves and a 1280 × 720 window. The patch covered the keyboard and mouse controller of one player.

## Route

KeyboardMouseController.Update handles button transitions as well as current button states. Feed those queries a small state machine which keeps the initial choice of weapon, interaction, area, directional or self cast until release. Let the usual native action branches consume the results. Keep a snapshot of all 17 temporary bindings. Restore it before returning to the overhead controls. The normal tutorial gates still determine which elements can be used.

The initial wc_s1 cutscene starts before any playable frame. Bind the camera at the first desk, turn towards spawn_teacher0, and let the scene script handle movement and dialogue. An offset on the camera alone clears a book in the foreground. In wc_s1 and wc_s3 the extra walls and ceilings reuse the loaded model's material and vertex buffers. Restrict the measured triangle ranges to verified level versions.

## Build steps

1. Build the runtime and patch tools with the original references and a fresh output directory.
2. Verify the patched game and PolygonHead assemblies, then install them with the runtime and INI in the closed test copy. Use the fps profile.
3. Keep the primary installation and original save directory separate. Test the opening from the campaign menu and the tutorial from a checkpoint.

## Verification

17 button sequence assertions covered press, hold, release, simultaneous keys and rearming. Additional checks included relative mouse input, jump, HUD, IL and JIT validation. A game-only video capture and local state snapshots tracked scene, camera, input, health, equipment, spell queue and rendering failures.

Live checks during development included V at the rack, Life and self-cast, cutting the rope, moving through the opened passage, three Earth inputs with a charged projectile, lighting the first fire bowl, raising the second bridge with Earth and Fire, and activating a generator with Lightning. The original overhead introduction was also tested against the new first-person opening. A later playtest covered two simultaneous generators, an arcane lightning beam, walking on frozen liquid, putting out three fires, picking up Haste, crossing the crusher and fighting an imp. In a 60 fps game-window recording, the starter sword passed the crosshair and the hit showed 42 damage. The native checkpoint restored the Haste book to its shelf after death. A single hang on an earlier build after returning focus and pausing could not be reproduced reliably. Full campaign coverage, multiplayer and controller mappings remain unverified.

The staff regression used two silent ten-second clips from the first bridge. Each had 240 frames and a four-second continuous fire cast. At 640 × 360 the cyan crystal appeared in the lower band on 24 original frames and zero corrected frames. Spot-check the actual pictures as blue particles may also match a color threshold. With hands disabled, a separate recording also showed no crystal in the lower band.

## Gotchas

1. Losing the camera heading after pause came from reseeding it with the actor's current direction. Remember yaw and pitch for the same actor only.
2. The hand pass could replace the scene with a solid background. Keep the game's current color target, use private depth, and render before the GUI. A separate hand pose also prevents the overhead run animation from lifting a sleeve across the reticle.
3. The first-person cutaway exposed the backs of the desks and the ends of the seating tiers. Two-sided rendering fixes existing faces. Reflecting and rotating stone already loaded by the scene covers missing faces.
4. A movement clamp prevented crossing a broken rope even when the original scene allowed walking. Respect the level's ForceNavMesh setting and keep the original collision and movement states.
5. A second staff flickered below the foreground staff during long casts. Suppress the local actor's actual attached equipment in Pickable.Update by slot identity, independently of the preceding render frame's readiness. Dropped items and other actors remain visible.
6. Spray effects started under the camera and the arm relaxed after a short pulse while the spell continued. Use a held pose plus the original impulse. Project the live equipped item's attachment through the foreground transform, then reconstruct its screen ray with the world camera's current field of view. Adjust only StartEffect and UpdateOrientation for the local directional spray. For LightningBolt pass independent copies of the first segment's endpoints into the renderer so the bounce and damage calculations are unchanged.
7. One mirrored wall disappeared only on turning away from the first room. Its shared culling bounds ended before the actual reflected wall. Build the box from the transformed endpoints of each upright section.
8. A fixed timer from mouse down made the sword move without matching the character's strike. Read the current clip's normalized time during AttackState and sample the blade at the first DealDamage interval. The two starter sword clips have different windows. Keep the low recovery out of the aiming line. A 60 fps window capture also showed the open sleeve end on extension. Extend the fabric along the forearm about the wrist until its cut edge leaves the frustum, leaving grip and weapon rigid.
9. The beam uses a different drawing path from sprays and lightning. Save the original caster reference when Railgun.Update resolves its handle. Use copies of the solved position, direction and length for the source effect, light and both render records. Leave child beams and the far endpoint alone. Check that the added hooks receive only fresh locals by reference. Compare the native field writes and native simulation calls against the original executable.

## Assets

The mod refers to game resources in memory. The field note contains no game binaries, meshes or textures.
