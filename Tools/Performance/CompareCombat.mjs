// node Tools/Performance/CompareCombat.mjs Builds/Perf-before Builds/Perf-after
import fs from 'node:fs';
import path from 'node:path';

function read(dir) {
  const lines = fs.readFileSync(path.join(dir,'Frames.csv'),'utf8').trim().split(/\r?\n/);
  const keys = lines.shift().replace(/^\uFEFF/,'').split(',');
  const data = lines.map((line,i) => {
    const cols = line.split(',');
    const result = {};
    for (const key of keys) {
      const v = cols.shift();
      if (!v || (key !== 'phase' && !Number.isFinite(+v))) throw Error(dir+' invalid sample '+i);
      result[key] = key === 'phase' ? v : +v;
    }
    return result;
  });
  const log = fs.readFileSync(path.join(dir,'Verify.log'),'utf8');
  const settings = log.match(/^COMBAT Unity=.*$/m)?.[0];
  if (!settings || !['campaign','expand','dense'].every(name =>
    log.includes('COMBAT '+name+' n='+data.filter(r => r.phase === name).length+' ')))
    throw Error(dir+' missing or incomplete measurement');
  const archive=path.join(dir,'Waves.txt');
  const report=fs.existsSync(archive) ? fs.readFileSync(archive,'utf8') : '';
  if (settings.includes('rules=field-') && !report) throw Error('Missing wave report in '+dir);
  return {data,settings,report};
}

function stats(rows) {
  const ms = rows.map(r => r.frameMs).sort((a,b) => a-b);
  const percentile = p => ms[Math.ceil(p*ms.length)-1].toFixed(3);
  const average = key => (rows.reduce((n,r) => n+r[key],0)/rows.length).toFixed(3);
  const peak = key => Math.max(...rows.map(r => r[key]));
  return {
    frames:ms.length,mean:average('frameMs'),p95:percentile(.95),p99:percentile(.99),max:percentile(1),
    over33:ms.filter(v => v>1000/30).length,logic:average('logicMs'),view:average('viewMs'),
    save:average('saveMs'),maxSave:peak('saveMs').toFixed(3),
    unityMiB:(peak('unityBytes')/1048576).toFixed(2),managedMiB:(peak('managedBytes')/1048576).toFixed(2)
  };
}

const paths = process.argv.slice(2);
if (paths.length!==2) throw Error('Supply the before and after measurement directories');
const [before,after] = paths.map(read);
if (before.settings !== after.settings || before.data.length !== after.data.length)
  throw Error('Different configurations or frame counts');
if (before.report!==after.report) throw Error('Different campaign wave reports');
for (const [i,row] of before.data.entries()) {
  const next = after.data[i];
  for (const name of ['phase','wave','tick','models','projectiles','cues'])
    if (row[name] !== next[name]) throw Error('Sample '+i+' differs at '+name);
  if ((row.saveMs>0) !== (next.saveMs>0)) throw Error('Save timing differs at sample '+i);
}
console.log(before.settings);
for (const [i,run] of [before,after].entries()) {
  console.log(paths[i]);
  const rows = run.data;
  const byPhase = Object.fromEntries(['campaign','expand','dense'].map(phase =>
    [phase,stats(rows.filter(r => r.phase === phase))]));
  const saves = rows.filter(r => r.saveMs>0);
  console.table({...byPhase,saveFrames:stats(saves)});
  console.log('First deployment',rows.find(r=>r.phase==='campaign' && r.models>0));
  console.log('Settlement',saves.at(-1));
  console.log('Slowest frame',rows.reduce((x,y) => x.frameMs>y.frameMs ? x : y));
}
