// node Tools/Performance/CompareCrowd.mjs Builds/Perf-A [Builds/Perf-B ...] [--pixels] [--medians]
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';

const pixels=process.argv.includes('--pixels');
const medians=process.argv.includes('--medians');
const dirs=process.argv.slice(2).filter(v=>v!=='--pixels' && v!=='--medians');
if (!dirs.length) throw Error('Pass at least one -Crowd output directory.');
if (new Set(dirs.map(dir=>fs.realpathSync(dir))).size!==dirs.length) throw Error('Repeated measurement directory');
if (pixels && dirs.length<2) throw Error('--pixels needs at least two captured rounds');
const originals=[];
const groups=new Map();
const labels=['流畅','均衡','精细'];
function comparePixels(dir,name,tier) {
  // Exclude the HUD, sky and water. Read a fixed 400x460 interior around the enemy ranks.
  const frame=execFileSync('ffmpeg',['-v','error','-i',path.join(dir,name+'.png'),
    '-f','rawvideo','-pix_fmt','rgb24','-frames:v','1','pipe:1'],{maxBuffer:4*1024*1024});
  if(frame.length!==1280*720*3) throw Error('Unexpected image dimensions in '+dir);
  const base=originals[tier];
  if (!base) { originals[tier]=frame; return; }
  let total=0,n=0,changed=0;
  for (let y=160;y<620;y++) for (let x=560;x<960;x++) {
    const i=(1280*y+x)*3;
    const d=Math.abs(frame[i]-base[i])+Math.abs(frame[i+1]-base[i+1])+Math.abs(frame[i+2]-base[i+2]);
    n++; total+=d; if(d>60) changed++;
  }
  console.log(name+' enemy area mean channel delta '+(total/n/3).toFixed(3)+', sum over 60 '+(100*changed/n).toFixed(3)+'%');
}
let system, reference;
for (const dir of dirs) {
  const log=fs.readFileSync(path.join(dir,'Verify.log'),'utf8');
  const info=log.match(/^CROWD engine=.+$/m)?.[0];
  const version=log.match(/^BENCHMARK version=(\S+) title=hidden/m)?.[1];
  if (medians && (!version || !info?.includes('title=hidden'))) throw Error('Need a player with the scene check in '+dir);
  if (!info || system && info!==system) throw Error('Different graphics or simulation settings in '+dir);
  if (!system) {
    console.log(system=info);
    console.log('Run | quality | FPS | mean ms | P95 | P99 | over 16.67 | logic | view | CPU | GPU | Unity MiB | managed MiB | CPU samples | GPU samples');
  }
  for (const tier of [0,1,2]) {
    const name='Crowd'+tier;
    const keys='frame,ms,logicMs,viewMs,cpuMs,gpuMs,models,projectiles,cues,gc,unityBytes,monoBytes,enemies'.split(',');
    const lines=fs.readFileSync(path.join(dir,name+'.csv'),'utf8').trim().split(/\r?\n/);
    if (lines.shift().replace(/^\uFEFF/,'')!==keys.join(',') || lines.length!==600) throw Error('Incomplete '+name);
    const rows=lines.map((line,i)=>{
      const v=line.split(',');
      // Unity writes its raw double even when an optional frame timer has no usable value.
      const invalid=(value,j)=>!value || (!Number.isFinite(+value) &&
        !(['cpuMs','gpuMs'].includes(keys[j]) && ['NaN','Infinity','-Infinity'].includes(value)));
      if (v.length!==keys.length || v.some(invalid)) throw Error('Invalid sample '+i);
      const r=Object.fromEntries(keys.map((k,i)=>[k,+v[i]]));
      if (r.frame!==i || r.ms<=0 || r.enemies<1000 || r.models<r.enemies) throw Error('Invalid workload at '+i);
      for (const key of ['models','enemies','projectiles','cues'])
        if (reference && r[key]!==reference[i][key]) throw Error(dir+' '+name+' mismatch '+key+' at '+i);
      return r;
    });
    reference??=rows;
    if (!rows.some(r=>r.projectiles>0) || !rows.some(r=>r.cues>0)) throw Error('No attacks');
    if (pixels) comparePixels(dir,name,tier);
    const avg=k=>rows.reduce((sum,r)=>sum+r[k],0)/rows.length;
    const mb=k=>Math.max(...rows.map(r=>r[k]))/1048576;
    const t=rows.map(r=>r.ms).sort((a,b)=>a-b);
    const p=q=>t[Math.ceil(q*t.length)-1];
    // Unity may return missing samples or a broken timestamp. Keep every Stopwatch frame.
    const duration=rows.reduce((s,r)=>s+r.ms,0);
    const timing=k=>{
      const values=rows.map(r=>r[k]).filter(ms=>ms>0 && ms<=duration);
      return {n:values.length,ms:values.length ? values.reduce((s,v)=>s+v,0)/values.length : NaN};
    };
    const cpu=timing('cpuMs'),gpu=timing('gpuMs');
    const metrics=[1000/avg('ms'),avg('ms'),p(.95),p(.99),t.filter(x=>x>1000/60).length,
      avg('logicMs'),avg('viewMs'),cpu.ms,gpu.ms,mb('unityBytes'),mb('monoBytes'),cpu.n,gpu.n];
    console.log([path.basename(dir),labels[tier],...format(metrics)].join(' | '));
    if (medians) {
      const key=version+' | '+labels[tier];
      if (!groups.has(key)) groups.set(key,[]);
      groups.get(key).push(metrics);
    }
  }
}
function format(metrics) {
  return metrics.map((v,i)=>!Number.isFinite(v) ? 'n/a' : i===4 || i>=11 ? v : v.toFixed(i===0 || i>=9 ? 1 : 3));
}
if (medians) {
  console.log('Medians per independent run. Slow frames and timer sample counts are totals.');
  console.log('Version | quality | runs | FPS | mean ms | P95 | P99 | over 16.67 | logic | view | CPU | GPU | Unity MiB | managed MiB | CPU samples | GPU samples | FPS range');
  for (const [key,runs] of groups) {
    if (runs.length<2) throw Error('Need at least two measurements for '+key);
    const middle=runs[0].map((_,i)=>{
      if (i===4 || i>=11) return runs.reduce((sum,row)=>sum+row[i],0);
      if (runs.some(row=>!Number.isFinite(row[i]))) return NaN;
      const values=runs.map(row=>row[i]).sort((a,b)=>a-b);
      return (values[Math.floor((values.length-1)/2)]+values[Math.floor(values.length/2)])/2;
    });
    const fps=runs.map(row=>row[0]);
    console.log([key,runs.length,...format(middle),Math.min(...fps).toFixed(1)+'–'+Math.max(...fps).toFixed(1)].join(' | '));
  }
}
