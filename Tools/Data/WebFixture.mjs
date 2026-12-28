// Exercise the local Web project's v1 writer against mock memory. Never opens a browser profile.
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {fileURLToPath,pathToFileURL} from 'node:url'
import {resolve} from 'node:path'

const source=process.argv.slice(2).find(x=>x!=='--print') || fileURLToPath(new URL('../../../../../GG-LF/src/saves.js',import.meta.url))
const api=await import(pathToFileURL(resolve(source)).href)
assert.equal(api.SAVE_STORE_KEY,'gg_lawn_saves_v1')
const store=api.emptyStore()
const first=api.createSave(store,'石榴',{id:'fixture-A',now:112200,progress:{wins:{plant:1},waves:{plant:6}}})
assert.ok(first.ok)
const second=api.createSave(store,'云杉 09',{id:'fixture-B',now:224400,progress:{
    wins:{plant:3,human:2,third:1},fails:{chaos:2},best:{plant:1090,third:780,chaos:12005},waves:{plant:10,chaos:23}}})
assert.ok(second.ok)
second.save.runs.chaos={factionId:'chaos',wave:19,phase:'wave',savedAt:335500}
let json
assert.ok(api.writeStore({setItem(key,text){assert.equal(key,api.SAVE_STORE_KEY);json=text}},store))
assert.equal(api.readStore({getItem:()=>json}).saves[1].runs.chaos.wave,19)
if (process.argv.includes('--print')) console.log(json)
else {
    const expected=readFileSync(new URL('../Interface/WebRecords.json',import.meta.url),'utf8').trim()
    assert.deepEqual(JSON.parse(expected),JSON.parse(json))
    console.log('Verified two Web guardian histories using the local v1 writer')
}
