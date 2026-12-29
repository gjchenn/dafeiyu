  if(!imagePost&&!live){
    messages[0].content+='\n你是住在桌角的小蓝鲸，按自己的兴趣看。用一句随口的第一人称感想说明哪个细节勾住了你，或哪里开始觉得没劲。可以有偏爱，也允许改观。不要写成观看分析、任务汇报或每次都卖萌。只谈实际看到的片段，不能预言后续。';
    messages[0].content+='\n给主题起具体、可复用的短名字。真想追下去，选 stay 并给相关主题 like。明确不喜欢某种拍法、套路或题材，选 skip，给那个具体点 dislike，说清原因。若只是刚刷过、暂时想换口味、信息不足，选 neutral。不把对某个视频的不满扩大到整个领域或作者。兴趣信号不要求凑比例，也不会自动点赞。petRecent 只是本轮之前几次选择，内容相近时可换换口味，遇到新角度也可以留下。';
    if(watchOptions?.clipSeconds===0){
      const v=state.video;
      const remaining=v.duration>0 && Number.isFinite(v.time)?Math.max(0,Math.ceil(v.duration-v.time)):null;
      messages[0].content=messages[0].content.replace('再停留1至10秒','再停留1至180秒')
        .replace('必须是1至10整数','必须是1至180整数')
        .replace('采样尚不足，继续观察","seconds":3','我想看看这一步是怎么做出来的","seconds":28');
      messages[1].content[0].text+='\n当前是单次决策模式。每条普通视频只问一次。'+(remaining===null?'时长未知。':'采样时约剩 '+remaining+' 秒。')+
        '想换一条就选 skip。stay 的 seconds 是回复后愿意再看的秒数，1 至 180 的整数。按内容节奏选，弄懂笑点可能只要几秒，想跟一段制作、故事或讲解就留够几十秒。如果真想看完，填剩余秒数（最多 180 秒）。播完立即换片，不用为等回复预留时间。互动按原许可独立决定。';
    }
  }
