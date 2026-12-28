// node Tools/Performance/Endless.mjs Builds/Perf-A [Builds/Perf-B ...]
import { strict as assert } from 'node:assert';
import fs from 'node:fs';
import path from 'node:path';
import { fieldId,secondId,thirdId } from '../Parity/Versions.mjs';

const folders=process.argv.slice(2);
assert.ok(folders.length,'Pass a completed Measure.ps1 -Endless run');
const columns=['tick','wave','rows','cols','models','shots','cues','expanding','saved'];
let reference;
for (const folder of folders) {
    console.log(folder);
    const text=name=>fs.readFileSync(path.join(folder,name),'utf8').replace(/^\uFEFF/,'').trim();
    const log=text('Verify.log');
    const rounds=+log.match(/^ENDLESS engine=.* rounds=(\d+) tier=1/m)?.[1];
    const final=log.match(/^ENDLESS ok=True frames=(\d+) seconds=([\d.]+) rules=(\S+)/m);
    assert.ok(rounds>=1 && rounds<=20 && final,'Incomplete Windows log');
    assert.ok([fieldId,secondId,thirdId].includes(final[3]),'Unrecognized battle rules');
    const groups=Array.from({length:rounds},()=>({frames:[],memory:[],boundaries:[]}));
    function load(name,header,key) {
        const lines=text(name).split(/\r?\n/);
        assert.equal(lines.shift(),header);
        const columns=header.split(',');
        for (const line of lines) {
            const row=line.split(',');
            assert.ok(row.length===columns.length && row.every(s=>s && Number.isFinite(+s)),'Malformed '+name);
            const obj=Object.fromEntries(columns.map((k,i)=>[k,+row[i]]));
            assert.ok(groups[obj.round-1],'Invalid round');
            groups[obj.round-1][key].push(obj);
        }
        return lines.length;
    }
    const count=load('EndlessFrames.csv','round,frame,tick,wave,rows,cols,models,shots,cues,expanding,saved,gc0,ms','frames');
    assert.equal(count,+final[1]);
    load('EndlessMemory.csv','round,frame,tick,seconds,unityBytes,reservedBytes,monoBytes,workingSet,mesh,material,texture,target,sound','memory');
    const player=log.match(/^BENCHMARK version=(\S+) title=hidden/m)?.[1];
    if (fs.existsSync(path.join(folder,'Boundaries.csv'))) assert.ok(player,'Missing scene visibility check');
    if(player) load('Boundaries.csv','round,frame,tick,cleared,stepMs,requestMs,frameMs,chars','boundaries');
    const reports=text('Waves1.txt');
    assert.ok(reports);
    const scene=log.match(/^ENDLESS engine=.+$/m)[0].replace(/ rounds=\d+/,'')+(player?' title=hidden':'');
    const ref=groups[0];
    if (!reference) reference={reports,scene,rules:final[3],frames:ref.frames,boundaries:ref.boundaries};
    else {
        assert.equal(final[3],reference.rules,'Different battle rules');
        assert.equal(scene,reference.scene,'Different rendering setup');
        assert.ok(reports===reference.reports,'Final reports differ');
        assert.equal(ref.frames.length,reference.frames.length,'Different frame counts');
        for (const [i,frame] of ref.frames.entries())
            for (const key of columns)
                assert.equal(frame[key],reference.frames[i][key],folder+' '+key+' differs at frame '+i);
        assert.equal(ref.boundaries.length,reference.boundaries.length,'Different checkpoint counts');
        for (const [i,point] of ref.boundaries.entries())
            for (const key of ['frame','tick','cleared','chars'])
                assert.equal(point[key],reference.boundaries[i][key],folder+' '+key+' differs at wave '+(i+1));
        console.log('Matches '+folders[0]+' on workload, checkpoints and wave reports.');
    }
    const os=text('Process.csv').split(/\r?\n/);
    assert.equal(os.shift(),'playerMs,workingSet,privateBytes');
    const samples=os.map(line=>line.split(',').map(Number));
    assert.ok(samples.length>1 && samples.every(([ms,working,bytes],i)=>
        ms>(samples[i-1]?.[0]??-1) && working>0 && bytes>0),'Missing or invalid Windows process measurements');
    const mb=bytes=>(bytes/1048576).toFixed(1);
    console.log('Windows samples '+samples.length+' from '+samples[0][0]+' to '+samples.at(-1)[0]+
        ' ms, peak working set '+mb(Math.max(...samples.map(row=>row[1])))+' MiB, peak private bytes '+mb(Math.max(...samples.map(row=>row[2])))+' MiB');
    console.log('round | frames | seconds | FPS | mean | P95 | P99 | max | >1/60s | >25ms | saves | Unity peak/end MiB | Mono peak/end | end meshes/materials/textures/targets/sounds');
    for (const [idx,{frames,memory,boundaries}] of groups.entries()) {
        const round=idx+1, n=frames.length, ref=groups[0].frames;
        const run=log.match(new RegExp('^ENDLESS round='+round+' frames=(\\d+) ticks=(\\d+) cleared=(\\d+) saves=(\\d+) replay=(\\d+)-(\\d+)','m'));
        assert.ok(run && n>0 && n===ref.length && +run[1]===n && +run[2]===+run[6] && +run[5]>0 && +run[5]<+run[6]);
        assert.equal(text('Waves'+round+'.txt'),reports,'Wave report mismatch');
        let saves=0, expansion=0, cues=0, last=0;
        for (const [i,f] of frames.entries()) {
            assert.ok(f.frame===i && f.ms>0 && f.tick>=last && f.tick<=last+1 && (f.tick!==last || f.expanding===1));
            for(const k of columns)
                assert.equal(f[k],ref[i][k],k+' differs on frame '+i);
            last=f.tick;
            saves+=f.saved;
            expansion+=f.expanding;
            cues+=f.cues;
        }
        assert.ok(last===+run[2] && saves===+run[4] && saves>0 && +run[3]>=10 && expansion>0 && cues>0);
        if (player) {
            assert.equal(boundaries.length,+run[3]);
            for (const [i,b] of boundaries.entries()) {
                const frame=frames[b.frame];
                assert.ok(b.cleared===i+1 && frame.saved && b.tick===frame.tick && frame.ms===b.frameMs &&
                    b.stepMs>=0 && b.requestMs>=0 && b.frameMs+.001>=b.stepMs+b.requestMs && b.chars>0);
            }
            const b=boundaries[0];
            console.log(player+' round '+round+' first clear at frame '+b.frame+', step '+b.stepMs+
                ' ms, save request '+b.requestMs+' ms, total '+b.frameMs+' ms, '+b.chars+' checkpoint chars');
        }
        const end=memory.at(-1);
        assert.ok(memory.length===Math.ceil((n-1)/600)+1 && end.frame===n-1);
        for (const [i,m] of memory.entries()) {
            assert.ok(m.frame===Math.min(n-1,i*600) && frames[m.frame].tick===m.tick &&
                m.unityBytes>0 && m.monoBytes>0 && m.reservedBytes>=m.unityBytes && m.seconds>(memory[i-1]?.seconds ?? 0));
        }
        const times=frames.map(f=>f.ms).sort((a,b)=>a-b);
        const mean=times.reduce((a,b)=>a+b,0)/n;
        const p=q=>times[Math.ceil(n*q)-1].toFixed(3);
        const span=k=>[Math.max(...memory.map(m=>m[k])),end[k]].map(x=>(x/1048576).toFixed(1)).join('/');
        console.log([round,n,(end.seconds-memory[0].seconds).toFixed(2),(1000/mean).toFixed(1),mean.toFixed(3),
            p(.95),p(.99),p(1),times.filter(x=>x>1000/60).length,times.filter(x=>x>25).length,saves,span('unityBytes'),span('monoBytes'),
            [end.mesh,end.material,end.texture,end.target,end.sound].join('/')].join(' | '));
    }
    console.log(rounds+' matches, '+count+' frames, '+final[2]+' s. Reports, render workloads and replay checkpoints verified.');
}
