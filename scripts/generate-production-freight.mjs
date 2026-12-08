/** Original generic metre-scale freight scenery for the first native production chain. */
import { mkdir, readFile, writeFile } from 'node:fs/promises';
const root = new URL('../godot/assets/vehicles/', import.meta.url);
const out = new URL('freight/', root); await mkdir(out, { recursive: true });
function scene() {
  const resources = [], nodes = [];
  const materials = new Map();
  const material = (color) => {
    if (materials.has(color)) return materials.get(color);
    const id = 'mat' + materials.size;
    resources.push(`[sub_resource type="StandardMaterial3D" id="${id}"]\nalbedo_color = Color(${color.split(',').map(Number).join(', ')}, 1)\nroughness = 0.8`);
    materials.set(color, id); return id;
  };
  function mesh(name, parent, type, properties, position, color, rotation = null) {
    const id = 'mesh' + resources.length, mat = material(color);
    resources.push(`[sub_resource type="${type}" id="${id}"]\n${properties}\nmaterial = SubResource("${mat}")`);
    nodes.push(`[node name="${name}" type="MeshInstance3D" parent="${parent}"]\nposition = Vector3(${position.join(', ')})\n${rotation ? `rotation = Vector3(${rotation.join(', ')})\n` : ''}mesh = SubResource("${id}")`);
  }
  return { resources, nodes,
    box(name, parent, size, position, color = '.22, .25, .24') { mesh(name, parent, 'BoxMesh', `size = Vector3(${size.join(', ')})`, position, color); },
    wheel(name, x, z) { mesh(name, '.', 'CylinderMesh', 'top_radius = 0.46\nbottom_radius = 0.46\nheight = 0.15\nradial_segments = 16', [x, .46, z], '.38, .41, .40', [0, 0, Math.PI / 2]); },
    text(rootNode, extra = '') { return `[gd_scene load_steps=${resources.length + 1 + (extra ? 1 : 0)} format=3]\n\n${extra}\n\n${resources.join('\n\n')}\n\n${rootNode}\n\n${nodes.join('\n\n')}\n`; }
  };
}
const bogie = scene();
bogie.box('bolster', '.', [2.1, .22, .5], [0, .95, 0]);
for (const side of [-1, 1]) bogie.box('frame_' + side, '.', [.2, .35, 2.5], [side * 1.02, .65, 0]);
for (const z of [-.9, .9]) for (const side of [-1, 1]) bogie.wheel('wheel_' + side + '_' + z, side * .7925, z);
await writeFile(new URL('bogie-1435.tscn', out), bogie.text('[node name="bogie" type="Node3D"]'));
for (const kind of ['flatcar', 'covered-hopper']) {
  const model = scene();
  model.box('underframe', 'body', [2.7, .3, 13.5], [0, 1, 0]);
  for (const sign of [-1, 1]) {
    model.box('coupler_' + sign, 'body', [.25, .2, .6], [0, .95, sign * 7]);
    model.box('endbeam_' + sign, 'body', [3.1, .35, .22], [0, 1.05, sign * 6.7]);
  }
  if (kind === 'flatcar') {
    model.box('deck', 'body', [3, .15, 12.8], [0, 1.225, 0], '.43, .33, .22');
    for (const sign of [-1, 1]) for (let i = -5; i <= 5; i += 2) model.box('tie_' + sign + '_' + i, 'body', [.1, .25, .2], [sign * 1.5, 1.12, i]);
  } else {
    model.box('shell', 'body', [2.85, 2.25, 11.6], [0, 2.55, 0], '.71, .72, .66');
    model.box('roof', 'body', [2.95, .15, 11.8], [0, 3.75, 0], '.57, .59, .55');
    model.box('roof_walk', 'body', [.55, .1, 11.9], [0, 3.88, 0]);
    for (let i = -4; i <= 4; i += 2) {
      model.box('hatch_' + i, 'body', [1, .12, .8], [0, 3.85, i], '.77, .77, .7');
      for (const sign of [-1, 1]) model.box('rib_' + sign + '_' + i, 'body', [.1, 2.3, .1], [sign * 1.45, 2.55, i], '.61, .63, .57');
    }
    for (const z of [-3.6, 0, 3.6]) model.box('discharge_' + z, 'body', [1.5, .5, 2.2], [0, 1.3, z], '.55, .57, .52');
  }
  const header = `[node name="${kind}" type="Node3D"]\n\n[node name="body" type="Node3D" parent="."]\n\n[node name="bogie_0" parent="." instance=ExtResource("bogie")]\nposition = Vector3(0, 0, 4.8)\n\n[node name="bogie_1" parent="." instance=ExtResource("bogie")]\nposition = Vector3(0, 0, -4.8)`;
  await writeFile(new URL(kind + '-1435.tscn', out), model.text(header, '[ext_resource type="PackedScene" path="res://assets/vehicles/freight/bogie-1435.tscn" id="bogie"]'));
}
const catalogPath = new URL('catalog.json', root), catalog = JSON.parse(await readFile(catalogPath, 'utf8'));
const common = { kind: 'freight', length: 14.5, width: 3.25, bogieCenters: 9.6, gauges: [1435], exhausts: [] };
const entries = [
  { ...common, id: 'flatcar', name: 'Generic flatcar', height: 2.5,
    physics: { massKg: 21000, powerW: 0, tractiveEffortN: 0, maxSpeedMps: 27.777777778 },
    models: { '1435': 'res://assets/vehicles/freight/flatcar-1435.tscn' },
    cargo: { capacities: { steel: 60, 'construction-materials': 60, 'christmas-gifts': 2000 }, visual: { bottomY: 1.32, topY: 2.35, bottomWidth: 2.5, topWidth: 2.5, length: 11.5, usableLength: 11.5 } },
    thumbnail: 'res://assets/vehicles/thumbnails/flatcar.svg' },
  { ...common, id: 'covered-hopper', name: 'Generic cement hopper', height: 4,
    physics: { massKg: 24000, powerW: 0, tractiveEffortN: 0, maxSpeedMps: 27.777777778 },
    models: { '1435': 'res://assets/vehicles/freight/covered-hopper-1435.tscn' },
    cargo: { capacities: { cement: 60 } }, thumbnail: 'res://assets/vehicles/thumbnails/covered-hopper.svg' }
];
for (const entry of entries) {
  const at = catalog.findIndex(v => v.id === entry.id); if (at < 0) catalog.push(entry); else catalog[at] = entry;
}
catalog.find(v => v.id === 'open-hopper').cargo.capacities.stone = 70;
await writeFile(catalogPath, JSON.stringify(catalog, null, 2) + '\n');
for (const [id, color, body] of [
  ['flatcar', '#76583a', '<path d="M15 35h150v9H15z"/><path d="M30 32h120" stroke="#a68c65" stroke-width="4"/>'],
  ['covered-hopper', '#b8b9a8', '<path d="M18 12h144v25l-12 9H30l-12-9z"/><path d="M20 12h140M40 14v23m25-23v23m25-23v23m25-23v23m25-23v23" fill="none" stroke="#7e8276"/>']
]) {
  await writeFile(new URL('thumbnails/' + id + '.svg', root), `<svg xmlns="http://www.w3.org/2000/svg" width="180" height="64" viewBox="0 0 180 64"><g fill="${color}" stroke="#303b37" stroke-width="2">${body}<path d="M9 46h162" stroke-width="4"/><g fill="#55605a"><circle cx="32" cy="53" r="7"/><circle cx="56" cy="53" r="7"/><circle cx="124" cy="53" r="7"/><circle cx="148" cy="53" r="7"/></g></g></svg>\n`);
}
console.log('Generated original flatcar, cement hopper and shared 1435 mm bogies.');
