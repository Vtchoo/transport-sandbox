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
