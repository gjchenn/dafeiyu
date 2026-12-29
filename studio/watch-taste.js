// Rebuild from confirmed actions and measured playback. No migration of the
// user's journal, and no interest inferred from time spent waiting for a model.
const petChoices = Symbol('observed decisions');
function petSummary(row) {
  const total=intervalSeconds(row.intervals);
  const deliberate=intervalSeconds(row.chosen);
  const active=intervalSeconds(row.nonWait);
  const ratio=seconds=>row.duration?Math.min(1,seconds/row.duration):0;
  const summary={
    watchedSeconds:rounded(total),watchRatio:ratio(total),actions:row.actions,
    chosenSeconds:rounded(deliberate),modelWaitSeconds:rounded(Math.max(0,total-active)),
    duration:rounded(row.duration),signal:'neutral',basisCode:'observed',
    basis:'还没拿定主意。采样和等回复的时间不会自动算成喜欢。'
  };
  const negative=[...row.dislikes].some(key=>row.skips.has(key)&&row.seen.has(key));
  let result;
  if(row.actions.share) result={signal:'like',basisCode:'confirmed-share',basis:'已确认分享过这条作品。'};
  else if(row.actions.stay && deliberate>=2 &&
      (deliberate>=8 || ratio(active)>=.6 || [...row.likes].some(key=>row.stays.has(key)&&row.extended.has(key))))
    result={signal:'like',basisCode:'chosen-stay',basis:'主动多看了 '+rounded(deliberate)+' 秒。'};
  else if(negative && !row.actions.stay)
    result={signal:'dislike',basisCode:'chosen-skip',basis:'明确说过不喜欢这个点，并实际划走了。'};
  else if(row.actions.skip)
    result={basisCode:'passing-skip',basis:'划走了，可能只是想换换口味。'};
  Object.assign(summary,result);
  // This index never goes into the UI, persona card or model context.
  Object.defineProperty(summary,petChoices,{value:row});
  return summary;
}
function petTopicSignal(ref,summary) {
  return petRecordedVote(summary,ref.proposalSignal,ref.source+'|'+ref.evidenceId);
}
function petRecordedVote(summary,proposal,key) {
  const row=summary[petChoices];
  if(proposal==='dislike')
    return !row.actions.share && !row.actions.stay && row.skips.has(key) && row.seen.has(key)?'dislike':'neutral';
  if(row.actions.share)return 'like';
  if(!row.stays.has(key)||!row.extended.has(key))return 'neutral';
  if(proposal==='like' && summary.chosenSeconds>=2)return 'like';
  return summary.signal==='like' && (summary.chosenSeconds>=8 ||
    summary.duration>0 && (summary.watchedSeconds-summary.modelWaitSeconds)/summary.duration>=.6)?'like':'neutral';
}
function petInterestSelection(items,limit){
  if(items.length<=limit)return items;
  const recent=items.slice(0,limit);
  // Keep room for up to three less frequent negative topics without flooding
  // the prompt. Retain the most recently updated topics within each group.
  const neg=items.filter(item=>item.signal==='dislike').slice(0,3);
  for(const choice of neg){
    if(recent.includes(choice))continue;
    const last=recent.findLastIndex(item=>item.signal!=='dislike');
    if(last>=0)recent[last]=choice;
  }
  return recent.sort((a,b)=>b.updatedAt-a.updatedAt);
}
function projectedInterests(state,summaries,{limit,evidenceLimit=0}){
  const items=state.interests.map(({evidence:refs,...topic})=>{
    const counts={like:0,dislike:0,neutral:0};
    const choices=[];
    for(const ref of refs){
      const vote=petTopicSignal(ref,summaries.get(ref.videoId));
      counts[vote]++;
      if(vote!=='neutral')choices.push(vote);
    }
    // One vote per distinct work. A run of newer choices can change old tastes.
    const latest=choices.slice(-5),likes=latest.filter(x=>x==='like').length;
    const dislikes=latest.length-likes;
    const signal=likes>dislikes?'like':dislikes>likes?'dislike':'neutral';
    const basis=latest.length?'最近 '+latest.length+' 次明确选择中，喜欢 '+likes+' 条，不喜欢 '+dislikes+' 条。':'还在观察，普通划走不算讨厌。';
    return {...topic,counts,signal,basis,evidenceCount:refs.length,refs};
  }).sort((a,b)=>b.updatedAt-a.updatedAt);
  return petInterestSelection(items,limit).map(({refs,...topic})=>{
    const evidence=evidenceLimit?refs.slice(-evidenceLimit).map(ref=>{
      const summary=summaries.get(ref.videoId),signal=petTopicSignal(ref,summary);
      const detail=signal!==summary.signal?{basisCode:'mixed-topic',basis:'这次选择没有明确针对这个主题。'}:{};
      return {...ref,proposalSignal:ref.proposalSignal??ref.signal,...summary,signal,...detail};
    }):[];
    return {...topic,evidence};
  });
}
