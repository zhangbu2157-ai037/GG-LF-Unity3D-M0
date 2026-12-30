// Static verification of the exact LFMA v1 stream read by BlenderLibrary.cs.
// This runs in parity checks even on a machine without Unity or Blender.
import { strict as assert } from 'node:assert';
import fs from 'node:fs';
import path from 'node:path';

export function verifyBlenderArt(root) {
    const load=name=>fs.readFileSync(path.join(root,name));
    const manifest=load('Assets/Game/CardInsignia.cs').toString().match(/"[a-z_]+"/g).map(JSON.parse);
    const rendered=load('ArtSource/Portraits.txt').toString().trim().split(/\r?\n/);
    assert.deepEqual(rendered,manifest,'Re-render the current card order');
    function image(folder,name,width,height) {
        const png=load(folder+'/'+name+'.png');
        assert.equal(png.toString('ascii',1,4),'PNG',name);
        assert.deepEqual([png.readUInt32BE(16),png.readUInt32BE(20)],[width,height],name);
    }
    for(const name of ['Foundry','Lagoon']) assert.ok(load('ArtSource/'+name+'.blend').length>0,name);
    image('ArtSource','Cover',1440,820);
    image('ArtSource','Leaf',256,256);
    image('ArtSource','Portraits',2048,1536);
    const art='Assets/Resources/Art';
    for (const name of ['Limestone','Basalt','Flow','Canopy','Breath','FlareMasks']) image(art,name,512,512);
    for (const group of ['plant','human','third','chaos']) image(art,'Mark_'+group,128,128);
    image(art,'Keycap',256,96);
    image(art,'Console',320,284);
    const reference=new Map();
    for (const model of JSON.parse(load('Tools/Art/Blender/Sockets.json')).models) {
        reference.set(model.id,model.joints);
        if(model.id.startsWith('multi_shooter_')) reference.set(model.id+'_dual',model.joints);
    }
    const props=['cursor','masonry','tablet','base','arch','fern','reeds','trail','moss','vine','lotus',
        'cliff_0','cliff_1','cliff_2','cliff_3','crest_plant','crest_human','crest_third','crest_chaos',
        'mote','seed','round','blight'];
    const data=load('Assets/Resources/Art/Foundry.bytes');
    assert.equal(data.toString('ascii',0,4),'LFMA');
    assert.equal(data.readUInt16LE(4),1);
    const count=data.readUInt16LE(6);
    assert.equal(count,2*reference.size+props.length);
    let offset=8;
    const byte=()=>data.readUInt8(offset++);
    const label=()=>{
        const n=byte();
        assert.ok(n>0 && n<128);
        const text=data.toString('utf8',offset,offset+n);
        offset+=n;
        return text;
    };
    const sizes=new Map();
    for(let i=0;i<count;i++){
        const name=label();
        assert.ok(!sizes.has(name),name+' is duplicated');
        const base=name.replace(/_lod$/,'');
        const joints=reference.get(base);
        assert.ok(joints || props.includes(name),name);
        const end=offset+4+data.readUInt32LE(offset);
        offset+=4;
        const bones=byte();
        const vertices=data.readUInt16LE(offset), indices=data.readUInt32LE(offset+2);
        offset+=6;
        sizes.set(name,vertices);
        assert.equal(bones,joints?.length ?? 0,name);
        assert.ok(vertices>2 && indices>0 && indices%3===0,name);
        for(const j of joints ?? []) {
            assert.equal(label(),j.name,name);
            assert.equal(data.readInt8(offset++),j.parent,name);
            assert.equal(byte(),j.code,name);
            for(const x of [j.pivot.x,j.pivot.y,j.pivot.z,j.axis.x,j.axis.y,j.axis.z,j.phase]){
                assert.ok(Math.abs(data.readFloatLE(offset)-x)<.00001,name+' bind point '+j.name);
                offset+=4;
            }
        }
        assert.equal(offset+vertices*19+indices*2,end,name);
        const weighted=new Set();
        for(let j=0;j<vertices;j++,offset+=19){
            const p=offset;
            if (!data.readUIntLE(p+9,3) || !data[p+12]) assert.fail(name+' missing pigment or visibility at '+j);
            if (data[p+16]>=Math.max(1,bones) || data[p+17]>=Math.max(1,bones) || data[p+18]>127)
                assert.fail(name+' invalid weight at '+j);
            weighted.add(data[p+16]);
            if (data[p+18]) weighted.add(data[p+17]);
            const normal=data.readInt8(p+6)**2+data.readInt8(p+7)**2+data.readInt8(p+8)**2;
            if (normal<15800 || normal>16450) assert.fail(name+' invalid normal at '+j);
        }
        for(let j=0;j<bones;j++)
            assert.ok(weighted.has(j) || joints[j].name==='Anchor',name+' unused joint '+joints[j].name);
        for(let j=0;j<indices;j++,offset+=2)
            if (data.readUInt16LE(offset)>=vertices) assert.fail(name+' invalid triangle at '+j);
    }
    assert.equal(offset,data.length);
    for(const name of reference.keys()){
        assert.ok(sizes.get(name)>sizes.get(name+'_lod'),name+' missing or oversized LOD');
        if(name.endsWith('_dual')) assert.ok(sizes.get(name)>sizes.get(name.slice(0,-5)),name);
    }
    for(const name of props) assert.ok(sizes.has(name),name);
    console.log('Blender: '+reference.size+' paired meshes, '+props.length+' scene meshes, '+manifest.length+' portraits.');
}
