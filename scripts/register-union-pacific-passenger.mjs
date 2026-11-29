import { readFile, writeFile } from 'node:fs/promises';
import { updateArrayEntry } from './lib/update-json-entry.mjs';

const root = new URL('../', import.meta.url);
const cars = [
  ['up-streamlined-coach', 'Union Pacific Streamlined Coach', 4.11, 56000],
  ['up-dome-coach', 'Union Pacific Dome Coach', 4.92, 68000],
  ['up-streamlined-baggage', 'Union Pacific Streamlined Baggage', 4.11, 48000],
];
const catalog = new URL('godot/assets/vehicles/catalog.json', root);
let raw = await readFile(catalog, 'utf8'), previous = 'atsf-pleasure-dome';
for (const [id, name, height, massKg] of cars) {
  const entry = { id, name, kind: id.includes('baggage') ? 'baggage' : 'coach', length: 25.908, bodyLength: 24.054,
    width: 3.048, height, bogieCenters: 18.1356,
    physics: { massKg, powerW: 0, tractiveEffortN: 0, maxSpeedMps: 44.704 },
    gauges: [1435], models: { '1435': `res://assets/vehicles/${id}-1435.tscn` },
    exhausts: [], thumbnail: `res://assets/vehicles/thumbnails/${id}.svg` };
  raw = updateArrayEntry(raw, id, entry, previous); previous = id;
  const windows = id.includes('baggage')
    ? '<path d="M44 27h27v22H44zm69 0h27v22h-27z" fill="#d5a820"/><path d="M49 30h7v6h-7zm11 0h7v6h-7zm58 0h7v6h-7zm11 0h7v6h-7z" fill="#263e49"/>'
    : Array.from({ length: 13 }, (_, i) => `<rect x="${19 + i * 11}" y="29" width="8" height="9" rx="1" fill="#263e49"/>`).join('');
  const dome = id.includes('dome') ? '<path d="M65 23v-9q27-8 54 0v9z" fill="#626970"/><path d="M69 15h46v8H69z" fill="#263e49"/><path d="M78 14v10m9-10v10m9-10v10m9-10v10" stroke="#626970"/>' : '';
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 184 72"><path d="M8 51V25h168v26Z" fill="#eebc26"/><path d="M8 25q84-9 168 0v2H8Z" fill="#626970"/>${dome}${windows}<path d="M8 49h168v5H8Z" fill="#626970"/><path d="M8 27h168M8 48h168" stroke="#b62630"/><text x="92" y="45" font-family="sans-serif" font-size="5" text-anchor="middle" fill="#b62630">UNION PACIFIC</text><g fill="#292c30"><circle cx="30" cy="58" r="6"/><circle cx="46" cy="58" r="6"/><circle cx="138" cy="58" r="6"/><circle cx="154" cy="58" r="6"/></g></svg>\n`;
  await writeFile(new URL(`godot/assets/vehicles/thumbnails/${id}.svg`, root), svg);
}
await writeFile(catalog, raw);
const path = new URL('godot/assets/menu/consists.json', root);
const consist = { id: 'union-pacific-big-boy', gauge: 1435, vehicles: [
  { id: 'up-big-boy' }, { id: 'up-streamlined-baggage' }, { id: 'up-streamlined-coach' },
  { id: 'up-dome-coach' }, { id: 'up-streamlined-coach' },
] };
await writeFile(path, updateArrayEntry(await readFile(path, 'utf8'), consist.id, consist, 'pacific-express'));
console.log('Registered three Union Pacific cars and the Big Boy menu consist.');
