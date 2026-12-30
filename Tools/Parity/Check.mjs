// Local project consistency and deterministic output verification. Never refresh the reference here.
import { strict as assert } from 'node:assert';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createHash } from 'node:crypto';
import { verifyBlenderArt } from '../Art/Blender/Validate.mjs';
import { playerVersion,fingerprint,field,fieldId,archivedId,secondId,thirdId } from './Versions.mjs';

const root=fileURLToPath(new URL('../../',import.meta.url));
const read=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'').replace(/\r/g,'');
const digest=s=>createHash('sha256').update(s).digest('hex');
const expected=JSON.parse(read(path.join(root,'Tools/Parity/Expected.json')));
const [name,source]=process.argv.slice(2);
if (name==='checkpoints') {
    const doc=read(path.join(root,'docs/SAVES.md'));
    const archive=read(path.join(source,'Stress.log'));
    const rows=[...doc.matchAll(/^\| (旧版混沌|本体共生|本体方舟|本体观测|本体混沌) \| ([0-9,]+) \| ([0-9,]+) \|$/gm)];
    const modes=['chaos 2-'+fingerprint,...['plant','human','third','chaos'].map(key=>key+' '+fieldId)];
    const labels=['旧版混沌','本体共生','本体方舟','本体观测','本体混沌'];
    assert.deepEqual(rows.map(row=>row[1]),labels,'Review the save stress table and protocol order');
    const lines=archive.split('\n').filter(Boolean);
    for (const [i,mode] of modes.entries()) {
        assert.equal(lines.shift(),mode,'Unexpected replay version or missing run for '+labels[i]);
        for (let wave=10;wave<=100;wave+=10) {
            const match=lines.shift()?.match(/^wave=(\d+) ticks=\d+ chars=\d+$/);
            assert.equal(+match?.[1],wave,'Missing checkpoint interval for '+labels[i]);
        }
        const [ticks,peak]=rows[i].slice(2).map(value=>value.replaceAll(',',''));
        assert.equal(lines.shift(),'PASS ticks='+ticks+' peakBase64Chars='+peak+' reports=32',
            labels[i]+' differs from docs/SAVES.md');
    }
    assert.equal(lines.length,0,'Unexpected output after the last checkpoint');
    console.log('All five 101-wave runs match the documented tick counts, maximum lengths and saved reports.');
    process.exit(0);
}
if (name) {
    assert.ok(Object.hasOwn(expected,name) && source,'Pass a suite name and its Builds directory');
    const version=name.startsWith('first-') ? archivedId : name.startsWith('second-') ? secondId :
        name.startsWith('third-') ? thirdId : fieldId;
    if (expected[name]['Layers.csv']) {
        assert.equal(read(path.join(source,'Layers.rules')).trim(),version,name+' layer test used a different battle version');
    }
    if (expected[name]['games.csv']) {
        assert.ok(read(path.join(source,'research.txt')).startsWith('Rules '+version+' '),name+' was run under different battle rules');
    }
    for(const [file,ref] of Object.entries(expected[name])) {
        const data=read(path.join(source,file));
        assert.equal(data.trimEnd().split('\n').length-1,ref.rows,name+'/'+file+' row count');
        assert.equal(digest(data),ref.sha256,name+'/'+file+' changed. Inspect the per-wave data and intended rules before accepting a new reference.');
    }
    console.log(name+' matches the archived sample ('+Object.keys(expected[name]).length+' files).');
    process.exit(0);
}

