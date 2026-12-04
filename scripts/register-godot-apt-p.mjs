/** Register native procedural APT-P vehicles; regenerate geometry with --suite=apt-p-author. */
import {readFile,writeFile,mkdir} from 'node:fs/promises';
import {updateArrayEntry} from './lib/update-json-entry.mjs';
const root=new URL('../',import.meta.url),folder=new URL('godot/assets/vehicles/ai/apt-p/',root);
await mkdir(folder,{recursive:true});
const specs=[
  ['dts','driving trailer second',21.44,33700,52,6.68,-10.72],
  ['ts','trailer second',21,24000,72,10.5,-10.5],
  ['trsb','restaurant/buffet second',21,26750,28,10.5,-10.5],
  ['tu','unclassified trailer',21,24150,43,10.5,-10.5],
  ['tf','trailer first',21,24300,47,10.5,-10.5],
  ['tbf','brake trailer first',21.1,31900,25,10.55,-6.85],
  ['motor','non-driving motor',20.4,67500,0,6.5,-6.5]
];
const shared={type:'apt-p-articulated',sharedBogie:true,gap:0},power={type:'apt-p-power-rake',gap:0};
const catalogPath=new URL('godot/assets/vehicles/catalog.json',root);
let raw=await readFile(catalogPath,'utf8');
for(const [code,name,length,mass,seats,front,rear] of specs){
  const id='br-apt-p-'+code,motor=code==='motor',driving=code==='dts',brake=code==='tbf';
  const definition={id,name:'APT-P '+name,aiCreated:false,kind:motor?'locomotive':'coach',length,width:2.72,height:motor?4.70:3.515,
    bogieCenters:front-rear,bodySupports:{front,rear},runningGearWheelRadius:motor?.425:.39,
    physics:{massKg:mass,powerW:motor?2984000:0,tractiveEffortN:motor?165000:0,maxSpeedMps:250/3.6},
    gauges:[1435],models:{1435:`res://assets/vehicles/ai/apt-p/${id}-1435.tscn`},exhausts:[],
    thumbnail:`res://assets/vehicles/ai/apt-p/${id}.svg`,
    connections:{front:driving?{type:'coupler'}:motor?power:shared,rear:motor?{type:'apt-p-motor-pair',gap:0}:brake?power:shared},
    tilt:{maxAngleRadians:Math.PI/20,rateRadiansPerSecond:Math.PI/36,pivotHeight:1.8,compensation:1,
      ...(motor?{stabilizedParts:[{node:'motion_pantograph',position:[0,3.51,-4.5]}]}:{})},
    ...(seats?{cargo:{capacities:{passengers:seats}}}:{})};
  raw=updateArrayEntry(raw,id,definition,JSON.parse(raw).at(-1).id);
  const windows=motor?'<path d="M40 13h17m5 0h17m5 0h17" stroke="#242b30" stroke-width="8"/>':Array.from({length:driving?6:9},(_,i)=>`<rect x="${34+i*8}" y="9" width="6" height="6" rx="1" fill="#263e49"/>`).join('');
  const shell=driving?'M5 23L17 5Q18 3 25 3H117V25H5Z':'M5 6Q5 3 10 3H114Q119 3 119 6V25H5Z';
  const svg=`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 124 34"><path d="${shell}" fill="#c1c5c3"/><path d="M30 7H117V18H30Z" fill="#313b43"/>${windows}<path d="M29 20H117" stroke="#c84135" stroke-width="3"/><path d="M29 18H117" stroke="#ecebe1" stroke-width="1.5"/>${driving?'<path d="M5 23L17 5Q18 3 25 3H32V23Z" fill="#f2c72b"/><path d="M13 13l7-8h9v9Z" fill="#263e49"/>':''}<path d="M19 28h14m61 0h15" stroke="#303638" stroke-width="6"/><circle cx="21" cy="30" r="3" fill="#242b30"/><circle cx="32" cy="30" r="3" fill="#242b30"/><circle cx="95" cy="30" r="3" fill="#242b30"/><circle cx="106" cy="30" r="3" fill="#242b30"/></svg>`;
  await writeFile(new URL(id+'.svg',folder),svg+'\n');
}
await writeFile(catalogPath,raw);
const formation={id:'apt-p',gauge:1435,vehicles:[...specs.map(s=>({id:'br-apt-p-'+s[0]})),...specs.slice().reverse().map(s=>({id:'br-apt-p-'+s[0],reversed:true}))]};
await writeFile(new URL('formation.json',folder),JSON.stringify(formation,null,2)+'\n');
const soundPath=new URL('godot/assets/audio/trains/sounds.json',root);
const sounds=JSON.parse(await readFile(soundPath,'utf8'));
sounds.vehicles['br-apt-p-motor']={...sounds.vehicles['tgv-sud-est-power'],engineProfile:'electric'};
// Reuse the current electric profile provisionally; dedicated APT recordings can replace it.
delete sounds.vehicles['br-apt-p-dts'];
await writeFile(soundPath,JSON.stringify(sounds,null,2)+'\n');
console.log('Registered seven AI-tagged APT-P vehicles and the 14-car reference formation.');
