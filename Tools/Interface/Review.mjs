// Package a portable visual review from the actual Windows QA runs. No Unity
// project, save, input fixture, log, or source file is copied to the review.
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here=path.dirname(fileURLToPath(import.meta.url));
const root=path.resolve(here,"../..");
const builds=fs.realpathSync(path.join(root,"Builds"));
const read=name=>fs.readFileSync(name,"utf8");
const version=read(path.join(root,"ProjectSettings/ProjectSettings.asset")).match(/^  bundleVersion: ([0-9.]+)\s*$/m)[1];
const argv=process.argv.slice(2);
assert.ok(argv.length===4 || argv.length===5,
    "Pass the Transition+Heads+Field, RecordSpace, Frontier, Crowd and optional PackageQA directories in that order.");
const inputs=["Assets","Packages"].flatMap(dir=>fs.readdirSync(path.join(root,dir),{recursive:true,withFileTypes:true})
    .filter(entry=>entry.isFile()).map(entry=>path.relative(root,path.join(entry.parentPath,entry.name))));
const files=new Map();
const hashes=[];
const digest=data=>createHash("sha256").update(data).digest("hex");
function readStage(arg,i) {
    const dir=fs.realpathSync(arg);
    const name=path.basename(dir);
    assert.equal(path.dirname(dir),builds);
    assert.match(name,i===3 ? /^Perf-[a-f0-9]{8}$/ : /^RailQA-[a-f0-9]{8}$/);
    for (const file of inputs)
        assert.ok(fs.readFileSync(path.join(root,file)).equals(fs.readFileSync(path.join(dir,file))),name+" has an older copy of "+file);
    const log=read(path.join(dir,"Verify.log"));
    assert.doesNotMatch(log,/Exception|Shader error|FRONTIER fail|RAIL ok=False|SPACE ok=False|ReadPixels was/);
    return {name,dir,log,index:i};
}
const stages=argv.slice(0,4).map(readStage);
const [rail,space,front,crowd]=stages;
const artwork={name:"Blender · ArtSource",dir:path.join(root,"ArtSource"),index:5};
let launcher;
if (argv[4]) {
    const dir=fs.realpathSync(argv[4]);
    const name=path.basename(dir);
    assert.equal(path.dirname(dir),builds);
    assert.match(name,/^PackageQA-[a-f0-9]{8}$/);
    for (const file of ["草坪碎片启动器.exe", ...["Game","View","Sim"].map(x=>"Game/LawnFragments_Data/Managed/GeneGear."+x+".dll")])
        assert.ok(fs.readFileSync(path.join(dir,"Bundle",file)).equals(fs.readFileSync(path.join(builds,"Windows",file))),file);
    const launches=["check","check-enter","play---check"].map(entry=>{
        const match=read(path.join(dir,entry,"Verify.log")).match(/^Launcher timing .*brightness=(\d+) version=(\S+)/m);
        assert.ok(match && match[2]===version,entry);
        return match[1];
    });
    assert.equal(new Set(launches).size,1);
    launcher={name,dir:path.join(dir,"preview"),index:4};
    stages.push(launcher);
}
for (const token of ["CHECK rail=True","HEADS count=7 mask=127","FIELD overlap=","CAMERA check=True"])
    assert.ok(rail.log.includes(token),token);
for (const key of ["Touch pin,","Minimap moving","Minimap live","CORNER 1024x768","CORNER 1440x600","CORNER 1280x720"])
    assert.ok(rail.log.split(/\r?\n/).some(line=>line.startsWith(key+" ") && line.endsWith("=True")),key);
assert.ok((rail.log.match(/^RAIL ok=True /gm)??[]).length>=29,"Incomplete list interaction checks");
assert.ok((rail.log.match(/^CORNER .*clear=True/gm)??[]).length>=3,"Missing corner samples");
assert.match(space.log,/SPACE ok=True frames=\d+ pick=True closure=True/);
const waves=[...space.log.matchAll(/^SPACE wave (\d+) start frame (\d+)/gm)];
assert.deepEqual(waves.map(m=>Number(m[1])),[1,2,3]);
for (const token of ["FRONTIER remains transfer=1 salvage=1 warehouse=2","FRONTIER embargo paid=2",
    "FRONTIER side gates ports=8 active=6 silent=2","FRONTIER ok=True mobs=16"])
    assert.ok(front.log.includes(token),token);
assert.match(crowd.log,/SHADOW .*ok=True/);
assert.match(rail.log,/PICKUPS visible=3 after=0/);
assert.match(rail.log,/HEADS count=7 mask=127 seeds=[1-9]/);
assert.deepEqual([...crowd.log.matchAll(/^BANK tier=(\d) reflections=(\d+) foliage=(\w+)/gm)].map(m=>m.slice(1).join(" ")),
    ["1 128 Off","0 0 Off","2 256 On","1 128 Off","0 0 Off","2 256 On"]);
