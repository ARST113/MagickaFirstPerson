# Offline Magicka XNB4 Texture2D extraction for Blender reconstruction

**Status 2026-11-08:** practical **PASS** for two required original textures (DXT1) and one additional foliage texture (DXT5). Converter and tests reside exclusively in `FirstPersonMod/rebuild_all/textures/`. No installed-game EXE/DLL or `Content/` files have been modified, no game was launched, and no shared reconstruction source (`XnbExport.cs`, `blender_import.py`, `.ps1` files elsewhere) was touched.

## Proven source format and decoding method

The required source files are `Content/Levels/Textures/Surface/Structure/Stone/wall_stone02_0.xnb` and `.../Surface/Structure/Wood/woodboards00_0.xnb`. Both carry the header `XNBw\x04\x80` (Windows XNB **version 4**, compressed flag 0x80), a verified file-size field, and a 32-bit expanded-length field at byte offset 10. Their decompressed payload contains a single `Microsoft.Xna.Framework.Content.Texture2DReader`, schema 0, zero shared resources, root reader ID 1, SurfaceFormat/width/height/mip count, and length-prefixed compressed mip data. Reader manifest, every mip length, and end-of-stream were parsed without using a GraphicsDevice.

For actual decompression, `XnbTextureDecode.cs` loads the machine's installed **Microsoft.Xna.Framework 3.1.0.0** assembly and instantiates its native-backed `Microsoft.Xna.Framework.Content.DecompressStream` by reflection in a **32-bit** .NET Framework 4 process. This is the same offline XNB decompression mechanism already used by the existing source geometry exporter, read independently; the game's EXE and running process are not involved. `XnbTextureDecode.exe.config` enables the legacy .NET 2 CLR assembly dependencies. Neither `texconv.exe` nor a stand-alone image converter was found in PATH or the checked local tool directories; no download was necessary.

The original XNA 3.1 `SurfaceFormat` enumeration was read by reflection, rather than assuming the different enum constants sometimes cited for newer XNA/MonoGame. The actual test files have **28 = Dxt1 (BC1)** and **32 = Dxt5 (BC3)**. The C# converter decodes little-endian 4×4 BC1/BC2/BC3 blocks into RGBA-equivalent **BGRA8** bytes suitable for `System.Drawing.Bitmap.Format32bppArgb`, writes a PNG, and logs SHA-256 of the original XNB, expanded payload, each mip, decoded BGRA pixels, and output PNG. Existing PNG files are not overwritten.

## Exact reproducible sample results

Paths and hashes are fully recorded in `SAMPLES_MANIFEST.json` in this directory. Input hashes were independently rechecked with PowerShell `Get-FileHash -Algorithm SHA256`. The images were opened and visually inspected: stone block masonry, vertical wooden boards, and leafy/tree-bark atlas in the respective PNGs.

| Source under `Content/Levels/Textures/` | Input bytes | Input SHA-256 | XNA format | Native size | PNG bytes | Output PNG SHA-256 |
|---|---:|---|---|---|---:|---|
| `Surface/Structure/Stone/wall_stone02_0.xnb` | 16,746 | `95e236e6bbacdee169bc84ed958b8875eba4cb25a057d17b68758180a2a9217e` | **Dxt1=28**, 9 mips | 256 × 128 | 37,967 | `381bf24f9ad76ef44d0d3cc917519f7f892591635b567cb91c7e7c7a14dc91cf` |
| `Surface/Structure/Wood/woodboards00_0.xnb` | 27,766 | `843fa736ba065f201edd3c8c87535ab33288d7f8a308b37b94a640d7b41779a6` | **Dxt1=28**, 9 mips | 256 × 256 | 54,613 | `7ac2171b647a8625ca831829592596b77b9848f45a46f07d62838157ce5da43e` |
| `Object/Nature/tree_oak00_0.xnb` (additional validation) | 30,832 | `5213fbc697e26f51991c4b7f4879f6576a208b3824bfb52de254c483c560743f` | **Dxt5=32**, 9 mips | 256 × 256 | 59,650 | `51a64133f67818889b8466ac0f3d041b0fc5f9d53d9f7901477dddbef5930c80` |

For wall: expanded payload **21,971 B**, SHA-256 `57359dfc2071dc6f091eb14cd400ae874ea51df3a562b097c552a793587472bd`; mip 0 **16,384 B**. For wood: expanded **43,811 B**, SHA-256 `9e6908f93a3c0e9e4140c5393fa088b9e615b00edeea92c92a3468c81cdc3891`; mip 0 **32,768 B**. For oak: expanded **87,515 B**, SHA-256 `eae832b17608e68e90d4976dfd11dba319771d01a56dafdf98e0634c6d349bd4`; mip 0 **65,536 B**. These sizes agree exactly with BC1 (8 bytes/4×4 block) and BC3 (16 bytes/4×4 block).

Independent PNG readback using `System.Drawing.Bitmap` confirmed dimensions and alpha: wall **32,768/32,768 opaque pixels**, wood **65,536/65,536 opaque**, and tree oak **19,060 transparent + 46,476 opaque** (no intermediate alpha pixels in this particular texture). This validates the observable BC3 transparency preservation in the foliage atlas, while making no claim about continuous alpha in other textures.

Files produced in this isolated directory:

