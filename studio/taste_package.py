"""Local desktop integration for evidenced preferences and one-shot video pacing."""
from pathlib import Path

def source(name):
    return Path(__file__).with_name(name).read_text(encoding='utf8')

def memory(s,one):
    s=one(s,'duration: 0, intervals: [], actions:', '''duration: 0, intervals: [], nonWait: [], chosen: [],
      skips:new Set(), stays:new Set(), seen:new Set(), extended:new Set(),
      likes:new Set(), dislikes:new Set(), actions:''')
    s=one(s,'      row.intervals.push(progress);','''      row.intervals.push(progress);
      const key=item.source+'|'+item.evidenceId;
      if(!item.sampleId.includes(':model-wait:')){
        row.nonWait.push(progress);
        row.seen.add(key);
        if(item.sampleId.includes(':stay-view:')){
          row.chosen.push(progress);
          row.extended.add(key);
        }
      }''')
    start=s.index('    if (onlyVideoId === undefined || item.videoId === onlyVideoId) result.get(item.videoId).actions')
    end=s.index('function text(value, label, maximum',start)
    s=s[:start]+'''    const row=result.get(item.videoId);
    if(!row || !item.confirmed)continue;
    row.actions[item.action]++;
    const key=item.source+'|'+item.evidenceId;
    if(item.action==='skip')row.skips.add(key);
    if(item.action==='stay')row.stays.add(key);
  }
  for(const topic of state.interests)for(const ref of topic.evidence){
    const row=result.get(ref.videoId);
    if(!row)continue;
    const key=ref.source+'|'+ref.evidenceId;
    if(ref.proposalSignal==='dislike')row.dislikes.add(key);
    if(ref.proposalSignal==='like')row.likes.add(key);
  }
  for(const [id,row] of result)result.set(id,petSummary(row));
  return result;
}
'''+source('watch-taste.js')+'\n'+s[end:]
    s=one(s,'  snapshot() {','  snapshot({allTopics=false}={}) {')
    s=one(s,'{ limit: 40, evidenceLimit: 20 }','{ limit: allTopics?state.interests.length:40, evidenceLimit: allTopics?5:20 }')
    s=one(s,'snapshot.interests.slice(0, 15).map','petInterestSelection(snapshot.interests,15).map')
    s=one(s,'...ref, reflection: ref.reflection.slice(0, 280)', '''signal:ref.signal,
        basis:ref.basis, reflection:ref.reflection.slice(0,120)''')
    s=one(s,'signal: summary.signal, proposalSignal: input.signal, assessmentVersion: 1',
          '''signal: petRecordedVote(summary,input.signal,origin+'|'+evidenceId), proposalSignal: input.signal, assessmentVersion: 1''')
    s=one(s,'喜好只依据实际观看进度与已确认互动；标题、画面和模型提案本身只能记为待观察。','偏好是你自己的，会随经历变化。只有真实的停留、分享或明确不喜欢且已确认划走才形成倾向。等回复和单纯换口味不算喜恶。')
    return s

def agent(s,one):
    s=one(s,'function parseWatchDecisionStrict(value, { shareContext, commentContext, reactionContext, mediaKind } = {}) {',
          '''function parseWatchDecisionStrict(value, { shareContext, commentContext, reactionContext, mediaKind, modelPaced=false } = {}) {
  const maxStay=modelPaced && mediaKind==='video'?180:10;''')
    s=one(s,'停留建议保守截到十秒','按作品类型和观看模式限制停留')
    s=one(s,'value.seconds > 10) value.seconds = 10;', 'value.seconds > maxStay) value.seconds = maxStay;')
    s=one(s,'value.seconds > 10 : value.seconds', 'value.seconds > maxStay : value.seconds')
    s=one(s,'只有停留动作可以包含1至10秒时长。','只有停留动作可以包含1至${maxStay}秒时长。')
    s=one(s,'mediaKind: (observation.state || observation).pageKind','modelPaced:watchOptions?.clipSeconds===0, mediaKind: (observation.state || observation).pageKind')
    s=one(s,'decisionProvider({ system: WATCH_SYSTEM_PROMPT, messages','decisionProvider({ system: messages[0].content, messages')
    a=s.index('  if(!imagePost&&!live&&watchOptions?.clipSeconds===0)')
    b=s.index('  if(watchOptions && !watchOptions.petRhythm)',a)
    return s[:a]+source('watch-taste-prompt.js')+'\n'+s[b:]

def watch(s,one):
    s=one(s,'const petAsked=new Set(), petBegan=this.now();','const petAsked=new Set(), petRecent=[], petBegan=this.now();')
    s=one(s,"reactionContext: await this.reactionContext(observedState.video.id), mediaKind: 'video'", "reactionContext: await this.reactionContext(observedState.video.id), mediaKind: 'video', modelPaced:petModelPaced")
    s=one(s,'        const sampleStartedAt = this.now();','''        options.petRecent=petRecent.slice(-5);
        const sampleStartedAt = this.now();''')
    anchor='        if (learned && decision.topics.length) this.personaMemory.updateAgentInterests'
    return one(s,anchor,'''        if(learned && decision.topics.length){
          petRecent.push({action:decision.action,topics:decision.topics.slice(0,2).map(x=>x.topic.slice(0,40))});
          if(petRecent.length>5)petRecent.shift();
        }
'''+anchor)

def adapt_taste(path,data,one,label):
    if path=='app.mjs':
        return one(data.decode(),'return reply(response, 200, personaMemory.snapshot());','return reply(response, 200, personaMemory.snapshot({allTopics:true}));').encode()
    if path=='public/app.js':
        s=data.decode()
        a=s.index('(0,Z.jsx)("h2",{children:"'+label('正在形成的兴趣')+'"}')
        b=s.index(']}),(0,Z.jsxs)("section",{className:"persona-records"',a)
        s=s[:a]+'(0,Z.jsx)(PetTastePanel,{items:e?.interests||[]})'+s[b:]
        s=one(s,'function tL({interest:e})',source('taste-ui.js')+'\nfunction tL({interest:e})')
        s=one(s,'className:"interest-card interest-details"', 'className:"interest-card interest-details","data-taste":e.signal')
        s=one(s,'let r=nL.get(e?.basisCode)??e?.basis;',"""if(e?.modelWaitSeconds>0)i.push('其中等回复 '+e.modelWaitSeconds.toFixed(1)+' 秒');
        let r=nL.get(e?.basisCode)??e?.basis;""")
        return s.encode()
    fn={'persona-memory.mjs':memory,'api-agent.mjs':agent,'autonomous-watch.mjs':watch}.get(path)
    return fn(data.decode(),one).encode() if fn else data