for (let t=0;t<3;t++) {
    const data=read(path.join(crowd.dir,"Crowd"+t+".csv")).trim().split(/\r?\n/);
    const enemies=data.shift().split(",").indexOf("enemies");
    assert.equal(data.length,600);
    assert.ok(data.every(row=>Number(row.split(",")[enemies])===1000),"Expected a full crowd sample");
}

function asset(stage,filename) {
    const relative="media/"+stage.index+"-"+filename;
    if (files.has(relative)) return relative;
    const folder=filename.endsWith(".mp4") || stage===crowd || stage===launcher || stage===artwork ? stage.dir : path.join(stage.dir,"Output/Game");
    const file=path.join(folder,filename);
    assert.ok(fs.lstatSync(file).isFile(),filename);
    if (filename.endsWith(".mp4")) {
        const {streams:[stream]}=JSON.parse(execFileSync("ffprobe",["-v","error","-select_streams","v:0",
            "-show_entries","stream=codec_name,width,height,nb_frames,avg_frame_rate","-of","json",file],{encoding:"utf8"}));
        assert.equal(stream.codec_name,"h264");
        assert.equal(stream.width,1280);
        assert.equal(stream.height,720);
        const [n,d]=stream.avg_frame_rate.split("/").map(Number);
        assert.equal(n/d,stage===space ? 30 : 60);
        assert.ok(Number(stream.nb_frames)>0);
        if (stage===space) assert.equal(stream.nb_frames,space.log.match(/SPACE ok=True frames=(\d+)/)[1]);
        else {
            const data=path.join(stage.dir,"Output/Game",filename.replace(/\.mp4$/,".rgb"));
            if (fs.existsSync(data)) assert.equal(fs.statSync(data).size,1280*720*3*Number(stream.nb_frames),"Frame count mismatch in "+filename);
        }
    } else {
        const png=fs.readFileSync(file);
        assert.equal(png.subarray(1,4).toString(),"PNG");
        assert.ok(png.readUInt32BE(16)>=(stage===launcher ? 720 : 1024) && png.readUInt32BE(20)>=(stage===launcher ? 410 : 600));
    }
    files.set(relative,file);
    return relative;
}
const photo=(stage,item)=>asset(stage,item+".png");
let photoCount=0;
function image(stage,item,caption) {
    const ref=photo(stage,item);
    photoCount++;
    return '<figure><a class="shot" href="'+ref+'"><img width="1280" height="720" loading="lazy" alt="'+caption+'" src="'+ref+'"></a><figcaption>'+caption+'</figcaption></figure>';
}
function movie(stage,name,poster) {
    const ref=asset(stage,name+".mp4");
    return '<video controls playsinline preload="metadata" poster="'+photo(stage,poster)+'" src="'+ref+'"></video>';
}
const section=(id,label,lead,content)=>'<section id="m'+id+'"><div class="intro"><span>M'+id.replace("-",".")+
    '</span><div><h2>'+label+'</h2><p>'+lead+'</p></div></div>'+content+'</section>';
const group=(stage,items)=>'<div class="grid">'+items.map(([name,cap])=>image(stage,name,cap)).join("")+'</div>';
const film=(item,poster,title,note)=>'<figure>'+movie(rail,item,poster)+'<figcaption><strong>'+title+
    '</strong>'+note+'</figcaption></figure>';
