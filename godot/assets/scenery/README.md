# Tree foliage

Runtime artwork is stored separately by species:

- `broadleaf.png`: exact left-half crop of the original `tree-crowns.png`.
- `pine.png`: exact right-half crop of the original `tree-crowns.png`.
- `cypress-crowns.png`: existing cypress side and overhead artwork; see `cypress-crowns.prompt.txt`.

The broadleaf and pine separation uses lossless pixel crops: no repainting, generation or resizing. Both crops were verified against every original pixel. `tree-crowns.png` remains the original source atlas and is no longer loaded by the renderer. The original artwork was generated with the built-in imagegen tool; no replacement artwork was used during separation.

Each species keeps one instanced surface. A second sampler supplies horizontal canopy cards: broadleaf foliage is shared by broadleaf/pine canopies; cypress uses its own overhead view. Both texture paths use alpha scissoring and mipmaps. Crowns use five planes below 250 m, four at 250?850 m and three beyond 850 m (chunk-centre distances); high detail doubles the thresholds, low detail always uses three. Existing distant shadow proxies remain separate.

Cypress accounts for about 12% of lowland trees and tapers out between 250 and 850 m. It grows 14?28 m tall with a much narrower crown than pine. Placement/density and existing pine selection remain stable. The vegetation cache signature refreshes old records on load without invalidating terrain meshes.

Original broadleaf/pine generation prompt:

> Create an original square RGBA transparent atlas containing two isolated tree crowns side by side: a round deciduous green oak on the left and a tapered evergreen spruce on the right. No trunks, ground, cast shadows, labels or backdrop. Detailed painted leaf/needle clusters, ragged silhouettes, dense opaque green interiors with small transparent gaps. Neutral diffuse lighting and orthographic front view. Original artwork, no reproduction of game assets.

Original layout refinement prompt:

> Preserve the two crowns and painting style. Fully contain the left crown between 4% and 46% of image width, and the right between 54% and 96%, with an empty central gutter. Each crown occupies 4%?96% of image height. Preserve true alpha transparency; no trunks or text.


## Near-tree volume

The nearest LOD bends upright cards into three-column strips and canopy cards into shallow tilted domes. Rounded vertex normals and generated tangents support subtle normal-map lighting. Crowns have 28/8/6 triangles at near/middle/far LOD; the five/four/three card counts and distance thresholds remain unchanged. Only near materials bind normal textures, and their contribution fades from 120 to 250 m. Transparent pixels are discarded before the extra texture fetch.

`broadleaf-normal.png` and `pine-normal.png` are 256 x 512; `cypress-normal.png` is 512 x 512. These are approximate technical lighting maps derived from rounded crown depth plus blurred luminance, not reconstructed or baked model depth. Existing albedo artwork is unchanged. Pine canopies share the broadleaf normal map. The three textures together require at most about 2.67 MiB as uncompressed RGBA with mipmaps (an estimate, not measured VRAM).

Regenerate deterministically from the existing artwork using `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build-tree-normal-maps.ps1`. No parallax mapping or per-frame mesh deformation is used. Shared meshes and tangents are generated once.
