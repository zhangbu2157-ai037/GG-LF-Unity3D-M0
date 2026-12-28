// Regenerate the recorded sample, refusing incomplete, unpaired or unrelated runs.
// node Tools/Frontier/Summarize.mjs Builds/FrontierRun-... Builds/FrontierRun-... [--write|--check]
import { readFileSync,writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'
import { fieldId } from '../Parity/Versions.mjs'

const [surveyDir, firstDir, action]=process.argv.slice(2)
if (!firstDir) throw new Error('Expected a -Seeds 10 -Survey 10 run and a -Seeds 10 -Tactics run')
const read=(dir,name)=>readFileSync(join(dir,name),'utf8').replace(/^\uFEFF/,'').replace(/\r/g,'')
function table(dir,name) {
    const [header,...data]=read(dir,name+'.csv').trimEnd().split('\n')
    const keys=header.split(',')
    return data.map(row=>{
        const values=row.split(',')
        assert.equal(values.length,keys.length,name)
        return Object.fromEntries(keys.map((key,i)=>[key,/^-?\d+(?:\.\d+)?$/.test(values[i]) ? Number(values[i]) : values[i]]))
    })
}
const gameId=x=>[x.mode,x.protocol,x.seed,x.site].join('/')
const sum=(rows,key)=>rows.reduce((a,x)=>a+x[key],0)
const avg=(rows,key)=>Number((sum(rows,key)/rows.length).toFixed(2))
const range=(rows,key)=>Math.min(...rows.map(x=>x[key]))+'–'+Math.max(...rows.map(x=>x[key]))
const won=rows=>rows.filter(x=>x.result==='Won').length+'/'+rows.length
function series(dir) {
    const g=table(dir,'games'),w=table(dir,'waves'),l=table(dir,'leaks')
    assert.equal(new Set(g.map(gameId)).size,g.length,'duplicate game')
    assert.equal(sum(g,'leaks'),l.length)
    assert.equal(sum(w,'leaks'),l.length)
    const match=(x,y)=>gameId(x)===gameId(y)
    for (const x of g) {
        const waves=w.filter(y=>match(x,y))
        assert.ok(['Won','Lost'].includes(x.result))
        assert.equal(waves.length,x.cleared+Number(x.result==='Lost'),gameId(x))
        assert.equal(waves.at(-1).endCore,x.core)
        assert.equal(waves.at(-1).energy,x.energy)
        assert.equal(sum(waves,'leaks'),x.leaks)
        assert.equal(l.filter(y=>match(x,y)).length,x.leaks)
        assert.equal(sum(waves,'kills'),x.kills)
        for (const [i,y] of waves.entries()) assert.equal(y.wave,i+1)
    }
    return {g,w,l}
}
const main=series(surveyDir),tactics=series(firstDir)
const survey=table(surveyDir,'survey')
const journal=read(surveyDir,'research.txt')
const meta=journal.split('\n')[0]
assert.equal(meta,read(firstDir,'research.txt').split('\n')[0])
if (action==='--write' || action==='--check')
    assert.ok(meta.startsWith('Rules '+fieldId+' '),'The current playtest report requires '+fieldId)
const missionRows=main.g.filter(x=>x.mode==='site')
const field=main.g.filter(x=>x.mode!=='site')
assert.equal(field.length,80)
assert.equal(missionRows.length,9)
assert.equal(tactics.g.length,110)
assert.equal(survey.length,360)
const rowset=new Set(survey.map(x=>[x.seed,x.site,x.policy,x.tool].join('/')))
for (let seed=101;seed<=110;seed++)
for (let site=0;site<9;site++)
for (const arm of ['outpost/0','mixed/-1','mixed/0','mixed/1'])
    assert.ok(rowset.has([seed,site,arm].join('/')),'incomplete pair')
for(const x of field.filter(x=>x.mode==='campaign')) {
    const ref=tactics.g.find(y=>y.mode==='base' && y.protocol===x.protocol && y.seed===x.seed)
    assert.deepEqual({...ref,mode:'campaign'},x,'different base game')
}
const protocols={plant:'共生',human:'方舟',third:'观测',chaos:'混沌'}
const arms={base:'默认装配',bare:'不装配',pulse:'不装配 + 电磁震荡',network:'多节点', 'network-pulse':'多节点 + 电磁震荡'}
const nodes=['沉滩前哨','分岔水渠','逆相标本室','过载堤岸','孢沼温床','双生镜湖','斜角防线','废齿保管局','深层齿心']
const text=[]
const line=(s='')=>text.push(s)
const row=(...cells)=>line('| '+cells.join(' | ')+' |')
function header(...labels) {
    line()
    row(...labels)
    row(...labels.map(()=>'---'))
}
function section(name) { line(); line('## '+name); line() }
line('# 本体固定策略对照')
line()
line('这是一组模拟层回归。所有指令均经过玩家命令接口，使用项目 Unity 版本附带的 Mono。独立的交互与渲染检查见[本体核对表](CONSISTENCY.md)。')
line()
line('`'+meta+'`')
line()
line('完整流程 '+main.g.length+' 局、'+main.w.length+' 波、'+main.l.length+' 条漏防。另有 '+survey.length+' 局配对探索和 '+tactics.g.length+' 局战术对照。战术对照的 40 局基线与完整流程相同，不能把两次执行当成额外的独立样本。')
section('六波首局')
line('种子 42–51，无研发。默认按掉落顺序尝试安装，另一组只取消装配。共生优先射手和光能打击，方舟及混沌会使用火炮。观测单节点优先补标记观察者，多节点在第 2 和第 6 列铺节点、其间布置观察者。震荡组在卡牌可用时瞄准队列首敌。累计过载含外部降稳，烧灼计入实际损血。')
header('协议','策略','通关','平均剩余核心','平均能量','漏防','过载','累计烧灼')
for (const [id,name] of Object.entries(protocols))
for (const [mode,label] of Object.entries(arms)) {
    const rows=tactics.g.filter(x=>x.protocol===id && x.mode===mode)
    if (!rows.length) continue
    assert.equal(rows.length,10)
    row(name,label,won(rows),avg(rows,'core'),avg(rows,'energy'),sum(rows,'leaks'),sum(rows,'overloads'),Math.round(sum(rows,'overloadHp')))
}
section('无尽进度')
line('每种协议 10 局。验证有效失守与研发记账时，守过第 10 波即停止增援。观测采用多节点策略，不自动收集能量孢。此前守住的波数独立计分，结果不能用于推算持续操作下的耐久上限。')
header('协议','守住波数','平均守住','有效失守','漏防','变体','过载','平均能量')
for (const [id,name] of Object.entries(protocols)) {
    const rows=field.filter(x=>x.protocol===id && x.mode==='endless')
    assert.equal(rows.length,10)
    row(name,range(rows,'cleared'),avg(rows,'cleared'),rows.filter(x=>x.result==='Lost'&&x.cleared>=10).length+'/10',sum(rows,'leaks'),sum(rows,'variants'),sum(rows,'overloads'),avg(rows,'energy'))
}
section('从新档到深层齿心')
line('种子 42 的四协议流程后按顺序出发，每局守住全部波次并清理撤离。各站继承相同档案上的前置研发、蓝图和抗体。素材为本局携带数，出发前后仍会消费资源。')
header('节点','种子','守住','核心','素材','回收','样本','制备','装配','过载','转化','穿门','联动击杀')
for (let i=0;i<nodes.length;i++) {
    const x=missionRows[i]
    assert.equal(x.site,i)
    assert.equal(x.result,'Won')
    row(nodes[i],x.seed,x.cleared,x.core,x.matter,x.salvage,x.samples,x.forged,x.installed,x.overloads,x.conversions,x.crossings,x.linked)
}
const complete=journal.match(/^Complete, (\d+) jobs (\d+) changes (\d+) recoveries (\d+) tech, (\d+) prints$/m)
assert.ok(complete)
line()
line('累计制备 '+complete[1]+' 件、转化 '+complete[2]+' 次、回收 '+complete[3]+' 次。已解锁 '+complete[4]+' 项研发，保存 '+complete[5]+' 份构筑。')
section('九站配对')
line('以走完全程后的研发为起点，同一地点、同一种子 101–110 各有四组。不继承配对局的奖励和残留。驻守组使用产能、步兵、观察者、节点和净化，不施放进攻法术。混编组会炮击、回收，并针对节点调整布防。仅在混编三组内比较出发工具。')
const choices=[['驻守','outpost',0],['混编 · 预清理','mixed',-1],['混编 · 常规','mixed',0],['混编 · 主动接种','mixed',1]]
const matchArm=(rows,[label,policy,tool])=>rows.filter(x=>x.policy===policy && x.tool===tool)
header('组别','通关','平均核心','平均初始灰腐格','平均携带素材','养殖产量','过载','累计烧灼','转化','叛变','变体','穿门')
for (const arm of choices) {
    const rows=matchArm(survey,arm)
    row(arm[0],won(rows),avg(rows,'core'),avg(rows,'initialTiles'),avg(rows,'cargo'),sum(rows,'harvested'),
        sum(rows,'overloads'),Math.round(sum(rows,'burn')),sum(rows,'conversions'),sum(rows,'betrayals'),sum(rows,'variants'),sum(rows,'passes'))
}
line()
line('携带素材按结算前的货舱计数。配对局止于胜负判定，未选择失守时要带回的物品。下表的“常规”均指混编常规出发。过载按每次进入状态记数，同一未装配单位在干扰消退后可再次过载。')
header('节点','驻守','预清理','常规','接种','常规平均携带素材','常规累计过载','常规转化','常规样本')
for (let i=0;i<nodes.length;i++) {
    const all=survey.filter(x=>x.site===i)
    const standard=matchArm(all,choices[2])
    row(nodes[i],...choices.map(c=>won(matchArm(all,c))),avg(standard,'cargo'),sum(standard,'overloads'),
        sum(standard,'conversions'),sum(standard,'samples'))
}
line()
const defeated=survey.filter(x=>x.result==='Lost')
const groups={}
for (const x of defeated) {
    const id=nodes[x.site]+'第 '+(x.cleared+1)+' 波'
    groups[id]=(groups[id]||0)+1
}
line('失守分布为'+(Object.keys(groups).length ? Object.entries(groups).map(([point,count])=>point+' '+count+' 局').join('、') : '零')+'。')
section('复测')
line('在工程根目录运行以下命令。两组数据均从隔离的纯 C# 进程写入新目录，不访问玩家档案。脚本检查配对完整性、逐波计数与结算，再核对两组相同基线。命令回放由对局工具逐局核对。')
line()
line('```powershell')
line('pwsh -File Tools/Frontier/Check.ps1 -Seeds 10 -Survey 10')
line('pwsh -File Tools/Frontier/Check.ps1 -Seeds 10 -Tactics')
line('node Tools/Frontier/Summarize.mjs <第一组目录> <第二组目录> --check')
line('```')
line()
line('用 `--write` 可按同一套采样条件重新生成本页。逐波明细见输出目录的 `waves.csv` 与 `leaks.csv`。条件与局限见[战术复盘](WAVE-REVIEW.md)。')
const output=text.join('\n')+'\n'
const dest=new URL('../../docs/PLAYTEST.md',import.meta.url)
if (action==='--write') writeFileSync(dest,output)
else if (action==='--check') assert.equal(readFileSync(dest,'utf8').replace(/\r/g,''),output)
else process.stdout.write(output)
if (action) console.log('Verified '+(main.g.length+survey.length+tactics.g.length)+' game records and '+(main.w.length+tactics.w.length)+' regular wave reports')
