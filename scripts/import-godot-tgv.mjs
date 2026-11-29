/** Import the manual TGV UV Workshop body with the game's existing TGV bogies. */
import {readFile,writeFile,mkdir,copyFile,access} from 'node:fs/promises';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';
import assert from 'node:assert/strict';
import {updateArrayEntry} from './lib/update-json-entry.mjs';
import {materialRole} from './lib/material-role.mjs';
import {smoothNormals} from './lib/smooth-normals.mjs';

const root=new URL('../',import.meta.url),require=createRequire(new URL('web/package.json',root));
const THREE=await import(pathToFileURL(require.resolve('three')).href);
const vehicle=process.argv.find(a=>a.startsWith('--vehicle='))?.slice(10)??'power';
assert.ok(['power','coach-end','coach-intermediate'].includes(vehicle),'Unknown TGV vehicle type');
const intermediate=vehicle==='coach-intermediate',coach=vehicle!=='power';
const vehicleId=intermediate?'tgv-sud-est-intermediate-coach-sketchup':coach?'tgv-sud-est-end-coach-sketchup':'tgv-sud-est-power-sketchup';
const version=process.argv.find(a=>a.startsWith('--version='))?.slice(10)??(coach?'v0':'v2');
assert.match(version,/^v\d+$/,'Version must be v followed by digits');
const kit=new URL(`.files/tgv/uv-paint-only/${intermediate?'coach_intermediate/':`${coach?'coach_end/':''}${version}/`}`,root);
const stem=intermediate?'tgv_coach_intermediate':coach?'tgv_coach_end':'tgv_power_car';
const source=new URL(`${stem}_${version}-uv.glb`,kit),mappingBytes=await readFile(new URL(`${stem}_${version}-uv-map.json`,kit));
const mapping=JSON.parse(mappingBytes);
const settingsPath=new URL('generated/import-settings.json',kit);
let settings={};try{settings=JSON.parse(await readFile(settingsPath,'utf8'));}catch(error){if(error.code!=='ENOENT')throw error;}
const smoothOption=process.argv.find(a=>a.startsWith('--smooth-angle='));
const smoothAngle=smoothOption?Number(smoothOption.slice(15)):(settings.smoothAngleDegrees??0);
assert.ok(Number.isFinite(smoothAngle)&&smoothAngle>=0&&smoothAngle<180,'Smooth angle must be 0 (disabled) or below 180 degrees');
const target=new URL(`godot/assets/vehicles/${vehicleId}-1435.glb`,root);
const bogieSource=new URL('.files/tgv/uv-paint-only/v0/default-tgv-bogies-source.glb',root);
try{await access(bogieSource);}catch{await copyFile(new URL('godot/assets/vehicles/ai/tgv/tgv-sud-est-power-1435.glb',root),bogieSource);}
const texture=new URL('generated/tgv-sud-est-orange.png',kit),png=await readFile(texture);
assert.equal(png.subarray(1,4).toString(),'PNG');assert.equal(png.readUInt32BE(16),4096);assert.equal(png.readUInt32BE(20),4096);
const readGlb=async path=>{
  const bytes=await readFile(path);assert.equal(bytes.readUInt32LE(0),0x46546c67);
  const count=bytes.readUInt32LE(12),json=JSON.parse(bytes.subarray(20,20+count)),binary=bytes.subarray(28+count);
  const sizes={SCALAR:1,VEC2:2,VEC3:3,VEC4:4};
  const types={5120:['getInt8',1],5121:['getUint8',1],5122:['getInt16',2],5123:['getUint16',2],5125:['getUint32',4],5126:['getFloat32',4]};
  const data=new DataView(binary.buffer,binary.byteOffset,binary.byteLength);
  function attribute(id){
    const a=json.accessors[id],v=json.bufferViews[a.bufferView],n=sizes[a.type],[method,bytes]=types[a.componentType];
    assert.ok(!a.sparse,'Sparse accessors need explicit expansion');
    return Array.from({length:a.count},(_,i)=>Array.from({length:n},(_,c)=>{
      let value=data[method]((v.byteOffset||0)+(a.byteOffset||0)+i*(v.byteStride||bytes*n)+c*bytes,true);
      if(a.normalized&&a.componentType!==5126){const max=2**(bytes*8-(a.componentType===5120||a.componentType===5122?1:0))-1;value=Math.max(-1,value/max);}return value;
    }));
  }
  const nodes=new Map();
  function visit(id,parent){const node=json.nodes[id],local=node.matrix?new THREE.Matrix4().fromArray(node.matrix):new THREE.Matrix4().compose(new THREE.Vector3(...(node.translation||[0,0,0])),new THREE.Quaternion(...(node.rotation||[0,0,0,1])),new THREE.Vector3(...(node.scale||[1,1,1])));const world=parent.clone().multiply(local);nodes.set(id,{node,world});for(const child of node.children||[])visit(child,world);}
  for(const id of json.scenes[json.scene||0].nodes)visit(id,new THREE.Matrix4());
  return {json,binary,bytes,attribute,nodes};
};
const authored=await readGlb(source),defaults=await readGlb(bogieSource);
const json={asset:{version:'2.0',generator:'Transport Sandbox TGV body importer'},scene:0,scenes:[{nodes:[0]}],nodes:[{name:vehicleId,children:[]}],meshes:[],materials:[],accessors:[],bufferViews:[],samplers:[{magFilter:9729,minFilter:9987,wrapS:33071,wrapT:33071}],textures:[{sampler:0,source:0}]};
const blocks=[];let byteLength=0;
function view(buffer,target){const pad=(4-byteLength%4)%4;if(pad){blocks.push(Buffer.alloc(pad));byteLength+=pad;}const id=json.bufferViews.length;json.bufferViews.push({buffer:0,byteOffset:byteLength,byteLength:buffer.length,...(target?{target}:{})});blocks.push(buffer);byteLength+=buffer.length;return id;}
function attribute(values,size){const data=new Float32Array(values),a={bufferView:view(Buffer.from(data.buffer),34962),componentType:5126,count:data.length/size,type:size===3?'VEC3':'VEC2'};if(size===3){a.min=[Infinity,Infinity,Infinity];a.max=[-Infinity,-Infinity,-Infinity];for(let i=0;i<data.length;i++){a.min[i%3]=Math.min(a.min[i%3],data[i]);a.max[i%3]=Math.max(a.max[i%3],data[i]);}}json.accessors.push(a);return json.accessors.length-1;}
json.images=[{bufferView:view(png),mimeType:'image/png',name:'TGV Sud-Est orange'}];
const materials=new Map(),groups=new Map(),bounds=new THREE.Box3(),decalTextures=new Map();
// The authored origin is at the bogie midpoint, .945 m behind the coupling-envelope midpoint.
// Normalize only the datum, preserving every real dimension and asymmetric support position.
const originShift=intermediate?0:coach?1.5725:.945,halfSupports=coach?9.35:7,front=halfSupports-originShift,rear=-halfSupports-originShift;
const report={version,source:source.pathname,mappingSha256:createHash('sha256').update(mappingBytes).digest('hex'),paintedTriangles:0,solidTriangles:0,skippedDegenerate:0,defaultBogieTriangles:0,letteringTriangles:0,bogies:[],sourceSha256:createHash('sha256').update(authored.bytes).digest('hex'),textureSha256:createHash('sha256').update(png).digest('hex'),authoredOriginShift:originShift};
function decalTexture(index){
  if(!decalTextures.has(index)){
    const im=defaults.json.images[defaults.json.textures[index].source],v=defaults.json.bufferViews[im.bufferView];
    const image=json.images.length;json.images.push({bufferView:view(defaults.binary.subarray(v.byteOffset||0,(v.byteOffset||0)+v.byteLength)),mimeType:im.mimeType});
    decalTextures.set(index,json.textures.length);json.textures.push({sampler:0,source:image});
  }return decalTextures.get(index);
}
function material(source,painted,hardware=false,lettering=false){
  const factor=source.pbrMetallicRoughness?.baseColorFactor||[1,1,1,1],name=lettering?'decal-fixed':painted?'TGV paintable panels':materialRole(source.name||'material');
  // Preserve the procedural TGV's actual wheel/frame colours and PBR settings.
  // A semantic metal-dark name would cause VehicleMaterials to replace them.
  const out=hardware?{...structuredClone(source),name:source.name||'original-tgv-bogie'}:{name,pbrMetallicRoughness:{baseColorFactor:painted?[1,1,1,1]:factor,metallicFactor:0,roughnessFactor:.45,...(painted?{baseColorTexture:{index:0}}:{}),...(lettering?{baseColorTexture:{index:decalTexture(source.pbrMetallicRoughness.baseColorTexture.index)}}:{})},...(lettering?{alphaMode:'BLEND'}:{}),...(source.doubleSided?{doubleSided:true}:{})};
  const key=JSON.stringify(out);if(!materials.has(key)){materials.set(key,json.materials.length);json.materials.push(out);}return materials.get(key);
}
function part(name,z=0){const id=json.nodes.length;json.nodes.push({name,translation:[0,0,z],children:[]});json.nodes[0].children.push(id);return id;}
function triangles(asset,ids,parent,transform,kind='body'){
  const hardware=kind==='bogie',lettering=kind==='lettering';
  for(const id of ids){const {node,world}=asset.nodes.get(id);if(node.mesh===undefined)continue;
    const matrix=transform.clone().multiply(world),normalMatrix=new THREE.Matrix3().getNormalMatrix(matrix);
    for(const primitive of asset.json.meshes[node.mesh].primitives){if((primitive.mode??4)!==4)continue;
      const a=primitive.attributes,positions=asset.attribute(a.POSITION),normals=a.NORMAL===undefined?null:asset.attribute(a.NORMAL),uv=a.TEXCOORD_0===undefined?null:asset.attribute(a.TEXCOORD_0);
      const indices=primitive.indices===undefined?positions.map((_,i)=>i):asset.attribute(primitive.indices).flat();
      const sourceMaterial=asset.json.materials[primitive.material]||{},painted=!hardware&&!lettering&&/^paint(?:\s*\/|$|-)/i.test(sourceMaterial.name||'');
      const mi=material(sourceMaterial,painted,hardware,lettering),key=`${parent}/${mi}`;
      if(!groups.has(key))groups.set(key,{parent,material:mi,positions:[],normals:[],uv:[],textured:painted||lettering,smooth:painted});const group=groups.get(key);
      for(let i=0;i<indices.length;i+=3){
        const order=indices.slice(i,i+3);if(matrix.determinant()<0)[order[1],order[2]]=[order[2],order[1]];
        const points=order.map(v=>new THREE.Vector3(...positions[v]).applyMatrix4(matrix)),cross=points[1].clone().sub(points[0]).cross(points[2].clone().sub(points[0]));
        if(cross.lengthSq()<1e-28){report.skippedDegenerate++;continue;}
        const expected=normals?new THREE.Vector3(...normals[order[0]]).applyMatrix3(normalMatrix):cross;
        if(cross.dot(expected)<0){[order[1],order[2]]=[order[2],order[1]];[points[1],points[2]]=[points[2],points[1]];}
        for(let c=0;c<3;c++){group.positions.push(...points[c].toArray());group.normals.push(...(normals?new THREE.Vector3(...normals[order[c]]).applyMatrix3(normalMatrix).normalize():cross.clone().normalize()).toArray());
          if(painted||lettering){assert.ok(uv,'Every textured triangle must have UVs');const [u,v]=uv[order[c]];group.uv.push(u,painted?1-v:v);}if(!hardware&&!lettering)bounds.expandByPoint(points[c]);}
        report[lettering?'letteringTriangles':hardware?'defaultBogieTriangles':painted?'paintedTriangles':'solidTriangles']++;
      }
    }
  }
}
const body=part('body');triangles(authored,[...authored.nodes.keys()],body,new THREE.Matrix4().makeTranslation(0,0,-originShift));
for(const [name,station] of [['bogie_0',front],['bogie_1',rear]]){
  const entry=[...defaults.nodes.entries()].find(([,v])=>v.node.name===name);assert.ok(entry,`Default ${name} required`);
  const [id,sourcePart]=entry,ids=[];const descend=i=>{ids.push(i);for(const child of defaults.json.nodes[i].children||[])descend(child);};descend(id);
  const origin=new THREE.Vector3().setFromMatrixPosition(sourcePart.world);report.bogies.push({name,station,sourceOrigin:origin.toArray()});
  triangles(defaults,ids,part(name,station),new THREE.Matrix4().makeTranslation(-origin.x,-origin.y,-origin.z),'bogie');
}
// Retain the old signs only where the underlying side is outside the paint map.
// Newer exports paint those panels directly, and must not get duplicate logos.
report.atlasSideLettering=[];
for(const [id,entry] of defaults.nodes){if(coach||!entry.node.name?.startsWith('lettering_'))continue;
  const origin=new THREE.Vector3().setFromMatrixPosition(entry.world),side=Math.sign(origin.x);
  const signPoint=new THREE.Vector3(side*1.407,2.15,-6.5),closest=new THREE.Vector3();
  const mapped=mapping.faces.some(f=>f.uv&&new THREE.Triangle(...f.p.map(p=>new THREE.Vector3(...p))).closestPointToPoint(signPoint,closest).distanceToSquared(signPoint)<1e-6);
  report.atlasSideLettering.push({side,mapped});if(mapped)continue;
  const signTransform=new THREE.Matrix4().makeTranslation(side*1.409,2.15,-6.5-originShift)
    .multiply(new THREE.Matrix4().makeScale(1,2,5)).multiply(new THREE.Matrix4().makeTranslation(-origin.x,-origin.y,-origin.z));
  triangles(defaults,[id],body,signTransform,'lettering');
}
assert.equal(report.paintedTriangles,mapping.faces.filter(f=>f.uv).length,'Every manually mapped paint triangle survives');
assert.ok(report.defaultBogieTriangles>0);assert.equal(report.paintedTriangles+report.solidTriangles+report.skippedDegenerate,mapping.faces.length,'Body triangles accounted for');
report.smoothing={angleDegrees:smoothAngle,changedCorners:0};
for(const group of groups.values()){
  if(!group.positions.length)continue;
  if(group.smooth&&smoothAngle>0){
    const normals=smoothNormals(group.positions,smoothAngle);
    for(let i=0;i<normals.length;i+=3)if(Math.hypot(...normals.slice(i,i+3).map((n,c)=>n-group.normals[i+c]))>1e-4)report.smoothing.changedCorners++;
    group.normals=normals;
  }
  const attrs={POSITION:attribute(group.positions,3),NORMAL:attribute(group.normals,3)};if(group.textured)attrs.TEXCOORD_0=attribute(group.uv,2);const mesh=json.meshes.length;json.meshes.push({primitives:[{attributes:attrs,material:group.material,mode:4}]});json.nodes[group.parent].children.push(json.nodes.length);json.nodes.push({name:`surface_${mesh}`,mesh});
}
const pad=(4-byteLength%4)%4;if(pad){blocks.push(Buffer.alloc(pad));byteLength+=pad;}json.buffers=[{byteLength}];
const binary=Buffer.concat(blocks),jb=Buffer.from(JSON.stringify(json)),jpad=Buffer.concat([jb,Buffer.alloc((4-jb.length%4)%4,32)]),header=Buffer.alloc(20),bh=Buffer.alloc(8);
header.writeUInt32LE(0x46546c67);header.writeUInt32LE(2,4);header.writeUInt32LE(28+jpad.length+binary.length,8);header.writeUInt32LE(jpad.length,12);header.writeUInt32LE(0x4e4f534a,16);bh.writeUInt32LE(binary.length);bh.writeUInt32LE(0x004e4942,4);
const catalogPath=new URL('godot/assets/vehicles/catalog.json',root),raw=await readFile(catalogPath,'utf8'),original=JSON.parse(raw).find(v=>v.id===(coach?'tgv-sud-est-coach':'tgv-sud-est-power'));assert.ok(original);
const textureName=intermediate?'intermediate-coach-orange.png':coach?'end-coach-orange.png':'orange.png';
const definition={...structuredClone(original),id:vehicleId,name:intermediate?'TGV intermediate coach':coach?'TGV end coach':'TGV',models:{'1435':`res://assets/vehicles/${vehicleId}-1435.glb`},length:intermediate?18.700:coach?21.845:22.150,bodyLength:bounds.max.z-bounds.min.z,width:bounds.max.x-bounds.min.x,height:bounds.max.y,bogieCenters:halfSupports*2,bodySupports:{front,rear},runningGearWheelRadius:.46,liveryMaterial:'TGV paintable panels',liveries:[{id:'orange',name:'Sud-Est orange',texture:`res://assets/vehicles/liveries/tgv-sud-est/${textureName}`}],connections:{front:{type:intermediate?'tgv-pse-articulated':coach?'tgv-pse-power-rake':'coupler',gap:coach?0:.12,...(intermediate?{sharedBogie:true}:{})},rear:{type:coach?'tgv-pse-articulated':'tgv-pse-power-rake',gap:0,...(coach?{sharedBogie:true}:{})}}};
// The retired reference supplies dimensions/physics, never provenance for handmade imports.
definition.aiCreated=false;
await mkdir(new URL('godot/assets/vehicles/liveries/tgv-sud-est/',root),{recursive:true});
await writeFile(target,Buffer.concat([header,jpad,bh,binary]));await copyFile(texture,new URL(`godot/assets/vehicles/liveries/tgv-sud-est/${textureName}`,root));
let catalogOutput=updateArrayEntry(raw,definition.id,definition,original.id);
if(coach&&!intermediate){
  const power=JSON.parse(catalogOutput).find(v=>v.id==='tgv-sud-est-power-sketchup');
  if(power)catalogOutput=updateArrayEntry(catalogOutput,power.id,{...power,connections:{front:{type:'coupler'},rear:{type:'tgv-pse-power-rake',gap:0}}});
}
await writeFile(catalogPath,catalogOutput);
const soundsPath=new URL('godot/assets/audio/trains/sounds.json',root),soundsRaw=await readFile(soundsPath,'utf8'),sounds=JSON.parse(soundsRaw);
if(!coach){
const profile=sounds.vehicles[original.id];assert.ok(profile,'Original TGV sound profile required');
const entry=JSON.stringify(profile,null,2).split('\n').map((s,i)=>i?'    '+s:s).join('\n');
const existing=new RegExp(`    "${definition.id}": \\{[^}]*\\}`);
const soundEntry=`    "${definition.id}": ${entry}`;
const nextSounds=existing.test(soundsRaw)?soundsRaw.replace(existing,soundEntry):soundsRaw.replace(/(    "tgv-sud-est-power": \{[^}]*\})/,`$1,\n${soundEntry}`);
assert.ok(JSON.parse(nextSounds).vehicles[definition.id]);await writeFile(soundsPath,nextSounds);
}
report.bounds={min:bounds.min.toArray(),max:bounds.max.toArray()};report.bodySupports=definition.bodySupports;report.placementLength=definition.length;
await writeFile(new URL('generated/godot-import-report.json',kit),JSON.stringify(report,null,2)+'\n');console.log(JSON.stringify(report,null,2));
if(smoothOption)await writeFile(settingsPath,JSON.stringify({...settings,smoothAngleDegrees:smoothAngle},null,2)+'\n');

