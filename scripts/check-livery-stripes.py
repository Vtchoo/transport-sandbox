"""Measure two ivory stripe intervals on both physical sides of a manual UV map."""
import argparse
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / '.tmp/uv-tools'))
import numpy as np
from PIL import Image

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--mapping', type=Path, required=True)
parser.add_argument('--texture', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True)
parser.add_argument('--stations', type=float, nargs='+', default=[-8, 0, 9])
parser.add_argument('--tolerance', type=float, default=.02, help='Maximum side-to-side stripe boundary difference, metres')
args = parser.parse_args()
mapping = json.loads(args.mapping.read_text(encoding='utf-8'))
texture = np.asarray(Image.open(args.texture).convert('RGB'))
heights = np.arange(.9, 3.1, .002)
measurements = []
for station in args.stations:
    sides = {}
    for side in (-1, 1):
        outside = np.full(len(heights), -np.inf)
        colors = np.zeros((len(heights), 3), dtype=np.uint8)
        for face in mapping['faces']:
            if not face.get('uv'):
                continue
            points = np.array(face['p'])
            matrix = np.column_stack((points[1, 1:]-points[0, 1:], points[2, 1:]-points[0, 1:]))
            if abs(np.linalg.det(matrix)) < 1e-8:
                continue
            relative = np.column_stack((heights-points[0, 1], np.full(len(heights), station-points[0, 2])))
            st = relative @ np.linalg.inv(matrix).T
            weights = np.column_stack((1-st.sum(axis=1), st))
            x = (weights @ points)[:, 0]*side
            visible = (weights.min(axis=1) >= -1e-6) & (x > .7) & (x > outside)
            uv = weights[visible] @ np.array(face['uv'])
            px = np.clip(np.rint(uv[:, 0]*(texture.shape[1]-1)).astype(int), 0, texture.shape[1]-1)
            py = np.clip(np.rint((1-uv[:, 1])*(texture.shape[0]-1)).astype(int), 0, texture.shape[0]-1)
            colors[visible] = texture[py, px]
            outside[visible] = x[visible]
        white = (colors.min(axis=1) > 190) & np.isfinite(outside)
        edges = np.diff(np.r_[False, white, False].astype(int))
        intervals = [[float(heights[a]), float(heights[min(b, len(heights)-1)])]
                     for a, b in zip(np.flatnonzero(edges == 1), np.flatnonzero(edges == -1))
                     if (b-a)*.002 >= .05]
        if len(intervals) != 2:
            raise SystemExit(f'Station {station}, side {side}: expected two measurable ivory stripes, found {intervals}')
        sides[str(side)] = intervals
    difference = float(np.max(np.abs(np.array(sides['-1'])-np.array(sides['1']))))
    measurements.append({'stationMetres': station, 'stripeHeightIntervalsMetres': sides, 'maximumBoundaryDifferenceMetres': difference})
maximum = max(m['maximumBoundaryDifferenceMetres'] for m in measurements)
report = {'texture': str(args.texture), 'mapping': str(args.mapping), 'samplingStepMetres': .002,
          'toleranceMetres': args.tolerance, 'maximumBoundaryDifferenceMetres': maximum,
          'passed': maximum <= args.tolerance, 'measurements': measurements}
args.output.parent.mkdir(parents=True, exist_ok=True)
args.output.write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
print(f"{'PASS' if report['passed'] else 'FAIL'}: maximum stripe-height difference {maximum:.3f} m (limit {args.tolerance:.3f} m)")
raise SystemExit(0 if report['passed'] else 1)
