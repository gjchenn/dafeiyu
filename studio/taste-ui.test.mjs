import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import path from 'node:path';

export async function testTastePanel(browser, root){
  const context=await browser.newContext({viewport:{width:940,height:720},serviceWorkers:'block'});
  const read=file=>readFileSync(path.join(root,'public',file),'utf8');
  const items=Array.from({length:17},(_,i)=>{
    const signal=i===16?'dislike':i%2?'like':'neutral';
    return {key:String(i),topic:'测试主题 '+i,signal,counts:{[signal]:1},basis:'test',evidenceCount:1,
      evidence:[{signal,source:'api',watchedSeconds:12,modelWaitSeconds:9,basis:'实测划走',reflection:'测试感想'}]};
  });
  const main=read('app.js');
  const end=main.lastIndexOf('(0,Uw.createRoot)');
  assert(end>0);
  // Render the actual bundled component with dummy data, without mounting any service.
  const js=main.slice(0,end)+'(0,Uw.createRoot)(document.getElementById("root")).render(Z.jsx(PetTastePanel,{items:'+JSON.stringify(items)+'}));';
  await context.route('**/*',async route=>{
    const name=new URL(route.request().url()).pathname;
    if(name==='/')return route.fulfill({contentType:'text/html',body:'<!doctype html><meta charset="utf-8"><link rel="stylesheet" href="/app.css"><link rel="stylesheet" href="/pet.css"><div id="root" class="app-frame"></div><script type="module" src="/app.js"></script>'});
    if(name==='/app.js')return route.fulfill({contentType:'text/javascript',body:js});
    if(['/app.css','/pet.css'].includes(name))return route.fulfill({contentType:'text/css',body:read(name.slice(1))});
    return route.abort();
  });
  try{
    const page=await context.newPage();
    await page.addInitScript(()=>{window.__pet={icon:''}});
    page.setDefaultTimeout(4500);
    page.on('pageerror',e=>console.log(e.message.slice(0,90)));
    await page.goto('https://offline.invalid/');
    await page.locator('.pet-taste-more').click();
    const cards=page.locator('.pet-taste details');
    assert.equal(await cards.count(),17);
    await page.getByRole('button',{name:/暂不感兴趣/}).click();
    assert.equal(await cards.count(),1);
    await cards.locator('summary').click();
    assert.match(await cards.innerText(),/等回复 9.0 秒/);
    assert.match(await cards.innerText(),/实测划走/);
    await page.setViewportSize({width:460,height:620});
    assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
    console.log('ok interest tabs, pagination, explanations and narrow layout');
  }finally{await context.close()}
}
