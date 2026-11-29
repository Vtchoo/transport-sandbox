"""Render a textured vehicle GLB from seven views and measure UV seam colour differences."""
from pathlib import Path
import argparse
import json
from io import BytesIO
import struct
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / '.tmp/uv-tools'))
import numpy as np
from PIL import Image, ImageDraw, ImageFont

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--model', type=Path, required=True)
parser.add_argument('--texture', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True)
args = parser.parse_args()
output = args.output
output.mkdir(parents=True, exist_ok=True)
data = args.model.read_bytes()
length = struct.unpack_from('<I', data, 12)[0]
gltf = json.loads(data[20:20+length])
binary = data[28+length:]
textures = {0: np.asarray(Image.open(args.texture).convert('RGBA'))}
for i, entry in enumerate(gltf.get('textures', [])):
    if i == 0: continue
    image = gltf['images'][entry['source']]
    v = gltf['bufferViews'][image['bufferView']]
    textures[i] = np.asarray(Image.open(BytesIO(binary[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']])).convert('RGBA'))

def accessor(index):
    a = gltf['accessors'][index]; v = gltf['bufferViews'][a['bufferView']]
    types = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}
    count = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]
    dtype=np.dtype(types[a['componentType']])
    return np.ndarray((a['count'],count),dtype=dtype,buffer=binary,
                      offset=v.get('byteOffset',0)+a.get('byteOffset',0),
                      strides=(v.get('byteStride',count*dtype.itemsize),dtype.itemsize)).copy()

triangles, texcoords, colors, painted, texture_ids, vertex_normals = [], [], [], [], [], []
def visit(index, parent):
    node = gltf['nodes'][index]
    local = np.array(node.get('matrix', np.eye(4).T.flatten())).reshape(4, 4).T
    if 'matrix' not in node:
        x,y,z,w=node.get('rotation',[0,0,0,1])
        local[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
                              [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
                              [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])@np.diag(node.get('scale',[1,1,1]))
        local[:3,3]=node.get('translation',[0,0,0])
    world = parent @ local
    if 'mesh' in node:
        for primitive in gltf['meshes'][node['mesh']]['primitives']:
            if primitive.get('mode',4) != 4: continue
            a = primitive['attributes']; p = accessor(a['POSITION'])
            p = (np.column_stack((p, np.ones(len(p)))) @ world.T)[:, :3]
            indices = accessor(primitive['indices']).flatten() if 'indices' in primitive else np.arange(len(p))
            t = p[indices].reshape(-1, 3, 3)
            if 'NORMAL' in a:
                n = accessor(a['NORMAL']) @ np.linalg.inv(world[:3, :3])
                n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-15)
                n = n[indices].reshape(-1, 3, 3)
            else:
                normal = np.cross(t[:, 1]-t[:, 0], t[:, 2]-t[:, 0])
                normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-15)
                n = np.repeat(normal[:, None, :], 3, axis=1)
            vertex_normals.extend(n)
            m = gltf['materials'][primitive['material']]
            info=m.get('pbrMetallicRoughness',{}).get('baseColorTexture')
            uses = 'TEXCOORD_0' in a and info is not None
            uv = accessor(a['TEXCOORD_0'])[indices].reshape(-1, 3, 2) if uses else np.zeros((len(t), 3, 2))
            if uses:
                transform_uv=info.get('extensions',{}).get('KHR_texture_transform',{})
                uv=uv*np.array(transform_uv.get('scale',[1,1]))
                angle=transform_uv.get('rotation',0);c,s=np.cos(angle),np.sin(angle)
                uv=uv@np.array([[c,s],[-s,c]])+np.array(transform_uv.get('offset',[0,0]))
            color = m['pbrMetallicRoughness'].get('baseColorFactor', [1, 1, 1, 1])[:3]
            color = {'metal-stainless': [.77, .79, .80], 'metal-dark': [.16, .18, .20], 'glass-tinted': [.10, .19, .24]}.get(m.get('name'), color)
            triangles.extend(t); texcoords.extend(uv); colors.extend([color]*len(t)); painted.extend([uses]*len(t))
            texture_ids.extend([info['index'] if uses else -1]*len(t))
    for child in node.get('children', []): visit(child, world)
for node in gltf['scenes'][gltf['scene']]['nodes']: visit(node, np.eye(4))
triangles, texcoords, colors, painted = map(np.asarray, (triangles, texcoords, colors, painted))
vertex_normals = np.asarray(vertex_normals)


def sample(uv, index=0, alpha=False):
    texture = textures[index]
    x = np.clip(uv[..., 0]*(texture.shape[1]-1), 0, texture.shape[1]-1).astype(int)
    y = np.clip(uv[..., 1]*(texture.shape[0]-1), 0, texture.shape[0]-1).astype(int)
    return texture[y, x, 3 if alpha else slice(0,3)].astype(float)

# Compare independently mapped copies of the same physical edge, sampled slightly
# inside each triangle to avoid measuring the background rather than the surface.
edges = {}
for ti in np.flatnonzero(painted):
    tri, uv = triangles[ti], texcoords[ti]
    for a, b in ((0, 1), (1, 2), (2, 0)):
        va, vb = tuple(np.round(tri[a], 4)), tuple(np.round(tri[b], 4))
        ua, ub = uv[a], uv[b]
        if va > vb: va, vb, ua, ub = vb, va, ub, ua
        edges.setdefault((va, vb), []).append((ti, ua, ub, uv.mean(axis=0)))
seams = []
for edge, entries in edges.items():
    if len(entries) != 2: continue
    a, b = entries
    if np.max(np.abs(np.array(a[1:3])-np.array(b[1:3]))) < 1e-5: continue
    distance = np.linalg.norm(np.array(edge[1])-edge[0])
    if distance < .15: continue
    t = np.linspace(.10, .90, 11)[:, None]
    def points(entry): return (entry[1]*(1-t)+entry[2]*t)*.985+entry[3]*.015
    difference = np.linalg.norm(sample(points(a))-sample(points(b)), axis=1)
    seams.append({'edge': [list(p) for p in edge], 'lengthMetres': float(distance),
                  'meanColorDifference': float(difference.mean()), 'maxColorDifference': float(difference.max())})
seams.sort(key=lambda s: -s['meanColorDifference']*s['lengthMetres'])
(output/'seams.json').write_text(json.dumps(seams, indent=2)+'\n')

width, height = 1400, 600
views = [('left-front', [-22, 8, 25], [0, 2.1, 0], 58), ('right-front', [22, 8, 25], [0, 2.1, 0], 58),
         ('left', [-25, 2.2, 0], [0, 2.2, 0], 58), ('right', [25, 2.2, 0], [0, 2.2, 0], 58),
         ('front', [0, 2.4, 30], [0, 2.2, 0], 105), ('rear', [0, 2.4, -30], [0, 2.2, 0], 105),
         ('roof', [0, 30, .001], [0, 2.2, 0], 58)]
sheet = Image.new('RGB', (width*2, height*4), '#252c34')
font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 26)
for vi, (name, eye, target, scale) in enumerate(views):
    eye, target = np.array(eye), np.array(target)
    forward = target-eye; forward /= np.linalg.norm(forward)
    right = np.cross(forward, [1, 0, 0] if name == 'roof' else [0, 1, 0]); right /= np.linalg.norm(right)
    up = np.cross(right, forward)
    basis = np.array([right, up, forward]).T
    screen = np.full((height, width, 3), [37, 44, 52], dtype=np.uint8)
    depth = np.full((height, width), np.inf)
    hits = np.full((height, width), -1, dtype=int)
    for ti, tri in enumerate(triangles):
        projected = (tri-target) @ basis
        xy = projected[:, :2]*[scale, -scale]+[width/2, height/2]
        lo = np.maximum(np.floor(xy.min(axis=0)).astype(int), [0, 0])
        hi = np.minimum(np.ceil(xy.max(axis=0)).astype(int), [width-1, height-1])
        if np.any(hi < lo): continue
        a, b = xy[1]-xy[0], xy[2]-xy[0]; det = a[0]*b[1]-a[1]*b[0]
        if abs(det) < 1e-8: continue
        yy, xx = np.mgrid[lo[1]:hi[1]+1, lo[0]:hi[0]+1]
        p = np.stack((xx+.5-xy[0, 0], yy+.5-xy[0, 1]), axis=-1)
        s = (p[..., 0]*b[1]-p[..., 1]*b[0])/det
        t = (a[0]*p[..., 1]-a[1]*p[..., 0])/det
        weights = np.stack((1-s-t, s, t), axis=-1)
        z = weights @ projected[:, 2]
        visible = (weights.min(axis=-1) >= -1e-6) & (z < depth[yy, xx])
        normal = weights @ vertex_normals[ti]
        normal /= np.maximum(np.linalg.norm(normal, axis=-1, keepdims=True), 1e-15)
        shade = .78+.22*abs(normal @ np.array([.3, .8, .52]))
        if painted[ti]: visible &= sample(weights @ texcoords[ti],texture_ids[ti],alpha=True)>127
        c = sample(weights @ texcoords[ti],texture_ids[ti]) if painted[ti] else colors[ti]*255
        c = np.broadcast_to(np.asarray(c*shade[..., None], dtype=np.uint8), (*xx.shape, 3))
        screen[yy[visible], xx[visible]] = c[visible]; depth[yy[visible], xx[visible]] = z[visible]
        hits[yy[visible], xx[visible]] = ti
    image = Image.fromarray(screen); ImageDraw.Draw(image).text((20, 14), name, font=font, fill='white')
    image.save(output/f'{name}.png'); sheet.paste(image, ((vi%2)*width, (vi//2)*height))
sheet.save(output/'review-sheet.png')
print(f'Review: {output}; {len(seams)} paired UV seams, {int(painted.sum())} painted triangles')
