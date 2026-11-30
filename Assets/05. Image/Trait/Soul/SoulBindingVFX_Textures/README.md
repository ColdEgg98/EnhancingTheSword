# SoulBindingVFX - Texture assets

Six RGBA textures for soul binding. Core, Spark, Shard, Glow and Flash come from the supplied sprite sheet. Trail uses a soft strip texture so adjacent segments blend along the spiral. White RGB carries the material tint, and alpha carries the light intensity.

| Texture | Pixels | Usage |
|---|---:|---|
| T_Soul_Core.png | 128x128 | Main spiral particles |
| T_Soul_Trail.png | 256x64 | PS_Trail uses tapered overlapping segments that follow the spiral behind each core |
| T_Soul_Spark.png | 64x64 | Auxiliary twinkle |
| T_Soul_Shard.png | 64x64 | Auxiliary crystal |
| T_Soul_Glow.png | 256x256 | Gathering and confirmation glow |
| T_Soul_Flash.png | 256x256 | Final 8-ray burst |

## Unity import

The PNGs use Default, Input Texture Alpha, Alpha Is Transparency, Clamp and Bilinear. Mipmaps and compression are disabled.

## Prefab mapping

Place `VFX_SoulBinding.prefab` under a weapon RectTransform inside a Canvas. In Play Mode, use the controller's **Play Soul Binding (Play Mode)** context menu to preview it. The game feeds hold progress to the same prefab and triggers the flash after a successful bind.

Each `PS_*` child uses the corresponding shared `M_Soul_*` material. These materials use the unlit `SoulAdditive` shader with additive blending, a #B882EF tint and separate brightness and bright-core controls. Adjust particle caps, size, lifetime and burst speed on each Particle System. Adjust spiral and transition timings on the root controller.
