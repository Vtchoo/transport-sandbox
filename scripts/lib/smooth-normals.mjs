/** Angle-weighted corner normals across shared edges below a crease threshold.
 * Geometry and UV arrays remain untouched; only a new normal array is returned.
 */
export function smoothNormals(positions, angleDegrees, tolerance=1e-5) {
  if(positions.length%9)throw new Error('Expected unindexed triangles');
  if(!Number.isFinite(angleDegrees)||angleDegrees<=0||angleDegrees>=180)throw new Error('Smoothing angle must be between 0 and 180 degrees');
  const count=positions.length/3,parents=Array.from({length:count},(_,i)=>i),edges=new Map();
  const faceNormals=[],weights=new Float64Array(count),cosine=Math.cos(angleDegrees*Math.PI/180);
  const root=i=>{while(parents[i]!==i){parents[i]=parents[parents[i]];i=parents[i];}return i;};
  const union=(a,b)=>{a=root(a);b=root(b);if(a!==b)parents[b]=a;};
  const point=i=>positions.slice(i*3,i*3+3);
  const sub=(a,b)=>a.map((v,i)=>v-b[i]);
  const dot=(a,b)=>a.reduce((s,v,i)=>s+v*b[i],0);
  const length=a=>Math.sqrt(dot(a,a));
  const key=p=>p.map(v=>Math.round(v/tolerance)).join(',');
  for(let i=0;i<count;i+=3){
    const p=[point(i),point(i+1),point(i+2)],a=sub(p[1],p[0]),b=sub(p[2],p[0]);
    let normal=[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
    const magnitude=length(normal);normal=magnitude>1e-20?normal.map(v=>v/magnitude):[0,1,0];faceNormals.push(normal);
    for(let c=0;c<3;c++){
      const u=sub(p[(c+1)%3],p[c]),v=sub(p[(c+2)%3],p[c]),denominator=length(u)*length(v);
      weights[i+c]=denominator>1e-20?Math.acos(Math.max(-1,Math.min(1,dot(u,v)/denominator))):0;
      let from=i+c,to=i+(c+1)%3,ka=key(p[c]),kb=key(p[(c+1)%3]);
      if(ka>kb){[ka,kb]=[kb,ka];[from,to]=[to,from];}
      const edge=ka+'|'+kb;if(!edges.has(edge))edges.set(edge,[]);edges.get(edge).push({from,to,face:i/3});
    }
  }
  for(const adjacent of edges.values()){
    // Do not connect non-manifold overlaps or surfaces sharing just one point.
    if(adjacent.length!==2)continue;
    const [a,b]=adjacent;
    if(dot(faceNormals[a.face],faceNormals[b.face])>=cosine){union(a.from,b.from);union(a.to,b.to);}
  }
  const sums=new Map();
  for(let i=0;i<count;i++){
    const r=root(i);if(!sums.has(r))sums.set(r,[0,0,0]);
    const sum=sums.get(r),normal=faceNormals[Math.floor(i/3)];
    for(let c=0;c<3;c++)sum[c]+=normal[c]*weights[i];
  }
  return Array.from({length:count},(_,i)=>{
    const sum=sums.get(root(i)),magnitude=length(sum);
    return magnitude>1e-20?sum.map(v=>v/magnitude):faceNormals[Math.floor(i/3)];
  }).flat();
}
