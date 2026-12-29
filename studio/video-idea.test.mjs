import assert from 'node:assert/strict';
import {videoIdea} from './video-idea.mjs';
const video={title:'@某人 · 第64集，非遗手工小玩意 #桌角',readyState:4,paused:false};
const state={pageKind:'video',video};
assert.equal(videoIdea(state),'手艺');
for(const key of ['privateChatVisible','loginRequired','verificationRequired','blocked','unsupportedPage'])
  assert.equal(videoIdea({...state,[key]:true}),undefined);
for(const title of ['@小猫123 风吹过','@某人 · 推荐','猫咪受伤','音乐节事故','http://abc.com/猫咪',''])
  assert.equal(videoIdea({...state,video:{...video,title}}),undefined);
for(const [title,key] of [['小猫找纸箱','猫咪'],['初学编程','科技'],['看看风景','自然'],['一起烘焙','美食']])
  assert.equal(videoIdea({...state,video:{...video,title}}),key);
assert.equal(videoIdea({...state,pageKind:'live-preview'}),undefined);
assert.equal(videoIdea({...state,videoSelection:{ambiguous:true}}),undefined);
console.log('OK public video themes, private or blocked surfaces excluded');
