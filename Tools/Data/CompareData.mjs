// node Tools/Data/CompareData.mjs [trusted local Web data.js]
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { createHash } from 'node:crypto';
import { generate } from './extract_game_data.mjs';

const root = fileURLToPath(new URL('../../',import.meta.url));
const source = path.resolve(process.argv[2] || path.join(root,'../../../GG-LF/src/data.js'));
const d = await import(pathToFileURL(source));
const read = name => fs.readFileSync(path.join(root,'Assets/Sim',name),'utf8').replaceAll('\r\n','\n');
const actual = read('GameData.cs'), expected = generate(d);
const rules = read('Canonical/CampaignRun.cs');
const hash = s => createHash('sha256').update(s).digest('hex');
const errors = [];
function check(table,id,where) {
  if (!Object.hasOwn(table,id)) errors.push(where+' -> '+id);
}
for (const [key,f] of Object.entries(d.FACTIONS))
  for (const id of f.cards) check(d.CARDS,id,key);
for (const [key,c] of Object.entries(d.CARDS)) {
  check(d.FACTIONS,c.faction,key);
  for (const id of c.requires || []) check(d.CARDS,id,key);
}
for (const w of d.WAVES)
  for (const entry of w.entries) check(d.ENEMIES,entry.type,'wave '+w.id);
for (const id of [...Object.values(d.FACTION_ELITES),...d.CHAOS_ELITE_TYPES,d.LATE_ELITE])
  check(d.ENEMIES,id,'elite');
if (!rules.includes('DataHash = "'+hash(actual)+'"')) errors.push('Check data hash and replay compatibility');
const differences = [];
const web = expected.split('\n'), unity = actual.split('\n');
for (let i=0; i<Math.max(web.length,unity.length); i++)
  if (web[i] !== unity[i]) differences.push({line:i+1,web:web[i],unity:unity[i]});
const report = {source,webHash:hash(expected),unityHash:hash(actual),
  factions:Object.keys(d.FACTIONS).length,cards:Object.keys(d.CARDS).length,
  enemies:Object.keys(d.ENEMIES).length,mods:Object.keys(d.MODS).length,waves:d.WAVES.length,
  errors,changedLines:differences.length};
const builds = path.join(root,'Builds');
fs.mkdirSync(builds,{recursive:true});
const folder = fs.mkdtempSync(path.join(builds,'Data-'));
fs.writeFileSync(path.join(folder,'GameData.cs'),expected);
fs.writeFileSync(path.join(folder,'diff.json'),JSON.stringify({...report,differences},null,2));
console.log(folder,report);
if (differences.length || errors.length) process.exitCode = 1;
