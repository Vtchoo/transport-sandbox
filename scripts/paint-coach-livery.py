"""Transfer an approved plain coach livery to another UV layout by physical height.

Requires explicit island IDs; never guesses faces, changes UVs, or copies windows.
"""
import argparse
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / '.tmp/uv-tools'))
import numpy as np
from PIL import Image

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--reference-mapping', type=Path, required=True)
parser.add_argument('--reference-texture', type=Path, required=True)
parser.add_argument('--mapping', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True)
parser.add_argument('--side-islands', type=int, nargs='+', required=True)
parser.add_argument('--roof-islands', type=int, nargs='+', required=True)
parser.add_argument('--end-islands', type=int, nargs='+', required=True)
args = parser.parse_args()
reference = json.loads(args.reference_mapping.read_text(encoding='utf-8'))
mapping = json.loads(args.mapping.read_text(encoding='utf-8'))
texture = np.asarray(Image.open(args.reference_texture).convert('RGB'))

def sample(uv):
    uv = np.asarray(uv)
    x = np.clip(np.rint(uv[..., 0]*(texture.shape[1]-1)).astype(int), 0, texture.shape[1]-1)
    y = np.clip(np.rint((1-uv[..., 1])*(texture.shape[0]-1)).astype(int), 0, texture.shape[0]-1)
    return texture[y, x]

heights = np.arange(.25, 4.101, .002)
def profile(role):
    # Pool many longitudinal stations so window holes do not leave gaps in a
    # saloon's plain paint profile. End-wall sampling uses the outer end plane.
    columns = []
    stations = np.linspace(-8, 11.5, 80) if role == 'side' else [-.8, -.4, .4, .8]
    for station in stations:
        values = np.full((len(heights), 3), np.nan)
        outside = np.full(len(heights), -np.inf)
        for face in reference['faces']:
            if not face.get('uv'):
                continue
            p = np.array(face['p'])
            normal = np.cross(p[1]-p[0], p[2]-p[0])
            axis = int(np.argmax(np.abs(normal)))
            if axis != (0 if role == 'side' else 2):
                continue
            if role == 'side':
                coordinates = p[:, [1, 2]]
                query = np.column_stack((heights, np.full(len(heights), station)))
                depth = p[:, 0]
            else:
                coordinates = p[:, [1, 0]]
                query = np.column_stack((heights, np.full(len(heights), station)))
                depth = p[:, 2]
            matrix = np.column_stack((coordinates[1]-coordinates[0], coordinates[2]-coordinates[0]))
            if abs(np.linalg.det(matrix)) < 1e-8:
                continue
            st = (query-coordinates[0]) @ np.linalg.inv(matrix).T
            weights = np.column_stack((1-st.sum(axis=1), st))
            distance = weights @ depth
            inside = (weights.min(axis=1) >= -1e-6) & (distance > outside)
            if role == 'side':
                inside &= distance > .7
            else:
                inside &= distance > 10
            values[inside] = sample(weights[inside] @ np.array(face['uv']))
            outside[inside] = distance[inside]
        columns.append(values)
    columns = np.stack(columns)
    valid = np.any(np.isfinite(columns[..., 0]), axis=0)
    colors = np.median(np.where(np.isfinite(columns), columns, 0), axis=0)
    # Missing window samples must not count as black paint in the median.
    for row in np.flatnonzero(valid):
        colors[row] = np.median(columns[np.isfinite(columns[:, row, 0]), row], axis=0)
    result = np.column_stack([np.interp(heights, heights[valid], colors[valid, c]) for c in range(3)])
    return result

profiles = {'side': profile('side'), 'end': profile('end')}
roof_colors = []
for face in reference['faces']:
    if not face.get('uv'):
        continue
    p = np.array(face['p'])
    if p[:, 1].min() >= 3.29:
        roof_colors.append(sample(np.array(face['uv']).mean(axis=0)))
roof = np.median(roof_colors, axis=0)
width, height = mapping['atlas']['width'], mapping['atlas']['height']
result = np.full((height, width, 3), [32, 42, 50], dtype=np.uint8)
painted = np.zeros((height, width), dtype=bool)
roles = {}
for role, ids in [('side', args.side_islands), ('roof', args.roof_islands), ('end', args.end_islands)]:
    for island_id in ids:
        island = next(i for i in mapping['islands'] if i['id'] == island_id)
        for face_id in island['faceIds']:
            if face_id in roles:
                raise SystemExit('Island roles overlap')
            roles[face_id] = role
count = 0
for face in mapping['faces']:
    if not face.get('uv'):
        continue
    if face['id'] not in roles:
        raise SystemExit(f"Paint face {face['id']} needs an explicit role")
    uv = np.array(face['uv'])
    xy = np.column_stack((uv[:, 0]*(width-1), (1-uv[:, 1])*(height-1)))
    lo = np.maximum(np.floor(xy.min(axis=0)).astype(int), 0)
    hi = np.minimum(np.ceil(xy.max(axis=0)).astype(int), [width-1, height-1])
    matrix = np.column_stack((xy[1]-xy[0], xy[2]-xy[0]))
    if abs(np.linalg.det(matrix)) < 1e-10:
        raise SystemExit(f"Paint face {face['id']} has a degenerate UV triangle")
    y, x = np.mgrid[lo[1]:hi[1]+1, lo[0]:hi[0]+1]
    st = np.stack((x-xy[0, 0], y-xy[0, 1]), axis=-1) @ np.linalg.inv(matrix).T
    weights = np.dstack((1-st.sum(axis=-1), st))
    inside = weights.min(axis=-1) >= -1e-7
    role = roles[face['id']]
    if role == 'roof':
        result[y[inside], x[inside]] = np.rint(roof).astype(np.uint8)
    else:
        world_height = weights[inside] @ np.array(face['p'])[:, 1]
        color = np.column_stack([np.interp(world_height, heights, profiles[role][:, c]) for c in range(3)])
        result[y[inside], x[inside]] = np.clip(np.rint(color), 0, 255).astype(np.uint8)
    painted[y[inside], x[inside]] = True
    count += 1

# Small exterior bleed avoids background fringes along rasterized edges. Window
# holes remain unmapped geometry; no window artwork is copied from the source.
for _ in range(3):
    old = painted.copy()
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        sy, sx = slice(max(0, -dy), min(height, height-dy)), slice(max(0, -dx), min(width, width-dx))
        ty, tx = slice(max(0, dy), min(height, height+dy)), slice(max(0, dx), min(width, width+dx))
        take = old[sy, sx] & ~painted[ty, tx]
        result[ty, tx][take] = result[sy, sx][take]
        painted[ty, tx][take] = True
args.output.parent.mkdir(parents=True, exist_ok=True)
Image.fromarray(result).save(args.output)
report = {'referenceMapping': str(args.reference_mapping), 'referenceTexture': str(args.reference_texture),
          'mapping': str(args.mapping), 'paintedTriangles': count, 'heightProfileStepMetres': .002,
          'roofColorRgb': np.rint(roof).astype(int).tolist(), 'geometryAndUvsChanged': False}
args.output.with_suffix('.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
print(json.dumps(report, indent=2))
