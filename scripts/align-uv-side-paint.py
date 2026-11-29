"""Transfer paint to a UV island from its geometrically mirrored counterpart.

Explicit pixel-edit workflow: geometry and UV files are read-only. Intended for
matching plain livery bands, not asymmetric logos or text.
"""
import argparse
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / '.tmp/uv-tools'))
import numpy as np
from PIL import Image, ImageDraw

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--mapping', type=Path, required=True)
parser.add_argument('--texture', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True)
parser.add_argument('--island', type=int, required=True, help='Target island ID; mirror source is found from geometry')
parser.add_argument('--bleed', type=int, default=8)
args = parser.parse_args()
if args.output.resolve() == args.texture.resolve():
    raise SystemExit('Choose a separate output file to preserve the original painting.')
mapping = json.loads(args.mapping.read_text(encoding='utf-8'))
source = np.asarray(Image.open(args.texture).convert('RGBA'))
result = source.copy()
height, width = source.shape[:2]
scale = np.array([width-1, height-1])
faces = {f['id']: f for f in mapping['faces']}
island = next(i for i in mapping['islands'] if i['id'] == args.island)
selected = set(island['faceIds'])

def key(points):
    return tuple(sorted(tuple(round(float(v), 4) for v in p) for p in points))

lookup = {key(f['p']): f for f in faces.values() if f.get('uv') and f['id'] not in selected}

def pixels(uv):
    uv = np.asarray(uv)
    return np.column_stack((uv[:, 0], 1-uv[:, 1]))*scale

def raster(triangle):
    lo = np.maximum(np.floor(triangle.min(axis=0)).astype(int), 0)
    hi = np.minimum(np.ceil(triangle.max(axis=0)).astype(int), [width-1, height-1])
    if np.any(hi < lo):
        return None
    matrix = np.column_stack((triangle[1]-triangle[0], triangle[2]-triangle[0]))
    if abs(np.linalg.det(matrix)) < 1e-10:
        return None
    y, x = np.mgrid[lo[1]:hi[1]+1, lo[0]:hi[0]+1]
    st = np.stack((x-triangle[0, 0], y-triangle[0, 1]), axis=-1) @ np.linalg.inv(matrix).T
    weights = np.dstack((1-st.sum(axis=-1), st))
    inside = weights.min(axis=-1) >= -1e-7
    return y[inside], x[inside], weights[inside]

painted = np.zeros((height, width), dtype=bool)
protected = np.zeros_like(painted)
for face in faces.values():
    if face['id'] in selected or not face.get('uv'):
        continue
    samples = raster(pixels(face['uv']))
    if samples is not None:
        y, x, _ = samples
        protected[y, x] = True

matched = 0
for face_id in island['faceIds']:
    face = faces[face_id]
    reflected = np.array(face['p'])*[-1, 1, 1]
    other = lookup.get(key(reflected))
    if other is None:
        raise SystemExit(f'Face {face_id} has no mirrored paint counterpart; no output written.')
    # Preserve vertex correspondence even if winding/order differs on the other side.
    positions = np.array(other['p'])
    indices = [int(np.argmin(np.linalg.norm(positions-p, axis=1))) for p in reflected]
    if len(set(indices)) != 3 or max(np.linalg.norm(positions[i]-p) for i, p in zip(indices, reflected)) > .0002:
        raise SystemExit(f'Face {face_id} has ambiguous mirror vertices.')
    samples = raster(pixels(face['uv']))
    if samples is None:
        continue
    y, x, weights = samples
    locations = weights @ pixels(np.array(other['uv'])[indices])
    sx = np.clip(locations[:, 0], 0, width-1)
    sy = np.clip(locations[:, 1], 0, height-1)
    x0, y0 = np.floor(sx).astype(int), np.floor(sy).astype(int)
    x1, y1 = np.minimum(x0+1, width-1), np.minimum(y0+1, height-1)
    dx, dy = (sx-x0)[:, None], (sy-y0)[:, None]
    color = (source[y0, x0]*(1-dx)*(1-dy)+source[y0, x1]*dx*(1-dy)
             +source[y1, x0]*(1-dx)*dy+source[y1, x1]*dx*dy)
    result[y, x] = np.clip(np.rint(color), 0, 255).astype(np.uint8)
    painted[y, x] = True
    matched += 1

# Protect enclosed window cut-outs. Bleed extends into exterior gaps only, and
# never overwrites another mapped island, including the adjacent roof strip.
outside_image = Image.fromarray(painted.astype(np.uint8))
ImageDraw.floodfill(outside_image, (0, 0), 2)
holes = np.asarray(outside_image) == 0
allowed = ~protected & ~holes
filled = painted.copy()
for _ in range(args.bleed):
    old = filled.copy()
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        src_y = slice(max(0, -dy), min(height, height-dy))
        src_x = slice(max(0, -dx), min(width, width-dx))
        dst_y = slice(max(0, dy), min(height, height+dy))
        dst_x = slice(max(0, dx), min(width, width+dx))
        take = old[src_y, src_x] & ~filled[dst_y, dst_x] & allowed[dst_y, dst_x]
        result[dst_y, dst_x][take] = result[src_y, src_x][take]
        filled[dst_y, dst_x][take] = True

assert np.array_equal(result[holes & ~painted], source[holes & ~painted]), 'Window interiors must remain unchanged'
assert np.array_equal(result[protected & ~painted], source[protected & ~painted]), 'Other UV islands must remain unchanged'
args.output.parent.mkdir(parents=True, exist_ok=True)
Image.fromarray(result).save(args.output)
report = {'source': str(args.texture), 'output': str(args.output), 'targetIsland': args.island,
          'matchedTriangles': matched, 'paintPixels': int(painted.sum()), 'bleedPixels': int((filled & ~painted).sum()),
          'changedPixels': int(np.any(result != source, axis=-1).sum()), 'windowInteriorsPreserved': True,
          'otherMappedIslandsPreserved': True, 'geometryAndUvsChanged': False}
args.output.with_suffix('.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
print(json.dumps(report, indent=2))
