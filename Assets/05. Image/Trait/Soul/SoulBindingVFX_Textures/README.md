# SoulBindingVFX - Texture assets

Six standalone RGBA PNGs. All RGB channels are white; the alpha channel contains the light intensity. Tint in Unity.

| Texture | Pixels | Usage |
|---|---:|---|
| T_Soul_Core.png | 128x128 | Main spiral particles |
| T_Soul_Trail.png | 256x64 | Core Trails material; tail left, head right |
| T_Soul_Spark.png | 64x64 | Auxiliary twinkle |
| T_Soul_Shard.png | 64x64 | Auxiliary crystal |
| T_Soul_Glow.png | 256x256 | Central soft glow; optional |
| T_Soul_Flash.png | 256x256 | Final 8-ray burst |

## Suggested Unity import
- Texture Type: Default (Particle System), Sprite (2D and UI) if used with an Image.
- Alpha Source: Input Texture Alpha. Wrap Mode: Clamp. Filter Mode: Bilinear.
- Disable mipmaps for screen-space UI; compression None initially.
- Use a particle material supporting SrcAlpha One additive blending, or an equivalent shader that respects alpha. Example tint: #B882EF.
- Trail texture mode: Stretch; inspect UV direction, reverse if necessary.

## Prefab mapping
SoulBindingVFX / SoulCore (+ Trails) / SoulSpark / SoulShard / SoulGlow / SoulFlash. Core spiral motion and flash timing are controlled separately. Textures only; no Unity prefab or material has been generated or tested.
