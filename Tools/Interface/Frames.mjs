// Inspect original Unity ReadPixels frames. No interpolation, color grading or video encoding.
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { strict as assert } from "node:assert";

const width=1280,height=720,size=width*height*3;
const round=n=>Math.round(n*1000)/1000;

function transition(root) {
    const source=path.join(root,"Transition.rgb");
    const count=fs.statSync(source).size/size;
    assert.equal(count,156,"Unexpected number of complete 60 Hz samples");
    let last=Buffer.alloc(size),frame=Buffer.alloc(size);
    const fd=fs.openSync(source,"r");
    const series=[];
    try {
        for(let f=0;f<count;f++) {
            assert.equal(fs.readSync(fd,frame,0,size,null),size);
            let light=0,delta=0,large=0;
            for(let i=0;i<size;i+=3) {
                light+=54*frame[i]+183*frame[i+1]+19*frame[i+2];
                if (!f) continue;
                const change=Math.abs(last[i]-frame[i])+Math.abs(last[i+1]-frame[i+1])+Math.abs(last[i+2]-frame[i+2]);
                delta+=change;
                if (change>180) large++;
            }
            series.push({frame:f, luma:round(light/(256*width*height)), meanDelta:round(delta/size),
                largePct:round(100*large/(width*height))});
            [frame,last]=[last,frame];
        }
    } finally { fs.closeSync(fd); }
    const peak=(key,rows=series)=>rows.reduce((a,b)=>b[key]>a[key]?b:a);
    const cut=series.slice(74,81);
    console.log("Transition", {count,cut,peak:peak("meanDelta"),largestArea:peak("largePct"),
        first:series[0].luma,last:series.at(-1).luma});
    fs.writeFileSync(path.join(root,"Frames.csv"),[Object.keys(series[0]).join(","),
        ...series.map(s=>Object.values(s).join(","))].join("\n")+"\n");
    assert.ok(series.every(f=>f.luma>4 && f.luma<238),"Blank or blown-out frame");
    assert.ok(peak("meanDelta",cut).meanDelta<=.05,"Scene switch visible through cover");
    assert.ok(peak("meanDelta").meanDelta<12 && peak("largePct").largePct<10,"Abrupt frame change");
    assert.ok(series[0].luma>cut[0].luma+10 && series.at(-1).luma>cut[0].luma+10,"Missing scene");
}

function illumination(root) {
    const data={};
    for (const key of ["Baseline","B0","B50","B100"]) {
        // Exclude cards, HUD, status text and the corners, keeping the same central battlefield crop.
        const image=execFileSync("ffmpeg",["-loglevel","error","-i",path.join(root,key+".png"),
            "-frames:v","1","-pix_fmt","rgb24","-f","rawvideo","pipe:1"],{maxBuffer:size*2});
        assert.equal(image.length,size,"A 1280 by 720 test frame is required");
        const bins=new Uint32Array(256);
        let n=0,sum=0,white=0,black=0;
        for (let y=120;y<605;y++) for(let x=300;x<1160;x++) {
            const p=(y*width+x)*3;
            const l=(54*image[p]+183*image[p+1]+19*image[p+2]+128)>>8;
            bins[l]++; sum+=l; n++;
            if (l>=250) white++;
            if (l<=5) black++;
        }
        function q(percent) {
            let left=percent*n;
            for(let i=0;i<256;i++) if ((left-=bins[i])<=0) return i;
        }
        data[key]={avg:round(sum/n),p05:q(.05),median:q(.5),p95:q(.95),
            darkPct:round(100*black/n),whitePct:round(100*white/n)};
    }
    console.table(data);
    assert.ok(data.B50.avg>data.Baseline.avg && data.B0.avg<data.B50.avg && data.B50.avg<data.B100.avg,
        "Brightness does not track slider");
    assert.ok(data.B100.whitePct<1 && data.B0.darkPct<2,"Check highlight or shadow detail");
}

const sources=process.argv.slice(2);
assert.ok(sources.length,"Pass the RailQA paths from Check.ps1 -Transition and/or -Frontier");
for (const source of sources) {
    const root=path.join(source,"Output","Game");
    if (fs.existsSync(path.join(root,"Transition.rgb"))) transition(root);
    else if (fs.existsSync(path.join(root,"Baseline.png"))) illumination(root);
    else throw Error("Missing captures in "+root);
}