let links=0,tables=0;
const docs=[path.join(root,'README.md'),...fs.readdirSync(path.join(root,'docs')).filter(x=>x.endsWith('.md')).map(x=>path.join(root,'docs',x))];
const units=[
    ['Sim','GeneGear.Sim',[]],
    ['View','GeneGear.View',['GeneGear.Sim']],
    ['Game','GeneGear.Game',['GeneGear.Sim','GeneGear.View']],
    ['Tests','GeneGear.RigTests',['GeneGear.Game','GeneGear.Sim','GeneGear.View']]
];
for(const [dir,name,references] of units) {
    const file=path.join(root,'Assets',dir,name+'.asmdef');
    const definition=JSON.parse(read(file));
    assert.equal(definition.name,name);
    assert.deepEqual([...definition.references].sort(),references,'Review assembly dependencies for '+name);
    if(dir==='Tests') {
        assert.ok(definition.optionalUnityReferences.includes('TestAssemblies'));
        assert.equal(definition.autoReferenced,false,'Production must not load the test assembly');
    }
    assert.ok(read(docs[0]).includes(name+'.asmdef'),'Quick start is missing '+name);
}
function slug(s) {
    return s.toLowerCase().replace(/[^\p{L}\p{M}\p{N}_ -]/gu,'').replace(/ /g,'-');
}
for (const file of docs) {
    const markdown=read(file);
    let columns=0,row=0;
    for(const [number,line] of markdown.split('\n').entries()) {
        if (!/^\|.*\|\s*$/.test(line)) {
            assert.ok(row!==1,file+':'+number+' missing table divider');
            row=0;
            continue;
        }
        const cells=line.replaceAll('\\|','').split('|').slice(1,-1);
        if (!row) { columns=cells.length; tables++; }
        const where=file+':'+(number+1);
        assert.equal(cells.length,columns,where+' inconsistent column count');
        const divider=cells.every(cell=>/^\s*:?-+:?\s*$/.test(cell));
        assert.equal(divider,row===1,where+' misplaced or missing table divider');
        row++;
    }
    for(const match of markdown.matchAll(/\[[^\]\n]*\]\(([^)\n]+)\)/g)) {
        const [target,anchor]=decodeURI(match[1]).split('#');
        if (/^https?:\/\//i.test(target)) continue;
        const dest=target?path.resolve(path.dirname(file),target):file;
        // The archived 2D design reference belongs to the adjacent project, not the shipped tree.
        if(target==='../../../GG-LF-Unity-M0/docs/ROADMAP.md' && !fs.existsSync(dest)) continue;
        assert.ok(fs.existsSync(dest),file+' missing '+target);
        if (anchor && dest.endsWith('.md')) {
            const headings=[...read(dest).matchAll(/^#+\s+(.+)$/gm)].map(x=>slug(x[1]));
            assert.ok(headings.includes(anchor),file+' missing '+match[1]);
        }
        links++;
    }
}
const guids=new Map();
// JsonUtility persists actions as numbers. Verify the documented IDs against
// the declaration and the payload fields actually consumed by every dispatcher.
const runSource=read(path.join(root,'Assets/Sim/Canonical/CampaignRun.cs'));
const actionEnum=runSource.match(/public enum Action\s*\{([^}]+)\}/);
assert.ok(actionEnum,'CampaignRun.Action not found');
const actions=actionEnum[1].split(',').map(s=>s.trim()).filter(Boolean);
const contracts=[...read(path.join(root,'docs/SAVES.md')).matchAll(/^\| (\d+) \| `(\w+)` \| ([^|]+) \| .+ \|$/gm)];
assert.equal(contracts.length,actions.length,'Update the saved command table');
const coverage=read(path.join(root,'docs/CONSISTENCY.md'));
assert.ok(coverage.includes('列出 '+actions.length+' 个指令编号'),'Stale command count in CONSISTENCY.md');
const tests=[...coverage.matchAll(/^\| \[(\w+Tests)\]\(\.\.\/Assets\/Tests\/\1\.cs\) \| (\d+) \| /gm)];
const fixtures=fs.readdirSync(path.join(root,'Assets/Tests')).filter(x=>x.endsWith('Tests.cs'));
assert.deepEqual(tests.map(x=>x[1]+'.cs').sort(),fixtures.sort(),'Update the test groups in CONSISTENCY.md');
const totalTests=tests.reduce((sum,row)=>sum+Number(row[2]),0);
assert.ok(read(path.join(root,'docs/ROADMAP-3D.md')).includes('核对 '+tests.length+' 组 '+totalTests+' 项'),
    'Update the Play Mode total in ROADMAP-3D.md');
assert.equal(new Set(contracts.map(row=>row[1])).size,contracts.length,'Duplicate action code');
assert.equal(new Set(contracts.map(row=>row[2])).size,contracts.length,'Duplicate command');
for(const [,index,name,args] of contracts) {
    assert.ok(actions.some(action=>action.replace(/\s+/g,'')===name+'='+index),'Mismatched action ID '+name);
    const dispatch=runSource.match(new RegExp('case Action\\.'+name+':\\s*return\\s+([^;]+);'));
    assert.ok(dispatch,'Missing action handler '+name);
    const fields=new Set([...dispatch[1].matchAll(/\bc\.(\w+)/g)].map(m=>m[1]));
    assert.deepEqual([...fields].sort(),args==='—'?[]:args.split(' ').sort(),'Stale command arguments for '+name);
}
let sounds=0;
function assets(dir) {
    for(const child of fs.readdirSync(dir,{withFileTypes:true})) {
        const file=path.join(dir,child.name);
        if(child.name.startsWith('.')) continue;
        if(child.name.endsWith('.meta')) {
            assert.ok(fs.existsSync(file.slice(0,-5)),'Orphan '+file);
            continue;
        }
        const guid=read(file+'.meta').match(/^guid: ([0-9a-f]{32})$/m)?.[1];
        assert.ok(guid,'Missing guid for '+file);
        assert.ok(!guids.has(guid),'Shared guid for '+file+' and '+guids.get(guid));
        guids.set(guid,file);
        if(child.isDirectory()) assets(file);
        else if (/^Sfx.+\.wav$/.test(child.name)) {
            const bytes=fs.readFileSync(file);
            assert.equal(bytes.toString('ascii',0,4),'RIFF');
            assert.equal(bytes.toString('ascii',8,12),'WAVE');
            assert.equal(bytes.readUInt32LE(4),bytes.length-8);
            const fmt=bytes.indexOf('fmt ')+8;
            assert.ok(fmt>=20 && bytes.includes(Buffer.from('data')));
            assert.equal(bytes.readUInt16LE(fmt),1,'Expected PCM');
            assert.equal(bytes.readUInt16LE(fmt+2),1,'Expected mono');
            assert.equal(bytes.readUInt32LE(fmt+4),32000,'Sample rate');
            sounds++;
        }
    }
}
assets(path.join(root,'Assets'));
assert.equal(sounds,5);
verifyBlenderArt(root);
const deck=fs.readFileSync(path.join(root,'Assets/Resources/Art/DeckAtlas.png'));
assert.deepEqual([deck.readUInt32BE(16),deck.readUInt32BE(20)],[1024,768]);
const data=read(path.join(root,'Assets/Sim/GameData.cs'));
assert.equal(digest(data),fingerprint,'Web migration data drifted from CampaignRun.DataHash');
assert.ok(read(path.join(root,'docs/DATA-CHECK.md')).includes(fingerprint));
assert.ok(read(path.join(root,'README.md')).includes('**'+playerVersion+'**'),'Update the player version in the quick start');
for(const file of ['README.md','docs/ROADMAP-3D.md','docs/CAMPAIGN.md','docs/SPACE-LAB.md','docs/SAVES.md'])
    assert.ok(read(path.join(root,file)).includes('`'+field+'`'),'Missing current battle rules in '+file);
for(const file of ['docs/PLAYTEST.md','docs/FIELD-GUIDE.md'])
    assert.ok(read(path.join(root,file)).includes(fieldId),'Regenerate '+file+' with the current rules');
console.log('Windows '+playerVersion+', new battles '+field+', reference samples '+Object.values(expected).reduce((total,table)=>total+Object.keys(table).length,0));
console.log(docs.length+' guides, '+tables+' tables, '+links+' local references, '+contracts.length+' commands, '+guids.size+' asset GUIDs, '+sounds+' sounds and game data checked.');