const content=[
    section("0","从协议选择进入战场","每份档案的四个协议分别记录首局。先打六波，此后进入对应协议的无尽模式。",
        '<div class="grid">'+(launcher ?
            image(launcher,"LauncherPreview","单击开始游戏或按 Enter。拖动滑杆可以调整亮度。") :
            image(artwork,"Cover","Blender 封面原画。游戏本体直接进入协议界面。"))+
            image(front,"Title","Unity 实机。分别守住共生、方舟和观测首局的六波，解锁混沌协议。")+'</div>'+
        '<div class="grid">'+film("Transition","Protocols","从选择到开战","以每秒 60 帧录制。暂停后可以拖动查看切换过程。")+
        image(rail,"Pause","按 Esc 暂停，选择继续、重开或返回主菜单。")+'</div>'),
    section("1","选中、移动和开火","悬停查看详情。左键优先部署，空手单击可固定详情。框选友方后，点目标格移动。",
        group(rail,[["Shield","鼠标或手指划过金色晶体即可拾取。蓝色护盾条紧贴血条上方。"],
            ["Pinned","查看固定的详情栏和单位在石板上的投影。"],
            ["Marquee","拖动框选，只有可移动的友方会接收移动指令。"],["Squad","下达一次移动指令后检查编队位置。"]])+
        '<div class="grid">'+film("Heads","Heads185","七个头独立开火","观察各个头的静息、抬头与出弹，七个发射点均有记录。")+
        film("Field","Field60","双源电磁波","两组波先叠加再计算强度。观察相遇处的亮暗条纹。")+'</div>'),
    section("1-5","三波空间实验","从页面顶部的第 1、2、3 波按钮可直接跳转。实验记录与四个协议的首局进度分开保存。",
        group(space,[["Crossing","第一波。入口和出口的门号相同，观察单位穿越前后的位置。"],
            ["Closure","门失去通行条件后，观察线路和门牌。"],
            ["MirrorShot","第二波。镜面两侧的友方投影与敌方复制体。"],
            ["Mass545","第三波。同一引力场下，观察不同质量单位的偏移。"]])),
    section("2","预设蓝图与战地装配","实验室保存构筑。战场使用已有库存，缺少的结构与标签可交给制备建筑。观察入队前后的能量和原料。",
        group(front,[["Blueprint1280","在实验室编辑构筑并检查手性、稳定性和槽位。"],
            ["QueueBlueprint","排产前检查所需能量、原料与预计耗时。"],
            ["QueuedBlueprint","提交工单后，确认原料扣减且必要零件仍在库存。"],
            ["Overload","在检视栏查看过载后的烧灼和下限。"]])),
    section("3","灰腐地块、换齿权与撤离","探索只带回结算确认的收获。先辨认污染和可回收的零件，再决定净化、回收或撤离。",
        group(front,[["Map1280","九站探索的开放条件和局部压力。"],
            ["LossChoice","失守后在容量范围内选择可带回的物品。"],
            ["Contaminated","灰腐覆盖残骸时，回收和切除都需要先净化。"],
            ["Carrier","噬脑病毒取走一件零件。悬停查看击杀可入库的物品。"],
            ["StackedRemains","两具残骸与工坊在同一格。切除其中一具会放弃该具的样本，另外两项目标保留。"],
            ["SealedShop","废齿保管局第三波。制备暂停，29 能量不足以解封。"],
            ["ReleasedShop","支付 30 能量后，温室从原工单进度继续制备。"],
            ["SealedHost","温室解除查封后，步兵仍被单独查封。"],
            ["DualShield","双锁多头射手的七个头、护盾和手性标识。"]])),
    section("4","门网、投影和敌人","空间态下，同一节点的四条边可单独编号和调度。检查出口方向、负载、通行冷却与实际命中。",
        group(front,[["GateSideInspector","在右栏调整独立边线门的位置和方向。"],
            ["CurveInspector","调整曲率增幅器，查看能耗与可用门容量。"],
            ["SideEditor","选择边线，给门分配独立编号。"],
            ["SideField","同一网络中既有活动门，也有静默门。"],
            ["GateBlastWarning","空间型高压核心在门边蓄压。出口的向下箭头标出预计爆区。"],
            ["GateBlastHit","爆炸时核对穿门后的实际落点。"],
            ["Tether","寄生腐藤与宿主保持连接时的牵引状态。"],
            ["Detached","拉离宿主后检查质量和连线。"]])),
    section("5","亮度、材质和密集战场","对照图中，前三幅保持同一机位和模拟时刻，只改变亮度。后三幅来自千敌压力场景，三档画质各采集 600 帧。敌人耐久和移动已为压力测试调整。",
        group(front,[["B0","亮度 0"],["B50","亮度 50"],["B100","亮度 100"]])+
        group(crowd,[["Crowd0","流畅 · 1,000 个敌人"],["Crowd1","均衡 · 1,000 个敌人"],["Crowd2","精细 · 1,000 个敌人"]])+
        '<div class="grid">'+image(artwork,"Portraits","Blender 肖像原图。43 张卡、4 个分类和副官共 48 格。")+
        image(rail,"Heads215","Unity 实机。近看多头射手的枝干、果荚和飞行中的芽孢弹。")+'</div>')
].join("\n");
const waveLabels=["门与通行","双面镜","质量与引力"];
const jumps=waves.map(([,id,frame],i)=>'<button data-time="'+(Number(frame)/30)+'"><span>0'+id+'</span>'+waveLabels[i]+'</button>').join("");
const html=read(path.join(here,"Review.html")).replaceAll("@VERSION@",version)
    .replace("@FEATURE@",movie(space,"Space","MirrorShot")).replace("@CHAPTERS@",jumps)
    .replace("@SECTIONS@",()=>content).replace("@SOURCES@",[...stages,artwork].map(s=>s.name).join("　"));
assert.ok(!/@[A-Z]+@/.test(html));
const folder=fs.mkdtempSync(path.join(builds,"Review-"));
fs.mkdirSync(path.join(folder,"media"));
for (const [out,file] of files) {
    const target=path.join(folder,out);
    fs.copyFileSync(file,target,fs.constants.COPYFILE_EXCL);
    const hash=digest(fs.readFileSync(target));
    assert.equal(hash,digest(fs.readFileSync(file)));
    hashes.push(hash+"  "+out);
}
fs.writeFileSync(path.join(folder,"index.html"),html);
hashes.push(digest(Buffer.from(html))+"  index.html");
fs.writeFileSync(path.join(folder,"SHA256SUMS.txt"),hashes.join("\n")+"\n");
console.log(folder);
console.log(inputs.length+" inputs per build. "+files.size+" media including "+photoCount+" comparison images.");
