# Asset sources and licenses

Every sound and image bundled with Clickable is **original work created for this project**. Nothing was
recorded, sampled, downloaded, or derived from third-party sound packs, fonts, or icon sets.

| Asset | Location | How it was made | License |
|---|---|---|---|
| Soft, Mechanical, Minimal, Typewriter, Bubble, Wood and Retro key sounds (WAV, 48 kHz, 16-bit mono) | `src/Clickable.App/Assets/Sounds/<profile>/` | Synthesised by `tools/Clickable.AssetGenerator` (filtered noise bursts plus decaying sine resonances; see `SoundDesigns.cs`) | MIT, same as the repository ([LICENSE](../LICENSE)) |
| Sound profile manifests (`profile.json`) | same folders | Written by the generator | MIT |
| Application icon (`Clickable.ico`, `Clickable.png`) | `src/Clickable.App/Assets/` | Drawn by `tools/Clickable.AssetGenerator/IconRenderer.cs` with signed-distance shapes | MIT |
| README icon | `docs/images/clickable-icon.png` | Same renderer | MIT |

## Regenerating the assets

The generator is deterministic: running it again produces byte-identical files.

```powershell
dotnet run --project tools/Clickable.AssetGenerator
```

Run it from the repository root. It rewrites the seven built-in profile folders and the icon files.

## Sound design notes

* All sounds start with a smooth (raised-cosine) attack and end with a fade, so there are no sharp edges.
* No sound is longer than 150 ms; resonances decay within about 40 ms, so nothing rings.
* No speech, music, or recorded material is used.
* The app normalises loudness again when it loads a profile, and the mixer has a soft limiter, so a
  custom profile cannot be dramatically louder than the built-in ones.