- `wall_stone02_0.png`, `woodboards00_0.png` (required sample PNGs);
- `tree_oak00_0.png` (additional BC3 visual/alpha validation);
- `png/Surface/Structure/Stone/wall_stone02_0.png` (batch-wrapper integration test; SHA identical to the direct wall image);
- `XnbTextureDecode.cs`, compiled `XnbTextureDecode.exe` and matching `.exe.config`;
- `ConvertTextures.ps1` and `SAMPLES_MANIFEST.json`, plus this report.

## Rebuild and run

Run the following in the game root `D:\SteamLibrary\steamapps\common\Magicka`. The compiler is the installed .NET Framework 4 C# compiler; **`/platform:x86` is required** to work with the original XNA 3.1 native decompression component.

```powershell
$root = (Resolve-Path '.\FirstPersonMod\rebuild_all\textures').Path
$src  = Join-Path $root 'XnbTextureDecode.cs'
$out  = Join-Path $root 'XnbTextureDecode.exe'
& 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' /nologo /platform:x86 /target:exe /r:System.Drawing.dll ("/out:" + $out) $src

# Read-only inspect, with no PNG output
& $out probe '.\Content\Levels\Textures\Surface\Structure\Stone\wall_stone02_0.xnb'
& $out probe '.\Content\Levels\Textures\Surface\Structure\Wood\woodboards00_0.xnb'

# Decode into the isolated folder ONLY (refuses to overwrite)
& $out decode '.\Content\Levels\Textures\Surface\Structure\Stone\wall_stone02_0.xnb' (Join-Path $root 'wall_stone02_0.png')
& $out decode '.\Content\Levels\Textures\Surface\Structure\Wood\woodboards00_0.xnb' (Join-Path $root 'woodboards00_0.png')
```

Existing output files cause a deliberate error in direct `decode` mode; choose new filenames for revalidation or move only your own isolated outputs after verifying their destination. Do **not** move or write into `Content/`. The source converter and PowerShell driver both enforce PNG destinations within `FirstPersonMod/rebuild_all/textures/` and do not overwrite existing images. A deliberate test specifying `Content/Levels/Textures/unsafe_test.png` as destination returned error/exit code 1 and did **not** create any game file.

For sequential batch preparation while preserving the original subfolder layout, use the independent driver:

```powershell
# SAFE default: list only the first two matching XNBs; no decompression and no writes.
powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\textures\ConvertTextures.ps1

# One-file source inspection; no PNG creation.
powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\textures\ConvertTextures.ps1 -Mode Probe -Pattern wall_stone02_0.xnb -MaxFiles 1

# One-file PNG output, mirrors source into textures/png/Surface/Structure/Stone/.
powershell -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\rebuild_all\textures\ConvertTextures.ps1 -Mode Decode -Pattern wall_stone02_0.xnb -MaxFiles 1

# User/prime can later intentionally request a larger sequential, non-overwriting batch.
# -Mode Decode -MaxFiles 1000 processes each file ONE AT A TIME and stops on error.
```

The driver `List` and `Decode` modes were tested on the actual wall sample. The generated mirrored PNG had **exactly the same SHA-256** as direct decoding. Repeating the batch with the PNG present caused a **safe skip with no overwrite**. All actions ran sequentially and the set of original `Content/Levels/Textures/**/*.xnb` files was not changed.

## Feasibility and hard boundaries

The directory contains **696 `.xnb` files**, counted read-only. This is the number of candidate texture files, **not** a verified count of all-successfully-decodable Texture2D assets. Only the three named originals above were fully parsed and decoded during this CPU-conservative QA. The converter supports known `Color`, `Dxt1`, `Dxt3`, and `Dxt5` SurfaceFormat names; **actual sample verification covers Dxt1 and Dxt5**. The `Color` and `Dxt3` code paths, uncompressed XNB variant, other reader manifests and other surface formats must be tested separately before asserting corpus-wide compatibility. Unsupported formats/reader layout, invalid mip sizes, unexpected trailing payload data, corrupt headers, and outputs outside the isolated folder fail closed.

The decoder extracts **only the top-resolution mip (mip 0)** into PNG. It validates and reports all mip records; it does **not** generate DDS, TGA, cubemaps, volume textures, normal-map channel conversion, or per-mip images. PNG output retains the DXT-decompressed color and alpha but does not add material-specific color-space metadata, tangent-space normal decoding or shader tuning. For Blender, load the diffuse PNG as an image texture; inspect whether associated `_NRM`, `_SPG`, diffuse2 or mask XNBs need separate roles. The existing OBJ exporter records material texture names as provenance comments in `.mtl` rather than wiring decoded `map_Kd` automatically; assigning the correct PNG to each mesh/material is a separate integration step owned by the reconstruction pipeline. **No claim is made that all rebuilt scenes are textured merely because the assets can now be decoded.**

The converter depends on the installed Windows XNA 3.1 runtime; if it is unavailable, `Assembly.Load` or native decompression fails with an error rather than guessing pixel data. Each XNB is processed in one x86 process, sequentially, without parallel jobs or a running GraphicsDevice. Input size and decompressed-size sanity checks are imposed, and all outputs are confined to this worker's folder. If a full conversion is later authorized, start with a short, filtered batch and retain format/error logs before scaling to the full folder.
