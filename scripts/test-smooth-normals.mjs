import assert from 'node:assert/strict';
import {smoothNormals} from './lib/smooth-normals.mjs';
const dot=(a,b)=>a.reduce((s,n,i)=>s+n*b[i],0);
const angle=20*Math.PI/180;
// Two roof facets sharing an edge, with duplicated vertices as at a UV seam.
const positions=[0,0,0, 1,0,0, 0,0,1, 1,0,0, 0,0,0, 0,Math.sin(angle),-Math.cos(angle)];
const preserved=[...positions];
const flat=smoothNormals(positions,10),smooth=smoothNormals(positions,45);
assert.deepEqual(positions,preserved,'Positions remain untouched');
assert.equal(smooth.length,positions.length,'Vertex count is unchanged');
assert.ok(dot(flat.slice(0,3),flat.slice(9,12))<.99,'Creases above threshold remain hard');
assert.ok(dot(smooth.slice(0,3),smooth.slice(12,15))>.999999,'Corresponding shared-edge corners smooth across duplicated vertices');
assert.ok(dot(smooth.slice(3,6),smooth.slice(9,12))>.999999,'Both shared-edge endpoints use consistent normals');
for(let i=0;i<smooth.length;i+=3)assert.ok(Math.abs(Math.hypot(...smooth.slice(i,i+3))-1)<1e-10,'Normals remain unit length');
const corner=[0,0,0, 1,0,0, 0,0,1, 0,0,0, 0,0,1, 0,1,0];
const hard=smoothNormals(corner,45);
assert.ok(Math.abs(dot(hard.slice(0,3),hard.slice(9,12)))<1e-10,'90-degree body corners remain hard');
console.log('Smooth normals: shared UV-seam edges, angle threshold, sharp corners and unchanged geometry PASS');
