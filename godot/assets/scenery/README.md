# Tree foliage

`tree-crowns.png` is original artwork generated using the built-in imagegen tool for this project. It is not extracted from RollerCoaster Tycoon or another game. It is a transparent two-cell atlas: broadleaf on the left, spruce on the right. Keep the central transparent gutter, alpha channel and mipmaps when replacing it.

The Godot renderer uses alpha scissoring rather than blended transparency. Instance transforms, seeded placement and per-tree color variation are preserved. Crowns use five planes below 250 m, four at 250?850 m and three beyond 850 m, measured from chunk centres. High detail doubles the thresholds; low detail always uses three. Trunk/shadow distance thresholds are unchanged. Rounded card normals provide canopy lighting, and horizontal cards provide coverage when viewed from above. Close shadows use the alpha-tested cards; existing distant shadow proxies and their fade remain separate.

Generation prompt:

> Create an original square RGBA transparent atlas containing two isolated tree crowns side by side: a round deciduous green oak on the left and a tapered evergreen spruce on the right. No trunks, ground, cast shadows, labels or backdrop. Detailed painted leaf/needle clusters, ragged silhouettes, dense opaque green interiors with small transparent gaps. Neutral diffuse lighting and orthographic front view. Original artwork, no reproduction of game assets.

Layout refinement prompt:

> Preserve the two crowns and painting style. Fully contain the left crown between 4% and 46% of image width, and the right between 54% and 96%, with an empty central gutter. Each crown occupies 4%–96% of image height. Preserve true alpha transparency; no trunks or text.
